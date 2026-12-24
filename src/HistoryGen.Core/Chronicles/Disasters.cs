using HistoryGen.Core.Definitions;
using HistoryGen.Core.History;
using HistoryGen.Core.Random;
using HistoryGen.Core.World;

namespace HistoryGen.Core.Chronicles;

/// <summary>
/// Natural disasters. The map says where each kind can strike: earthquakes near high
/// mountains, floods on great rivers, storms on the coast. Named plagues that travel
/// from realm to realm are here too.
/// </summary>
internal sealed class Disasters(Chronicle story) : Chapter(story)
{
    private const string Drought = "disaster.drought";

    private const int YearsOfPlague = 3;

    private static readonly string[] BurningBiomes =
        ["biome.taiga", "biome.temperate_forest", "biome.savanna", "biome.shrubland", "biome.jungle"];

    /// <summary>For each kind the sites it can strike, and how likely each is. Later towns are not in it.</summary>
    private readonly Dictionary<string, List<(Site Site, int Risk)>> _risks = [];

    /// <summary>The named plagues that still travel.</summary>
    public List<Outbreak> Outbreaks { get; } = [];

    /// <summary>The risk of each kind of disaster at a cell, if it is above 0.</summary>
    public static Dictionary<string, int> RisksAt(WorldMap map, int x, int y)
    {
        const int VolcanoReach = 4;
        int size = map.Size;
        int lava = map.Definitions.Geology.FirstOrDefault(g => g.Key == "geology.igneous_extrusive")?.Id ?? -1;
        int highest = 0;
        int volcanic = 0;
        bool onCoast = false;
        int river = 0;
        for (int ny = Math.Max(0, y - VolcanoReach); ny <= Math.Min(size - 1, y + VolcanoReach); ny++)
        {
            for (int nx = Math.Max(0, x - VolcanoReach); nx <= Math.Min(size - 1, x + VolcanoReach); nx++)
            {
                int near = ny * size + nx;
                int height = map.Elevation[near];
                highest = Math.Max(highest, height);
                if (map.Geology[near] == lava && height >= 1000 && map.Water[near] == Water.Land)
                {
                    volcanic = Math.Max(volcanic, height / 100);
                }
                if (Math.Abs(nx - x) <= 1 && Math.Abs(ny - y) <= 1)
                {
                    onCoast |= map.Water[near] == Water.Ocean;
                    river = Math.Max(river, map.RiverFlow[near]);
                }
            }
        }
        int cell = y * size + x;
        int rain = map.Rainfall[cell];
        bool canBurn = rain < 1400 && BurningBiomes.Contains(map.Definitions.Biomes[map.Biome[cell]].Key);
        (string Kind, int Risk)[] all =
        [
            ("disaster.earthquake", (highest - 600) / 50),
            ("disaster.eruption", volcanic),
            ("disaster.flood", Math.Min(river / 20, 40) + (rain >= 1500 && river > 0 ? 5 : 0)),
            (Drought, (700 - rain) / 20),
            ("disaster.storm", onCoast ? 20 : 0),
            ("disaster.wildfire", canBurn ? 15 + Math.Max(0, map.Temperature[cell]) / 2 : 0),
        ];
        return all.Where(r => r.Risk > 0).ToDictionary(r => r.Kind, r => r.Risk);
    }

    public void SetUp()
    {
        foreach (DisasterKind kind in Rules.Disasters.Kinds)
        {
            _risks[kind.Key] = [];
        }
        foreach (Site site in State.Sites.Where(s => !s.IsLair))
        {
            foreach ((string kind, int risk) in RisksAt(State.Map, site.X, site.Y))
            {
                _risks.GetValueOrDefault(kind)?.Add((site, risk));
            }
        }
    }

    /// <summary>How many percent of the harvest a drought takes.</summary>
    public int DroughtCutOf(Realm realm) => realm.DroughtUntil >= Year ? 40 : 0;

    public void EndYear()
    {
        Pcg32 dice = Story.WorldDice;
        SpreadPlagues(dice);
        foreach (DisasterKind kind in Rules.Disasters.Kinds)
        {
            if (dice.ChancePermille(kind.Chance) && PickSite(kind, dice) is { } site)
            {
                Strike(kind, site, dice);
            }
        }
    }

