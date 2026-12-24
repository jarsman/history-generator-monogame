using HistoryGen.Core.Definitions;
using HistoryGen.Core.History;
using HistoryGen.Core.Random;

namespace HistoryGen.Core.Chronicles;

/// <summary>The people: towns grow, shrink, are left empty and founded, and suffer famine and plague.</summary>
internal sealed class Towns(Chronicle story) : Chapter(story)
{
    /// <summary>How far from its own sites a realm resettles a ruin, in cells.</summary>
    private const int ResettleReach = 15;

    private static readonly string[] PlagueAdjectives =
        ["plague.grey", "plague.red", "plague.black", "plague.weeping", "plague.burning", "plague.sleeping"];

    private static readonly string[] PlagueNouns = ["plague.cough", "plague.fever", "plague.rot", "plague.pox", "plague.sweat"];

    /// <summary>The kinds of sites that settlers found, the best first.</summary>
    private static readonly string[] ColonyTypes = ["site.village", "site.camp", "site.hamlet"];

    /// <summary>What settlers of a race build first.</summary>
    public static string ColonyTypeOf(Race race) => Array.Find(ColonyTypes, race.SiteTypes.ContainsKey) ?? race.CapitalType;

    // Growth.

    /// <summary>A year of births and deaths. Small places become larger kinds, or are left empty.</summary>
    public void GrowOrShrink()
    {
        foreach (Site site in State.Sites)
        {
            if (site.Owner is not { } owner || site.IsRuined || site.IsLair)
            {
                continue;
            }
            IntRange usual = State.Definitions.SiteType(site.Type).Population;
            int people = site.TotalPopulation;
            int growth = 2 + State.Map.Fertility[Story.CellOf(site)] / 15 + Chronicle.BonusOf(owner, "growth");
            growth -= site.State == "state.declining" ? 6 : 0;
            if (people > usual.High * 3 / 2)
            {
                growth = Math.Min(growth, -5);
            }
            Chronicle.AddPeople(site, people * growth / 1000 + (growth > 0 ? 1 : 0));
            Chronicle.AddWealth(site, growth > 0 ? 1 : -1);
            people = site.TotalPopulation;
            if (site.State == "state.declining" && people >= usual.Low)
            {
                site.State = "state.thriving";
            }
            if (people < 10 || (site.State == "state.declining" && people < usual.Low / 5))
            {
                Story.Downfall.Ruin(site, Tell("event.site_abandoned", 45, [("site", site)],
                    [("cause_key", "cause.decline")], site: site), "cause.decline");
                continue;
            }
            Upgrade(site, people);
        }
    }

    /// <summary>A realm sends settlers back into a ruin, or into the wild next to its land.</summary>
    public void SendSettlers(Realm realm)
    {
        Pcg32 dice = realm.Dice;
        if (!dice.ChancePermille(realm.Race.Expansion / 2))
        {
            return;
        }
        Site[] own = Story.SitesOf(realm);
        if (own.Length == 0)
        {
            return;
        }
        Site[] ruins = [.. State.Sites.Where(s => CanResettle(realm, own, s))];
        if (ruins.Length > 0 && dice.ChancePermille(450))
        {
            Resettle(realm, own, dice.Pick(ruins));
        }
        else if (FindLand(realm, own) is { } cell
            && Array.Exists(ColonyTypes, realm.Race.SiteTypes.ContainsKey))
        {
            Site colony = Story.Placement.AddSite(dice, realm, cell, ColonyTypeOf(realm.Race));
            colony.FoundedYear = Year;
            Site origin = Chronicle.Nearest(own, colony)!;
            colony.FoundedEvent = colony.ChangeEvent = Tell("event.colony_founded", 45,
                [("civ", realm), ("site", colony), ("from_site", origin)], site: colony);
            MovePeople(origin, colony, dice);
            Story.ClaimLandAround(colony, realm);
        }
    }

    /// <summary>People flee to the nearest site their realm still holds.</summary>
    public void Flee(Site from, Site? refuge, HistoryEvent cause, int people)
    {
        if (refuge is null || people < 10)
        {
            return;
        }
        Chronicle.AddPeople(from, -people);
        Chronicle.AddPeople(refuge, people);
        Tell("event.refugees_arrived", 25, [("from_site", from), ("site", refuge)], [("refugees", people)], [cause], refuge);
    }

