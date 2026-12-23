using HistoryGen.Core.History;
using HistoryGen.Core.Random;

namespace HistoryGen.Core.Chronicles;

/// <summary>
/// Politics and war: friendships drift, alliances are sworn and broken, realms raid
/// each other and declare war over borders, claims, faith and old grudges. Battles
/// are fought from March to October. Rebels fight their own ruler.
/// </summary>
internal sealed class Warfare(Chronicle story) : Chapter(story)
{
    /// <summary>Peoples at least this aggressive raid and sack.</summary>
    private const int Warlike = 60;

    private const int MonthsToRecover = 120;

    /// <summary>A score this far from zero wins the war.</summary>
    private const int WinningScore = 30;

    /// <summary>A rebel with this score takes the throne, and one this far below zero is beaten.</summary>
    private const int RebelScore = 60;

    private const int LongestRebellion = 36;

    private readonly List<Conflict> _conflicts = [];

    /// <summary>In the order they were declared.</summary>
    public IEnumerable<OpenWar> OpenWars => _conflicts.OfType<OpenWar>();

    /// <summary>On opposite sides of a war, as leaders or as allies.</summary>
    public bool AreAtWar(Realm a, Realm b) => OpenWars.Any(w =>
        (w.Attacker.Realms.Contains(a) && w.Defender.Realms.Contains(b))
        || (w.Attacker.Realms.Contains(b) && w.Defender.Realms.Contains(a)));

    /// <summary>Leads one side of a war.</summary>
    public bool InWar(Realm realm) => OpenWars.Any(w => w.Involves(realm));

    public bool HasRebellion(Realm realm) => _conflicts.OfType<Rebellion>().Any(r => r.Involves(realm));

    // Politics.

    /// <summary>Every third month: relations, alliances, raids and declarations of war.</summary>
    public void PlayPolitics()
    {
        Realm[] realms = Story.LivingRealms;
        if (Story.Month == 1)
        {
            DriftRelations(realms);
        }
        foreach (Realm realm in realms)
        {
            SeekAllies(realm);
            RaidNeighbour(realm);
            ConsiderWar(realm);
        }
    }

    /// <summary>A greedy marshal on the losing side, whom the ruler does not hold as a friend, may go over to the enemy.</summary>
    public void TemptMarshals()
    {
        foreach (OpenWar war in OpenWars)
        {
            foreach ((Realm realm, Realm enemy, int sign) in (ReadOnlySpan<(Realm, Realm, int)>)
                [(war.Attacker.Leader, war.Defender.Leader, 1), (war.Defender.Leader, war.Attacker.Leader, -1)])
            {
                if (Offices.HolderOf(realm, Offices.Marshal) is not { } marshal
                    || war.Score * sign > -20 || marshal.Traits["greed"] < 65
                    || Bonds.FriendshipOf(realm.Ruler, marshal) >= 40
                    || !Story.DiceOf(marshal).ChancePermille(25))
                {
                    continue;
                }
                HistoryEvent treason = Tell("event.defected", 60, [("figure", marshal), ("from", realm), ("civ", enemy)],
                    causes: [war.LastEvent], site: enemy.Capital, collection: war.Collection);
                Story.Bonds.Strengthen(realm.Ruler, marshal, Bonds.Rival, 70, treason);
                Story.Ambitions.Flee(realm, marshal, enemy, treason, tell: false);
                marshal.Goal = null;
                war.Score -= sign * 15;
                if (enemy.Ruler.IsAlive)
                {
                    Story.Bonds.Strengthen(enemy.Ruler, marshal, Bonds.Friend, 25, treason);
                }
                return;
            }
        }
    }

    /// <summary>A month of every war and rebellion: perhaps a battle, and perhaps peace.</summary>
    public void Campaign()
    {
        foreach (Conflict conflict in _conflicts.ToArray())
        {
            if (!_conflicts.Contains(conflict))
            {
                continue; // it ended with another war this month
            }
            if (conflict is OpenWar war)
            {
                Wage(war);
            }
            else
            {
                PlayOut((Rebellion)conflict);
            }
        }
    }

