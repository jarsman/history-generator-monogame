using HistoryGen.Core.Definitions;
using HistoryGen.Core.History;
using HistoryGen.Core.Random;

namespace HistoryGen.Core.Chronicles;

/// <summary>
/// The ruling houses: aging and death, marriages and births, successions, and
/// those who want the throne or revenge.
/// </summary>
internal sealed class Court(Chronicle story) : Chapter(story)
{
    /// <summary>The largest a house grows before it has no more children.</summary>
    private const int MaxHouse = 14;

    /// <summary>A new claim needs this many months before it turns into a plot.</summary>
    private const int MonthsToPlot = 6;

    /// <summary>Finds out who belongs to which realm, and what they want from the backstory on.</summary>
    public void SetUp()
    {
        foreach (FigureLink link in State.Links)
        {
            if (link.Type == "link.spouse" && link.Figure.IsAlive && link.Other.IsAlive)
            {
                link.Figure.Spouse = link.Other;
            }
            else if (link.Type == "link.child")
            {
                link.Figure.Children++;
            }
        }
        foreach (Figure figure in State.Figures)
        {
            Realm? realm = figure.House?.Realm ?? figure.Spouse?.House?.Realm ?? figure.Home?.Owner;
            figure.Realm = IsLive(realm) ? realm : null;
            if (figure.IsAlive)
            {
                Story.Living.Add(figure);
            }
        }
        foreach (Realm realm in State.LivingRealms)
        {
            if (realm.Claimant is { Figure: { IsAlive: true } rival } claim)
            {
                Story.SetGoal(rival, new Goal("goal.rule", realm) { Cause = claim.Event });
            }
        }
        foreach (StorySeed seed in State.StorySeeds.Where(s => s.Type == "seed.blood_feud"))
        {
            Story.SetGoal(seed.Party<Figure>("avenger"),
                new Goal("goal.avenge", seed.Party<Realm>("enemy")) { Slain = seed.Party<Figure>("slain"), Cause = seed.Cause });
        }
    }

    /// <summary>Every figure grows a year older in a month of their own. Beasts do not age.</summary>
    public void AgeEveryone()
    {
        foreach (Figure figure in Story.Living.ToArray())
        {
            if (figure.LifeMonth == Story.Month && figure.IsAlive && Story.RaceOf(figure) is { } race)
            {
                LiveAnotherYear(figure, race);
            }
        }
    }

    /// <summary>Everyone with a goal acts on it now and then.</summary>
    public void PursueGoals()
    {
        foreach (Figure figure in Story.Living.ToArray())
        {
            if (!figure.IsAlive || figure.Goal is not { } goal || figure.IsBusy)
            {
                continue;
            }
            switch (goal.Key)
            {
                case "goal.rule":
                    Plot(figure, goal);
                    break;
                case "goal.avenge":
                    SeekRevenge(figure, goal);
                    break;
                default:
                    Story.Ambitions.Pursue(figure, goal);
                    break;
            }
        }
    }

    /// <summary>Claimants who are not ambitious enough may give up.</summary>
    public void EndYear()
    {
        foreach (Figure figure in Story.Living)
        {
            if (figure is { IsAlive: true, Goal: { Key: "goal.rule", Target: Realm realm } goal }
                && figure.Traits["ambition"] < 75
                && Story.DiceOf(figure).ChancePermille(35)
                && IsLive(realm))
            {
                figure.RenouncedEvent = Tell("event.claim_renounced", 50, [("figure", figure), ("civ", realm)],
                    causes: [goal.Cause], site: realm.Capital);
                figure.Goal = null;
            }
        }
    }

    public void OnDeath(Figure figure, HistoryEvent death)
    {
        if (figure.Spouse is { } spouse)
        {
            spouse.Spouse = null;
            figure.Spouse = null;
            foreach (FigureLink link in figure.Links.Where(l => l.Type == "link.spouse").SelectMany(l => l.Other.Links.Where(o => o.Other == figure).Prepend(l)))
            {
                if (link.Type == "link.spouse" && link.EndYear is null)
                {
                    link.EndYear = Year;
                }
            }
        }
        if (IsRuler(figure))
        {
            Succeed(figure.Realm!, figure, death);
        }
        Story.Relics.OnDeath(figure, death);
    }

