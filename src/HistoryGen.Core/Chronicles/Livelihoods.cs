using HistoryGen.Core.Definitions;
using HistoryGen.Core.History;
using HistoryGen.Core.Random;
using HistoryGen.Core.World;

namespace HistoryGen.Core.Chronicles;

/// <summary>
/// How people find their food. The land decides it for each site, and it shapes what a realm
/// holds dear, how it treats its neighbours, what those who grow up there are like, and the customs
/// they keep.
/// </summary>
internal sealed class Livelihoods(Chronicle story) : Chapter(story)
{
    /// <summary>Another way of life must feed this many percent more people before a realm counts as living by it.</summary>
    private const int Lead = 25;

    /// <summary>In percent of the present way, how good another must be for a hungry town to turn to it.</summary>
    private const int GoodEnough = 55;

    private const int TurnPermille = 120;

    private readonly Dictionary<Site, Dictionary<Livelihood, int>> _yields = [];
    private Pcg32 _dice = null!;

    public void SetUp()
    {
        _dice = State.Stream("chronicle_livelihoods");
        FeedSites();
        foreach (Realm realm in State.LivingRealms)
        {
            Enrol(realm);
        }
        foreach (Figure figure in State.Figures.Where(f => f.IsAlive))
        {
            Raise(figure);
        }
    }

    /// <summary>A realm takes the customs of the one it came from, or those of its own way of life.</summary>
    public void Enrol(Realm realm)
    {
        FeedSites();
        realm.Livelihood = MainOf(realm);
        if (realm.Parent is Realm { Customs: { } inherited })
        {
            realm.Customs = inherited;
        }
        else if (realm.Livelihood is { } way)
        {
            Pcg32 dice = State.Stream("customs", realm.Id);
            realm.Customs = new Customs(dice.Pick(way.Feasts), dice.Pick(way.Burials), dice.Pick(way.Laws));
        }
        Shape(realm);
    }

    public void EndYear()
    {
        FeedSites();
        foreach (Realm realm in Story.LivingRealms)
        {
            FollowThePeople(realm);
        }
        Quarrel();
    }

    /// <summary>What someone eats as a child, and how it is won, stays with them.</summary>
    public void Raise(Figure figure)
    {
        figure.Customs = figure.Realm?.Customs;
        if (figure.Home?.Livelihood is not { } way || Story.RaceOf(figure) is null)
        {
            return;
        }
        figure.Upbringing = way;
        foreach ((string trait, int shift) in way.Traits)
        {
            figure.Traits[trait] = Math.Clamp(figure.Traits[trait] + shift, 0, 100);
        }
    }

    /// <summary>What the land around a site gives to those who live in some way, about 0 to 150 for each cell.</summary>
    public int YieldOf(Site site, Livelihood way) => YieldsOf(site)[way];

    /// <summary>After a lean year a town may give up the way of life that failed it.</summary>
    public void Turn(Realm realm, HistoryEvent famine)
    {
        foreach (Site site in Story.SitesOf(realm).Where(s => s.Livelihood == realm.Livelihood))
        {
            Livelihood old = site.Livelihood!;
            Livelihood other = Rules.Livelihoods.Livelihoods.Where(l => l != old).MaxBy(l => YieldOf(site, l))!;
            if (YieldOf(site, other) * 100 < YieldOf(site, old) * GoodEnough || !realm.Dice.ChancePermille(TurnPermille))
            {
                continue;
            }
            site.Livelihood = other;
            Story.Economy.ForgetLand(site);
            Tell("event.livelihood_changed", 35, [("site", site), ("civ", realm)],
                [("old_key", old.Key), ("new_key", other.Key)], [famine], site);
            return; // the others wait and see
        }
    }

    /// <summary>Every place that has none yet takes up the way of life that suits its land and its people best.</summary>
    private void FeedSites()
    {
        foreach (Site site in State.Sites.Where(s => s is { Owner: not null, IsRuined: false, IsLair: false, Livelihood: null }))
        {
            site.Livelihood = Rules.Livelihoods.Livelihoods.MaxBy(l => YieldOf(site, l));
        }
    }