    // Hunger and sickness.

    /// <summary>Poor soil around the capital brings famine more often.</summary>
    public void Starve(Realm realm)
    {
        int fertility = State.Map.Fertility[Story.CellOf(realm.Capital)];
        if (!realm.Dice.ChancePermille(Math.Clamp((70 - fertility) / 5, 2, 12)))
        {
            return;
        }
        int deaths = 0;
        foreach (Site site in Story.SitesOf(realm))
        {
            int dead = site.TotalPopulation * realm.Dice.Range(3, 10) / 100;
            Chronicle.AddPeople(site, -dead);
            deaths += dead;
        }
        HistoryEvent famine = Tell("event.famine", 55, [("civ", realm)], [("deaths", Math.Max(deaths, 10))], site: realm.Capital);
        Story.Faith.OnFamine(realm, deaths, famine);
    }

    /// <summary>Rarely a new sickness appears, most likely where the most people live.</summary>
    public void BreedPlague()
    {
        Pcg32 dice = Story.WorldDice;
        if (!dice.ChancePermille(2))
        {
            return;
        }
        Realm[] realms = Story.LivingRealms;
        int[] people = [.. realms.Select(Story.PeopleOf)];
        int total = people.Sum();
        if (total <= 0)
        {
            return;
        }
        int roll = dice.Index(total);
        int first = 0;
        while (roll >= people[first])
        {
            roll -= people[first];
            first++;
        }
        BreakOut(realms[first], null, dice);
    }

    /// <summary>A new sickness with a name, which will travel on from this realm.</summary>
    public void BreakOut(Realm realm, HistoryEvent? cause, Pcg32 dice)
    {
        var plague = new Outbreak(dice.Pick(PlagueAdjectives), dice.Pick(PlagueNouns), Year);
        plague.Event = SpreadSickness(realm, cause, dice, plague);
        Story.Disasters.Outbreaks.Add(plague);
    }

    /// <summary>A sickness goes through a realm.</summary>
    /// <param name="plague">Null for one without a name.</param>
    /// <param name="from">The realm it came from. Null if it began here.</param>
    public HistoryEvent SpreadSickness(Realm realm, HistoryEvent? cause, Pcg32 dice, Outbreak? plague = null, Realm? from = null)
    {
        Site[] sites = Story.SitesOf(realm);
        Site origin = Chronicle.Largest(sites)!;
        int deaths = 0;
        foreach (Site site in sites)
        {
            int before = site.TotalPopulation;
            int dead = before * dice.Range(4, 20) / 100;
            Chronicle.AddPeople(site, -dead);
            deaths += dead;
            if (dead * 10 > site.TotalPopulation + dead)
            {
                site.State = "state.declining";
            }
        }
        var who = new List<(string, Subject)> { ("civ", realm), ("site", origin) };
        var details = new List<(string, Schema.DbValue)> { ("deaths", Math.Max(deaths, 10)) };
        if (plague is not null)
        {
            details.Add(("plague_adj_key", plague.Adjective));
            details.Add(("plague_noun_key", plague.Noun));
            details.Add(("variant", from is null ? "named" : "spread"));
            if (from is not null)
            {
                who.Add(("from", from));
            }
            plague.Struck.Add(realm);
        }
        HistoryEvent outbreak = Tell("event.plague", from is null ? 65 : 55, [.. who], [.. details], [cause], origin);
        bool stayed = Story.Faith.StaysPlague(realm, origin, deaths, outbreak);
        foreach (Figure figure in Story.Living.ToArray())
        {
            if (!figure.IsAlive || figure.Realm != realm || Story.RaceOf(figure) is null || figure.IsRecluse
                || !Story.DiceOf(figure).ChancePermille(stayed ? 35 : 70)
                || (IsRuler(figure) && Story.Faith.HealsRuler(realm, figure)))
            {
                continue;
            }
            Story.Kill(figure, "event.figure_died", IsRuler(figure) ? 45 : 30,
                details: [("cause_key", "cause.plague")], causes: [outbreak]);
        }
        return outbreak;
    }

