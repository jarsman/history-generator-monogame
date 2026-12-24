using HistoryGen.Core.History;
using HistoryGen.Core.Random;

namespace HistoryGen.Core.Chronicles;

/// <summary>
/// What the age of heroes left behind. Peoples whose oath held help each other. The house of the one
/// who broke an oath bears a curse, and each of its rulers can fear it, mock it, or make good what was done.
/// An oath binds those who come after, too: whoever wants a war with the other people, or is asked for food by them, keeps it or breaks it.
/// </summary>
internal sealed class OldOaths(Chronicle story) : Chapter(story)
{
    /// <summary>What peoples bound by an oath think of each other from the start, and how the betrayed see the house of the traitor.</summary>
    private const int Trust = 20;
    private const int Bitterness = -20;

    /// <summary>A mocked curse strikes so many times as often.</summary>
    private const int Mocked = 2;

    private static readonly string[] Deaths = ["horse", "river", "stair", "lightning", "hunt"];

    private Pcg32 _dice = null!;

    /// <summary>The curse, while someone bears it.</summary>
    private Curse? Curse => State.Curse is { EndedEvent: null } curse ? curse : null;

    public void SetUp()
    {
        _dice = State.Stream("chronicle_oaths");
        foreach (Relation relation in State.Relations.Where(r => OathBetween(r.A, r.B) is not null))
        {
            relation.Standing = Math.Clamp(relation.Standing + Trust, -100, 100);
            relation.Usual = Math.Clamp(relation.Usual + Trust, -100, 100);
        }
        if (Curse is { } curse && WrongedRealms(curse).MinBy(r => r.Founded) is { } heir)
        {
            Realm bearer = curse.House.Realm;
            Story.ShiftStanding(heir, bearer, Bitterness, curse.BorneEvent.Causes[0]);
            heir.Grudges.TryAdd(bearer, new Grudge("cause.old_betrayal", curse.BorneEvent.Causes[0]));
        }
    }

    /// <summary>The oath that binds the peoples of two realms, or null.</summary>
    public OldOath? OathBetween(Realm a, Realm b) => State.OldOaths.Find(o => o.Binds(a.RaceKey, b.RaceKey));

    /// <summary>Whether the one who decides in a realm has sworn or chosen to keep the peace with another.</summary>
    public bool IsKept(Realm realm, Realm other) => OathBetween(realm, other)?.Keepers.Contains((Regents.VoiceOf(realm), realm, other)) == true;

    /// <summary>Everything speaks for a war, but there is an oath. Whoever holds to it does so for as long as they rule.</summary>
    public bool HoldsBack(Realm realm, Realm other, HistoryEvent? why)
    {
        if (OathBetween(realm, other) is not { } oath)
        {
            return false;
        }
        Figure voice = Regents.VoiceOf(realm);
        if (!IsTrue(voice, other))
        {
            return false;
        }
        oath.Keepers.Add((voice, realm, other));
        (string, Subject)[] who = PartiesOf(oath, voice, realm, other);
        // The marshal had the army ready.
        Figure? marshal = Offices.HolderOf(realm, Offices.Marshal) is { } m && m != voice && m.Traits["bravery"] + m.Traits["ambition"] >= 100 ? m : null;
        HistoryEvent kept = Tell("event.oath_kept", 50, marshal is null ? who : [.. who, ("other", marshal)],
            [("variant", marshal is null ? "alone" : "marshal")], [oath.Event, why], realm.Capital);
        Story.ShiftStanding(realm, other, 20);
        if (marshal is not null)
        {
            Story.Bonds.Strengthen(marshal, voice, Bonds.Rival, 35, kept);
        }
        return true;
    }

    /// <summary>Whether someone holds to what others swore before them.</summary>
    private bool IsTrue(Figure voice, Realm other)
    {
        Dictionary<string, int> traits = voice.Traits;
        int odds = Rules.Myths.Keep + (traits["piety"] - 50) * 7 - (traits["cruelty"] + traits["ambition"] - 100) * 4
            + Bonds.FriendshipOf(voice, Regents.VoiceOf(other)) * 3;
        return _dice.ChancePermille(Math.Clamp(odds, 80, 920));
    }

