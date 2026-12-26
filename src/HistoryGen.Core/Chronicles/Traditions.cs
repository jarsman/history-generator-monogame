using HistoryGen.Core.Definitions;
using HistoryGen.Core.History;
using HistoryGen.Core.Random;

namespace HistoryGen.Core.Chronicles;

/// <summary>
/// What becomes of people because of their customs: a law is broken and the ruler has to judge, a family
/// with two peoples in it cannot agree on a grave, a conqueror forbids the rites of a town, and at a
/// feast people make friends, enemies, or peace.
/// </summary>
internal sealed class Traditions(Chronicle story) : Chapter(story)
{
    /// <summary>A friend this close, or anyone of the ruling house, may be let off.</summary>
    private const int CloseFriend = 25;

    /// <summary>A rivalry as strong as this is a reason to do harm.</summary>
    private const int OldGrudge = 20;

    /// <summary>The cruelty from which a ruler kills who defies them.</summary>
    private const int Merciless = 50;

    /// <summary>Years for which people remember a famine or a disgrace when they come to a law.</summary>
    private const int LongMemory = 12;

    /// <summary>Years after a famine in which laws are broken twice as often.</summary>
    private const int LeanYears = 8;

    /// <summary>What breaking a law can be about, other than food: these are not.</summary>
    private static readonly HashSet<string> NotAboutFood = ["custom.law_castaway", "custom.law_debt", "custom.law_guest", "custom.law_axe"];

    /// <summary>These leave a body, and someone who wants to bury it.</summary>
    private static readonly HashSet<string> LeavesABody =
    [
        "event.figure_died", "event.murdered", "event.usurpation", "event.died_in_battle",
        "event.slain_in_duel", "event.guest_slain", "event.executed",
    ];

    private TraditionOdds Odds => Rules.Livelihoods.Traditions;

    public void EndYear()
    {
        foreach (Realm realm in Story.LivingRealms)
        {
            if (realm.Customs is not { } customs || !realm.Ruler.IsAlive)
            {
                continue;
            }
            if (realm.Dice.ChancePermille(Odds.FeastPermille))
            {
                Celebrate(realm, customs.Feast);
            }
            if (realm.Dice.ChancePermille(Odds.CrimePermille * (realm.HungryYear > Year - LeanYears ? 2 : 1)))
            {
                BreakLaw(realm, customs.Law);
            }
            WatchTheConquered(realm, customs);
        }
    }

    // The law.

    private void BreakLaw(Realm realm, Law law)
    {
        Pcg32 dice = realm.Dice;
        Figure[] people = [.. Story.Offices.MembersOf(realm).Append(realm.Ruler).Where(f => f.IsAlive && !f.IsBusy && Story.IsAdult(f))];
        if (people.Length < 2)
        {
            return;
        }
        bool costsAHand = law.Punishment == Punishment.Hand;
        Figure culprit = people.MaxBy(f => (costsAHand && f.IsHandless ? -1000 : 0) + f.Traits["greed"] + f.Traits["cruelty"] - f.Traits["piety"] / 2 + (!NotAboutFood.Contains(law.Key) && StarvedChildOf(f) is not null ? 60 : 0) + dice.Range(0, 80))!;
        HistoryEvent crime;
        Figure victim;
        if (law.IsAboutGuests)
        {
            Realm[] hosts = [.. Story.LivingRealms.Where(o => o != realm && !Story.War.AreAtWar(realm, o))];
            Figure[] guests = [.. hosts.SelectMany(Story.Offices.MembersOf).Where(f => !f.IsBusy)];
            if (guests.Length == 0)
            {
                return;
            }
            victim = dice.Pick(guests);
            Realm home = victim.Realm!;
            (string why, HistoryEvent? past) = ReasonOf(realm, law, culprit, victim);
            crime = Story.Kill(victim, "event.guest_slain", 60, [("slayer", culprit), ("civ", realm), ("from", home)],
                [("custom_key", law.Key), ("why_key", why)], [past], realm.Capital);
            Story.ShiftStanding(realm, home, -30, crime);
            home.Grudges[realm] = new Grudge("cause.slain_guest", crime);
        }
        else
        {
            Figure[] others = [.. people.Where(f => f != culprit)];
            victim = others.FirstOrDefault(f => Bonds.RivalryOf(f, culprit) >= OldGrudge) ?? dice.Pick(others);
            (string why, HistoryEvent? past) = ReasonOf(realm, law, culprit, victim);
            Figure? grave = law.Key == "custom.law_boundary" && realm.Customs?.Burial == "custom.burial_field" ? GraveBetween(culprit, victim) : null;
            if (grave is not null)
            {
                (why, past) = ("why.grave", grave.DeathEvent);
            }
            crime = Tell("event.law_broken", 45,
                grave is null ? [("figure", culprit), ("victim", victim), ("civ", realm)] : [("figure", culprit), ("victim", victim), ("civ", realm), ("grave", grave)],
                [("variant", law.Key["custom.law_".Length..]), ("custom_key", law.Key), ("why_key", why)], [past], realm.Capital);
            Story.Bonds.Strengthen(victim, culprit, Bonds.Rival, 50, crime);
        }
        if (culprit != realm.Ruler && culprit != realm.Regent)
        {
            Judge(realm, law, culprit, victim, crime);
        }
        else if (victim.IsAlive)
        {
            TurnAgainst(realm, victim, crime); // there is no judge above the one who rules
        }
    }

