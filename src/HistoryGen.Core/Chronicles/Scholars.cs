using HistoryGen.Core.Definitions;
using HistoryGen.Core.History;
using HistoryGen.Core.Random;
using HistoryGen.Core.Schema;

namespace HistoryGen.Core.Chronicles;

/// <summary>
/// Technology. Each year the scholars of a realm work on one thing they can learn. It grows out of what
/// people do every day: only a realm with bronze smiths finds out how to work iron.
/// What others know spreads along trade routes and over peaceful borders.
/// </summary>
internal sealed class Scholars(Chronicle story) : Chapter(story)
{
    public void SetUp()
    {
        foreach (Realm realm in State.LivingRealms)
        {
            foreach (string key in Rules.Tech.Start.GetValueOrDefault(realm.RaceKey, []))
            {
                Learn(realm, Rules.Technology(key), "means.start", null, null);
            }
            realm.Age = AgeOf(realm);
        }
    }

    public void EndYear()
    {
        Realm[] realms = Story.LivingRealms;
        foreach (Realm realm in realms)
        {
            DoResearch(realm);
        }
        foreach (Realm realm in realms)
        {
            LearnFromOthers(realm, realms);
        }
        foreach (Realm realm in realms)
        {
            int age = AgeOf(realm);
            if (age > realm.Age)
            {
                realm.Age = age;
                Tell("event.new_age", 55, [("civ", realm)], [("age_key", Rules.Tech.Ages[age - 1].Key)], site: realm.Capital);
            }
        }
    }

    /// <summary>The craftsmen of a captured site take their knowledge to the victor.</summary>
    public void OnSiteTaken(Realm victor, Realm loser, HistoryEvent cause) =>
        LearnFrom(victor, loser, 250, "means.captured", [("variant", "captured")], cause);

    /// <summary>A realm that breaks away knows what the one it left knows.</summary>
    public void Inherit(Realm realm, Realm source, HistoryEvent why)
    {
        foreach (Technology technology in Rules.Tech.Techs.Where(t => source.Technologies.Contains(t.Key)))
        {
            Learn(realm, technology, "means.inherited", why, source);
        }
        realm.Age = AgeOf(realm);
    }

    private int AgeOf(Realm realm) => Rules.Tech.AgeOf(realm.Technologies.Select(Rules.Technology));

    private void Learn(Realm realm, Technology technology, string means, HistoryEvent? why, Realm? source)
    {
        realm.Technologies.Add(technology.Key);
        foreach ((string effect, int percent) in technology.Effects)
        {
            realm.TechEffects[effect] = realm.TechEffects.GetValueOrDefault(effect) + percent;
        }
        Records.Technologies.Add(new TechLearned(realm, technology.Key, Year, means, why, source));
    }

    /// <summary>It knows what must come before, and its market has the goods.</summary>
    private bool CanLearn(Realm realm, Technology technology) =>
        !realm.Technologies.Contains(technology.Key)
        && Array.TrueForAll(technology.Requires, realm.Technologies.Contains)
        && Array.TrueForAll(technology.Needs ?? [], good => IsInMarket(realm, good))
        && (technology.NeedsAny is not { Length: > 0 } any || Array.Exists(any, good => IsInMarket(realm, good)));

    /// <summary>Nobody finds out what no one works at. They may still learn it from others.</summary>
    private bool CanDiscover(Realm realm, Technology technology) =>
        CanLearn(realm, technology) && Story.Occupations.PractisersOf(realm, technology).Workers > 0;

    private bool IsInMarket(Realm realm, string good) => Story.Economy.HasInMarket(realm, good);

    // Research.