    private static (string, Subject)[] PartiesOf(OldOath oath, Figure voice, Realm realm, Realm other) =>
        [("figure", voice), ("civ", realm), ("to", other), ("first", oath.First), ("second", oath.Second)];

    /// <summary>An oath that lifted a curse must be sworn at the stone by every ruler of the house. Who does not come has broken it.</summary>
    private void CallToStone(Curse curse)
    {
        if (State.OldOaths.Find(o => o.Event == curse.EndedEvent) is not { } oath
            || curse.House.Realm is not { IsFallen: false } realm || realm.House != curse.House)
        {
            return;
        }
        Figure ruler = realm.Ruler;
        if (!ruler.IsAlive || !Story.IsAdult(ruler) || ruler.IsBusy || Regents.VoiceOf(realm) != ruler || Array.Exists([.. oath.Keepers], k => k.Ruler == ruler)
            || WrongedRealms(curse).Where(r => !Story.War.AreAtWar(realm, r) && r.Ruler.IsAlive).MaxBy(r => Story.StandingOf(realm, r)) is not { } other
            || !_dice.ChancePermille(Rules.Myths.Call))
        {
            return;
        }
        if (!IsTrue(ruler, other))
        {
            Break(realm, other, "stone", ruler.CrownedEvent);
            return;
        }
        Figure host = Regents.VoiceOf(other);
        oath.Keepers.UnionWith([(ruler, realm, other), (host, other, realm)]);
        HistoryEvent kept = Tell("event.oath_kept", 50, [.. PartiesOf(oath, ruler, realm, other), ("other", host)], [("variant", "stone")],
            [oath.Event, ruler.CrownedEvent], other.Capital);
        Story.Bonds.Strengthen(ruler, host, Bonds.Friend, 40, kept);
        Story.ShiftStanding(realm, other, 20);
    }

    /// <summary>A war against a people one is sworn to breaks the oath for everyone.</summary>
    public void OnWar(Realm attacker, Realm defender, HistoryEvent declaration) => Break(attacker, defender, "war", declaration);

    /// <summary>So does letting them starve.</summary>
    public void OnRefusal(Realm refuser, Realm asker, HistoryEvent refusal) => Break(refuser, asker, "grain", refusal);

    private void Break(Realm breaker, Realm wronged, string how, HistoryEvent? deed)
    {
        if (OathBetween(breaker, wronged) is not { } oath)
        {
            return;
        }
        Figure voice = Regents.VoiceOf(breaker);
        HistoryEvent broken = Tell("event.oath_broken", 70,
            PartiesOf(oath, voice, breaker, wronged), [("variant", how)], [oath.Event, deed], site: breaker.Capital);
        State.OldOaths.Remove(oath);
        foreach (Relation relation in State.Relations.Where(r => oath.Binds(r.A.RaceKey, r.B.RaceKey)))
        {
            relation.Usual = Math.Clamp(relation.Usual - Trust, -100, 100);
        }
        foreach (Realm other in Story.LivingRealms.Where(r => r != breaker && r.RaceKey == wronged.RaceKey))
        {
            Story.ShiftStanding(breaker, other, Bitterness, broken);
        }
        wronged.Grudges[breaker] = new Grudge("cause.broken_oath", broken);
        Story.Bonds.Strengthen(voice, Regents.VoiceOf(wronged), Bonds.Rival, 60, broken);
        if (State.Curse is { } curse && curse.EndedEvent == oath.Event && breaker.House == curse.House)
        {
            Return(curse, breaker, voice, broken);
        }
    }

    /// <summary>The oath that had lifted the curse is broken by the same house, and it is as if nobody had sworn it.</summary>
    private void Return(Curse curse, Realm realm, Figure breaker, HistoryEvent broken)
    {
        curse.BorneEvent = Tell("event.curse_returned", 70,
            [("figure", breaker), ("dynasty", curse.House), ("civ", realm), ("hero", curse.Wronged), ("traitor", curse.Traitor)],
            [("curse_key", curse.Key)], [curse.BorneEvent.Causes[0], broken], realm.Capital);
        curse.EndedEvent = null;
        curse.LastStrike = null;
        curse.Mocker = null;
        curse.Answered.Add(breaker);
    }

