using HistoryGen.Core.Definitions;
using HistoryGen.Core.Random;
using HistoryGen.Core.Schema;
using HistoryGen.Core.World;

namespace HistoryGen.Core.History;

/// <summary>
/// Where the peoples come from. One pair of creatures has children that spread over the
/// world, and the gods shape each branch until it is one of the peoples of today.
/// </summary>
/// <remarks>
/// It is written when the chronicle begins, because only then the gods have names. It has
/// random streams of its own, so the history that follows is the same with or without it.
/// </remarks>
internal static class Origins
{
    /// <summary>Peoples arise in these years, and all species they come from before them.</summary>
    private static readonly IntRange PeoplesArise = new(-140_000, -40_000);
    private const int LastAncestors = -150_000;

    /// <summary>Regions smaller than this are not worth a journey.</summary>
    private const int MinRegionCells = 8;

    private static readonly string[] Fates = ["fade.cold", "fade.hunger", "fade.kin", "fade.forsaken"];

    /// <param name="Shaper">The god its first faith prays to.</param>
    /// <param name="Home">The cell where it arose.</param>
    private sealed record People(Race Race, Faith Faith, Deity Shaper, int Home);

    public static void Write(HistoryState state)
    {
        Era era = state.Era;
        state.Era = Era.Origins;
        new Writer(state).Write();
        state.Era = era;
    }

    private sealed class Writer(HistoryState state)
    {
        private readonly WorldMap _map = state.Map;
        private readonly Pcg32 _rng = state.Stream("origins");
        private readonly Region[] _landRegions = FindLandRegions(state.Map);
        private readonly int[] _landmass = FindLandmasses(state.Map);

        public void Write()
        {
            List<People> peoples =
            [
                .. from faith in state.Faiths
                   where faith.Parent is null && faith.Gods.Count > 0
                   let race = state.Definitions.FindRace(faith.RaceKey)
                   where race is not null
                   select new People(race, faith, faith.Gods[0], HomeOf(race)),
            ];
            if (peoples.Count == 0)
            {
                return;
            }

            Species first = AddFirstPair(_rng.Pick(peoples).Shaper);
            Branch(first, peoples);
            AddLostBranches([.. peoples.Select(p => p.Shaper)]);
            foreach (Species ancestor in state.Species.Where(s => s.Children.Count > 0).ToArray())
            {
                End(ancestor, ancestor.Children.Max(c => c.EmergedYear) + _rng.Range(5_000, 15_000), "fade.descendants", 30);
            }
        }

        private Species AddFirstPair(Deity maker)
        {
            int year = -_rng.Range(300_000, 500_000);
            int cradle = PickCradle();
            Species species = AddSpecies(null, null, maker, cradle, year, null);
            Forebear[] pair = [AddForebear(species, "sex.female"), AddForebear(species, "sex.male")];
            species.EmergedEvent = state.AddEvent("event.first_pair", year, 90,
                [("god", maker), ("first", pair[0]), ("second", pair[1]), ("species", species)],
                [("biome_key", species.BiomeKey), ("region_id", species.RegionId)], cell: CellAt(cradle));
            pair[0].FirstEvent = pair[1].FirstEvent = species.EmergedEvent;
            return species;
        }

        /// <summary>Splits the peoples in two at random, again and again, until each stands alone.</summary>
        private void Branch(Species parent, List<People> peoples)
        {
            for (int k = peoples.Count - 1; k > 0; k--)
            {
                int j = _rng.Index(k + 1);
                (peoples[k], peoples[j]) = (peoples[j], peoples[k]);
            }
            int half = peoples.Count < 2 ? peoples.Count : _rng.Range(1, peoples.Count - 1);
            foreach (List<People> group in (List<People>[])[peoples[..half], peoples[half..]])
            {
                if (group.Count == 1)
                {
                    People people = group[0];
                    Species race = Shape(parent, people.Race, people.Shaper, people.Home, _rng.Range(PeoplesArise), 75);
                    people.Faith.FoundedEvent?.Causes.Add(race.EmergedEvent);
                }
                else if (group.Count > 1)
                {
                    int year = parent.EmergedYear + (LastAncestors - parent.EmergedYear) / 100 * _rng.Range(20, 60);
                    int home = Between(parent, [.. group.Select(p => p.Home)]);
                    Branch(Shape(parent, null, _rng.Pick(group).Shaper, home, year, 60), group);
                }
            }
        }