    /// <summary>The living children of a figure, oldest first.</summary>
    public IEnumerable<Figure> ChildrenOf(Figure figure) => OldestFirst(
        figure.Links.Where(l => l.Type == "link.child").Select(l => l.Other).Where(f => f.IsAlive));

    /// <summary>The living members of a house who can inherit, oldest first.</summary>
    public Figure[] MembersOf(Dynasty house) =>
        [.. OldestFirst(Story.Living.Where(f => f.IsAlive && f.House == house && f.IsAtHome))];

    public void LeaveThrone(Realm realm, Figure figure)
    {
        foreach (PositionHeld held in figure.Positions.Where(p => p.Realm == realm && p.EndYear is null))
        {
            held.EndYear = Year;
        }
        Story.Regents.End(realm);
    }

    /// <summary>Takes the throne by force, within the ruling house or as the founder of a new one.</summary>
    public void Seize(Realm realm, Figure figure, HistoryEvent cause)
    {
        if (figure.House == realm.House)
        {
            HistoryEvent seized = Tell("event.seized_throne", 65, [("figure", figure), ("civ", realm)],
                [("position_key", realm.Race.Position)], [cause], realm.Capital);
            TakeThrone(realm, figure, seized);
            figure.CrownedEvent = seized;
        }
        else
        {
            FoundHouse(realm, figure, "how.usurped", cause);
        }
        figure.IsExiled = false;
    }

    /// <summary>The oldest who could lead the people of a fallen realm in the name of its house, or null.</summary>
    public Figure? HeirOfFallen(Realm realm) => OldestFirst(Story.Living.Where(f =>
        f is { IsAlive: true, IsBusy: false, IsRecluse: false, Office: null } && f.House?.Realm == realm
        && !IsLive(f.Realm) && Story.IsAdult(f))).FirstOrDefault();

    /// <summary>The most ambitious of a ruling house without a throne or an office, or null if all are content.</summary>
    public Figure? RestlessNobleOf(Realm realm) => MembersOf(realm.House)
        .Where(f => f != realm.Ruler && f != realm.Regent && f is { IsBusy: false, IsRecluse: false, Office: null }
            && f.Realm == realm && Story.IsAdult(f) && f.Traits["ambition"] >= 60)
        .MaxBy(f => f.Traits["ambition"]);

    /// <summary>The first ruler of a realm that begins in the chronicle. Spouse and children come along.</summary>
    /// <param name="isHeir">Of the house that ruled the realm of old, which returns with them.</param>
    public void EnthroneFounder(Realm realm, Figure founder, bool isHeir, HistoryEvent cause)
    {
        Dynasty house = State.AddHouse(realm.Dice, realm, Year, isHeir ? founder.House!.Name : null);
        Realm? old = founder.Realm;
        bool ComesAlong(Figure f) => !IsLive(f.Realm) || (f.Realm == old && !IsRuler(f) && f is { IsBusy: false, Office: null });
        foreach (Figure child in ChildrenOf(founder).Where(c => c.House == founder.House && ComesAlong(c)).ToArray())
        {
            child.House = house;
            Join(child, realm);
        }
        if (founder.Spouse is { } spouse && ComesAlong(spouse))
        {
            Join(spouse, realm);
        }
        Dynasty? before = founder.House;
        house.Founder = founder;
        founder.House = house;
        Join(founder, realm);
        founder.IsExiled = false;
        if (founder.Goal?.Key != "goal.avenge")
        {
            founder.Goal = null;
        }
        realm.House = house;
        house.FoundedEvent = Tell("event.dynasty_founded", 65, [("figure", founder), ("dynasty", house), ("civ", realm)],
            [("how_key", isHeir ? "how.restored" : "how.with_realm")], [cause], realm.Capital);
        TakeThrone(realm, founder, house.FoundedEvent);
        founder.CrownedEvent = house.FoundedEvent;
        if (isHeir)
        {
            Story.Oaths.OnReturn(before!, house);
        }
    }

    public void Exile(Realm realm, Figure figure, HistoryEvent cause)
    {
        Story.Offices.Vacate(figure);
        figure.IsExiled = true;
        figure.BanishedBy.Add(realm);
        HistoryEvent exile = Tell("event.exiled", 45, [("figure", figure), ("civ", realm)], causes: [cause], site: realm.Capital);
        Story.Vows.OnExile(realm, figure, exile);
    }

