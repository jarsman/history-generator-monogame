using HistoryGen.Core.Definitions;
using HistoryGen.Core.History;
using HistoryGen.Core.Random;
using HistoryGen.Core.World;

namespace HistoryGen.Core.Chronicles;

/// <summary>
/// The wild. Bands of lesser monsters gather in savage land, in ruins and on old
/// battlefields. They grow and raid the towns nearby, until a realm hunts them down.
/// Now and then a new great beast wakes and makes its lair.
/// </summary>
internal sealed class Wild(Chronicle story) : Chapter(story)
{
    public const int MaxStrength = 130;

    /// <summary>A band attacks towns once it is this strong.</summary>
    private const int RaidStrength = 40;

    /// <summary>The dead rise only where at least this many fell.</summary>
    private const int DeadForGrave = 400;

    /// <summary>The battlefields where the dead may rise, oldest first.</summary>
    private readonly Queue<(Site Site, HistoryEvent Battle)> _graves = [];

    public List<Band> Bands { get; } = [];

    public void EndYear()
    {
        Pcg32 dice = Story.WorldDice;
        if (Bands.Count < Rules.Wild.MaxBands && dice.ChancePermille(Rules.Wild.SpawnPermille))
        {
            GatherBand(dice);
        }
        if (dice.ChancePermille(Rules.Wild.AwakenPermille))
        {
            WakeBeast(dice);
        }
        foreach (Band band in Bands.ToArray())
        {
            band.Strength = Math.Min(MaxStrength, band.Strength + dice.Range(band.BandKind.Growth));
            band.KnownStrength = band.Strength;
            if (band.Strength >= RaidStrength && dice.ChancePermille(350))
            {
                Raid(band, dice);
            }
        }
    }

    public void OnBattle(Site site, int casualties, HistoryEvent battle)
    {
        if (casualties >= DeadForGrave)
        {
            _graves.Enqueue((site, battle));
        }
    }

    /// <summary>The nearest town of a realm, if there is one within reach.</summary>
    public Site? NearestTown((int X, int Y) cell, int reach) =>
        NearestTown(cell) is { } town && town.SquaredDistanceTo(cell.X, cell.Y) <= reach * reach ? town : null;

    public void End(Band band, HistoryEvent why)
    {
        band.EndedEvent = why;
        band.Nest?.IsNest = false;
        Bands.Remove(band);
    }

    // Lairs.

    /// <summary>The most savage empty land of some places, far from every site, that suits the creature.</summary>
    public int? FindLair(Creature creature, Pcg32 dice) => FindWildCell(dice, 80, cell =>
        Story.Placement.SuitsBeast(creature, cell)
        && !State.Sites.Exists(s => Math.Abs(s.X - cell % State.Map.Size) <= 4 && Math.Abs(s.Y - cell / State.Map.Size) <= 4))?.Cell;

    /// <summary>A lair with its beast. The caller tells how it came to be, and then calls <see cref="OpenLair"/>.</summary>
    /// <param name="beastName">A new one unless given.</param>
    public Lair MakeLair(Creature creature, int cell, Pcg32 dice, Name? beastName = null)
    {
        Site site = Story.Placement.AddLair(dice, creature, cell);
        site.FoundedYear = Year;
        Figure beast = Story.AddBeast(creature, dice.Range(100, 600), site);
        beast.Name = beastName ?? beast.Name;
        return new Lair(site, creature) { Beast = beast, Arrived = Year };
    }

    public void OpenLair(Lair lair, HistoryEvent why)
    {
        lair.Site.FoundedEvent = why;
        lair.ArrivedEvent = why;
        State.Lairs.Add(lair);
    }

    private void WakeBeast(Pcg32 dice)
    {
        Creature creature = dice.Pick(State.Definitions.Creatures);
        if (FindLair(creature, dice) is not { } cell)
        {
            return;
        }
        Lair lair = MakeLair(creature, cell, dice);
        OpenLair(lair, Tell("event.beast_awakened", 60, [("beast", lair.Beast), ("site", lair.Site)],
            [("creature_key", creature.Key)], site: lair.Site));
    }

    // Bands.

    /// <summary>On an old battlefield, in a ruin, or in the wild.</summary>
    private void GatherBand(Pcg32 dice)
    {
        BandKind[] kinds = Rules.Wild.Bands;
        if (_graves.Count > 0 && dice.ChancePermille(300))
        {
            (Site field, HistoryEvent battle) = _graves.Dequeue();
            AddBand(Array.Find(kinds, k => k.Key == "band.undead")!, field.Cell, field.IsRuined ? field : null, battle, dice);
            return;
        }
        int roll = dice.Index(kinds.Sum(k => k.Weight));
        int pick = 0;
        while (roll >= kinds[pick].Weight)
        {
            roll -= kinds[pick].Weight;
            pick++;
        }
        BandKind kind = kinds[pick];
        Site[] ruins = [.. State.Sites.Where(s => s.IsRuined && !s.IsLair && !s.IsNest && Suits(kind, Story.CellOf(s)))];
        if (ruins.Length > 0 && dice.ChancePermille(500))
        {
            Site ruin = dice.Pick(ruins);
            AddBand(kind, ruin.Cell, ruin, null, dice);
        }
        else if (FindWildCell(dice, 60, cell => Suits(kind, cell)) is { Score: >= 50 } wild)
        {
            AddBand(kind, (wild.Cell % State.Map.Size, wild.Cell / State.Map.Size), null, null, dice);
        }
    }