        /// <summary>One or two species that left no children.</summary>
        private void AddLostBranches(List<Deity> gods)
        {
            Species[] ancestors = [.. state.Species.Where(s => s.Children.Count > 0)];
            HashSet<int> settled = [.. state.Species.Select(s => s.RegionId)];
            Region[] free = [.. _landRegions.Where(r => !settled.Contains(r.Id))];
            int count = Math.Min(_rng.Range(1, 2), free.Length);
            for (int k = 0; k < count; k++)
            {
                Region region = _rng.Pick([.. free.Where(r => !settled.Contains(r.Id))]);
                settled.Add(region.Id);
                Species parent = _rng.Pick(ancestors);
                int year = _rng.Range(parent.EmergedYear + 10_000, -80_000);
                // The parent must still be there.
                year = Math.Min(year, parent.Children.Max(c => c.EmergedYear));
                Species lost = Shape(parent, null, _rng.Pick(gods), NearestCells(parent.Cell)[region.Id], year, 50);
                End(lost, year + _rng.Range(15_000, 50_000), _rng.Pick(Fates), 40);
            }
        }

        /// <summary>A god leads some of a species away and makes them into another.</summary>
        private Species Shape(Species parent, Race? race, Deity god, int cell, int year, int importance)
        {
            string change = "change." + (race?.Key ?? BiomeAt(cell));
            Species species = AddSpecies(parent, race, god, cell, year, change);
            string way = species.RegionId == parent.RegionId ? "home" : _landmass[parent.Cell] == _landmass[cell] ? "land" : "sea";
            species.EmergedEvent = state.AddEvent("event.species_shaped", year, importance,
                [("god", god), ("parent", parent), ("species", species)],
                [("biome_key", species.BiomeKey), ("change_key", change), ("domain_key", god.Domain), ("region_id", species.RegionId), ("variant", way), ("wish_key", "wish." + god.Domain)],
                [parent.EmergedEvent], cell: CellAt(cell));
            return species;
        }

        private void End(Species species, int year, string cause, int importance)
        {
            species.EndedYear = year;
            species.EndedEvent = state.AddEvent("event.species_faded", year, importance, [("species", species)],
                [("cause_key", cause)], [species.EmergedEvent], cell: CellAt(species.Cell));
        }

        private Species AddSpecies(Species? parent, Race? race, Deity shaper, int cell, int year, string? change)
        {
            Name? name = race is null ? state.Names.Pick("species", _rng, "house", state.Definitions.CreatureLanguage) : null;
            var species = new Species(state.Species.Count + 1, parent, race?.Key, name, shaper, cell, _map.Region[cell], BiomeAt(cell), year, change);
            state.Species.Add(species);
            parent?.Children.Add(species);
            return species;
        }

        private Forebear AddForebear(Species species, string sex)
        {
            Name name = state.Names.Pick("forebear", _rng, "person", state.Definitions.CreatureLanguage, Site.WithoutPrefix(sex));
            var forebear = new Forebear(state.Forebears.Count + 1, species, sex, name);
            state.Forebears.Add(forebear);
            return forebear;
        }

        // Places.

        private (int X, int Y) CellAt(int cell) => (cell % _map.Size, cell / _map.Size);

        /// <summary>That of the region, which may have specks of others in it.</summary>
        private string BiomeAt(int cell) => _map.Definitions.Biomes[_map.Regions[_map.Region[cell] - 1].BiomeId].Key;

        private static Region[] FindLandRegions(WorldMap map)
        {
            HashSet<int> land = [.. Enumerable.Range(0, map.CellCount).Where(c => map.Water[c] == Water.Land).Select(c => map.Region[c])];
            return [.. map.Regions.Where(r => land.Contains(r.Id) && r.CellCount >= MinRegionCells)];
        }