    public void Rebel(Realm realm, Figure figure, Goal goal)
    {
        EventCollection collection = State.AddCollection("collection.civil_war", realm.Dice, realm, Year, Year);
        HistoryEvent uprising = Tell("event.rebellion", 75, [("figure", figure), ("ruler", realm.Ruler), ("civ", realm)],
            causes: [goal.PlotEvent], site: realm.Capital, collection: collection);
        figure.IsExiled = false;
        Story.Offices.Vacate(figure);
        Begin(new Rebellion(realm, figure, collection, Story.Tick, uprising));
    }

    /// <summary>At the end of the chronicle the wars that go on have no end year.</summary>
    public void LeaveWarsOpen()
    {
        foreach (Conflict conflict in _conflicts)
        {
            conflict.Collection.EndYear = null;
            conflict.Collection.OutcomeKey = "outcome.ongoing";
        }
    }

    private void Begin(Conflict conflict)
    {
        _conflicts.Add(conflict);
        Story.Conflicts++;
    }

    private void End(Conflict conflict, string outcome)
    {
        _conflicts.Remove(conflict);
        Story.Conflicts = Math.Max(0, Story.Conflicts - 1);
        conflict.Collection.EndYear = Year;
        conflict.Collection.OutcomeKey = outcome;
    }

    /// <summary>Once a year the feelings between two realms at peace move back to what is usual.</summary>
    private void DriftRelations(Realm[] realms)
    {
        for (int i = 0; i < realms.Length; i++)
        {
            for (int j = i + 1; j < realms.Length; j++)
            {
                if (!AreAtWar(realms[i], realms[j]) && Story.RelationOf(realms[i], realms[j]) is { } relation)
                {
                    relation.Standing += Math.Clamp(relation.Usual - relation.Standing, -4, 4);
                }
            }
        }
    }

    private void SeekAllies(Realm realm)
    {
        // Each pair once a turn: the older realm asks.
        foreach (Realm other in Story.LivingRealms.Where(o => o.Id > realm.Id))
        {
            int standing = Story.StandingOf(realm, other);
            if (realm.SwornAllies.Contains(other))
            {
                if (standing < 0 && realm.Dice.ChancePermille(150))
                {
                    BreakAlliance(realm, other);
                }
                continue;
            }
            if (standing < 35 || AreAtWar(realm, other))
            {
                continue;
            }
            int chance = ShareAnEnemy(realm, other) ? 40 : realm.Faith == other.Faith ? 12 : 4;
            if (realm.Dice.ChancePermille(chance))
            {
                SwearAlliance(realm, other);
            }
        }
    }

    public void SwearAlliance(Realm realm, Realm other, HistoryEvent? why = null)
    {
        realm.SwornAllies.Add(other);
        other.SwornAllies.Add(realm);
        Tell("event.alliance_sworn", 55, [("party_a", realm), ("party_b", other)], causes: [why], cell: realm.Capital.Cell);
        Story.ShiftStanding(realm, other, 10);
    }

    public void BreakAlliance(Realm realm, Realm other, HistoryEvent? why = null)
    {
        realm.SwornAllies.Remove(other);
        other.SwornAllies.Remove(realm);
        Tell("event.alliance_broken", 55, [("party_a", realm), ("party_b", other)], causes: [why], cell: realm.Capital.Cell);
        Story.ShiftStanding(realm, other, -20);
    }

    private bool ShareAnEnemy(Realm a, Realm b) =>
        a.Grudges.Keys.Any(b.Grudges.ContainsKey)
        || OpenWars.Any(w =>
            (w.Defender.Realms.Contains(a) && w.Defender.Realms.Contains(b))
            || (w.Attacker.Realms.Contains(a) && w.Attacker.Realms.Contains(b)));