    /// <summary>Why someone breaks a law: what life did to them comes before what they are like.</summary>
    private (string Key, HistoryEvent? Past) ReasonOf(Realm realm, Law law, Figure culprit, Figure victim)
    {
        bool isAboutFood = !NotAboutFood.Contains(law.Key);
        if (isAboutFood && StarvedChildOf(culprit) is { } child)
        {
            return ("why.starved_child", child.DeathEvent);
        }
        if (law.IsAboutGuests && realm.Grudges.GetValueOrDefault(victim.Realm!) is { } grudge)
        {
            return ("why.grudge", grudge.Why);
        }
        if (Bonds.RivalryOf(culprit, victim) >= OldGrudge)
        {
            return ("why.enemy", Story.Bonds.CauseOfRivalry(culprit, victim));
        }
        if (isAboutFood && realm.HungryYear > Year - LongMemory && realm.Famine is { } famine)
        {
            return ("why.hunger", famine);
        }
        if (culprit == realm.Ruler && realm.YearsBroke > 0 && !law.IsAboutGuests)
        {
            return ("why.empty_treasury", null);
        }
        if (culprit.DisgracedYear > Year - LongMemory)
        {
            return ("why.disgrace", null);
        }
        Dictionary<string, int> traits = culprit.Traits;
        return (traits["greed"] >= 65 && !law.IsAboutGuests ? "why.greed" : traits["cruelty"] >= 65 ? "why.cruelty"
            : traits["piety"] <= 35 ? "why.scorn" : "why.unknown", null);
    }

    /// <summary>
    /// Whom someone lost to marriage and buried in a field that is now their family's. Where the dead guard
    /// the border of their field, the stone then stands between the two.
    /// </summary>
    private Figure? GraveBetween(Figure mourner, Figure owner) => State.Links
        .Where(l => l.Figure == mourner && l.Type == "link.spouse" && l.Other is { DeathEvent: not null, House: not null } && l.Other.House == owner.House)
        .Select(l => l.Other).FirstOrDefault();

    private Figure? StarvedChildOf(Figure figure) => figure.Children == 0 ? null
        : State.Links.Where(l => l.Figure == figure && l.Type == "link.child" && l.Other.DeathEvent is { Type: "event.starved" }).Select(l => l.Other).FirstOrDefault();