    /// <summary>Permille added to the odds of a lean year.</summary>
    public int HungerOf(Realm realm) => IsCursed(realm, Curse.Hunger) ? Rules.Myths.Hunger * Haste() : 0;

    /// <summary>The people know why the fields are empty.</summary>
    public void OnFamine(Realm realm, HistoryEvent famine)
    {
        if (IsCursed(realm, Curse.Hunger) && realm.Ruler.IsAlive)
        {
            Curse!.LastStrike = Tell("event.curse_hunger", 50, [("figure", realm.Ruler), ("civ", realm), ("traitor", Curse.Traitor)],
                causes: [famine, Curse.BorneEvent, Curse.LastStrike], site: realm.Capital);
        }
    }

    /// <summary>A ruler who would have died in bed does not, if the curse of the bed is on the house.</summary>
    public bool TakesFromBed(Figure figure)
    {
        if (!IsRuler(figure) || !IsCursed(figure.Realm!, Curse.NoBed))
        {
            return false;
        }
        Strike(figure.Realm!);
        return true;
    }

    /// <summary>The house of a fallen realm returns, and what follows it comes too.</summary>
    public void OnReturn(Dynasty old, Dynasty house)
    {
        if (Curse is { } curse && curse.House == old)
        {
            curse.House = house;
            curse.BorneEvent = Tell("event.curse_borne", 55, [("dynasty", house), ("civ", house.Realm), ("traitor", curse.Traitor)],
                [("curse_key", curse.Key)], [curse.BorneEvent.Causes[0], house.FoundedEvent], house.Realm.Capital);
        }
    }

    public void EndYear()
    {
        if (Curse is not { } curse)
        {
            if (State.Curse is { } lifted)
            {
                CallToStone(lifted);
            }
            return;
        }
        Realm realm = curse.House.Realm;
        if (!IsLive(realm) || realm.House != curse.House)
        {
            if (!Story.Living.Exists(f => f.IsAlive && f.House == curse.House))
            {
                curse.EndedEvent = Tell("event.curse_ended", 60, [("dynasty", curse.House), ("hero", curse.Wronged)], causes: [curse.LastStrike ?? curse.BorneEvent, curse.House.FoundedEvent]);
            }
            return;
        }
        if (!realm.Ruler.IsAlive || !Story.IsAdult(realm.Ruler) || realm.Ruler.IsBusy)
        {
            return;
        }
        if (curse.LastStrike is not null && !curse.Answered.Contains(realm.Ruler) && _dice.ChancePermille(Rules.Myths.Answer))
        {
            AnswerTo(curse, realm, realm.Ruler);
        }
        else if (curse.Key == Curse.NoBed && _dice.ChancePermille(Rules.Myths.Death * Haste()))
        {
            Strike(realm);
        }
        else if (curse.Key == Curse.OwnKin && _dice.ChancePermille(Rules.Myths.Whisper * Haste()))
        {
            Whisper(curse, realm);
        }
    }

    private bool IsCursed(Realm realm, string key) => Curse is { } curse && curse.Key == key && realm.House == curse.House;

    private int Haste() => Curse is { Mocker: { IsAlive: true } mocker } && IsRuler(mocker) ? Mocked : 1;

    private IEnumerable<Realm> WrongedRealms(Curse curse) =>
        Story.LivingRealms.Where(r => r.RaceKey == curse.Wronged.Species.RaceKey && r != curse.House.Realm);

    private void Strike(Realm realm)
    {
        Curse curse = Curse!;
        // Before the death, because an heir may take the throne within it.
        HistoryEvent? before = curse.LastStrike;
        curse.LastStrike = Story.Kill(realm.Ruler, "event.curse_death", 65, [("dynasty", curse.House), ("civ", realm)],
            [("variant", _dice.Pick(Deaths))], [curse.BorneEvent, before], realm.Capital);
    }

