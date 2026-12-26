using HistoryGen.Core.Definitions;
using HistoryGen.Core.History;
using HistoryGen.Core.Random;

namespace HistoryGen.Core.Chronicles;

/// <summary>
/// What grown figures want for themselves: an office, glory, wealth, to serve the
/// faith, or to make a masterwork. Their strongest trait decides.
/// </summary>
internal sealed class Ambitions(Chronicle story) : Chapter(story)
{
    /// <summary>Months until someone gives up.</summary>
    private const int Patience = 144;

    private static readonly (string Trait, string Goal)[] GoalOfTrait =
    [
        ("ambition", "goal.office"), ("bravery", "goal.glory"), ("greed", "goal.wealth"),
        ("piety", "goal.faith"), ("skill_craft", "goal.masterwork"),
    ];

    /// <summary>One of the goals this chapter is about.</summary>
    public static bool IsAmbition(Goal goal) => Array.Exists(GoalOfTrait, g => g.Goal == goal.Key);

    /// <summary>Someone acts on their ambition now and then.</summary>
    public void Pursue(Figure figure, Goal goal)
    {
        if (!IsAmbition(goal))
        {
            return;
        }
        if (!IsLive(figure.Realm) || figure.IsExiled || Story.Tick - goal.Since > Patience)
        {
            figure.Goal = null;
            return;
        }
        Realm realm = figure.Realm;
        Pcg32 dice = Story.DiceOf(figure);
        switch (goal.Key)
        {
            case "goal.office" when dice.ChancePermille(60):
                SeekOffice(realm, figure, goal, dice);
                break;
            case "goal.glory" when dice.ChancePermille(45):
                SeekGlory(realm, figure, dice);
                break;
            case "goal.wealth" when dice.ChancePermille(35):
                SeekWealth(realm, figure, dice);
                break;
            case "goal.faith" when dice.ChancePermille(35):
                ServeFaith(realm, figure, goal, dice);
                break;
            case "goal.masterwork" when dice.ChancePermille(10):
                Story.Relics.MakeMasterwork(realm, figure, dice);
                figure.Goal = null;
                break;
        }
    }

    public void EndYear()
    {
        foreach (Realm realm in Story.LivingRealms)
        {
            Figure[] members = Story.Offices.MembersOf(realm);
            foreach (Figure figure in members)
            {
                TakeUpGoal(realm, figure);
            }
            LiveAtCourt(realm, members);
        }
        MurderRivals();
        ReceiveExiles();
    }

    /// <summary>Someone leaves for another realm and becomes one of its people.</summary>
    /// <param name="tell">False if the caller tells it.</param>
    public HistoryEvent? Flee(Realm from, Figure figure, Realm to, HistoryEvent? cause, bool tell = true)
    {
        Story.Offices.Vacate(figure);
        HistoryEvent? flight = tell
            ? Tell("event.fled_to", 40, [("figure", figure), ("from", from), ("civ", to)],
                figure.IsExiled ? [("variant", "exile")] : null, [cause], to.Capital)
            : null;
        figure.Realm = to;
        figure.Home = to.Capital;
        figure.IsExiled = false;
        figure.BanishedBy.Remove(to);
        figure.HasFled = true;
        return flight;
    }

