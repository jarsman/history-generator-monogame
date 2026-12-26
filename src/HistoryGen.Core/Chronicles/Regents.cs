using HistoryGen.Core.History;
using HistoryGen.Core.Random;

namespace HistoryGen.Core.Chronicles;

/// <summary>
/// Who rules for a child on the throne. When the child is grown, a regent gives the power back or
/// clings to it, and then the ruler has to take it.
/// </summary>
internal sealed class Regents(Chronicle story) : Chapter(story)
{
    /// <summary>What speaks for a regent, next to their skill: a parent before kin, and kin before the court.</summary>
    private const int ForParent = 250;
    private const int ForKin = 60;
    private const int ForSteward = 40;

    private Pcg32? _dice;

    private Pcg32 Dice => _dice ??= State.Stream("chronicle_regents");

    /// <summary>The one who decides in a realm: the regent if there is one, else the ruler.</summary>
    public static Figure VoiceOf(Realm realm) => realm.Regent is { IsAlive: true } regent ? regent : realm.Ruler;

    /// <summary>Who judges someone of a realm. A regent answers to nobody but the ruler, even a young one.</summary>
    public static Figure JudgeOf(Realm realm, Figure accused) => VoiceOf(realm) is var voice && voice != accused ? voice : realm.Ruler;

    /// <summary>A child on the throne needs someone who rules for them.</summary>
    public void OnNewRuler(Realm realm, HistoryEvent accession)
    {
        if (!Story.IsAdult(realm.Ruler))
        {
            Name(realm, accession);
        }
    }

    /// <summary>The power of a regent ends, because the ruler or the regent is gone or no longer in need of it.</summary>
    public void End(Realm realm)
    {
        if (realm.Regent is { } regent)
        {
            foreach (PositionHeld held in State.Positions.Where(p => p.Figure == regent && p.Realm == realm && p.Key == Offices.Regent && p.EndYear is null))
            {
                held.EndYear = Year;
            }
        }
        realm.Regent = null;
        realm.RegencyEvent = null;
        realm.RegentClings = false;
    }

    public void OnDeath(Figure figure)
    {
        if (figure.Realm is { } realm && realm.Regent == figure)
        {
            End(realm);
            if (IsLive(realm) && realm.Ruler.IsAlive && !Story.IsAdult(realm.Ruler))
            {
                Name(realm, figure.DeathEvent);
            }
        }
    }

    public void EndYear()
    {
        foreach (Realm realm in Story.LivingRealms.Where(r => r.Ruler.IsAlive))
        {
            if (realm.Regent is { } old && !(old.IsAlive && old.Realm == realm && old.IsAtHome))
            {
                End(realm);
            }
            if (!Story.IsAdult(realm.Ruler))
            {
                if (realm.Regent is null)
                {
                    Name(realm, realm.Ruler.CrownedEvent);
                }
            }
            else if (realm.Regent is { } regent && !Story.War.HasRebellion(realm))
            {
                if (realm.RegentClings)
                {
                    TakeBack(realm, realm.Ruler, regent);
                }
                else
                {
                    ComeOfAge(realm, realm.Ruler, regent);
                }
            }
        }
    }

    private void Name(Realm realm, HistoryEvent? cause)
    {
        Figure child = realm.Ruler;
        if (!child.IsAlive)
        {
            return;
        }
        HashSet<Figure> parents = [.. ParentsOf(child)];
        int ScoreOf(Figure f) => f.Traits["skill_rule"] + f.Traits["ambition"] + (parents.Contains(f) ? ForParent : 0)
            + (f.House == child.House ? ForKin : 0) + (f.Office == Offices.Steward ? ForSteward : 0);
        Figure regent = Story.Offices.MembersOf(realm).Where(f => !f.IsBusy && f.IsAtHome).MaxBy(ScoreOf)
            ?? Story.Offices.RaiseCommoner(realm, Offices.Steward);
        string who = parents.Contains(regent) ? "parent" : regent.House == child.House ? "kin" : "court";
        realm.RegencyEvent = Tell("event.regent_named", 50, [("figure", regent), ("ruler", child), ("civ", realm)],
            [("variant", who), ("age", Story.AgeOf(child))], [cause], realm.Capital);
        Story.Offices.Vacate(regent); // whoever rules needs no other office
        realm.Regent = regent;
        Story.Offices.BeginTerm(regent, realm, Offices.Regent);
    }

    /// <summary>The ruler is grown. Who has got used to power does not like to give it back.</summary>
    private void ComeOfAge(Realm realm, Figure ruler, Figure regent)
    {
        Dictionary<string, int> traits = regent.Traits;
        bool wantsThrone = regent.Goal is { Key: "goal.rule" } goal && goal.Target == realm;
        bool isFree = regent.Goal is null || Ambitions.IsAmbition(regent.Goal);
        int will = traits["ambition"] + (traits["greed"] + traits["cruelty"] - traits["piety"]) / 2 - Bonds.FriendshipOf(regent, ruler) / 2
            - (ParentsOf(ruler).Contains(regent) ? 30 : 0);
        if (wantsThrone || (isFree && Dice.ChancePermille(Math.Clamp((will - 45) * 12, 40, 850))))
        {
            HistoryEvent kept = Tell("event.regency_kept", 60, [("figure", regent), ("ruler", ruler), ("civ", realm)],
                causes: [realm.RegencyEvent, wantsThrone ? regent.Goal!.Cause : null], site: realm.Capital);
            realm.RegencyEvent = kept;
            realm.RegentClings = true;
            Story.Bonds.Strengthen(ruler, regent, Bonds.Rival, 50, kept);
            if (!wantsThrone)
            {
                Story.SetGoal(regent, new Goal("goal.rule", realm) { Cause = kept });
            }
            return;
        }
        HistoryEvent end = Tell("event.regency_ended", 40, [("figure", regent), ("ruler", ruler), ("civ", realm)],
            causes: [realm.RegencyEvent], site: realm.Capital);
        regent.Renown += 20;
        End(realm);
        Story.Bonds.Strengthen(ruler, regent, Bonds.Friend, 40, end);
    }

    private void TakeBack(Realm realm, Figure ruler, Figure regent)
    {
        Dictionary<string, int> traits = ruler.Traits;
        int odds = 100 + (traits["bravery"] + traits["ambition"]) * 3 + (traits["skill_rule"] - regent.Traits["skill_rule"]) * 2;
        if (ruler.IsBusy || !Dice.ChancePermille(Math.Clamp(odds, 100, 650)))
        {
            return;
        }
        HistoryEvent fall = Tell("event.regent_ousted", 60, [("figure", regent), ("ruler", ruler), ("civ", realm)],
            causes: [realm.RegencyEvent], site: realm.Capital);
        End(realm);
        ruler.Renown += 20;
        if (traits["cruelty"] >= 60)
        {
            Story.Kill(regent, "event.executed", 60, [("civ", realm)], [("cause_key", "cause.treason")], [fall], realm.Capital);
        }
        else
        {
            Story.Court.Exile(realm, regent, fall);
        }
    }

    private IEnumerable<Figure> ParentsOf(Figure child) => State.Links.Where(l => l.Figure == child && l.Type == "link.parent").Select(l => l.Other);
}