        /// <summary>The richest cell of one of the five richest regions.</summary>
        private int PickCradle()
        {
            var riches = new long[_map.Regions.Count + 1];
            for (int cell = 0; cell < _map.CellCount; cell++)
            {
                riches[_map.Region[cell]] += _map.Water[cell] == Water.Land ? 1 + _map.Fertility[cell] : 0;
            }
            int[] best = [.. _map.Regions.Select(r => r.Id).Where(id => riches[id] > 0).OrderByDescending(id => riches[id]).ThenBy(id => id).Take(5)];
            int region = _rng.Pick(best);
            return Enumerable.Range(0, _map.CellCount).Where(c => _map.Region[c] == region && _map.Water[c] == Water.Land).MaxBy(c => _map.Fertility[c]);
        }

        /// <summary>Land the race thrives on, near the seat of its oldest realm.</summary>
        private int HomeOf(Race race)
        {
            int seat = state.AllRealms.Where(r => r.Race == race).MinBy(r => r.Founded)!.Seat;
            int home = seat;
            int best = 0;
            Dictionary<int, int> nearest = NearestCells(seat);
            foreach (Region region in _landRegions)
            {
                int liking = race.PreferredBiomes.GetValueOrDefault(_map.Definitions.Biomes[region.BiomeId].Key);
                int cell = nearest[region.Id];
                int score = liking * 1000 / (40 + RealmPlacement.SquareRoot(SquaredDistance(cell, seat)));
                (home, best) = score > best ? (cell, score) : (home, best);
            }
            return home;
        }

        /// <summary>The land halfway from where a species arose to the middle of other places, but not where it is already.</summary>
        private int Between(Species parent, int[] others)
        {
            int from = parent.Cell;
            int x = (from % _map.Size + others.Sum(o => o % _map.Size) / others.Length) / 2;
            int y = (from / _map.Size + others.Sum(o => o / _map.Size) / others.Length) / 2;
            int middle = y * _map.Size + x;
            Dictionary<int, int> nearest = NearestCells(middle);
            return _landRegions.Where(r => state.Species.TrueForAll(s => s.RegionId != r.Id)).Select(r => nearest[r.Id])
                .DefaultIfEmpty(from).MinBy(c => SquaredDistance(c, middle));
        }

        /// <summary>For each region with land, its land cell nearest to a place.</summary>
        private Dictionary<int, int> NearestCells(int place)
        {
            var nearest = new Dictionary<int, int>();
            for (int cell = 0; cell < _map.CellCount; cell++)
            {
                if (_map.Water[cell] == Water.Land
                    && (!nearest.TryGetValue(_map.Region[cell], out int other) || SquaredDistance(cell, place) < SquaredDistance(other, place)))
                {
                    nearest[_map.Region[cell]] = cell;
                }
            }
            return nearest;
        }

        private int SquaredDistance(int a, int b)
        {
            int x = a % _map.Size - b % _map.Size;
            int y = a / _map.Size - b / _map.Size;
            return x * x + y * y;
        }

        /// <summary>For each cell a number that all cells share which can be reached without crossing the sea.</summary>
        private static int[] FindLandmasses(WorldMap map)
        {
            var landmass = new int[map.CellCount];
            int count = 0;
            var open = new Stack<int>();
            for (int start = 0; start < landmass.Length; start++)
            {
                if (landmass[start] != 0 || map.Water[start] == Water.Ocean)
                {
                    continue;
                }
                landmass[start] = ++count;
                open.Push(start);
                while (open.TryPop(out int cell))
                {
                    foreach (int direction in WorldMap.AllDirections)
                    {
                        int next = map.Neighbour(cell, direction);
                        if (next >= 0 && landmass[next] == 0 && map.Water[next] != Water.Ocean)
                        {
                            landmass[next] = count;
                            open.Push(next);
                        }
                    }
                }
            }
            return landmass;
        }
    }
}
