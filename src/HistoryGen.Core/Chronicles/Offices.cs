using HistoryGen.Core.Definitions;
using HistoryGen.Core.History;
using HistoryGen.Core.Random;

namespace HistoryGen.Core.Chronicles;

/// <summary>
/// The court around the throne: a marshal, a high priest, a champion and a
/// steward. The ruler appoints them and sends them away.
/// </summary>
internal sealed class Offices(Chronicle story) : Chapter(story)
{
    public const string Marshal = "position.marshal";
    public const string HighPriest = "position.high_priest";
    public const string Champion = "position.champion";
    public const string Steward = "position.steward";

    /// <summary>Who rules for a child. The court has none of its own, see <see cref="Regents"/>.</summary>
    public const string Regent = "position.regent";

    /// <summary>Below this score nobody at court is fit for an office.</summary>
    private const int LeastScore = 150;

    public static IReadOnlyList<string> All { get; } = [Marshal, HighPriest, Champion, Steward];

    /// <summary>Whether a position is something else than the throne.</summary>
    public static bool IsBelowThrone(string position) => position == Regent || All.Contains(position);

    public static Figure? HolderOf(Realm realm, string office) =>
        realm.Offices.GetValueOrDefault(office) is { IsAlive: true } holder && holder.Realm == realm ? holder : null;

    /// <summary>Whoever lost both hands to the law leads no army and fights for nobody.</summary>
    public static bool CanServeAs(Figure figure, string office) => office is not (Marshal or Champion) || !figure.IsHandless;

    /// <summary>How well someone would do in an office.</summary>
    public static int SkillFor(Figure figure, string office)
    {
        Dictionary<string, int> traits = figure.Traits;
        return office switch
        {
            _ when !CanServeAs(figure, office) => 0,
            Marshal => traits["skill_war"] * 2 + traits["bravery"] / 2 + traits["skill_rule"] / 2,
            HighPriest => traits["piety"] * 2 + traits["skill_lore"],
            Steward => traits["skill_rule"] * 2 + traits["skill_lore"] / 2 + traits["greed"] / 4,
            _ => traits["skill_war"] + traits["bravery"] * 2,
        };
    }

    /// <summary>The grown members of a realm who could serve: not the ruler, not in exile, not withdrawn from the world, not in arms against it.</summary>
    public Figure[] MembersOf(Realm realm) =>
    [
        .. Story.Living.Where(f =>
            f.IsAlive && f.Realm == realm && !f.IsExiled && !f.IsRecluse && f != realm.Ruler && Story.IsAdult(f) && !Story.War.IsRebel(f)),
    ];

    /// <summary>Each month some of the empty offices are filled.</summary>
    public void FillVacancies()
    {
        foreach (Realm realm in Story.LivingRealms)
        {
            if (!realm.Ruler.IsAlive || !Story.IsAdult(Regents.VoiceOf(realm)))
            {
                continue;
            }
            foreach (string office in All)
            {
                if (HolderOf(realm, office) is null && realm.Dice.ChancePermille(220))
                {
                    Appoint(realm, office, null);
                }
            }
        }
    }

    /// <summary>The marshal of a realm. A war needs one, so an empty post is filled at once.</summary>
    public Figure? MarshalFor(Realm realm, HistoryEvent cause) =>
        HolderOf(realm, Marshal) ?? Appoint(realm, Marshal, cause);

    /// <summary>
    /// Fills an office. The ruler, or the regent of a child, weighs skill, renown, friendship and kin, and now
    /// and then raises someone from the common people. The best of those who were
    /// passed over may resent it.
    /// </summary>
    /// <param name="chosen">Gets the office without a contest.</param>
    /// <returns>Null if there is no ruler to appoint anyone, if the chosen one rules already or is in arms against the realm, or if they cannot hold a sword any more.</returns>
    public Figure? Appoint(Realm realm, string office, HistoryEvent? cause, Figure? chosen = null)
    {
        Figure ruler = Regents.VoiceOf(realm);
        if (!ruler.IsAlive || chosen == ruler || (chosen is not null && (!CanServeAs(chosen, office) || Story.War.IsRebel(chosen))))
        {
            return null;
        }
        Figure? passedOver = null;
        if (chosen is null)
        {
            (chosen, passedOver) = PickFor(realm, office, ruler);
        }
        Vacate(chosen); // if they held another office
        HistoryEvent appointment = Tell("event.appointed", office == Marshal ? 40 : 30,
            [("figure", chosen), ("ruler", ruler), ("civ", realm)], [("position_key", office)], [cause], realm.Capital);
        realm.Offices[office] = chosen;
        chosen.Office = office;
        BeginTerm(chosen, realm, office);
        if (chosen.Goal?.Key == "goal.office")
        {
            chosen.Goal = null;
        }
        if (passedOver is { IsAlive: true, Goal: null } && passedOver.Traits["ambition"] >= 60)
        {
            Story.Bonds.Strengthen(passedOver, chosen, Bonds.Rival, 25, appointment);
            Story.SetGoal(passedOver, new Goal("goal.office", realm) { Office = office, Cause = appointment });
        }
        if (office == Marshal)
        {
            realm.General = chosen;
        }
        return chosen;
    }