    /// <summary>A plague travels along trade routes and over borders.</summary>
    private void SpreadPlagues(Pcg32 dice)
    {
        Outbreaks.RemoveAll(o => Year - o.Year > YearsOfPlague);
        foreach (Outbreak plague in Outbreaks)
        {
            Realm[] sick = [.. plague.Struck];
            // In a long history a realm can lose its last town and still have a ruler. Nobody is left there to fall sick.
            foreach (Realm realm in Story.LivingRealms.Where(r => !sick.Contains(r) && Story.SitesOf(r).Length > 0))
            {
                foreach (Realm source in sick)
                {
                    int chance = Story.Economy.AreTrading(source, realm) ? 450 : Story.AreNeighbours(source, realm) ? 250 : 0;
                    if (chance > 0 && dice.ChancePermille(chance))
                    {
                        Story.Towns.SpreadSickness(realm, plague.Event, dice, plague, source);
                        break;
                    }
                }
            }
        }
    }

    private Site? PickSite(DisasterKind kind, Pcg32 dice)
    {
        (Site Site, int Risk)[] pool = [.. _risks[kind.Key].Where(r => r.Site.Owner is not null && r.Site.TotalPopulation > 0)];
        if (pool.Length == 0)
        {
            return null;
        }
        int roll = dice.Index(pool.Sum(p => p.Risk));
        int pick = 0;
        while (roll >= pool[pick].Risk)
        {
            roll -= pool[pick].Risk;
            pick++;
        }
        return pool[pick].Site;
    }

    private int PickSeverity(Pcg32 dice)
    {
        int[] weights = Rules.Disasters.SeverityWeights;
        int roll = dice.Index(weights.Sum());
        return roll < weights[0] ? 0 : roll < weights[0] + weights[1] ? 1 : 2;
    }

    private void Strike(DisasterKind kind, Site center, Pcg32 dice)
    {
        Realm realm = center.Owner!;
        int severity = PickSeverity(dice);
        // A god may shield the faithful.
        HistoryEvent? miracle = Story.Faith.Shield(realm, kind.Gods, center, kind.Key, dice);
        severity -= miracle is null ? 0 : 1;
        if (severity < 0)
        {
            return;
        }
        bool isDrought = kind.Key == Drought;
        var dead = new Dictionary<Site, int>();
        foreach (Site site in isDrought ? Story.SitesOf(realm) : SitesHitBy(kind, center))
        {
            int level = site == center || isDrought ? severity : severity - 1;
            if (level < 0)
            {
                continue;
            }
            dead[site] = site.TotalPopulation * dice.Range(kind.Deaths[level]) / 1000;
            Chronicle.AddPeople(site, -dead[site]);
            Chronicle.AddWealth(site, -kind.Wealth[level]);
            if (level >= 1)
            {
                site.State = "state.declining";
            }
        }
        int deaths = dead.Values.Sum();
        if (deaths < 10 && severity == 0)
        {
            return; // a scare, not a disaster
        }
        string name = Site.WithoutPrefix(kind.Key);
        HistoryEvent disaster = Tell("event.disaster", 45 + 10 * severity, [("civ", realm), ("site", center)],
            [("variant", name), ("severity_key", Rules.Disasters.Severity[severity]), ("deaths", deaths)], [miracle], center);
        Religion.Inspire(realm, -3 - 2 * severity);
        if (isDrought)
        {
            realm.DroughtEvent = disaster;
            realm.DroughtUntil = Year + kind.Years![severity];
            return;
        }
        // Survivors go to the nearest town of the realm that was not hit. The worst can leave a town in ruins.
        foreach (Site site in dead.Keys)
        {
            Site? refuge = Chronicle.Nearest(Story.SitesOf(realm).Where(s => !dead.ContainsKey(s)), site);
            if (severity == 2 && site == center && kind.CanRuin && !site.IsCapital && site.TotalPopulation < 1000
                && dice.ChancePermille(700))
            {
                HistoryEvent end = Tell("event.site_destroyed", 60, [("site", site), ("civ", realm)],
                    [("cause_key", "cause." + name)], [disaster], site);
                Story.Towns.Flee(site, refuge, end, site.TotalPopulation);
                Story.Downfall.Ruin(site, end, "cause." + name);
            }
            else if (severity >= 1 && dead[site] > 0)
            {
                Story.Towns.Flee(site, refuge, disaster, site.TotalPopulation / (12 - 4 * severity));
            }
        }
    }

    /// <summary>The struck site first, then the others at risk around it.</summary>
    private IEnumerable<Site> SitesHitBy(DisasterKind kind, Site center) =>
        _risks[kind.Key].Select(r => r.Site)
            .Where(s => s != center && s.Owner is not null && kind.Radius > 0
                && Math.Abs(s.X - center.X) <= kind.Radius && Math.Abs(s.Y - center.Y) <= kind.Radius)
            .Prepend(center);
}