    private void Judge(Realm realm, Law law, Figure culprit, Figure victim, HistoryEvent crime)
    {
        Figure ruler = Regents.VoiceOf(realm);
        bool isWrongedRuler = victim == ruler;
        bool isDear = Bonds.FriendshipOf(ruler, culprit) >= CloseFriend || (culprit.House is not null && culprit.House == ruler.House);
        if (realm.Dice.ChancePermille(isDear ? Odds.FavourPermille : Odds.MercyPermille))
        {
            HistoryEvent pardon = Tell("event.law_pardoned", 45, [("ruler", ruler), ("figure", culprit), ("victim", victim), ("civ", realm)],
                [("variant", isWrongedRuler ? "forgiven" : victim.IsAlive ? "wronged" : "slain")], [crime], realm.Capital);
            Story.Bonds.Strengthen(ruler, culprit, Bonds.Friend, 25, pardon);
            if (victim.IsAlive && !isWrongedRuler)
            {
                Story.Bonds.Strengthen(victim, ruler, Bonds.Rival, 45, pardon);
                TurnAgainst(realm, victim, pardon);
            }
            return;
        }
        switch (law.Punishment)
        {
            case Punishment.Death:
                Story.Kill(culprit, "event.executed", 50, [("civ", realm)], [("cause_key", "cause.broken_law")], [crime], realm.Capital);
                return;
            case Punishment.Exile:
                Story.Court.Exile(realm, culprit, crime);
                break;
            default:
                Tell("event.law_enforced", 40, [("figure", culprit), ("ruler", ruler), ("civ", realm)],
                    [("variant", law.Punishment != Punishment.Hand ? "labour" : culprit.LostHands == 0 ? "hand" : "last_hand")], [crime], realm.Capital);
                Story.Offices.Vacate(culprit);
                culprit.DisgracedYear = Year;
                if (law.Punishment == Punishment.Hand)
                {
                    culprit.LostHands++;
                    culprit.Traits["skill_war"] /= 2;
                    culprit.Traits["skill_craft"] /= 2;
                }
                break;
        }
        Story.Bonds.Strengthen(culprit, ruler, Bonds.Rival, 40, crime);
    }

    /// <summary>Who finds no justice at court may look for it on the throne.</summary>
    private void TurnAgainst(Realm realm, Figure victim, HistoryEvent why)
    {
        if (victim.Goal is not { Key: "goal.rule" or "goal.avenge" } && victim.Traits["ambition"] + victim.Traits["bravery"] >= 110 && victim.Realm == realm)
        {
            Story.SetGoal(victim, new Goal("goal.rule", realm) { Cause = why });
        }
    }

    // The dead.

    /// <summary>
    /// Whoever mourns the dead may want another grave than the realm does, because one of the two came from
    /// another people. Call it while the bonds of the dead still hold.
    /// </summary>
    public void OnDeath(Figure dead, HistoryEvent death)
    {
        if (!LeavesABody.Contains(death.Type) || dead.Realm is not { Customs: { } here } realm || !IsLive(realm))
        {
            return;
        }
        Figure? mourner = new[] { dead.Spouse }
            .Concat(State.Links.Where(l => l.Figure == dead && l.Type == "link.child").Select(l => l.Other).OrderBy(c => c.Id))
            .Append(Bonds.BestFriendOf(dead))
            .FirstOrDefault(f => f is { IsAlive: true, IsAtHome: true } && f.Realm == realm && Story.IsAdult(f));
        if (mourner is null)
        {
            return;
        }
        Customs? rite = new[] { mourner.Customs, dead.Customs }.FirstOrDefault(c => c is not null && c.Burial != here.Burial);
        if (rite is null || !Story.DiceOf(dead).ChancePermille(Odds.GravePermille))
        {
            return;
        }
        Figure? keeper = Story.Living.Where(f => f.IsAlive && f != mourner && f != dead
                && (f == realm.Ruler || (f.House is not null && f.House == dead.House)) && f.Realm == realm && f.IsAtHome && Story.IsAdult(f))
            .OrderBy(f => f == realm.Ruler).ThenBy(f => f.Id).FirstOrDefault();
        if (keeper is null)
        {
            return;
        }
        bool isStolen = mourner.Traits["bravery"] + Story.DiceOf(dead).Range(0, 50) >= 75;
        HistoryEvent quarrel = Tell("event.burial_quarrel", 45,
            [("figure", mourner), ("other", keeper), ("dead", dead), ("civ", realm)],
            [("variant", isStolen ? "stolen" : "forbidden"), ("custom_key", rite.Burial)], [death], realm.Capital);
        Story.Bonds.Strengthen(mourner, keeper, Bonds.Rival, isStolen ? 45 : 60, quarrel);
    }

