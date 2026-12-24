using HistoryGen.Core.History;
using HistoryGen.Core.Random;

namespace HistoryGen.Core.Chronicles;

/// <summary>Great beasts and the heroes who hunt them, and those who set out to find a lost relic or to take back a stolen one.</summary>
internal sealed class Quests(Chronicle story) : Chapter(story)
{
    /// <summary>Beasts that a hero is after. If the hero dies on the way for another reason, nobody else goes.</summary>
    private readonly HashSet<Figure> _hunted = [];

    // Beasts.

    public void LetBeastsRaid()
    {
        foreach (Lair lair in State.Lairs)
        {
            if (lair.Beast.IsAlive && Story.DiceOf(lair.Beast) is var dice && dice.ChancePermille(5))
            {
                Raid(lair, dice);
            }
        }
    }

    /// <summary>A figure in search of glory goes after the nearest beast.</summary>
    /// <returns>False if there is none within reach.</returns>
    public bool HuntNear(Realm realm, Figure figure, Pcg32 dice)
    {
        Site home = figure.Home ?? realm.Capital;
        int reach = State.Map.Size / 3;
        if (State.Lairs.Where(l => l.Beast.IsAlive && !_hunted.Contains(l.Beast)).MinBy(l => l.Site.SquaredDistanceTo(home))
                is not { } lair
            || lair.Site.SquaredDistanceTo(home) > reach * reach)
        {
            return false;
        }
        BeginHunt(figure, lair, home, null, dice);
        return true;
    }

    /// <summary>A beast that a story seed is about draws hunters even when it is quiet.</summary>
    public void SendHunters()
    {
        foreach (StorySeed seed in State.StorySeeds.Where(s => s.Type == "seed.beast_threat" && s.IsOpen))
        {
            var beast = seed.Party<Figure>("beast");
            var realm = seed.Party<Realm>("civ");
            if (beast.IsAlive && IsLive(realm) && !_hunted.Contains(beast) && Story.Stirs(realm, realm.Dice, 120)
                && State.Lairs.Find(l => l.Beast == beast) is { } lair)
            {
                SendHunter(realm, lair, realm.Capital, seed.Cause);
            }
        }
    }

    // Relics.

    /// <summary>Now and then a realm sends someone after a relic.</summary>
    public void SendSeekers()
    {
        foreach (Artifact relic in State.Artifacts)
        {
            if (relic.IsSought || (relic.Holder is Figure holder && Story.RaceOf(holder) is null))
            {
                continue;
            }
            // A relic from a story seed is talked about more.
            bool isFamous = State.StorySeeds.Exists(s => Array.Exists(s.Parties, p => p.Subject == relic));
            int chance = isFamous ? 80 : 40;
            if (relic.IsUnclaimed)
            {
                (int x, int y) = relic.LastSeen;
                if (State.LivingRealms.MinBy(r => r.Capital.SquaredDistanceTo(x, y)) is { } nearest
                    && Story.Stirs(nearest, nearest.Dice, chance))
                {
                    int distance = RealmPlacement.SquareRoot(nearest.Capital.SquaredDistanceTo(x, y));
                    int months = 3 + distance / 6 + nearest.Dice.Range(0, 6);
                    Figure seeker = PickSeeker(nearest, "skill_lore", 50);
                    HistoryEvent quest = BeginQuest(nearest, seeker, relic, "find_relic");
                    Story.Send(seeker, months, () => Find(seeker, relic, quest));
                }
            }
            else if (IsLive(relic.TakenFrom) && relic.HolderRealm != relic.TakenFrom)
            {
                Realm owner = relic.TakenFrom;
                if (Story.Stirs(owner, owner.Dice, chance))
                {
                    int months = owner.Dice.Range(3, 10);
                    Figure seeker = PickSeeker(owner, "bravery", 60);
                    HistoryEvent quest = BeginQuest(owner, seeker, relic, "reclaim_relic");
                    Story.Send(seeker, months, () => Reclaim(seeker, relic, quest));
                }
            }
        }
    }