    private void TakeUpGoal(Realm realm, Figure figure)
    {
        if (figure.Goal is not null || figure.IsBusy)
        {
            return;
        }
        Pcg32 dice = Story.DiceOf(figure);
        if (!dice.ChancePermille(120))
        {
            return;
        }
        string? pick = null;
        int strongest = 64;
        foreach ((string trait, string goalKey) in GoalOfTrait)
        {
            int strength = figure.Traits[trait] + dice.Range(0, 15);
            if (strength > strongest)
            {
                strongest = strength;
                pick = goalKey;
            }
        }
        // The ruling house is rich enough, and does not often risk its neck.
        bool isRoyal = figure.House == realm.House;
        switch (pick)
        {
            case null:
            case "goal.office" when figure.Office is not null || figure.IsConsumed || figure.DisgracedYear > Year - 15:
            case "goal.masterwork" when realm.ValueOf("craft") < 40 || figure.IsHandless || figure.Traits["skill_craft"] < 75:
            case "goal.wealth" when isRoyal:
            case "goal.glory" when isRoyal && dice.ChancePermille(500):
                return;
        }
        Goal goal = pick == "goal.office"
            ? new Goal(pick, realm) { Office = Offices.All.MaxBy(o => Offices.SkillFor(figure, o)) }
            : new Goal(pick);
        Story.SetGoal(figure, goal);
        // Only the first ambition of a life is told.
        if (figure.AmbitionEvent is null)
        {
            goal.Cause = figure.AmbitionEvent = Tell("event.ambition", 15, [("figure", figure), ("civ", realm)], [("goal_key", pick)]);
        }
    }

    // An office.

    private void SeekOffice(Realm realm, Figure figure, Goal goal, Pcg32 dice)
    {
        string office = goal.Office!;
        if (figure.Office is not null)
        {
            figure.Goal = null;
            return;
        }
        Figure ruler = Regents.VoiceOf(realm);
        if (figure == ruler || !Offices.CanServeAs(figure, office))
        {
            figure.Goal = null; // a regent has more than an office, and nobody fights without hands
            return;
        }
        if (Offices.HolderOf(realm, office) is not { } holder)
        {
            return; // the next appointment favours them
        }
        if (Bonds.RivalryOf(figure, holder) >= 30 || figure.Traits["cruelty"] >= 65)
        {
            Slander(realm, figure, holder, office, goal.Cause, dice);
            return;
        }
        HistoryEvent? favour = figure.FavourEvent;
        if (Bonds.FriendshipOf(ruler, figure) < 40)
        {
            favour = figure.FavourEvent = Tell("event.won_favour", 20, [("figure", figure), ("ruler", ruler), ("civ", realm)],
                site: realm.Capital);
            Story.Bonds.Strengthen(ruler, figure, Bonds.Friend, dice.Range(20, 35), favour);
        }
        else if (dice.ChancePermille(500))
        {
            Story.Bonds.Strengthen(ruler, figure, Bonds.Friend, 10, favour);
        }
        int friendship = Bonds.FriendshipOf(ruler, figure);
        if (friendship >= 55 && Bonds.FriendshipOf(ruler, holder) < friendship && dice.ChancePermille(400))
        {
            HistoryEvent? dismissal = Story.Offices.Dismiss(realm, holder, favour);
            Story.Bonds.Strengthen(holder, figure, Bonds.Rival, 35, dismissal);
            Story.Offices.Appoint(realm, office, dismissal, figure);
        }
    }

    private void Slander(Realm realm, Figure figure, Figure holder, string office, HistoryEvent? cause, Pcg32 dice)
    {
        Figure ruler = Regents.VoiceOf(realm);
        (string, Subject)[] who = [("figure", figure), ("target", holder), ("ruler", ruler), ("civ", realm)];
        int odds = 350 + figure.Traits["skill_lore"] * 3 - holder.Traits["skill_lore"] * 2 - Bonds.FriendshipOf(ruler, holder) * 3;
        if (dice.ChancePermille(Math.Clamp(odds, 100, 750)))
        {
            HistoryEvent slander = Tell("event.slandered", 40, who, [("position_key", office)], [cause], realm.Capital);
            Story.Bonds.Strengthen(holder, figure, Bonds.Rival, 45, slander);
            HistoryEvent? dismissal = Story.Offices.Dismiss(realm, holder, slander);
            Story.Offices.Appoint(realm, office, dismissal, figure);
            Story.Secrets.OnLie(figure, holder, office, slander);
            return;
        }
        HistoryEvent exposure = Tell("event.slander_exposed", 40, who, site: realm.Capital);
        Story.Bonds.Strengthen(holder, figure, Bonds.Rival, 50, exposure);
        Story.Bonds.Strengthen(ruler, figure, Bonds.Rival, 25, exposure);
        figure.Goal = null;
        figure.DisgracedYear = Year;
        if (ruler.Traits["cruelty"] >= 60 && dice.ChancePermille(400))
        {
            Story.Court.Exile(realm, figure, exposure);
        }
    }