    private bool Suits(BandKind kind, int cell) =>
        kind.Biomes.Length == 0 || kind.Biomes.Contains(State.Map.Definitions.Biomes[State.Map.Biome[cell]].Key);

    /// <summary>Looks at some cells and takes the most savage one that no realm owns.</summary>
    private (int Cell, int Score)? FindWildCell(Pcg32 dice, int tries, Func<int, bool> suits)
    {
        WorldMap map = State.Map;
        (int Cell, int Score)? best = null;
        for (int attempt = 0; attempt < tries; attempt++)
        {
            int cell = dice.Index(map.CellCount);
            if (map.Water[cell] != Water.Land || State.Territory[cell] != 0 || !suits(cell))
            {
                continue;
            }
            int score = map.Savagery[cell] + dice.Index(30);
            if (best is null || score > best.Value.Score)
            {
                best = (cell, score);
            }
        }
        return best;
    }

    private void AddBand(BandKind kind, (int X, int Y) cell, Site? nest, HistoryEvent? cause, Pcg32 dice)
    {
        Name name = State.Names.Pick("band", dice, "beast", State.Definitions.CreatureLanguage);
        var band = new Band(State.Entities.Count + 1, kind, name, cell.X, cell.Y, nest, dice.Range(kind.Strength));
        State.Entities.Add(band);
        nest?.IsNest = true;
        band.FoundedEvent = Tell("event.band_gathered", 40, nest is null ? [("band", band)] : [("band", band), ("site", nest)],
            [("variant", nest is null ? "wild" : "nest")], [cause], nest, cell);
        Bands.Add(band);
    }

    private Site? NearestTown((int X, int Y) cell) => State.Sites
        .Where(s => s.Owner is not null && !s.IsRuined && !s.IsLair)
        .MinBy(s => s.SquaredDistanceTo(cell.X, cell.Y));

    private void Raid(Band band, Pcg32 dice)
    {
        if (NearestTown((band.X, band.Y), Rules.Wild.RaidReach) is not { } town)
        {
            Roam(band);
            return;
        }
        Realm realm = town.Owner!;
        int dead = Math.Min(town.TotalPopulation / 10, band.Strength * dice.Range(1, 4));
        Chronicle.AddPeople(town, -dead);
        Chronicle.AddWealth(town, -5);
        band.Raids++;
        HistoryEvent raid = Tell("event.band_raid", band.Raids <= 2 ? 40 : 30, [("band", band), ("site", town), ("civ", realm)],
            [("dead", Math.Max(dead, 1))], [band.FoundedEvent, band.RousedEvent], town);
        if (band.BandKind.Loot)
        {
            realm.Treasury = Math.Max(0, realm.Treasury - band.Strength * 5);
        }
        Religion.Inspire(realm, -1);
        // A realm at war has other worries.
        if (!Story.War.InWar(realm) || !dice.ChancePermille(600))
        {
            Hunt(band, realm, raid, dice);
        }
    }

    /// <summary>A band without a nest moves towards the nearest town.</summary>
    private void Roam(Band band)
    {
        if (band.Nest is null && NearestTown((band.X, band.Y)) is { } town)
        {
            band.X += Math.Sign(town.X - band.X) * 2;
            band.Y += Math.Sign(town.Y - band.Y) * 2;
        }
    }

    /// <summary>The realm strikes back, led by its marshal or its champion.</summary>
    private void Hunt(Band band, Realm realm, HistoryEvent raid, Pcg32 dice)
    {
        Figure? leader = Offices.HolderOf(realm, Offices.Marshal);
        if (leader is null || dice.ChancePermille(400))
        {
            leader = Offices.HolderOf(realm, Offices.Champion) ?? leader;
        }
        int strength = Story.ArmyOf(realm) * 2 / 3 + dice.Range(0, 40);
        if (leader is not null)
        {
            strength += leader.Traits["skill_war"] / 2 + leader.Traits["bravery"] / 4;
        }
        (string, Subject)[] who = leader is null
            ? [("civ", realm), ("band", band)]
            : [("civ", realm), ("band", band), ("figure", leader)];
        if (strength > band.Strength + dice.Range(0, 40))
        {
            HistoryEvent victory = Tell("event.band_destroyed", 45, who, leader is null ? [("variant", "no_leader")] : null,
                [raid], band.Nest, (band.X, band.Y));
            End(band, victory);
            leader?.Renown += 10;
            return;
        }
        Tell("event.band_hunt_failed", 40, who,
            [("variant", leader is null ? "repulsed_no_leader" : "repulsed")], [raid], band.Nest, (band.X, band.Y));
        band.Strength = Math.Max(20, band.Strength - 20);
        if (leader is not null && dice.ChancePermille(250))
        {
            Story.Kill(leader, "event.figure_slain_by_band", 50, [("band", band)], causes: [raid]);
        }
    }
}