    private void Raid(Lair lair, Pcg32 dice)
    {
        int reach = State.Map.Size / 5;
        Site[] targets = [.. State.Sites.Where(s =>
            s.Owner is not null && !s.IsRuined && !s.IsLair && s.SquaredDistanceTo(lair.Site) <= reach * reach)];
        if (targets.Length == 0)
        {
            return;
        }
        Site target = dice.Pick(targets);
        Realm owner = target.Owner!;
        int deaths = Math.Max(2, target.TotalPopulation * dice.Range(2, 15) / 100);
        Chronicle.AddPeople(target, -deaths);
        HistoryEvent attack = Tell("event.beast_attack", 55, [("beast", lair.Beast), ("site", target), ("civ", owner)],
            [("deaths", deaths)], [lair.LastAttack ?? lair.ArrivedEvent], target);
        lair.LastAttack = attack;
        lair.Attacks.Add(new BeastAttack(Year, target, attack, owner));
        foreach (Artifact relic in Story.Relics.HeldBy(target))
        {
            HistoryEvent theft = Tell("event.artifact_stolen", 60, [("artifact", relic), ("thief", lair.Beast), ("victim", owner)],
                causes: [attack], site: target);
            RelicKeeper.Give(relic, lair.Beast, lair.Site, theft);
            relic.TakenFrom = owner;
        }
        bool isSmall = State.Definitions.SiteType(target.Type).Rank <= 2 && !target.IsCapital;
        if (isSmall && dice.ChancePermille(120))
        {
            Story.Downfall.Ruin(target, Tell("event.site_destroyed_by_beast", 60, [("site", target), ("beast", lair.Beast)],
                causes: [attack], site: target), "cause.collapse_beast");
        }
        if (IsLive(owner) && !_hunted.Contains(lair.Beast) && Story.Stirs(owner, owner.Dice, 350))
        {
            SendHunter(owner, lair, target.IsRuined ? owner.Capital : target, attack);
        }
    }

    private void SendHunter(Realm realm, Lair lair, Site home, HistoryEvent? cause)
    {
        int maturity = realm.Race.MaturityAge;
        Figure hero = Story.AddPerson(realm, realm.Dice.Range(maturity + 3, maturity + 20), home);
        hero.Traits["bravery"] = realm.Dice.Range(70, 100);
        hero.Traits["skill_war"] = realm.Dice.Range(50, 100);
        BeginHunt(hero, lair, home, cause, realm.Dice);
    }

    private void BeginHunt(Figure hero, Lair lair, Site home, HistoryEvent? cause, Pcg32 dice)
    {
        HistoryEvent quest = Tell("event.quest_begun", 45, [("figure", hero), ("site", home), ("beast", lair.Beast)],
            [("quest_key", "quest.slay_beast")], [cause], home);
        Story.SetGoal(hero, new Goal("goal.slay_beast", lair.Beast) { Cause = quest });
        _hunted.Add(lair.Beast);
        Story.Send(hero, dice.Range(2, 8), () => FightBeast(hero, lair, quest));
    }

    private void FightBeast(Figure hero, Lair lair, HistoryEvent quest)
    {
        Figure beast = lair.Beast;
        _hunted.Remove(beast);
        if (!beast.IsAlive)
        {
            hero.Goal = null;
            return;
        }
        Pcg32 dice = Story.DiceOf(hero);
        int attack = hero.Traits["skill_war"] + hero.Traits["bravery"] / 2 + dice.Range(0, 120);
        int defence = PowerOf(beast) + dice.Range(0, 60);
        if (attack <= defence)
        {
            Story.Kill(hero, "event.figure_slain", 55, [("slayer", beast)], causes: [quest], site: lair.Site);
            return;
        }
        HistoryEvent victory = Story.Kill(beast, "event.beast_slain", 75, [("hero", hero)], causes: [quest], site: lair.Site);
        lair.SlainYear = Year;
        lair.Site.State = "state.abandoned";
        hero.Goal = null;
        hero.Renown += 30;
        if (IsLive(hero.Realm) && hero.Realm.Ruler.IsAlive)
        {
            Story.Bonds.Strengthen(hero.Realm.Ruler, hero, Bonds.Friend, 30, victory);
        }
        foreach (Artifact relic in (Artifact[])[.. Story.Relics.HeldBy(beast), .. Story.Relics.HeldBy(lair.Site)])
        {
            HistoryEvent find = Tell("event.artifact_found", 65, [("artifact", relic), ("figure", hero), ("site", lair.Site)],
                causes: [victory], site: lair.Site);
            RelicKeeper.Give(relic, hero, hero.Home, find);
        }
    }