    /// <summary>A hard ruler forbids the rites of a town that another people built, and someone there keeps them all the same.</summary>
    private void WatchTheConquered(Realm realm, Customs customs)
    {
        Figure ruler = Regents.VoiceOf(realm);
        foreach (Site town in Story.SitesOf(realm))
        {
            if (town.Kin is not { Customs: { } old } kin || kin == realm || old.Burial == customs.Burial || !ruler.IsAlive)
            {
                continue;
            }
            if (town.RiteBan is null)
            {
                if (ruler.Traits["cruelty"] + ruler.Traits["piety"] >= 90 && realm.Dice.ChancePermille(Odds.BanPermille))
                {
                    town.RiteBan = Tell("event.rite_banned", 45, [("figure", ruler), ("civ", realm), ("old_civ", kin), ("site", town)],
                        [("custom_key", old.Burial)], [town.ChangeEvent, kin.EndedEvent], town);
                }
            }
            else if (!town.HasDefied && realm.Dice.ChancePermille(Odds.DefyPermille))
            {
                Defy(realm, ruler, town, kin, old);
            }
        }
    }

    private void Defy(Realm realm, Figure ruler, Site town, Realm kin, Customs old)
    {
        town.HasDefied = true;
        Race race = Story.State.Definitions.FindRace(town.RaceKey) ?? realm.Race;
        Figure figure = Story.AddPerson(realm, realm.Dice.Range(race.MaturityAge + 5, race.MaturityAge + 30), town, race: race);
        figure.Customs = old;
        figure.Traits["piety"] = Math.Max(figure.Traits["piety"], 75);
        figure.Traits["bravery"] = Math.Max(figure.Traits["bravery"], 60);
        HistoryEvent defiance = Tell("event.rite_defied", 50, [("figure", figure), ("ruler", ruler), ("civ", realm), ("old_civ", kin), ("site", town)],
            [("custom_key", old.Burial)], [town.RiteBan, kin.EndedEvent], town);
        Story.Bonds.Strengthen(figure, ruler, Bonds.Rival, 60, defiance);
        if (ruler.Traits["cruelty"] >= Merciless)
        {
            town.RiteBan = Story.Kill(figure, "event.executed", 50, [("civ", realm)], [("cause_key", "cause.old_rites")], [defiance], town);
        }
        else
        {
            town.RiteBan = defiance;
            Story.SetGoal(figure, new Goal("goal.rule", realm) { Cause = defiance });
        }
    }

    // Feasts.

    /// <summary>Who has made peace no longer plots against the other.</summary>
    private void LayDown(Figure figure, Figure other, HistoryEvent peace)
    {
        if (figure.Goal is { Key: "goal.rule", Target: Realm realm } && realm.Ruler == other)
        {
            figure.RenouncedEvent = Tell("event.claim_renounced", 50, [("figure", figure), ("civ", realm)], causes: [peace], site: realm.Capital);
            figure.Goal = null;
        }
        else if (figure.Goal is { Key: "goal.avenge" } revenge && revenge.Target == other)
        {
            figure.Goal = null;
        }
    }

    private void Celebrate(Realm realm, Feast feast)
    {
        Pcg32 dice = realm.Dice;
        Figure[] guests = [.. Story.Offices.MembersOf(realm).Append(realm.Ruler).Where(f => f.IsAlive && !f.IsBusy && Story.IsAdult(f))];
        (Figure A, Figure B)[] pairs =
        [
            .. from a in guests
               from b in guests
               where a != b && (feast.Effect == FeastEffect.Peace ? Bonds.RivalryOf(a, b) > 0 : Bonds.RivalryOf(a, b) == 0 && Bonds.FriendshipOf(a, b) == 0)
               select (a, b),
        ];
        if (pairs.Length == 0)
        {
            return;
        }
        (Figure figure, Figure other) = dice.Pick(pairs);
        HistoryEvent night = Tell("event.feast", 30, [("figure", figure), ("other", other), ("civ", realm)],
            [("variant", feast.Key["custom.feast_".Length..])], [feast.Effect == FeastEffect.Peace ? Story.Bonds.CauseOfRivalry(figure, other) : null], realm.Capital);
        Story.Bonds.Strengthen(figure, other, feast.Effect == FeastEffect.Quarrel ? Bonds.Rival : Bonds.Friend, dice.Range(30, 55), night);
        if (feast.Effect == FeastEffect.Peace)
        {
            LayDown(figure, other, night);
            LayDown(other, figure, night);
        }
    }
}
