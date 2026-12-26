using HistoryGen.Core.Definitions;
using HistoryGen.Core.Random;
using HistoryGen.Core.World;

namespace HistoryGen.Core.History;

/// <summary>
/// Places the sites: those of the living realms, those that fallen realms left
/// behind, and the lairs of great beasts. Sites keep a distance from each other,
/// and the best land is taken first.
/// </summary>
internal sealed class SitePlacement
{
    private readonly HistoryState _state;
    private readonly LandFacts _land;
    private readonly WorldMap _map;

    /// <summary>Cells too close to a site for another one.</summary>
    private readonly bool[] _blocked;

    public SitePlacement(HistoryState state, LandFacts land)
    {
        _state = state;
        _land = land;
        _map = state.Map;
        _blocked = new bool[_map.CellCount];
        int landPerSite = Math.Max(20, land.LandCells / state.Scale.Sites);
        Spacing = Math.Max(3, RealmPlacement.SquareRoot(landPerSite) / 2);
    }

    /// <summary>The least distance between two sites.</summary>
    public int Spacing { get; }

    public void PlaceSitesOfLivingRealms()
    {
        Pcg32 rng = _state.Stream("sites");
        // Capitals first, so that nothing takes their place.
        foreach (Realm realm in _state.LivingRealms)
        {
            AddCapital(rng, realm, realm.Seat);
            Block(realm.Seat, Spacing);
        }

        int[] area = new int[_state.Entities.Count + 1];
        var candidates = new List<(int Score, int Cell)>[area.Length];
        foreach (Realm realm in _state.LivingRealms)
        {
            candidates[realm.Id] = [];
        }
        long salt = rng.NextU32();
        for (int i = 0; i < _map.CellCount; i++)
        {
            int owner = _state.Territory[i];
            if (owner == 0)
            {
                continue;
            }
            area[owner]++;
            int score = _land.Score(((Realm)_state.Entities[owner - 1]).Race, i);
            if (score > 0)
            {
                // A little noise, so that sites do not line up on the very best land.
                candidates[owner].Add((score + (int)(IntNoise.Hash2(i, 0, salt) % 60), i));
            }
        }

        // About 80% of all sites belong to living realms; ruins and lairs are the rest.
        int areaPerSite = Math.Max(20, area.Sum() * 10 / (_state.Scale.Sites * 8));
        foreach (Realm realm in _state.LivingRealms)
        {
            PlaceTowns(rng, realm, candidates[realm.Id], Math.Max(3, area[realm.Id] / areaPerSite) - 1);
        }

        foreach (Site site in _state.Sites)
        {
            // Larger places may have a minority from the nearest realm of another race.
            string? minority = _state.Definitions.SiteType(site.Type).Rank >= 5 && rng.ChancePermille(300)
                ? NearestForeignRace(site)
                : null;
            _state.Populate(site, rng, minority);
        }
    }

    /// <summary>What a fallen realm built around its old capital. The backstory decides what became of it.</summary>
    public void PlaceSitesOfFallenRealm(Realm realm)
    {
        Pcg32 rng = _state.Stream("fallen_sites", realm.Id);
        var sites = new List<Site>();
        if (!_blocked[realm.Seat])
        {
            sites.Add(AddCapital(rng, realm, realm.Seat));
            Block(realm.Seat, Spacing);
        }
        int want = rng.Range(2, 4) + 1;
        foreach (int widen in (int[])[3, 6, 12])
        {
            foreach ((_, int cell) in BestFirst(CellsAround(realm, Spacing * widen)))
            {
                if (sites.Count >= want)
                {
                    break;
                }
                if (!_blocked[cell])
                {
                    string type = PickType(rng, realm.Race, cell, sites.Count, want, remotePercent: 50);
                    sites.Add(AddSite(rng, realm, cell, type));
                    Block(cell, Spacing);
                }
            }
            if (sites.Count > 0)
            {
                break;
            }
        }
        if (sites.Count == 0)
        {
            // No free land anywhere near: the old seat stands right beside another site.
            sites.Add(AddCapital(rng, realm, realm.Seat));
        }
        else if (!sites[0].IsCapital)
        {
            // The spot of the old capital was taken, so the best other site was the seat.
            sites[0].Type = realm.Race.CapitalType;
            sites[0].ThemeKey = Site.ThemeOf(realm.Race.CapitalType);
            sites[0].IsCapital = true;
            realm.Capital = sites[0];
        }
        foreach (Site site in sites)
        {
            _state.Populate(site, rng);
        }
    }