    /// <summary>Warlike peoples raid neighbours they dislike without a full war.</summary>
    private void RaidNeighbour(Realm realm)
    {
        if (realm.Race.Aggression < Warlike || InWar(realm))
        {
            return;
        }
        Pcg32 dice = realm.Dice;
        foreach (Realm other in Story.LivingRealms)
        {
            if (other == realm || AreAtWar(realm, other) || realm.SwornAllies.Contains(other)
                || Story.StandingOf(realm, other) >= -5 || !Story.AreNeighbours(realm, other)
                || !Story.Stirs(realm, dice, 6 + realm.Race.Aggression / 10)
                || Chronicle.Nearest(Story.SitesOf(other), realm.Capital) is not { IsCapital: false } target)
            {
                continue;
            }
            int loot = Math.Min(target.Wealth, dice.Range(5, 20));
            target.Wealth -= loot;
            Economy.Plunder(realm, loot * target.TotalPopulation / 40);
            int dead = Math.Max(1, target.TotalPopulation * dice.Range(1, 5) / 100);
            Chronicle.AddPeople(target, -dead);
            Tell("event.raid", 45, [("attacker", realm), ("defender", other), ("site", target)], [("deaths", dead)], site: target);
            Story.ShiftStanding(realm, other, -8);
            other.Grudges[realm] = "cause.plunder";
            return;
        }
    }

    /// <summary>A realm weighs every other: how much it wants a war with it, and why.</summary>
    private void ConsiderWar(Realm realm)
    {
        if (realm.Weariness > 0 || InWar(realm) || HasRebellion(realm))
        {
            return;
        }
        Pcg32 dice = realm.Dice;
        int army = Story.ArmyOf(realm);
        (Realm Enemy, int Will, string Cause, Site? Prize)? best = null;
        foreach (Realm other in Story.LivingRealms)
        {
            if (other == realm || AreAtWar(realm, other) || realm.SwornAllies.Contains(other) || InWar(other))
            {
                continue;
            }
            bool isNear = Story.AreNeighbours(realm, other);
            int will = -Story.StandingOf(realm, other) + realm.Race.Aggression / 2 + (isNear ? 15 : 0);
            string cause = "cause.border";
            Site? prize = null;
            foreach (Site claim in realm.Claims.Where(s => s.Owner == other))
            {
                will += 35;
                cause = "cause.claim";
                prize = claim;
            }
            bool hasGrudge = realm.Grudges.TryGetValue(other, out string? grudge);
            if (hasGrudge)
            {
                will += 25;
                cause = grudge!;
            }
            if (isNear && prize is null && !hasGrudge && Story.Economy.Coveted(realm, other) is { } source)
            {
                will += 30;
                cause = "cause.resource";
                prize = source;
            }
            if (prize is null && Story.Faith.HolyPlaceHeldBy(realm, other) is { } shrine)
            {
                will += 20 + Religion.ZealOf(realm) / 2;
                cause = "cause.holy_site";
                prize = shrine;
            }
            if (!isNear && prize is null && !hasGrudge)
            {
                continue;
            }
            will -= realm.YearsBroke > 0 ? 40 : 0;
            if (realm.Faith != other.Faith && cause == "cause.border" && dice.ChancePermille(300))
            {
                cause = "cause.faith";
            }
            int enemies = Story.ArmyOf(other) + other.SwornAllies.Where(IsLive).Sum(a => Story.ArmyOf(a) / 2);
            will += Math.Clamp((army - enemies) * 30 / Math.Max(enemies, 1), -40, 25);
            will += realm.Ruler.Traits["ambition"] / 5 - 10;
            if (will > (best?.Will ?? 0))
            {
                best = (other, will, cause, prize);
            }
        }
        if (best is not var (enemy, bestWill, bestCause, bestPrize))
        {
            return;
        }
        if (bestCause == "cause.border" && realm.Race.Aggression >= Warlike && dice.ChancePermille(400))
        {
            bestCause = "cause.plunder";
        }
        if (Story.Stirs(realm, dice, (bestWill - 60) / 4))
        {
            Declare(realm, enemy, bestCause, bestPrize);
        }
    }

    // Wars.