    /// <summary>The nearest to the throne begins to want it.</summary>
    private void Whisper(Curse curse, Realm realm)
    {
        Figure ruler = realm.Ruler;
        bool IsTempted(Figure f) => f != ruler && f is { Goal: null, IsBusy: false, IsRecluse: false } && f.Realm == realm && Story.IsAdult(f);
        if ((Story.Court.ChildrenOf(ruler).FirstOrDefault(c => c.House == curse.House && IsTempted(c))
            ?? Array.Find(Story.Court.MembersOf(curse.House), IsTempted)) is not { } kin)
        {
            return;
        }
        kin.Traits["ambition"] = Math.Max(kin.Traits["ambition"], 80);
        curse.LastStrike = Tell("event.curse_whisper", 55, [("figure", kin), ("ruler", ruler), ("dynasty", curse.House), ("civ", realm)],
            causes: [curse.BorneEvent, curse.LastStrike], site: realm.Capital);
        Story.Bonds.Strengthen(kin, ruler, Bonds.Rival, 50, curse.LastStrike);
        Story.SetGoal(kin, new Goal("goal.rule", realm) { Cause = curse.LastStrike });
    }

    /// <summary>The devout try to make good what was done, the hard mock it, and the rest look away.</summary>
    private void AnswerTo(Curse curse, Realm realm, Figure ruler)
    {
        curse.Answered.Add(ruler);
        Dictionary<string, int> traits = ruler.Traits;
        if (traits["piety"] >= 50 && traits["cruelty"] < 70)
        {
            Atone(curse, realm, ruler);
        }
        else if (traits["cruelty"] + traits["ambition"] >= 100 && curse.Mocker is null)
        {
            curse.Mocker = ruler;
            curse.LastStrike = Tell("event.curse_defied", 55, [("figure", ruler), ("dynasty", curse.House), ("hero", curse.Wronged), ("civ", realm)],
                causes: [curse.LastStrike], site: realm.Capital);
        }
    }

    private void Atone(Curse curse, Realm realm, Figure ruler)
    {
        Realm? to = WrongedRealms(curse).Where(r => !Story.War.AreAtWar(realm, r) && r.Ruler.IsAlive && Story.IsAdult(r.Ruler))
            .MaxBy(r => Story.StandingOf(realm, r));
        if (to is null)
        {
            curse.EndedEvent = Tell("event.oath_renewed", 75, [("figure", ruler), ("dynasty", curse.House), ("hero", curse.Wronged), ("civ", realm)],
                [("variant", "grave")], [curse.LastStrike], realm.Capital);
            Release(curse);
            return;
        }
        Figure other = to.Ruler;
        int odds = 550 + Story.StandingOf(realm, to) * 4 + (other.Traits["piety"] - other.Traits["cruelty"]) * 2;
        (string, Subject)[] who = [("figure", ruler), ("other", other), ("dynasty", curse.House), ("hero", curse.Wronged), ("civ", realm), ("to", to)];
        if (!_dice.ChancePermille(Math.Clamp(odds, 200, 900)))
        {
            HistoryEvent refusal = Tell("event.oath_spurned", 55, who, causes: [curse.LastStrike], site: to.Capital);
            Story.Bonds.Strengthen(ruler, other, Bonds.Rival, 45, refusal);
            Story.ShiftStanding(realm, to, -10, refusal);
            return;
        }
        curse.EndedEvent = Tell("event.oath_renewed", 75, who, [("variant", curse.Mocker is null ? "together" : "ruins")], [curse.LastStrike], to.Capital);
        Release(curse);
        Story.Bonds.Strengthen(ruler, other, Bonds.Friend, 60, curse.EndedEvent);
        Story.ShiftStanding(realm, to, 40);
        if (to.Grudges.GetValueOrDefault(realm)?.CauseKey == "cause.old_betrayal")
        {
            to.Grudges.Remove(realm);
        }
        var oath = new OldOath(curse.Traitor, curse.Wronged, curse.EndedEvent);
        oath.Keepers.UnionWith([(ruler, realm, to), (other, to, realm)]);
        State.OldOaths.Add(oath);
    }

    /// <summary>Those whom the curse had set against their ruler wake from it, unless they are at war already.</summary>
    private void Release(Curse curse)
    {
        foreach (Figure kin in Story.Living.Where(f => f.House == curse.House && f.Goal?.Cause?.Type == "event.curse_whisper"
            && !(IsLive(f.Realm) && Story.War.HasRebellion(f.Realm))))
        {
            kin.Goal = null;
        }
    }
}