    /// <summary>A place with enough people becomes the next larger kind, if the race builds it.</summary>
    private void Upgrade(Site site, int people)
    {
        string? next = site.Type switch
        {
            "site.hamlet" => "site.village",
            "site.village" => "site.town",
            "site.town" => "site.city",
            _ => null,
        };
        if (next is null
            || State.Definitions.FindRace(site.RaceKey) is not { } race
            || !(race.SiteTypes.ContainsKey(next) || race.CapitalType == next)
            || people < State.Definitions.SiteType(next).Population.Low)
        {
            return;
        }
        string old = site.Type;
        site.Type = next;
        site.ThemeKey = Site.ThemeOf(next);
        Tell("event.site_grew", 40, [("site", site)], [("old_type_key", old), ("new_type_key", next)], site: site);
    }

    private bool CanResettle(Realm realm, Site[] own, Site site) =>
        site.IsRuined && !site.IsLair
        && (State.Territory[Story.CellOf(site)] is var owner && (owner == 0 || owner == realm.Id))
        && Chronicle.Nearest(own, site)!.SquaredDistanceTo(site) <= ResettleReach * ResettleReach
        && site.RuinedYear < Year - 2;

    private void Resettle(Realm realm, Site[] own, Site site)
    {
        Pcg32 dice = realm.Dice;
        Site origin = Chronicle.Nearest(own, site)!;
        HistoryEvent resettling = Tell("event.site_resettled", 45, [("civ", realm), ("site", site)],
            causes: [site.RuinedEvent], site: site);
        Reoccupy(site, realm, dice, resettling);
        MovePeople(origin, site, dice);
        Story.ClaimLandAround(site, realm);
        foreach (Artifact relic in State.Artifacts)
        {
            if (relic.IsLost && relic.LastSeen == site.Cell && dice.ChancePermille(500))
            {
                HistoryEvent find = Tell("event.artifact_found", 60, [("artifact", relic), ("civ", realm), ("site", site)],
                    [("variant", "settlers")], [resettling], site);
                RelicKeeper.Give(relic, site, site, find);
            }
        }
    }

    /// <summary>A ruin has an owner again. The caller brings the people.</summary>
    public void Reoccupy(Site site, Realm realm, Pcg32 dice, HistoryEvent why)
    {
        site.RuinedYear = null;
        site.RuinedEvent = null;
        Falls.HandOver(State, dice, site, realm, Year, why);
        site.ChangeEvent = why;
        Story.Relics.FollowOwnerOf(site);
    }

    /// <summary>The best of some random spots of free land around the sites of a realm.</summary>
    private int? FindLand(Realm realm, Site[] own)
    {
        int size = State.Map.Size;
        int spacing = Story.Placement.Spacing;
        int? best = null;
        int highest = 0;
        foreach (Site site in own)
        {
            for (int k = 0; k < 6; k++)
            {
                int x = site.X + realm.Dice.Range(-14, 14);
                int y = site.Y + realm.Dice.Range(-14, 14);
                if (x < 0 || y < 0 || x >= size || y >= size || State.Territory[y * size + x] != 0)
                {
                    continue;
                }
                int score = Story.Land.Score(realm.Race, y * size + x);
                if (score > highest && !State.Sites.Exists(s => s.SquaredDistanceTo(x, y) < spacing * spacing))
                {
                    highest = score;
                    best = y * size + x;
                }
            }
        }
        return best;
    }

    /// <summary>Settlers leave one site for another, which has nobody else yet.</summary>
    public void MovePeople(Site from, Site to, Pcg32 dice)
    {
        int least = State.Definitions.SiteType(to.Type).Population.Low / 2;
        int settlers = Math.Max(least, from.TotalPopulation / 10) + dice.Range(0, 40);
        settlers = Math.Min(settlers, Math.Max(10, from.TotalPopulation / 3));
        Chronicle.AddPeople(from, -settlers);
        to.Population = new() { [to.RaceKey] = settlers };
        to.Wealth = 5;
    }
}

/// <summary>A sickness with a name, which travels from realm to realm.</summary>
internal sealed class Outbreak(string adjective, string noun, int year)
{
    public string Adjective { get; } = adjective;

    public string Noun { get; } = noun;

    public int Year { get; } = year;

    public HistoryEvent Event { get; set; } = null!;

    /// <summary>In the order it reached them.</summary>
    public List<Realm> Struck { get; } = [];
}