    /// <param name="why">What drove them to it, if not only their own will.</param>
    public void Declare(Realm attacker, Realm defender, string cause, Site? prize, HistoryEvent? why = null)
    {
        EventCollection collection = State.AddCollection("collection.war", attacker.Dice, attacker, Year, Year);
        HistoryEvent declaration = Tell("event.war_declared", 70, [("attacker", attacker), ("defender", defender)],
            [("cause_key", cause)], [why], cell: defender.Capital.Cell, collection: collection);
        var war = new OpenWar(new Side(attacker), new Side(defender), collection, Story.Tick, declaration, prize);
        Begin(war);
        Story.SetStanding(attacker, defender, Math.Min(-60, Story.StandingOf(attacker, defender)));
        CallAllies(war, war.Defender, 550);
        CallAllies(war, war.Attacker, 300);
        Story.Offices.MarshalFor(attacker, declaration);
        Story.Offices.MarshalFor(defender, declaration);
    }

    private void CallAllies(OpenWar war, Side side, int permille)
    {
        foreach (Realm ally in side.Leader.SwornAllies.OrderBy(a => a.Id))
        {
            if (!IsLive(ally) || InWar(ally) || war.Attacker.Realms.Contains(ally) || war.Defender.Realms.Contains(ally)
                || !war.Attacker.Leader.Dice.ChancePermille(permille))
            {
                continue;
            }
            side.Realms.Add(ally);
            Tell("event.war_joined", 50, [("ally", ally), ("side", side.Leader)], causes: [war.Declaration],
                cell: ally.Capital.Cell, collection: war.Collection);
        }
    }

    private void Wage(OpenWar war)
    {
        Realm attacker = war.Attacker.Leader;
        Realm defender = war.Defender.Leader;
        Pcg32 dice = attacker.Dice;
        if (Story.Month is >= 3 and <= 10 && dice.ChancePermille(250))
        {
            Fight(war, dice);
            if (!_conflicts.Contains(war))
            {
                return;
            }
        }
        int months = Story.Tick - war.Start;
        int chance = 0;
        if (Math.Abs(war.Score) >= 70)
        {
            chance = 160;
        }
        else if (months >= 60)
        {
            chance = 90;
        }
        else if (months >= 24 && war.Battles >= 2)
        {
            chance = 30;
        }
        // An empty treasury cannot pay for another season.
        chance += attacker.YearsBroke > 0 || defender.YearsBroke > 0 ? 60 : 0;
        if (months >= 6 && dice.ChancePermille(chance))
        {
            MakePeace(war);
        }
    }

    private void Fight(OpenWar war, Pcg32 dice)
    {
        // The winning side is the one that marches, most of the time.
        bool attackerMarches = dice.ChancePermille(war.Score >= 0 ? 650 : 350);
        (Side marching, Side holding) = attackerMarches ? (war.Attacker, war.Defender) : (war.Defender, war.Attacker);
        Realm offense = marching.Leader;
        Realm defense = holding.Leader;
        Site? target = attackerMarches && war.Prize is not null && war.Prize.Owner == defense && dice.ChancePermille(600)
            ? war.Prize
            : Chronicle.Nearest(Story.SitesOf(defense), offense.Capital);
        if (target is null)
        {
            return;
        }

        int strength = StrengthOf(marching, dice) + CommandOf(offense, war);
        int resistance = StrengthOf(holding, dice) + CommandOf(defense, war) + 15;
        strength = strength * (100 + Chronicle.BonusOf(offense, "attack")) / 100;
        resistance = resistance * (100 + Chronicle.BonusOf(defense, "defense")) / 100;
        int aid = Story.Faith.AidInBattle(offense, strength, resistance, target, dice);
        strength += aid;
        if (aid == 0)
        {
            resistance += Story.Faith.AidInBattle(defense, resistance, strength, target, dice);
        }
        int duel = LetChampionsFight(offense, defense, war.LastEvent, dice);
        strength += Math.Max(duel, 0);
        resistance -= Math.Min(duel, 0);

        bool won = strength > resistance;
        (Realm victor, Realm loser) = won ? (offense, defense) : (defense, offense);
        int casualties = dice.Range(30, 400) * (3 + State.Definitions.SiteType(target.Type).Rank) / 3;
        HistoryEvent battle = Tell("event.battle", 50, [("victor", victor), ("loser", loser), ("site", target)],
            [("casualties", casualties)], [war.LastEvent], target, collection: war.Collection);
        war.LastEvent = battle;
        war.Battles++;
        Story.Wild.OnBattle(target, casualties, battle);
        Remember(victor, loser, battle, target, dice);
        // Most of the fallen are soldiers from all over the realm, but the place itself suffers too.
        Chronicle.AddPeople(target, -casualties / (won ? 12 : 6));
        int swing = dice.Range(18, 32);
        bool attackerWon = victor == war.Attacker.Leader;
        war.Score += attackerWon ? swing : -swing;

        MournCommanders(loser, victor, battle, target, dice);
        if (won && target.Owner == loser && (attackerWon ? war.Score : -war.Score) >= 35 && dice.ChancePermille(450))
        {
            Take(war, victor, loser, target, battle, dice);
        }
    }