    /// <summary>Lairs in savage land, away from towns.</summary>
    public void PlaceLairs()
    {
        Pcg32 rng = _state.Stream("lairs");
        int want = rng.Range(_state.Scale.Lairs);
        long salt = rng.NextU32();
        int spacing = Math.Max(4, _map.Size / 14);
        List<(int Score, int Cell)> ranked = BestFirst(
            from i in Enumerable.Range(0, _map.CellCount)
            where _map.Water[i] == Water.Land
            let wild = _state.Territory[i] == 0 ? 120 : 0
            select (_map.Savagery[i] * 2 + (int)(IntNoise.Hash2(i, 7, salt) % 100) + wild, i));

        IReadOnlyList<Creature> creatures = _state.Definitions.Creatures;
        int totalWeight = creatures.Sum(c => c.Weight);
        for (int k = 0; k < want; k++)
        {
            int roll = rng.Index(totalWeight);
            int pick = 0;
            while (roll >= creatures[pick].Weight)
            {
                roll -= creatures[pick].Weight;
                pick++;
            }
            Creature creature = creatures[pick];
            int cell = ranked.Select(r => r.Cell).FirstOrDefault(i => !_blocked[i] && SuitsBeast(creature, i), -1);
            if (cell >= 0)
            {
                _state.Lairs.Add(new Lair(AddLair(rng, creature, cell), creature));
                Block(cell, spacing);
            }
        }
    }

    /// <summary>Of equal scores the lower cell comes first. Score and cell make one number, which sorts much faster than pairs.</summary>
    private static List<(int Score, int Cell)> BestFirst(IEnumerable<(int Score, int Cell)> cells)
    {
        long[] order = [.. cells.Select(c => (-(long)c.Score << 32) | (uint)c.Cell)];
        Array.Sort(order);
        return [.. order.Select(o => (-(int)(o >> 32), (int)(o & uint.MaxValue)))];
    }

    private void PlaceTowns(Pcg32 rng, Realm realm, List<(int Score, int Cell)> candidates, int want)
    {
        var cells = new List<int>();
        foreach ((_, int cell) in BestFirst(candidates))
        {
            if (cells.Count >= want)
            {
                break;
            }
            if (!_blocked[cell])
            {
                cells.Add(cell);
                Block(cell, Spacing);
            }
        }
        int farthest = Math.Max(1, cells.Select(c => SquaredDistance(c, realm.Seat)).DefaultIfEmpty().Max());
        for (int k = 0; k < cells.Count; k++)
        {
            int remotePercent = SquaredDistance(cells[k], realm.Seat) * 100 / farthest;
            AddSite(rng, realm, cells[k], PickType(rng, realm.Race, cells[k], k, cells.Count, remotePercent));
        }
    }

    /// <summary>Draws from the race's table of sites, after weighing what the place is good for.</summary>
    /// <param name="index">How many of this realm's <paramref name="count"/> sites got better land.</param>
    private string PickType(Pcg32 rng, Race race, int cell, int index, int count, int remotePercent)
    {
        bool nearBorder = IsNearBorder(cell);
        KeyValuePair<string, int>[] table = [.. race.SiteTypes.OrderBy(t => t.Key, StringComparer.Ordinal)];
        var weights = new int[table.Length];
        for (int j = 0; j < table.Length; j++)
        {
            SiteType type = _state.Definitions.SiteType(table[j].Key);
            int weight = table[j].Value;
            weight = type.Needs switch
            {
                "ore" => _land.NearOre[cell] ? weight : 0,
                "forest" => _land.IsForest[cell] ? weight : weight / 4,
                "border" => nearBorder ? weight * 3 : weight / 5,
                "remote" => remotePercent > 50 ? weight * 2 : weight / 4,
                _ => weight,
            };
            // Large places on the best land, small ones on the rest.
            if (index < count / 3 && type.Rank >= 4)
            {
                weight *= 3;
            }
            else if (index >= count * 2 / 3 && type.Rank <= 2)
            {
                weight *= 2;
            }
            weights[j] = weight;
        }
        int total = weights.Sum();
        if (total <= 0)
        {
            return race.SiteTypes.ContainsKey("site.hamlet") ? "site.hamlet" : table[0].Key;
        }
        int roll = rng.Index(total);
        int pick = 0;
        while (roll >= weights[pick])
        {
            roll -= weights[pick];
            pick++;
        }
        return table[pick].Key;
    }