    /// <summary>Ends the time in office of someone who died, fled or was sent away.</summary>
    public void Vacate(Figure figure)
    {
        if (figure.Office is not { } office)
        {
            return;
        }
        foreach (PositionHeld held in figure.Positions.Where(p => p.Key == office && p.EndYear is null))
        {
            held.EndYear = Year;
        }
        if (figure.Realm is { } realm && realm.Offices.GetValueOrDefault(office) == figure)
        {
            realm.Offices.Remove(office);
            if (office == Marshal)
            {
                realm.General = null;
            }
        }
        figure.Office = null;
    }

    /// <summary>The ruler sends someone away, who will not forget it.</summary>
    /// <returns>Null if they had no office.</returns>
    public HistoryEvent? Dismiss(Realm realm, Figure figure, HistoryEvent? cause)
    {
        if (figure.Office is not { } office)
        {
            return null;
        }
        Figure ruler = Regents.VoiceOf(realm);
        HistoryEvent dismissal = Tell("event.dismissed", 35, [("figure", figure), ("ruler", ruler), ("civ", realm)],
            [("position_key", office)], [cause], realm.Capital);
        Vacate(figure);
        if (ruler.IsAlive)
        {
            Story.Bonds.Strengthen(figure, ruler, Bonds.Rival, 20, dismissal);
        }
        return dismissal;
    }

    /// <summary>A new ruler, or the regent of a child, sends rivals away, and sometimes others too.</summary>
    public void OnNewRuler(Realm realm, HistoryEvent accession)
    {
        Figure ruler = Regents.VoiceOf(realm);
        foreach (string office in All)
        {
            if (HolderOf(realm, office) is not { } holder)
            {
                continue;
            }
            if (Bonds.RivalryOf(ruler, holder) > 0 || realm.Dice.ChancePermille(100))
            {
                Dismiss(realm, holder, accession);
            }
        }
    }

    public void OnDeath(Figure figure) => Vacate(figure);

    private (Figure Chosen, Figure? PassedOver) PickFor(Realm realm, string office, Figure ruler)
    {
        Figure? best = null;
        Figure? second = null;
        int bestScore = -1000;
        int secondScore = -1000;
        foreach (Figure figure in MembersOf(realm))
        {
            if (figure == ruler || figure.Office is not null || figure.IsBusy || figure.IsConsumed || !CanServeAs(figure, office))
            {
                continue;
            }
            int score = SkillFor(figure, office) + figure.Renown + Bonds.FriendshipOf(ruler, figure)
                - Bonds.RivalryOf(ruler, figure) * 2 + realm.Dice.Range(0, 40);
            score += figure.House == realm.House ? 10 : 0;
            score += figure.Goal?.Key == "goal.office" && figure.Goal.Office == office ? 60 : 0;
            if (score > bestScore)
            {
                (second, secondScore) = (best, bestScore);
                (best, bestScore) = (figure, score);
            }
            else if (score > secondScore)
            {
                (second, secondScore) = (figure, score);
            }
        }
        return best is null || bestScore < LeastScore || realm.Dice.ChancePermille(150)
            ? (RaiseCommoner(realm, office), best)
            : (best, second);
    }

    /// <summary>Someone from the common people with a gift for an office.</summary>
    public Figure RaiseCommoner(Realm realm, string office)
    {
        Pcg32 dice = realm.Dice;
        int maturity = realm.Race.MaturityAge;
        Figure figure = Story.AddPerson(realm, dice.Range(maturity + 5, maturity + 30), realm.Capital);
        void AtLeast(string trait, int low) => figure.Traits[trait] = Math.Max(figure.Traits[trait], dice.Range(low, 100));
        switch (office)
        {
            case Marshal:
                AtLeast("skill_war", 55);
                AtLeast("bravery", 40);
                break;
            case HighPriest:
                AtLeast("piety", 60);
                AtLeast("skill_lore", 40);
                break;
            case Steward:
                AtLeast("skill_rule", 55);
                break;
            default:
                AtLeast("skill_war", 50);
                AtLeast("bravery", 65);
                break;
        }
        return figure;
    }

    /// <summary>Someone sent away and called back in the same year has one term, not two.</summary>
    public void BeginTerm(Figure figure, Realm realm, string office)
    {
        if (figure.Positions.Find(p => p.Realm == realm && p.Key == office && p.StartYear == Year) is { } term)
        {
            term.EndYear = null;
            return;
        }
        State.AddPosition(new PositionHeld(figure, realm, office, Year));
    }
}