    // Glory.

    private void SeekGlory(Realm realm, Figure figure, Pcg32 dice)
    {
        if (figure.IsHandless)
        {
            return;
        }
        if (Array.Find(Bonds.Of(figure, Bonds.Rival), r => Story.IsAdult(r) && !r.IsBusy && !IsRuler(r)) is { } rival)
        {
            HistoryEvent challenge = Tell("event.challenged", 25, [("figure", figure), ("target", rival)], site: realm.Capital);
            Story.Send(figure, dice.Range(1, 4), () => FightForHonour(figure, rival, challenge, forOffice: false));
            return;
        }
        if (figure.House != realm.House && Story.Quests.HuntNear(realm, figure, dice))
        {
            return;
        }
        if (Offices.HolderOf(realm, Offices.Champion) is { } champion && dice.ChancePermille(300)
            && figure.Traits["skill_war"] >= 50 && champion != figure && !champion.IsBusy)
        {
            HistoryEvent challenge = Tell("event.challenged", 30, [("figure", figure), ("target", champion)],
                [("variant", "champion")], site: realm.Capital);
            Story.Send(figure, 1, () => FightForHonour(figure, champion, challenge, forOffice: true));
        }
    }

    /// <summary>The loser yields, or dies.</summary>
    private void FightForHonour(Figure figure, Figure target, HistoryEvent challenge, bool forOffice)
    {
        if (!target.IsAlive)
        {
            return;
        }
        Pcg32 dice = Story.DiceOf(figure);
        int own = figure.Traits["skill_war"] + figure.Traits["bravery"] / 3 + dice.Range(0, 100);
        int others = target.Traits["skill_war"] + target.Traits["bravery"] / 3 + dice.Range(0, 100);
        (Figure winner, Figure loser) = own > others ? (figure, target) : (target, figure);
        winner.Renown += 15;
        if (dice.ChancePermille(100 + winner.Traits["cruelty"] * 2))
        {
            Story.Kill(loser, "event.slain_in_duel", 50, [("slayer", winner)], causes: [challenge], site: figure.Home);
        }
        else
        {
            HistoryEvent duel = Tell("event.duel_fought", 30, [("figure", winner), ("loser", loser)],
                causes: [challenge], site: figure.Home);
            Story.Bonds.Strengthen(loser, winner, Bonds.Rival, 15, duel);
            if (forOffice && winner == figure && loser.Office == Offices.Champion && IsLive(loser.Realm))
            {
                HistoryEvent? dismissal = Story.Offices.Dismiss(loser.Realm, loser, duel);
                Story.Offices.Appoint(loser.Realm, Offices.Champion, dismissal, winner);
            }
        }
        if (winner == figure && figure.Goal?.Key == "goal.glory" && figure.Renown >= 30)
        {
            figure.Goal = null;
        }
    }

    // Wealth.