    private int StrengthOf(Side side, Pcg32 dice)
    {
        int strength = 0;
        foreach (Realm realm in side.Realms.Where(IsLive))
        {
            int army = Story.ArmyOf(realm) * (100 + Chronicle.BonusOf(realm, "war")) / 100;
            strength += realm == side.Leader ? army + Story.Economy.WarChestOf(realm) : army / 2;
        }
        return strength + dice.Range(0, Math.Max(30, strength / 2));
    }

    /// <summary>What the marshal adds. A realm at war names a new one if it has none.</summary>
    private int CommandOf(Realm realm, OpenWar war) =>
        (Story.Offices.MarshalFor(realm, war.Declaration)?.Traits["skill_war"] ?? 0) / 2;

    /// <summary>Before a battle the two champions may fight each other.</summary>
    /// <returns>What it is worth to the first realm. Below zero, its champion lost.</returns>
    private int LetChampionsFight(Realm a, Realm b, HistoryEvent cause, Pcg32 dice)
    {
        if (Offices.HolderOf(a, Offices.Champion) is not { IsBusy: false } first
            || Offices.HolderOf(b, Offices.Champion) is not { IsBusy: false } second
            || !dice.ChancePermille(300))
        {
            return 0;
        }
        int firstRoll = first.Traits["skill_war"] + first.Traits["bravery"] / 2 + dice.Range(0, 100);
        int secondRoll = second.Traits["skill_war"] + second.Traits["bravery"] / 2 + dice.Range(0, 100);
        bool firstWon = firstRoll > secondRoll;
        (Figure winner, Figure loser) = firstWon ? (first, second) : (second, first);
        winner.Renown += 20;
        if (dice.ChancePermille(450))
        {
            Story.Kill(loser, "event.slain_in_duel", 50, [("slayer", winner)], [("variant", "champions")], [cause]);
        }
        else
        {
            HistoryEvent duel = Tell("event.duel_fought", 35, [("figure", winner), ("loser", loser)],
                [("variant", "champions")], [cause]);
            Story.Bonds.Strengthen(loser, winner, Bonds.Rival, 30, duel);
        }
        return firstWon ? 40 : -40;
    }

    /// <summary>The beaten marshal resents the other one. Those who look for glory may find it, or fall.</summary>
    private void Remember(Realm victor, Realm loser, HistoryEvent battle, Site site, Pcg32 dice)
    {
        Figure? winner = Offices.HolderOf(victor, Offices.Marshal);
        Figure? beaten = Offices.HolderOf(loser, Offices.Marshal);
        if (winner is not null)
        {
            winner.Renown += 5;
            if (beaten is not null)
            {
                Story.Bonds.Strengthen(beaten, winner, Bonds.Rival, 15, battle);
            }
        }
        foreach (Realm realm in (Realm[])[victor, loser])
        {
            Figure? seeker = Array.Find(Story.Offices.MembersOf(realm),
                f => f is { IsBusy: false, Goal.Key: "goal.glory" } && dice.ChancePermille(250));
            if (seeker is null)
            {
                continue;
            }
            if (realm == victor)
            {
                HistoryEvent deed = Tell("event.deed_in_battle", 35, [("figure", seeker), ("civ", realm)], causes: [battle], site: site);
                seeker.Renown += 20;
                Story.Bonds.Strengthen(realm.Ruler, seeker, Bonds.Friend, 20, deed);
                if (winner is not null)
                {
                    Story.Bonds.Strengthen(winner, seeker, Bonds.Friend, 15, deed);
                }
                if (seeker.Renown >= 30)
                {
                    seeker.Goal = null;
                }
            }
            else if (dice.ChancePermille(400))
            {
                FallInBattle(seeker, 40, victor, battle, site);
            }
        }
    }