    private static int PowerOf(Figure beast) => beast.RaceKey switch
    {
        "creature.wyrm" => 190,
        "creature.horror" => 175,
        "creature.roc" => 160,
        "creature.serpent" => 140,
        _ => 150,
    };

    private Figure PickSeeker(Realm realm, string trait, int least)
    {
        int maturity = realm.Race.MaturityAge;
        Figure seeker = Story.AddPerson(realm, realm.Dice.Range(maturity + 5, maturity + 30), realm.Capital);
        seeker.Traits[trait] = realm.Dice.Range(least, 100);
        return seeker;
    }

    private HistoryEvent BeginQuest(Realm realm, Figure seeker, Artifact relic, string quest)
    {
        HistoryEvent start = Tell("event.quest_begun", 45, [("figure", seeker), ("site", realm.Capital), ("artifact", relic)],
            [("quest_key", "quest." + quest)], [relic.CustodyEvent], realm.Capital);
        Story.SetGoal(seeker, new Goal("goal." + quest, relic) { Cause = start });
        relic.IsSought = true;
        return start;
    }

    private void Find(Figure seeker, Artifact relic, HistoryEvent quest)
    {
        relic.IsSought = false;
        seeker.Goal = null;
        if (!relic.IsUnclaimed)
        {
            return;
        }
        Pcg32 dice = Story.DiceOf(seeker);
        Site? site = State.SiteAt(relic.LastSeen);
        if (dice.ChancePermille(Math.Clamp(250 + seeker.Traits["skill_lore"] * 4, 250, 700)))
        {
            HistoryEvent find = site is not null
                ? Tell("event.artifact_found", 65, [("artifact", relic), ("figure", seeker), ("site", site)], causes: [quest], site: site)
                : Tell("event.artifact_found", 65, [("artifact", relic), ("figure", seeker)], [("variant", "wilds")], [quest],
                    cell: relic.LastSeen);
            RelicKeeper.Give(relic, seeker, IsLive(seeker.Realm) ? seeker.Realm.Capital : null, find);
        }
        else if (dice.ChancePermille(350))
        {
            Story.Kill(seeker, "event.figure_died", 35, details: [("cause_key", "cause.lost_in_wilds")], causes: [quest], site: site);
        }
        else
        {
            TellFailure(seeker, relic, quest, "quest.find_relic");
        }
    }

    /// <summary>Takes back what was stolen from the realm, if all goes well.</summary>
    private void Reclaim(Figure seeker, Artifact relic, HistoryEvent quest)
    {
        relic.IsSought = false;
        seeker.Goal = null;
        Realm? home = seeker.Realm;
        if (relic.IsLost || relic.HolderRealm == home)
        {
            return;
        }
        Pcg32 dice = Story.DiceOf(seeker);
        Realm? holder = IsLive(relic.HolderRealm) ? relic.HolderRealm : null;
        int odds = 250 + seeker.Traits["skill_lore"] * 2 + seeker.Traits["bravery"] * 2;
        if (home is not null && dice.ChancePermille(Math.Clamp(odds, 200, 650)))
        {
            Site? capital = IsLive(home) ? home.Capital : null;
            (string, Subject)[] who = [("artifact", relic), ("figure", seeker), ("civ", home)];
            HistoryEvent recovery = Tell("event.artifact_recovered", 65, holder is null ? who : [.. who, ("victim", holder)],
                causes: [quest], site: capital);
            RelicKeeper.Give(relic, home, capital, recovery);
            relic.TakenFrom = null;
            Story.ShiftStanding(home, holder, -10, recovery);
        }
        else if (holder is not null && dice.ChancePermille(500))
        {
            HistoryEvent death = Story.Kill(seeker, "event.executed", 50, [("civ", holder)], [("cause_key", "cause.theft")], [quest], holder.Capital);
            Story.ShiftStanding(home, holder, -15, death);
        }
        else
        {
            TellFailure(seeker, relic, quest, "quest.reclaim_relic");
        }
    }

    private void TellFailure(Figure seeker, Artifact relic, HistoryEvent quest, string questKey) =>
        Tell("event.quest_failed", 30, [("figure", seeker), ("artifact", relic)], [("quest_key", questKey)], [quest], seeker.Home);
}