    /// <summary>Someone in office takes from the treasury. Anyone else steals a relic and runs.</summary>
    private void SeekWealth(Realm realm, Figure figure, Pcg32 dice)
    {
        if (figure.Office is { } office)
        {
            Embezzle(realm, figure, office, dice);
            return;
        }
        Artifact? loot = State.Artifacts
            .Where(a => a.HolderRealm == realm && a.Holder is not null && a.Holder != figure).MaxBy(a => a.Quality);
        if (loot is null)
        {
            if (dice.ChancePermille(250))
            {
                figure.Goal = null;
            }
            return;
        }
        if (RefugeFrom(realm, figure) is not { } refuge)
        {
            return;
        }
        Figure ruler = Regents.VoiceOf(realm);
        Subject victim = loot.Holder is Figure owner ? owner : realm;
        if (dice.ChancePermille(Math.Clamp(250 + figure.Traits["skill_lore"] * 4, 250, 700)))
        {
            HistoryEvent theft = Tell("event.artifact_stolen", 55, [("artifact", loot), ("thief", figure), ("victim", victim)],
                site: realm.Capital);
            figure.Goal = null;
            HistoryEvent? flight = Flee(realm, figure, refuge, theft);
            loot.TakenFrom = realm;
            RelicKeeper.Give(loot, figure, refuge.Capital, flight);
            if (victim is Figure robbed)
            {
                Story.Bonds.Strengthen(robbed, figure, Bonds.Rival, 60, theft);
            }
            Story.Bonds.Strengthen(ruler, figure, Bonds.Rival, 50, theft);
        }
        else
        {
            HistoryEvent foiled = Tell("event.theft_foiled", 40, [("figure", figure), ("artifact", loot), ("victim", victim)],
                site: realm.Capital);
            figure.Goal = null;
            Punish(realm, figure, foiled, "cause.theft", dice);
        }
    }

    private void Embezzle(Realm realm, Figure figure, string office, Pcg32 dice)
    {
        Figure ruler = Regents.VoiceOf(realm);
        int risk = 150 + ruler.Traits["skill_rule"] * 3 - figure.Traits["skill_lore"] * 2;
        if (dice.ChancePermille(Math.Clamp(risk, 80, 600)))
        {
            HistoryEvent discovery = Tell("event.embezzlement_discovered", 45, [("figure", figure), ("ruler", ruler), ("civ", realm)],
                [("position_key", office), ("amount", figure.Theft.Amount)], site: realm.Capital);
            Story.Secrets.OnThiefCaught(figure);
            HistoryEvent? dismissal = Story.Offices.Dismiss(realm, figure, discovery);
            figure.Goal = null;
            Punish(realm, figure, dismissal ?? discovery, "cause.theft", dice);
            return;
        }
        int taken = Economy.Skim(realm, office == Offices.Steward ? 120 : 40);
        figure.Theft = (figure.Theft.Times + 1, figure.Theft.Amount + taken);
        if (figure.Theft.Times == 1)
        {
            Story.Secrets.OnTheft(figure, Tell("event.embezzled", 15, [("figure", figure), ("civ", realm)], [("position_key", office)], site: realm.Capital));
        }
        if (figure.Theft.Times >= 4)
        {
            figure.Goal = null;
        }
    }

    /// <summary>A cruel ruler may put the guilty to death. Otherwise they are sent into exile.</summary>
    public void Punish(Realm realm, Figure figure, HistoryEvent crime, string causeKey, Pcg32 dice)
    {
        Figure ruler = Regents.VoiceOf(realm);
        if (figure == ruler || figure == realm.Ruler)
        {
            return; // nobody in the realm can punish the one who rules it
        }
        if (ruler.IsAlive)
        {
            Story.Bonds.Strengthen(ruler, figure, Bonds.Rival, 40, crime);
        }
        if (ruler.Traits["cruelty"] >= 55 && dice.ChancePermille(600))
        {
            Story.Kill(figure, "event.executed", 45, [("civ", realm)], [("cause_key", causeKey)], [crime], realm.Capital);
        }
        else
        {
            Story.Court.Exile(realm, figure, crime);
        }
    }

    /// <summary>Where someone on the run goes: to the realm on the worst terms with their own, unless it cast them out.</summary>
    private Realm? RefugeFrom(Realm realm, Figure figure) =>
        State.LivingRealms.Where(o => o != realm && !figure.BanishedBy.Contains(o)).MinBy(o => Story.StandingOf(realm, o));

    // Faith.