    /// <summary>A child of someone slain by another realm swears to avenge them.</summary>
    public void SwearVengeance(Figure slain, Realm enemy, HistoryEvent death)
    {
        if (!IsLive(enemy) || ChildrenOf(slain).FirstOrDefault(c => c is { Goal: null, Vow: null } && c.Realm != enemy) is not { } child)
        {
            return;
        }
        HistoryEvent oath = Tell("event.oath_of_vengeance", 50, [("figure", child), ("slain", slain), ("enemy", enemy)],
            causes: [death]);
        Story.SetGoal(child, new Goal("goal.avenge", enemy) { Slain = slain, Cause = oath });
        State.AddLink(new FigureLink(child, slain, "link.avenging", Year));
    }

    /// <summary>Someone moves to the seat of a new realm, with all they carry.</summary>
    private void Join(Figure figure, Realm realm)
    {
        Story.Offices.Vacate(figure);
        figure.Realm = realm;
        figure.Home = realm.Capital;
        foreach (Artifact relic in Story.Relics.HeldBy(figure))
        {
            relic.HolderRealm = realm;
        }
    }

    private static IEnumerable<Figure> OldestFirst(IEnumerable<Figure> figures) =>
        figures.OrderBy(f => f.BirthYear).ThenBy(f => f.Id);

    // Lives.

    private void LiveAnotherYear(Figure figure, Race race)
    {
        Pcg32 dice = Story.DiceOf(figure);
        int age = Story.AgeOf(figure);
        int percent = Story.Ascension.LifePercentOf(figure);
        int old = race.Lifespan.Low * percent / 100;
        int oldest = race.Lifespan.High * percent / 100;
        int risk = Story.Ascension.IsBeyondIllness(figure) ? 0 : 6;
        if (age >= oldest)
        {
            risk = 1000;
        }
        else if (age >= old)
        {
            risk = 60 + (age - old) * 700 / Math.Max(1, oldest - old);
        }
        else if (age < 3)
        {
            risk = 15;
        }
        if (dice.ChancePermille(risk))
        {
            if (Story.Oaths.TakesFromBed(figure))
            {
                return;
            }
            int importance = IsRuler(figure) ? 55 : figure.House is not null ? 30 : 20;
            Story.Kill(figure, "event.figure_died", importance,
                details: [("cause_key", age >= old ? "cause.old_age" : "cause.illness")]);
            return;
        }
        if (figure.House is null || figure.IsRecluse || !IsLive(figure.Realm))
        {
            return;
        }
        Realm realm = figure.Realm;
        int maturity = race.MaturityAge;
        if (age == maturity)
        {
            Tell("event.came_of_age", 15, [("figure", figure), ("dynasty", figure.House)], site: realm.Capital);
        }
        bool canMarry = age > maturity && age <= maturity + race.Generation.High && !figure.IsExiled;
        if (figure.Spouse is null)
        {
            if (canMarry && dice.ChancePermille(220))
            {
                Marry(realm, figure, race, dice);
            }
        }
        else
        {
            HaveChild(realm, figure, figure.Spouse, race, dice);
        }
    }

    private void Marry(Realm realm, Figure figure, Race race, Pcg32 dice)
    {
        Realm? foreign = null;
        if (dice.ChancePermille(300))
        {
            Realm[] matches = [.. Story.LivingRealms.Where(o =>
                o != realm && o.Race == race && Story.StandingOf(realm, o) >= 0 && !Story.War.AreAtWar(realm, o))];
            foreign = matches.Length > 0 ? dice.Pick(matches) : null;
        }
        int third = race.Generation.Low / 3;
        int age = Math.Clamp(Story.AgeOf(figure) + dice.Range(-third, third), race.MaturityAge, race.Lifespan.Low);
        Figure spouse = Story.AddPerson(realm, age, realm.Capital, sex: figure.Sex == "sex.female" ? "sex.male" : "sex.female", race: race);
        spouse.Customs = foreign?.Customs ?? spouse.Customs;
        figure.Spouse = spouse;
        spouse.Spouse = figure;
        State.AddLink(new FigureLink(figure, spouse, "link.spouse", Year));
        State.AddLink(new FigureLink(spouse, figure, "link.spouse", Year));
        HistoryEvent wedding = Tell("event.married", IsRuler(figure) ? 40 : 25, [("figure", figure), ("spouse", spouse)],
            site: realm.Capital);
        if (foreign is not null && !realm.SwornAllies.Contains(foreign))
        {
            Tell("event.alliance_formed", 50, [("party_a", realm), ("party_b", foreign), ("figure", figure), ("spouse", spouse)],
                causes: [wedding], site: realm.Capital);
            Story.ShiftStanding(realm, foreign, 25);
            realm.SwornAllies.Add(foreign);
            foreign.SwornAllies.Add(realm);
        }
    }

