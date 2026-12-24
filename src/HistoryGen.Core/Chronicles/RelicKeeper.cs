using HistoryGen.Core.Definitions;
using HistoryGen.Core.History;
using HistoryGen.Core.Random;

namespace HistoryGen.Core.Chronicles;

/// <summary>Who has which relic: they are made, inherited, given, looted and lost.</summary>
internal sealed class RelicKeeper(Chronicle story) : Chapter(story)
{
    /// <summary>Hands a relic to someone, or puts it in a site.</summary>
    /// <param name="place">Where it is seen from now on. Null: where it was.</param>
    public static void Give(Artifact relic, Subject holder, Site? place, HistoryEvent? why)
    {
        relic.GiveTo(holder, place?.Cell ?? relic.LastSeen);
        relic.HolderRealm = RealmOf(holder);
        relic.CustodyEvent = why;
    }

    public static void Lose(Artifact relic, (int X, int Y) place, HistoryEvent why)
    {
        relic.LoseAt(place);
        relic.HolderRealm = null;
        relic.CustodyEvent = why;
    }

    public void SetUp()
    {
        foreach (Artifact relic in State.Artifacts)
        {
            relic.HolderRealm = RealmOf(relic.Holder);
        }
    }

    public Artifact[] HeldBy(Subject holder) => [.. State.Artifacts.Where(a => a.Holder == holder)];

    /// <summary>What is kept in a site belongs to whoever holds the site now.</summary>
    public void FollowOwnerOf(Site site)
    {
        foreach (Artifact relic in HeldBy(site))
        {
            relic.HolderRealm = site.Owner;
        }
    }

    /// <summary>What the dead carried goes to an heir or to the realm, or is lost on the battlefield.</summary>
    public void OnDeath(Figure figure, HistoryEvent death)
    {
        foreach (Artifact relic in HeldBy(figure))
        {
            if (death is { Type: "event.died_in_battle", Site: { } battlefield } && Story.DiceOf(figure).ChancePermille(500))
            {
                HistoryEvent loss = Tell("event.artifact_lost_battle", 60,
                    [("artifact", relic), ("figure", figure), ("site", battlefield)], causes: [death], site: battlefield);
                Lose(relic, battlefield.Cell, loss);
            }
            else if (Story.RaceOf(figure) is null)
            {
                // The hoard of a beast stays in its lair, until the hero finds it.
            }
            else if (HeirOf(figure) is { } heir)
            {
                HistoryEvent legacy = Tell("event.artifact_inherited", 30,
                    [("artifact", relic), ("from", figure), ("figure", heir)], causes: [death]);
                Give(relic, heir, heir.Home, legacy);
            }
            else if (IsLive(figure.Realm))
            {
                Realm realm = figure.Realm;
                HistoryEvent legacy = Tell("event.artifact_inherited", 25,
                    [("artifact", relic), ("from", figure), ("civ", realm)], [("variant", "realm")], [death], realm.Capital);
                Give(relic, realm, realm.Capital, legacy);
            }
            else
            {
                // Nobody is left to take it.
                HistoryEvent? burial = figure.Home is { } grave
                    ? Tell("event.artifact_buried", 45, [("artifact", relic), ("figure", figure), ("site", grave)], causes: [death], site: grave)
                    : null;
                Lose(relic, figure.Home?.Cell ?? relic.LastSeen, burial ?? death);
            }
        }
    }

    /// <summary>Whoever takes a site takes the relics kept there, and with the seat of a realm its regalia.</summary>
    public void Loot(Site site, Realm victor, HistoryEvent cause)
    {
        foreach (Artifact relic in State.Artifacts)
        {
            Realm? victim;
            if (relic.Holder is Realm owner && relic.LastSeen == site.Cell)
            {
                victim = owner;
            }
            else if (relic.Holder == site)
            {
                victim = relic.HolderRealm;
            }
            else
            {
                continue;
            }
            (string, Subject)[] who = [("artifact", relic), ("thief", victor)];
            if (victim is not null && victim != victor)
            {
                who = [.. who, ("victim", victim)];
                relic.TakenFrom = victim;
            }
            Give(relic, victor, victor.Capital, Tell("event.artifact_stolen", 60, who, causes: [cause], site: site));
        }
    }

    /// <summary>A realm that loves craft makes a masterwork now and then.</summary>
    public void CraftMasterwork(Realm realm)
    {
        if (realm.Dice.ChancePermille(realm.Race.Values["craft"] / 4))
        {
            MakeMasterwork(realm, null, realm.Dice);
        }
    }

    /// <param name="maker">Null: a new master from one of the larger towns.</param>
    public void MakeMasterwork(Realm realm, Figure? maker, Pcg32 dice)
    {
        Site[] towns = [.. Story.SitesOf(realm).Where(s => State.Definitions.SiteType(s.Type).Rank >= 3)];
        if (towns.Length == 0)
        {
            return;
        }
        Site site = dice.Pick(towns);
        Race race = realm.Race;
        if (maker is null)
        {
            maker = Story.AddPerson(realm, dice.Range(race.MaturityAge + 10, race.MaturityAge + 40), site);
            maker.Traits["skill_craft"] = dice.Range(85, 100);
        }
        else if (maker.Home is { } home && home.Owner == realm)
        {
            site = home;
        }
        maker.Renown += 15;
        string type = dice.Pick(race.ArtifactTypes);
        string material = dice.Pick(State.Definitions.ArtifactMaterials[type]);
        Artifact relic = State.AddArtifact(dice, type, material, dice.Range(60, 100), maker, race);
        HistoryEvent making = Tell("event.artifact_created", 50, [("artifact", relic), ("figure", maker), ("site", site)],
            [("artifact_type_key", type), ("material_key", material)], site: site);
        relic.CreatedEvent = making;
        Figure ruler = realm.Ruler;
        if (ruler.IsAlive && ruler != maker && dice.ChancePermille(450))
        {
            Story.Bonds.Strengthen(ruler, maker, Bonds.Friend, 25, making);
            HistoryEvent gift = Tell("event.artifact_gifted", 35, [("artifact", relic), ("giver", maker), ("receiver", ruler)],
                causes: [making], site: realm.Capital);
            Give(relic, ruler, realm.Capital, gift);
        }
        else
        {
            Give(relic, site, site, null);
        }
    }

    private static Realm? RealmOf(Subject? holder) => holder switch
    {
        Realm realm => realm,
        Figure figure => figure.Realm,
        Site site => site.Owner,
        _ => null,
    };

    /// <summary>The new ruler if a ruler died, else the eldest child, else the spouse.</summary>
    private Figure? HeirOf(Figure figure)
    {
        if (IsLive(figure.Realm) && figure.DeathEvent!.Type != "event.executed" && figure.Realm.Ruler is { IsAlive: true } ruler
            && State.Positions.Exists(p =>
                p.Figure == figure && p.Realm == figure.Realm && p.Key == figure.Realm.Race.Position && p.EndYear == Year))
        {
            return ruler;
        }
        return Story.Court.ChildrenOf(figure).FirstOrDefault() ?? figure.Spouse;
    }
}