    /// <summary>The beaten commander may fall, and so may a ruler who leads the army in person.</summary>
    private void MournCommanders(Realm loser, Realm victor, HistoryEvent battle, Site site, Pcg32 dice)
    {
        if (loser.General is { IsAlive: true } general && dice.ChancePermille(150))
        {
            FallInBattle(general, 50, victor, battle, site);
        }
        Figure ruler = loser.Ruler;
        bool leads = loser.Race.Succession == "succession.strongest" || ruler.Traits["skill_war"] >= 70;
        if (ruler.IsAlive && leads && Story.IsAdult(ruler) && dice.ChancePermille(70))
        {
            HistoryEvent death = FallInBattle(ruler, 75, victor, battle, site);
            Story.Court.SwearVengeance(ruler, victor, death);
        }
    }

    private HistoryEvent FallInBattle(Figure figure, int importance, Realm enemy, HistoryEvent battle, Site site) =>
        Story.Kill(figure, "event.died_in_battle", importance, [("site", site), ("enemy", enemy)], causes: [battle], site: site);

    // Conquest.

    /// <summary>The victor sacks a small place, or takes it.</summary>
    private void Take(OpenWar war, Realm victor, Realm loser, Site site, HistoryEvent battle, Pcg32 dice)
    {
        Site[] others = [.. Story.SitesOf(loser).Where(s => s != site)];
        Site? refuge = Chronicle.Nearest(others, site);
        if (State.Definitions.SiteType(site.Type).Rank <= 2 && !site.IsCapital && victor.Race.Aggression >= Warlike
            && dice.ChancePermille(350))
        {
            HistoryEvent sack = Tell("event.site_sacked", 55, [("site", site), ("attacker", victor)],
                causes: [battle], site: site, collection: war.Collection);
            Story.Relics.Loot(site, victor, sack);
            Story.Faith.OnSacked(site, victor, sack);
            Economy.Plunder(victor, site.TotalPopulation * (site.Wealth + 20) / 200);
            Story.Towns.Flee(site, refuge, sack, site.TotalPopulation / 2);
            Chronicle.Ruin(site, Year, sack);
            return;
        }
        HistoryEvent capture = Tell("event.site_captured", 65, [("civ", victor), ("loser", loser), ("site", site)],
            causes: [battle], site: site, collection: war.Collection);
        Story.Towns.Flee(site, refuge, capture, site.TotalPopulation / 4);
        Story.Transfer(site, victor, capture);
        Story.Tech.OnSiteTaken(victor, loser, capture);
        Story.Faith.OnCaptured(site, victor, capture);
        site.State = "state.declining";
        site.CapturedFrom = loser;
        war.Captured.Add(site);
        Story.Relics.Loot(site, victor, capture);
        if (site != loser.Capital)
        {
            return;
        }
        if (Chronicle.Largest(others) is not { } seat)
        {
            Conquer(loser, victor, capture, war.Collection);
            return;
        }
        loser.Capital = seat;
        site.IsCapital = false;
        seat.IsCapital = true;
        Tell("event.capital_moved", 55, [("civ", loser), ("site", seat)], causes: [capture], site: seat);
    }