    private void HaveChild(Realm realm, Figure figure, Figure spouse, Race race, Pcg32 dice)
    {
        int maturity = race.MaturityAge;
        int last = maturity + race.Generation.High + 10;
        int most = race.Children.High;
        if (Story.AgeOf(figure) > last || Story.AgeOf(spouse) > last || Story.AgeOf(spouse) < maturity
            || figure.Children > most
            || Story.Living.Count(f => f.IsAlive && f.House == figure.House) >= MaxHouse)
        {
            return;
        }
        int years = Math.Max(10, last - maturity);
        if (!dice.ChancePermille(most * 1000 / (2 * years)))
        {
            return;
        }
        Figure child = Story.AddPerson(realm, 0, realm.Capital, figure.House, race: race);
        foreach (Figure parent in (Figure[])[figure, spouse])
        {
            parent.Children++;
            State.AddLink(new FigureLink(parent, child, "link.child", Year));
            State.AddLink(new FigureLink(child, parent, "link.parent", Year));
        }
        Tell("event.figure_born", IsRuler(figure) ? 30 : 20, [("figure", child), ("parent", figure), ("parent2", spouse)],
            site: realm.Capital);
    }

    // Successions.

    /// <summary>The ruler is gone, and the next one takes the throne.</summary>
    private void Succeed(Realm realm, Figure old, HistoryEvent cause)
    {
        LeaveThrone(realm, old);
        if (realm.Usurper is { } usurper)
        {
            realm.Usurper = null;
            if (usurper.IsAlive)
            {
                Seize(realm, usurper, cause);
                return;
            }
        }
        Race race = realm.Race;
        Figure? heir = PickHeir(realm, old);
        bool warlord = race.Succession == "succession.strongest" && Story.Stirs(realm, realm.Dice, 200);
        if (heir is null || warlord)
        {
            Figure founder = Story.AddPerson(realm, realm.Dice.Range(race.MaturityAge + 8, race.MaturityAge + 30), realm.Capital);
            if (warlord)
            {
                founder.Traits["skill_war"] = Math.Max(founder.Traits["skill_war"], realm.Dice.Range(60, 100));
                founder.Traits["ambition"] = Math.Max(founder.Traits["ambition"], realm.Dice.Range(60, 100));
            }
            FoundHouse(realm, founder, warlord ? "how.usurped" : "how.line_ended", cause);
            return;
        }
        HistoryEvent succession = Tell("event.succeeded", 55, [("figure", heir), ("predecessor", old), ("civ", realm)],
            [("position_key", race.Position)], [cause], realm.Capital);
        TakeThrone(realm, heir, succession);
        heir.CrownedEvent = succession;
        Dispute(realm, heir, succession);
    }

    /// <summary>Who inherits by the custom of the race, or null if nobody of the house is left.</summary>
    private Figure? PickHeir(Realm realm, Figure old)
    {
        Figure[] members = [.. MembersOf(realm.House).Where(f => f != old)];
        if (members.Length == 0)
        {
            return null;
        }
        string custom = realm.Race.Succession;
        if (custom == "succession.eldest_child")
        {
            return ChildrenOf(old).FirstOrDefault(c => c.House == realm.House && c.IsAtHome)
                ?? Array.Find(members, Story.IsAdult)
                ?? members[0];
        }
        Figure? best = null;
        int highest = -1;
        foreach (Figure member in members.Where(Story.IsAdult))
        {
            Dictionary<string, int> traits = member.Traits;
            int score = custom == "succession.strongest"
                ? traits["skill_war"] * 2 + traits["ambition"] + realm.Dice.Range(0, 60)
                : traits["skill_rule"] * 2 + traits["ambition"] / 2;
            if (score > highest)
            {
                highest = score;
                best = member;
            }
        }
        return best ?? members[0];
    }

