using HistoryGen.Core.Definitions;
using HistoryGen.Core.History;
using HistoryGen.Core.Random;

namespace HistoryGen.Core.Chronicles;

/// <summary>
/// Lean years. What fails depends on how a realm finds its food, and what its ruler does about it
/// depends on what the ruler and the people are like: open the granaries or shut them, ask a
/// neighbour for grain, or take it.
/// </summary>
internal sealed class Hunger(Chronicle story) : Chapter(story)
{
    /// <summary>A people at least this aggressive takes what it needs.</summary>
    private const int Raiders = 50;

    /// <summary>What it costs to feed a realm from the granaries, and what is added for each so many people.</summary>
    private const int Upkeep = 60;
    private const int PeopleForACoin = 40;

    /// <summary>In permille, that someone swears to bring down the ruler who let them starve.</summary>
    private const int AccuserPermille = 700;

    private enum Answer { Open, Shut, Ask, Raid }

    public void EndYear(Realm realm)
    {
        if (realm.Livelihood is not { } way || Story.SitesOf(realm) is not { Length: > 0 } sites)
        {
            return;
        }
        bool isDry = realm.DroughtUntil >= Year && realm.DroughtEvent is not null;
        int chance = way.Hunger + Math.Clamp((60 - Story.Livelihoods.YieldOf(realm.Capital, way)) / 5, 0, 8);
        chance = chance * (isDry ? way.Drought : 100) / 100;
        chance = chance * (100 - Math.Min(Chronicle.BonusOf(realm, "food"), 50)) / 100;
        chance += Story.Oaths.HungerOf(realm);
        if (!realm.Dice.ChancePermille(chance))
        {
            return;
        }
        int deaths = 0;
        foreach (Site site in sites)
        {
            // Those who live in another way have something left to eat.
            int dead = site.TotalPopulation * (site.Livelihood == way ? realm.Dice.Range(3, 10) : realm.Dice.Range(0, 3)) / 100;
            Chronicle.AddPeople(site, -dead);
            deaths += dead;
        }
        HistoryEvent famine = Tell("event.famine", 55, [("civ", realm)],
            [("deaths", Math.Max(deaths, 10)), ("variant", Site.WithoutPrefix(way.Key))], [isDry ? realm.DroughtEvent : null], realm.Capital);
        realm.HungryYear = Year;
        realm.Famine = famine;
        Story.Oaths.OnFamine(realm, famine);
        if (!Story.Faith.EndsFamine(realm, deaths, famine) && Regents.VoiceOf(realm) is { IsAlive: true } voice && Story.IsAdult(voice))
        {
            Decide(realm, voice, deaths, famine);
        }
        Story.Livelihoods.Turn(realm, famine);
    }

    private void Decide(Realm realm, Figure ruler, int deaths, HistoryEvent famine)
    {
        Pcg32 dice = realm.Dice;
        Dictionary<string, int> traits = ruler.Traits;
        int cost = Upkeep + Story.PeopleOf(realm) / PeopleForACoin;
        Realm[] others = [.. Story.LivingRealms.Where(o => o != realm && !Story.War.AreAtWar(realm, o)
            && Story.SitesOf(o).Length > 0)];
        Realm[] neighbours = [.. others.Where(o => Story.AreNeighbours(realm, o))];
        // An oath reaches further than a border.
        int BondWith(Realm o) => Story.StandingOf(realm, o) + (Story.Oaths.OathBetween(realm, o) is null ? 0 : 50);
        Realm? friend = others.Where(o => o.HungryYear < Year && (neighbours.Contains(o) || Story.Oaths.OathBetween(realm, o) is not null)).MaxBy(BondWith);
        (Realm Owner, Site Site)? prey = neighbours.Where(o => !realm.SwornAllies.Contains(o) && Story.Oaths.OathBetween(realm, o) is null)
            .OrderBy(o => Story.StandingOf(realm, o)).ThenBy(o => o.Id)
            .Select(o => (o, Chronicle.Nearest(Story.SitesOf(o).Where(s => !s.IsCapital), realm.Capital)))
            .Where(p => p.Item2 is not null).Select(p => ((Realm, Site)?)(p.o, p.Item2!)).FirstOrDefault();

        var choices = new List<(Answer Answer, int Will)> { (Answer.Shut, (traits["greed"] + traits["cruelty"]) / 2 + dice.Range(0, 30)) };
        if (realm.Treasury >= cost)
        {
            choices.Add((Answer.Open, 100 - (traits["greed"] * 2 + traits["cruelty"]) / 3 + dice.Range(0, 30)));
        }
        if (friend is not null)
        {
            choices.Add((Answer.Ask, 45 + realm.ValueOf("trade") / 3 + BondWith(friend) / 4 + dice.Range(0, 30)));
        }
        if (prey is not null && realm.Aggression >= Raiders)
        {
            choices.Add((Answer.Raid, realm.Aggression / 2 + traits["bravery"] / 3 + dice.Range(0, 30)));
        }
        switch (choices.MaxBy(c => c.Will).Answer)
        {
            case Answer.Open:
                realm.Treasury -= cost;
                Tell("event.granary_opened", 45, [("figure", ruler), ("civ", realm)], causes: [famine], site: realm.Capital);
                Chronicle.AddPeople(realm.Capital, deaths / 2);
                ruler.Renown += 25;
                break;
            case Answer.Shut:
                ShutOut(realm, ruler, deaths, famine);
                break;
            case Answer.Ask:
                Beg(realm, ruler, friend!, deaths, famine);
                break;
            case Answer.Raid:
                TakeFood(realm, ruler, prey!.Value.Owner, prey.Value.Site, deaths, famine);
                break;
        }
    }