    private void DoResearch(Realm realm)
    {
        if (realm.Project is null || !CanDiscover(realm, realm.Project))
        {
            realm.Project = ChooseProject(realm);
        }
        if (realm.Project is not { } project)
        {
            return;
        }
        Figure? sage = WisestOf(realm);
        (int workers, Occupation? work) = Story.Occupations.PractisersOf(realm, project);
        realm.Research += PointsOf(realm, sage, workers);
        int cost = Rules.Tech.CostOf(project);
        if (realm.Research < cost)
        {
            return;
        }
        realm.Research -= cost;
        realm.Project = null;
        (string, Subject)[] who = [("civ", realm)];
        (string, DbValue)[] details = [("tech_key", project.Key), ("work_key", work!.Key)];
        if (sage is not null && sage.Traits["skill_lore"] >= 50)
        {
            who = [.. who, ("figure", sage)];
            sage.Renown += 8 + 4 * project.Era;
        }
        else
        {
            details = [.. details, ("variant", "no_sage")];
        }
        HistoryEvent discovery = Tell("event.tech_discovered", Math.Min(40 + 5 * project.Era, 55), who, details, [Story.Occupations.OriginOf(realm, work)], realm.Capital);
        Learn(realm, project, "means.discovered", discovery, null);
    }

    /// <summary>Hands that need not win food have time to try things, above all those that do such work every day.</summary>
    /// <param name="workers">How many practise what the scholars study.</param>
    private int PointsOf(Realm realm, Figure? sage, int workers)
    {
        int points = RealmPlacement.SquareRoot(realm.FreeHands) / 4 + RealmPlacement.SquareRoot(workers) / 4 + realm.ValueOf("craft") / 10;
        points += (sage?.Traits["skill_lore"] ?? 0) / 10;
        points += realm.Treasury > realm.Income * 3 ? 3 : 0; // patrons for the scholars
        points -= Story.War.InWar(realm) ? points / 3 : 0;
        return Math.Max(1, points * (100 + Chronicle.BonusOf(realm, "research")) / 100);
    }

    /// <summary>The most learned of the court or the ruler, once grown. If two are, the older id.</summary>
    private Figure? WisestOf(Realm realm)
    {
        IEnumerable<Figure> court = Story.Offices.MembersOf(realm);
        return (realm.Ruler.IsAlive && Story.IsAdult(realm.Ruler) ? court.Append(realm.Ruler) : court)
            .OrderByDescending(f => f.Traits["skill_lore"]).ThenBy(f => f.Id).FirstOrDefault();
    }

    /// <summary>What the race values comes first, and so does the earlier age.</summary>
    private Technology? ChooseProject(Realm realm)
    {
        (int Weight, Technology Technology)[] open = [.. Rules.Tech.Techs.Where(t => CanDiscover(realm, t)).Select(t => (WeightOf(realm, t), t))];
        if (open.Length == 0)
        {
            return null;
        }
        int roll = realm.Dice.Range(0, open.Sum(o => o.Weight) - 1);
        int pick = 0;
        while (roll >= open[pick].Weight)
        {
            roll -= open[pick].Weight;
            pick++;
        }
        return open[pick].Technology;
    }

    private int WeightOf(Realm realm, Technology technology)
    {
        string value = Rules.Tech.FieldValue.GetValueOrDefault(technology.Field, "");
        return (10 + realm.ValueOf(value)) * 4 / (2 + technology.Era);
    }

    // Knowledge travels.

    /// <summary>At most one thing a year.</summary>
    private void LearnFromOthers(Realm realm, Realm[] realms)
    {
        foreach (Realm other in realms)
        {
            if (other == realm || Story.War.AreAtWar(realm, other))
            {
                continue;
            }
            int chance = 0;
            if (Story.Economy.AreTrading(realm, other))
            {
                chance = 60;
            }
            else if (Story.AreNeighbours(realm, other) && Story.StandingOf(realm, other) >= 0)
            {
                chance = 25;
            }
            if (chance > 0 && LearnFrom(realm, other, chance, "means.learned", [], null))
            {
                return;
            }
        }
    }

    private bool LearnFrom(
        Realm realm, Realm source, int permille, string means, (string, DbValue)[] details, HistoryEvent? cause)
    {
        Technology? learned = Array.Find(Rules.Tech.Techs, t =>
            source.Technologies.Contains(t.Key) && CanLearn(realm, t) && realm.Dice.ChancePermille(permille));
        if (learned is null)
        {
            return false;
        }
        HistoryEvent spread = Tell("event.tech_spread", 40, [("civ", realm), ("from", source)],
            [("tech_key", learned.Key), .. details], [cause], realm.Capital);
        Learn(realm, learned, means, spread, source);
        return true;
    }
}