    private void TakeThrone(Realm realm, Figure figure, HistoryEvent why)
    {
        Story.Offices.Vacate(figure); // also one at the court of another realm
        State.AddPosition(new PositionHeld(figure, realm, realm.Race.Position, Year));
        realm.Ruler = figure;
        figure.BanishedBy.Remove(realm);
        figure.Realm = realm;
        if (figure.Goal is { } goal && ((goal.Key == "goal.rule" && goal.Target == realm) || Ambitions.IsAmbition(goal)))
        {
            figure.Goal = null;
        }
        Story.Regents.OnNewRuler(realm, why);
        Story.Offices.OnNewRuler(realm, why);
    }

    private void FoundHouse(Realm realm, Figure founder, string how, HistoryEvent cause)
    {
        Dynasty old = realm.House;
        old.EndedYear = Year;
        Dynasty house = State.AddHouse(realm.Dice, realm, Year);
        house.Founder = founder;
        founder.House = house;
        HistoryEvent founded = Tell("event.dynasty_founded", 70, [("figure", founder), ("dynasty", house), ("civ", realm)],
            [("how_key", how)], [cause], realm.Capital);
        house.FoundedEvent = founded;
        realm.House = house;
        TakeThrone(realm, founder, founded);
        founder.CrownedEvent = founded;
        // One of the fallen house may want the throne back.
        if (Array.Find(MembersOf(old), f => Story.IsAdult(f) && f.Traits["ambition"] >= 55 && f.Goal is null) is { } pretender)
        {
            Story.SetGoal(pretender, new Goal("goal.rule", realm) { Cause = founded });
        }
    }

    /// <summary>The most ambitious of the house may dispute the right of a new ruler.</summary>
    private void Dispute(Realm realm, Figure heir, HistoryEvent succession)
    {
        string custom = realm.Race.Succession;
        int least = custom == "succession.strongest" ? 45 : 60;
        Figure? rival = MembersOf(realm.House)
            .Where(f => f != heir && Story.IsAdult(f) && f.Goal is null && f.Traits["ambition"] >= least)
            .MaxBy(f => f.Traits["ambition"]);
        int chance = custom switch
        {
            "succession.strongest" => 500,
            "succession.council" => 300,
            _ => 200,
        };
        if (rival is null || !Story.Stirs(realm, realm.Dice, chance))
        {
            return;
        }
        HistoryEvent dispute = Tell("event.succession_disputed", 65, [("figure", heir), ("rival", rival), ("civ", realm)],
            causes: [succession], site: realm.Capital);
        Story.Bonds.Strengthen(heir, rival, Bonds.Rival, 50, dispute);
        Story.SetGoal(rival, new Goal("goal.rule", realm) { Cause = dispute });
    }

    // The throne and revenge.

    private void Plot(Figure figure, Goal goal)
    {
        var realm = (Realm)goal.Target!;
        if (!IsLive(realm) || realm.Ruler == figure)
        {
            figure.Goal = null;
            return;
        }
        if (!Story.IsAdult(figure) || Story.War.HasRebellion(realm) || Story.Tick - goal.Since < MonthsToPlot)
        {
            return;
        }
        Pcg32 dice = Story.DiceOf(figure);
        int chance = figure.IsExiled ? 50 : 120;
        chance += realm.YearsBroke > 0 ? 80 : 0; // an empty treasury breeds discontent
        chance -= 30 * Chronicle.BonusOf(realm, "order");
        if (!Story.Stirs(realm, dice, chance))
        {
            return;
        }
        Figure ruler = realm.Ruler;
        Dictionary<string, int> traits = figure.Traits;
        if (goal.Plot == 0)
        {
            goal.PlotEvent = Tell("event.plot_formed", 45, [("figure", figure), ("target", ruler), ("civ", realm)],
                [("position_key", realm.Race.Position)], [goal.Cause], realm.Capital);
        }
        goal.Plot += dice.Range(5, 15) + (traits["ambition"] + traits["skill_rule"]) / 20;
        int cohesion = realm.Cohesion;
        int risk = Math.Clamp(30 + cohesion / 3 + ruler.Traits["skill_rule"] / 4 - traits["skill_lore"] / 4, 15, 150);
        if (Bonds.BestFriendOf(ruler) is { } watcher && watcher.Realm == realm)
        {
            risk += watcher.Traits["skill_lore"] * Bonds.FriendshipOf(ruler, watcher) / 400;
        }
        // A regent watches over the child.
        if (realm.Regent is { } regent && regent != figure && !realm.RegentClings)
        {
            risk += regent.Traits["skill_lore"] / 4;
        }
        if (dice.ChancePermille(risk))
        {
            Discover(realm, figure, goal);
            return;
        }
        if (goal.Plot < 100)
        {
            return;
        }
        goal.Plot = 0;
        if (traits["cruelty"] < 55 && !dice.ChancePermille(350))
        {
            Story.War.Rebel(realm, figure, goal);
            return;
        }
        int odds = 400 + traits["skill_lore"] * 3 - cohesion * 2;
        if (dice.ChancePermille(Math.Clamp(odds, 150, 700)))
        {
            realm.Usurper = figure;
            Story.Kill(ruler, "event.usurpation", 75, [("usurper", figure), ("civ", realm)],
                causes: [goal.PlotEvent], site: realm.Capital);
        }
        else
        {
            Discover(realm, figure, goal);
        }
    }