    /// <summary>The ruler eats and the people do not. Someone who buried a child will remember it.</summary>
    private void ShutOut(Realm realm, Figure ruler, int deaths, HistoryEvent famine)
    {
        Site[] sites = Story.SitesOf(realm);
        int dead = 0;
        foreach (Site site in sites)
        {
            int more = site.TotalPopulation * realm.Dice.Range(1, 4) / 100;
            Chronicle.AddPeople(site, -more);
            dead += more;
        }
        HistoryEvent shame = Tell("event.granary_shut", 55, [("figure", ruler), ("civ", realm)],
            [("deaths", Math.Max(dead, 5))], [famine], realm.Capital);
        // Who falls with the throne is the ruler, and not the regent who gave the order.
        if (!realm.Dice.ChancePermille(AccuserPermille) || ruler != realm.Ruler)
        {
            return;
        }
        Site home = realm.Dice.Pick(sites);
        int maturity = realm.Race.MaturityAge;
        Figure accuser = Story.AddPerson(realm, realm.Dice.Range(maturity + 6, maturity + 25), home);
        accuser.Traits["ambition"] = Math.Max(accuser.Traits["ambition"], 75); // who swears this does not give up
        accuser.Traits["bravery"] = Math.Max(accuser.Traits["bravery"], 60);
        Figure child = Story.AddPerson(realm, realm.Dice.Range(2, 6), home, race: Story.RaceOf(accuser));
        accuser.Children++;
        State.Links.Add(new FigureLink(accuser, child, "link.child", child.BirthYear));
        State.Links.Add(new FigureLink(child, accuser, "link.parent", child.BirthYear));
        HistoryEvent death = Story.Kill(child, "event.starved", 35, [("civ", realm)], causes: [shame], site: home);
        HistoryEvent oath = Tell("event.hunger_oath", 45, [("figure", accuser), ("child", child), ("ruler", ruler), ("civ", realm)], causes: [death, shame], site: home);
        Story.Bonds.Strengthen(accuser, ruler, Bonds.Rival, 80, oath);
        Story.SetGoal(accuser, new Goal("goal.rule", realm) { Cause = oath });
    }

    /// <summary>A neighbour who gives is remembered for it, and so is one who does not.</summary>
    private void Beg(Realm realm, Figure ruler, Realm other, int deaths, HistoryEvent famine)
    {
        Figure giver = Regents.VoiceOf(other);
        if (!giver.IsAlive)
        {
            return;
        }
        (string, Subject)[] who = [("figure", giver), ("asker", ruler), ("civ", other), ("to", realm)];
        OldOath? oath = Story.Oaths.OathBetween(realm, other);
        int odds = 550 + (oath is null ? 0 : Rules.Myths.Grain) + Story.StandingOf(realm, other) * 5 - (giver.Traits["greed"] + giver.Traits["cruelty"] - 100) * 4;
        if (realm.Dice.ChancePermille(Math.Clamp(odds, 80, 920)))
        {
            HistoryEvent gift = oath is null
                ? Tell("event.grain_given", 45, who, causes: [famine], site: realm.Capital)
                : Tell("event.grain_given", 50, [.. who, ("first", oath.First), ("second", oath.Second)], [("variant", "oath")], [famine, oath.Event], realm.Capital);
            Chronicle.AddPeople(realm.Capital, deaths / 2);
            Story.ShiftStanding(realm, other, 25);
            Story.Bonds.Strengthen(ruler, giver, Bonds.Friend, 45, gift);
            giver.Renown += 15;
            return;
        }
        HistoryEvent refusal = Tell("event.grain_refused", 50, who, causes: [famine], site: realm.Capital);
        Story.ShiftStanding(realm, other, -25, refusal);
        realm.Grudges[other] = new Grudge("cause.refused_grain", refusal);
        Story.Bonds.Strengthen(ruler, giver, Bonds.Rival, 45, refusal);
        Story.Oaths.OnRefusal(other, realm, refusal);
    }

    private void TakeFood(Realm realm, Figure ruler, Realm other, Site target, int deaths, HistoryEvent famine)
    {
        Figure leader = Offices.HolderOf(realm, Offices.Marshal) ?? ruler;
        int dead = Math.Max(1, target.TotalPopulation * realm.Dice.Range(2, 7) / 100);
        Chronicle.AddPeople(target, -dead);
        Chronicle.AddWealth(target, -15);
        Chronicle.AddPeople(realm.Capital, deaths / 3);
        HistoryEvent raid = Tell("event.food_raid", 55, [("figure", leader), ("civ", realm), ("victim", other), ("site", target)],
            [("deaths", dead)], [famine], target);
        leader.Renown += 15;
        Story.ShiftStanding(realm, other, -20, raid);
        other.Grudges[realm] = new Grudge("cause.food_raid", raid);
        if (other.Ruler.IsAlive)
        {
            Story.Bonds.Strengthen(other.Ruler, leader, Bonds.Rival, 40, raid);
        }
    }
}