    /// <summary>A realm that lost its last seat is no more. Everything it had goes to the victor.</summary>
    private void Conquer(Realm loser, Realm victor, HistoryEvent cause, EventCollection collection)
    {
        HistoryEvent conquest = Tell("event.civ_conquered", 85, [("civ", loser), ("conqueror", victor)],
            causes: [cause], site: loser.Capital, collection: collection);
        Dissolve(loser, conquest);
        foreach (Site site in Story.SitesOf(loser))
        {
            HistoryEvent capture = Tell("event.site_captured", 35, [("civ", victor), ("loser", loser), ("site", site)],
                causes: [conquest], site: site, collection: collection);
            site.Owner = victor;
            site.ChangedYear = Year;
            site.ChangeEvent = capture;
            site.IsCapital = false;
        }
        loser.Capital.IsCapital = false;
        Story.GiveAllLand(loser, victor);
        Figure ruler = loser.Ruler;
        if (ruler.IsAlive)
        {
            Story.Court.LeaveThrone(loser, ruler);
            if (victor.Race.Aggression >= 50 && victor.Dice.ChancePermille(500))
            {
                Story.Kill(ruler, "event.executed", 70, [("civ", victor)], [("cause_key", "cause.conquest")], [conquest], loser.Capital);
            }
            else
            {
                Story.Court.Exile(loser, ruler, conquest);
            }
        }
        foreach (Figure figure in Story.Living.Where(f => f.IsAlive && f.Realm == loser))
        {
            figure.Realm = figure.House is null ? victor : null;
        }
    }

    private void Dissolve(Realm realm, HistoryEvent end)
    {
        realm.IsFallen = true;
        realm.Fell = Year;
        realm.EndedEvent = end;
        realm.House.EndedYear = Year;
        State.LivingRealms.Remove(realm);
        State.FallenRealms.Add(realm);
        foreach (Conflict conflict in _conflicts.Where(c => c.Involves(realm)).ToArray())
        {
            End(conflict, "outcome.conquest");
        }
        foreach (Realm other in State.LivingRealms)
        {
            other.SwornAllies.Remove(realm);
            other.Grudges.Remove(realm);
        }
    }

    private void MakePeace(OpenWar war)
    {
        Realm attacker = war.Attacker.Leader;
        Realm defender = war.Defender.Leader;
        (string outcome, Realm? winner, Realm? loser) = war.Score switch
        {
            >= WinningScore => ("outcome.attacker_won", attacker, defender),
            <= -WinningScore => ("outcome.defender_won", defender, attacker),
            _ => ("outcome.stalemate", (Realm?)null, (Realm?)null),
        };
        HistoryEvent treaty = Tell("event.peace_treaty", 60, [("party_a", attacker), ("party_b", defender)],
            [("outcome_key", outcome)], [war.LastEvent], cell: attacker.Capital.Cell, collection: war.Collection);
        if (winner == attacker && war.Prize is { } prize && prize.Owner == defender)
        {
            HistoryEvent cession = Tell("event.site_ceded", 60, [("civ", attacker), ("loser", defender), ("site", prize)],
                causes: [treaty], site: prize);
            Story.Transfer(prize, attacker, cession);
            prize.CapturedFrom = defender;
        }
        End(war, outcome);
        Story.SetStanding(attacker, defender, winner is null ? -30 : -45);
        attacker.Weariness = defender.Weariness = MonthsToRecover;
        attacker.Grudges.Remove(defender);
        defender.Grudges.Remove(attacker);
        if (winner is null || loser is null)
        {
            return;
        }
        if (war.Captured.Exists(s => s.Owner == winner && s.CapturedFrom == loser))
        {
            loser.Grudges[winner] = "cause.revenge";
        }
        // A ruler who swore vengeance counts the debt as paid.
        Figure ruler = winner.Ruler;
        if (ruler is { IsAlive: true, Goal: { Key: "goal.avenge" } goal } && goal.Target == loser && ruler.Realm == winner)
        {
            ruler.AvengedEvent = treaty;
            ruler.Goal = null;
        }
    }

    // Rebellions.