    private void Discover(Realm realm, Figure figure, Goal goal)
    {
        Figure ruler = Regents.JudgeOf(realm, figure);
        HistoryEvent discovery = Tell("event.plot_discovered", 55, [("figure", figure), ("ruler", ruler), ("civ", realm)],
            // How they came to lay hands on someone who was out of their reach.
            figure.IsExiled ? [("variant", realm.Dice.Pick(["lured", "betrayed", "returned"]))] : null,
            [goal.PlotEvent], realm.Capital);
        Story.Bonds.Strengthen(ruler, figure, Bonds.Rival, 60, discovery);
        goal.Plot = 0;
        goal.PlotEvent = null;
        if ((ruler.Traits["cruelty"] >= 50 && realm.Dice.ChancePermille(650)) || figure.IsExiled)
        {
            Story.Kill(figure, "event.executed", 60, [("civ", realm)], [("cause_key", "cause.treason")], [discovery], realm.Capital);
        }
        else
        {
            Exile(realm, figure, discovery);
        }
    }

    /// <summary>A ruler makes it the grudge of the realm. Anyone else rides out to challenge a lord of the enemy.</summary>
    private void SeekRevenge(Figure figure, Goal goal)
    {
        var enemy = (Realm)goal.Target!;
        if (!IsLive(enemy))
        {
            figure.Goal = null;
            return;
        }
        if (!Story.IsAdult(figure))
        {
            return;
        }
        if (IsRuler(figure))
        {
            figure.Realm!.Grudges[enemy] = new Grudge("cause.revenge", goal.Cause);
            return;
        }
        Pcg32 dice = Story.DiceOf(figure);
        if (!Story.Stirs(enemy, dice, 60))
        {
            return;
        }
        Figure target = enemy.Ruler;
        if (dice.ChancePermille(500))
        {
            target = Array.Find(MembersOf(enemy.House), f => f != target && Story.IsAdult(f)) ?? target;
        }
        if (!target.IsAlive)
        {
            return;
        }
        int distance = RealmPlacement.SquareRoot(enemy.Capital.SquaredDistanceTo(figure.Home ?? enemy.Capital));
        Story.Send(figure, 2 + distance / 10 + dice.Range(0, 4), () => FightDuel(figure, target, enemy));
    }

    private void FightDuel(Figure figure, Figure target, Realm enemy)
    {
        if (!target.IsAlive || !IsLive(enemy))
        {
            return;
        }
        Pcg32 dice = Story.DiceOf(figure);
        int attack = figure.Traits["skill_war"] + figure.Traits["bravery"] / 3 + dice.Range(0, 100);
        int defence = target.Traits["skill_war"] + target.Traits["bravery"] / 3 + dice.Range(0, 100) + 10;
        HistoryEvent? cause = figure.Goal?.Cause;
        int importance = IsRuler(target) ? 70 : 60;
        if (attack > defence)
        {
            figure.AvengedEvent = Story.Kill(target, "event.slain_in_duel", importance, [("slayer", figure)],
                causes: [cause], site: enemy.Capital);
            figure.Goal = null;
            Story.ShiftStanding(figure.Realm, enemy, -15, figure.AvengedEvent);
        }
        else
        {
            Story.Kill(figure, "event.slain_in_duel", importance - 5, [("slayer", target)], causes: [cause], site: enemy.Capital);
        }
    }
}