    /// <summary>First a pilgrimage. The most devout then go to preach to a neighbour of another faith.</summary>
    private void ServeFaith(Realm realm, Figure figure, Goal goal, Pcg32 dice)
    {
        Faith faith = realm.Faith;
        if (!goal.IsPilgrim)
        {
            Site shrine = Story.Faith.ShrineOf(realm);
            int distance = RealmPlacement.SquareRoot((figure.Home ?? realm.Capital).SquaredDistanceTo(shrine));
            Story.Send(figure, 2 + distance / 8 + dice.Range(0, 3), () => EndPilgrimage(figure, shrine, faith));
            return;
        }
        Realm? heathens = figure.Traits["piety"] < 90
            ? null
            : State.LivingRealms.Find(o =>
                o != realm && o.Faith != faith && !Story.War.AreAtWar(realm, o) && Story.AreNeighbours(realm, o));
        if (heathens is null)
        {
            figure.Goal = null;
            return;
        }
        HistoryEvent? cause = goal.Cause;
        Story.Send(figure, dice.Range(3, 8), () => Preach(figure, heathens, faith, cause));
    }

    private void EndPilgrimage(Figure figure, Site shrine, Faith faith)
    {
        if (Story.DiceOf(figure).ChancePermille(60))
        {
            Story.Kill(figure, "event.figure_died", 30, details: [("cause_key", "cause.pilgrimage")], site: shrine);
            return;
        }
        HistoryEvent pilgrimage = Tell("event.pilgrimage", 25, [("figure", figure), ("site", shrine), ("faith", faith)], site: shrine);
        figure.Traits["piety"] = Math.Min(100, figure.Traits["piety"] + 10);
        figure.Renown += 5;
        if (figure.Realm is { } realm)
        {
            Religion.Please(realm, 3);
            if (IsLive(realm) && Offices.HolderOf(realm, Offices.HighPriest) is { } priest && Bonds.RivalryOf(priest, figure) == 0)
            {
                Story.Bonds.Strengthen(priest, figure, Bonds.Friend, 20, pilgrimage);
            }
        }
        if (figure.Goal is { Key: "goal.faith" } goal)
        {
            goal.IsPilgrim = true;
            goal.Cause = pilgrimage;
        }
    }

    private void Preach(Figure figure, Realm host, Faith faith, HistoryEvent? cause)
    {
        if (!IsLive(host) || !IsLive(figure.Realm))
        {
            return;
        }
        Realm home = figure.Realm;
        int roll = Story.DiceOf(figure).Index(1000);
        HistoryEvent sermon = Tell("event.preached", 30, [("figure", figure), ("civ", host), ("faith", faith)],
            causes: [cause], site: host.Capital);
        figure.Renown += 10;
        figure.Goal = null;
        Figure ruler = Regents.VoiceOf(host);
        if (roll < 100 + figure.Traits["skill_lore"] && host.Faith != faith && !host.HasOpenSplit)
        {
            Story.Faith.TellConversion(host, faith, 55, sermon);
            Story.ShiftStanding(home, host, 10);
        }
        else if (roll >= 820 && ruler.IsAlive && ruler.Traits["piety"] >= 40)
        {
            HistoryEvent death = Story.Kill(figure, "event.martyred", 50, [("civ", host), ("ruler", ruler)],
                causes: [sermon], site: host.Capital);
            Religion.OnMartyr(host, faith, death);
            Story.ShiftStanding(home, host, -15, death);
            if (host.Faith != faith)
            {
                home.Grudges[host] = new Grudge("cause.faith", death);
            }
        }
    }

    // Life at court.

