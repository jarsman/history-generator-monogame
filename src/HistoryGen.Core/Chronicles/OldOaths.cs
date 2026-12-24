using HistoryGen.Core.History;
using HistoryGen.Core.Random;

namespace HistoryGen.Core.Chronicles;

/// <summary>
/// What the age of heroes left behind. Peoples whose oath held help each other. The house of the one
/// who broke an oath bears a curse, and each of its rulers can fear it, mock it, or make good what was done.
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
        State.OldOaths.Add(new OldOath(curse.Traitor, curse.Wronged, curse.EndedEvent));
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