    private Site AddCapital(Pcg32 rng, Realm realm, int cell)
    {
        Site site = AddSite(rng, realm, cell, realm.Race.CapitalType);
        site.IsCapital = true;
        realm.Capital = site;
        return site;
    }

    public Site AddSite(Pcg32 rng, Realm realm, int cell, string type)
    {
        Name name = _state.Names.Pick("site", rng, "place", realm.Race.Language, "place");
        var site = new Site(_state.Sites.Count + 1, cell % _map.Size, cell / _map.Size, type, name)
        {
            RaceKey = realm.Race.Key,
            Founder = realm,
            Owner = realm,
        };
        _state.Sites.Add(site);
        return site;
    }

    public Site AddLair(Pcg32 rng, Creature creature, int cell)
    {
        // The first version named a lair as a town and then again as a beast.
        // Both draws stay, because the first one uses up a name.
        _state.Names.Pick("site", rng, "place", _state.Definitions.CreatureLanguage);
        Name name = _state.Names.Pick("site", rng, "beast", _state.Definitions.CreatureLanguage, "place");
        var site = new Site(_state.Sites.Count + 1, cell % _map.Size, cell / _map.Size, "site.lair", name)
        {
            RaceKey = creature.Key,
            Founder = null,
            Owner = null,
            State = "state.occupied",
            ThemeKey = "theme.lair_" + Site.WithoutPrefix(creature.Key),
        };
        _state.Sites.Add(site);
        return site;
    }

    public bool SuitsBeast(Creature creature, int cell) =>
        (creature.LairBiomes.Length == 0 || creature.LairBiomes.Contains(_map.Definitions.Biomes[_map.Biome[cell]].Key))
        && _map.Strangeness[cell] >= creature.MinStrangeness;

    private IEnumerable<(int Score, int Cell)> CellsAround(Realm realm, int radius)
    {
        int size = _map.Size;
        int cx = realm.Seat % size;
        int cy = realm.Seat / size;
        for (int y = Math.Max(cy - radius, 0); y <= Math.Min(cy + radius, size - 1); y++)
        {
            for (int x = Math.Max(cx - radius, 0); x <= Math.Min(cx + radius, size - 1); x++)
            {
                int cell = y * size + x;
                int score = _land.Score(realm.Race, cell);
                if (score > 0)
                {
                    yield return (score + (int)(IntNoise.Hash2(cell, 1, realm.Id) % 80), cell);
                }
            }
        }
    }

    /// <summary>Is there wild land, or another realm, within three cells?</summary>
    private bool IsNearBorder(int cell)
    {
        int size = _map.Size;
        int cx = cell % size;
        int cy = cell / size;
        for (int y = Math.Max(cy - 3, 0); y <= Math.Min(cy + 3, size - 1); y++)
        {
            for (int x = Math.Max(cx - 3, 0); x <= Math.Min(cx + 3, size - 1); x++)
            {
                int other = y * size + x;
                if (_map.Water[other] == Water.Land && _state.Territory[other] != _state.Territory[cell])
                {
                    return true;
                }
            }
        }
        return false;
    }

    private string? NearestForeignRace(Site site) =>
        _state.Sites.Where(s => s.IsCapital && s.RaceKey != site.RaceKey).MinBy(s => s.SquaredDistanceTo(site))?.RaceKey;

    private int SquaredDistance(int a, int b)
    {
        int dx = a % _map.Size - b % _map.Size;
        int dy = a / _map.Size - b / _map.Size;
        return dx * dx + dy * dy;
    }

    private void Block(int cell, int radius)
    {
        int size = _map.Size;
        int cx = cell % size;
        int cy = cell / size;
        for (int y = Math.Max(cy - radius, 0); y <= Math.Min(cy + radius, size - 1); y++)
        {
            for (int x = Math.Max(cx - radius, 0); x <= Math.Min(cx + radius, size - 1); x++)
            {
                if ((x - cx) * (x - cx) + (y - cy) * (y - cy) <= radius * radius)
                {
                    _blocked[y * size + x] = true;
                }
            }
        }
    }
}