    private Dictionary<Livelihood, int> YieldsOf(Site site)
    {
        if (_yields.TryGetValue(site, out Dictionary<Livelihood, int>? yields))
        {
            return yields;
        }
        WorldMap map = State.Map;
        int reach = Rules.Economy.Reach;
        string[] biomes =
        [
            .. Story.CellsAround(site, reach)
                .Where(c => site.SquaredDistanceTo(c % map.Size, c / map.Size) <= reach * reach)
                .Select(c => map.Definitions.Biomes[map.Biome[c]].Key),
        ];
        bool hasRiver = Story.Land.NearRiver[Story.CellOf(site)];
        return _yields[site] = Rules.Livelihoods.Livelihoods.ToDictionary<Livelihood, Livelihood, int>(l => l, l =>
            (biomes.Sum(b => l.Land.GetValueOrDefault(b)) / biomes.Length + (hasRiver ? l.River : 0))
                * l.Races.GetValueOrDefault(site.RaceKey, 100) / 100, ReferenceEqualityComparer.Instance);
    }

    /// <summary>The way of life that feeds the most people of a realm.</summary>
    private Livelihood? MainOf(Realm realm)
    {
        Dictionary<Livelihood, int> fed = PeopleFedBy(realm);
        return Rules.Livelihoods.Livelihoods.Where(fed.ContainsKey).MaxBy(l => fed[l]);
    }

    private Dictionary<Livelihood, int> PeopleFedBy(Realm realm)
    {
        // Livelihoods are records, which would compare and hash all that they hold.
        var fed = new Dictionary<Livelihood, int>(ReferenceEqualityComparer.Instance);
        foreach (Site site in Story.SitesOf(realm))
        {
            if (site.Livelihood is { } way)
            {
                fed[way] = fed.GetValueOrDefault(way) + site.TotalPopulation;
            }
        }
        return fed;
    }

    /// <summary>A realm that grew or shrank may live in another way than before. Its customs stay.</summary>
    private void FollowThePeople(Realm realm)
    {
        if (MainOf(realm) is not { } way || way == realm.Livelihood)
        {
            return;
        }
        Dictionary<Livelihood, int> fed = PeopleFedBy(realm);
        Livelihood? old = realm.Livelihood;
        if (old is not null && fed[way] * 100 <= fed.GetValueOrDefault(old) * (100 + Lead))
        {
            return;
        }
        realm.Livelihood = way;
        Shape(realm);
        if (old is not null)
        {
            Tell("event.way_of_life_changed", 45, [("civ", realm)], [("old_key", old.Key), ("new_key", way.Key)], site: realm.Capital);
        }
    }

    private static void Shape(Realm realm)
    {
        realm.Shifts.Clear();
        foreach ((string key, int shift) in (realm.Livelihood?.Shifts ?? []).Concat(realm.Customs?.Law.Shifts ?? []))
        {
            realm.Shifts[key] = realm.Shifts.GetValueOrDefault(key) + shift;
        }
    }

    /// <summary>Neighbours who live off the same land in different ways get in each other's way.</summary>
    private void Quarrel()
    {
        foreach (LivelihoodQuarrel quarrel in Rules.Livelihoods.Quarrels)
        {
            foreach (Realm doer in Story.LivingRealms.Where(r => r.Livelihood?.Key == quarrel.Doer))
            {
                foreach (Realm victim in Story.LivingRealms.Where(r => r != doer && r.Livelihood?.Key == quarrel.Victim))
                {
                    if (!Story.AreNeighbours(doer, victim) || doer.SwornAllies.Contains(victim) || Story.War.AreAtWar(doer, victim)
                        || !_dice.ChancePermille(quarrel.Permille)
                        || Chronicle.Nearest(Story.SitesOf(victim), doer.Capital) is not { } site)
                    {
                        continue;
                    }
                    HistoryEvent harm = Tell("event.livelihood_quarrel", 40, [("civ", doer), ("victim", victim), ("site", site)],
                        [("variant", quarrel.Variant)], [Story.RelationOf(doer, victim)?.SouredBy], site);
                    Story.ShiftStanding(doer, victim, -12, harm);
                    victim.Grudges.TryAdd(doer, new Grudge("cause." + quarrel.Variant, harm));
                }
            }
        }
    }
}