    private void PlayOut(Rebellion rebellion)
    {
        Realm realm = rebellion.Realm;
        Figure rebel = rebellion.Rebel;
        Pcg32 dice = realm.Dice;
        if (!rebel.IsAlive)
        {
            Crush(rebellion, 60, rebel.DeathEvent);
            return;
        }
        if (dice.ChancePermille(300) && !FightRebels(rebellion, dice))
        {
            return;
        }
        if (rebellion.Score >= RebelScore)
        {
            Overthrow(rebellion, dice);
        }
        else if (rebellion.Score <= -RebelScore || Story.Tick - rebellion.Start >= LongestRebellion)
        {
            HistoryEvent defeat = Crush(rebellion, 65, null);
            if (dice.ChancePermille(450))
            {
                Story.Kill(rebel, "event.executed", 65, [("civ", realm)], [("cause_key", "cause.treason")], [defeat], realm.Capital);
            }
            else
            {
                Story.Court.Exile(realm, rebel, defeat);
                rebel.Goal?.Plot = 0;
            }
        }
    }

    /// <returns>False if the rebel fell.</returns>
    private bool FightRebels(Rebellion rebellion, Pcg32 dice)
    {
        Realm realm = rebellion.Realm;
        Figure rebel = rebellion.Rebel;
        Site[] sites = Story.SitesOf(realm);
        Site site = sites.Length > 0 ? dice.Pick(sites) : realm.Capital;
        int strength = rebel.Traits["skill_war"] + rebel.Traits["ambition"] / 3 + dice.Range(0, 120);
        int resistance = realm.Ruler.Traits["skill_rule"] / 2 + realm.Race.Cohesion / 2 + dice.Range(0, 120);
        int casualties = dice.Range(20, 300);
        bool won = strength > resistance;
        HistoryEvent battle = Tell(won ? "event.rebel_victory" : "event.rebel_defeat", 50,
            [("figure", rebel), ("civ", realm), ("site", site)], [("casualties", casualties)],
            [rebellion.LastEvent], site, collection: rebellion.Collection);
        Chronicle.AddPeople(site, -casualties / 3);
        rebellion.LastEvent = battle;
        rebellion.Battles++;
        rebellion.Score += won ? 30 : -30;
        if (!won && dice.ChancePermille(150))
        {
            FallInBattle(rebel, 65, realm, battle, site);
            return false;
        }
        return true;
    }

    private HistoryEvent Crush(Rebellion rebellion, int importance, HistoryEvent? rebelDeath)
    {
        HistoryEvent defeat = Tell("event.rebellion_crushed", importance, [("figure", rebellion.Rebel), ("civ", rebellion.Realm)],
            causes: [rebellion.LastEvent, rebelDeath], site: rebellion.Realm.Capital, collection: rebellion.Collection);
        End(rebellion, "outcome.rebels_lost");
        return defeat;
    }

    /// <summary>The rebel takes the throne. The old ruler dies, or goes into exile and wants it back.</summary>
    private void Overthrow(Rebellion rebellion, Pcg32 dice)
    {
        Realm realm = rebellion.Realm;
        Figure rebel = rebellion.Rebel;
        Figure ruler = realm.Ruler;
        Story.Court.LeaveThrone(realm, ruler);
        if (dice.ChancePermille(500))
        {
            realm.Usurper = rebel;
            Story.Kill(ruler, "event.usurpation", 75, [("usurper", rebel), ("civ", realm)],
                causes: [rebellion.LastEvent], site: realm.Capital);
        }
        else
        {
            HistoryEvent deposition = Tell("event.deposed", 75, [("figure", ruler), ("usurper", rebel), ("civ", realm)],
                causes: [rebellion.LastEvent], site: realm.Capital, collection: rebellion.Collection);
            ruler.IsExiled = true;
            Story.Court.Seize(realm, rebel, deposition);
            if (ruler.Goal is null && Story.IsAdult(ruler))
            {
                Story.SetGoal(ruler, new Goal("goal.rule", realm) { Cause = deposition });
            }
        }
        End(rebellion, "outcome.rebels_won");
    }
}