    /// <summary>Two people of a court become friends, or fall out.</summary>
    private void LiveAtCourt(Realm realm, Figure[] members)
    {
        Pcg32 dice = realm.Dice;
        if (members.Length < 2 || !dice.ChancePermille(300))
        {
            return;
        }
        Figure a = dice.Pick(members);
        Figure b = dice.Pick(members);
        if (a == b || Bonds.RivalryOf(a, b) > 0 || Bonds.FriendshipOf(a, b) > 0)
        {
            return;
        }
        int Difference(string trait) => Math.Abs(a.Traits[trait] - b.Traits[trait]);
        int Sum(string trait) => a.Traits[trait] + b.Traits[trait];
        int liking = 100 - Difference("piety") / 2 - Difference("bravery") / 2;
        int clash = Sum("ambition") / 2 + Sum("cruelty") / 4;
        if (clash >= 75 && clash > liking)
        {
            HistoryEvent quarrel = Tell("event.quarrel", 20, [("figure", a), ("other", b), ("civ", realm)], site: realm.Capital);
            Story.Bonds.Strengthen(a, b, Bonds.Rival, dice.Range(20, 45), quarrel);
        }
        else if (liking >= 60)
        {
            HistoryEvent friendship = Tell("event.befriended", 15, [("figure", a), ("other", b)], site: realm.Capital);
            Story.Bonds.Strengthen(a, b, Bonds.Friend, dice.Range(25, 50), friendship);
        }
    }

    /// <summary>Someone cruel may murder a bitter rival in the same realm.</summary>
    private void MurderRivals()
    {
        foreach (Figure figure in Story.Living.ToArray())
        {
            if (!figure.IsAlive || figure.IsBusy || figure.IsExiled || figure.IsHandless || figure.Traits["cruelty"] < 60 || !Story.IsAdult(figure) || !IsLive(figure.Realm))
            {
                continue;
            }
            Realm realm = figure.Realm;
            Pcg32 dice = Story.DiceOf(figure);
            Figure? victim = Array.Find(Bonds.Of(figure, Bonds.Rival),
                r => Bonds.RivalryOf(figure, r) >= 55 && r.Realm == realm && !IsRuler(r));
            if (victim is null || !dice.ChancePermille(80))
            {
                continue;
            }
            int odds = 350 + figure.Traits["skill_lore"] * 3 - victim.Traits["skill_lore"] * 2;
            if (!dice.ChancePermille(Math.Clamp(odds, 150, 750)))
            {
                HistoryEvent failure = Tell("event.murder_failed", 40, [("figure", figure), ("target", victim)], site: realm.Capital);
                Story.Bonds.Strengthen(victim, figure, Bonds.Rival, 30, failure);
                Punish(realm, figure, failure, "cause.murder", dice);
                continue;
            }
            HistoryEvent murder = Story.Kill(victim, "event.murdered", 50, [("murderer", figure)]);
            if (dice.ChancePermille(350))
            {
                HistoryEvent discovery = Tell("event.murder_discovered", 45,
                    [("figure", figure), ("victim", victim), ("civ", realm)], causes: [murder], site: realm.Capital);
                Story.Vows.OnMurderKnown(victim, figure, discovery);
                Story.Secrets.OnKilled(figure, victim, murder);
                Punish(realm, figure, discovery, "cause.murder", dice);
            }
            else
            {
                Story.Secrets.OnMurder(figure, victim, murder);
            }
        }
    }

    /// <summary>
    /// Exiles may find shelter in a realm on bad terms with the one that cast them
    /// out. A claimant still wants the throne from there.
    /// </summary>
    private void ReceiveExiles()
    {
        foreach (Figure figure in Story.Living.ToArray())
        {
            if (!figure.IsAlive || !figure.IsExiled || figure.IsBusy || figure.HasFled || !IsLive(figure.Realm))
            {
                continue;
            }
            Realm realm = figure.Realm;
            if (!Story.DiceOf(figure).ChancePermille(150)
                || RefugeFrom(realm, figure) is not { } refuge || Story.StandingOf(realm, refuge) > 10)
            {
                continue;
            }
            HistoryEvent? flight = Flee(realm, figure, refuge, null);
            if (figure.Goal is { Key: "goal.rule" } goal)
            {
                goal.Cause = flight;
                Story.ShiftStanding(realm, refuge, -10, flight);
                figure.IsExiled = true;
            }
        }
    }
}
