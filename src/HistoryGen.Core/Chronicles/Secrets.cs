using HistoryGen.Core.History;
using HistoryGen.Core.Random;

namespace HistoryGen.Core.Chronicles;

/// <summary>
/// What someone did and nobody saw: a murder, a theft from the treasury, a lie that cost another their office.
/// Years later somebody may learn of it, and then they have to choose: to keep it, to live on it, or to tell.
/// </summary>
internal sealed class Secrets(Chronicle story) : Chapter(story)
{
    /// <summary>The chance in a year that somebody learns of it, in permille.</summary>
    private const int LearnPermille = 130;

    private const int MurderPermille = 160;
    private const int ConfessPermille = 70;
    private const int ConsciencePermille = 60;
    private const int LetterPermille = 450;
    private const int TellAfterDeathPermille = 500;

    /// <summary>Whoever is crueller than this looks for an end to the payments.</summary>
    private const int Cruel = 55;

    private readonly List<Secret> _secrets = [];
    private Pcg32? _dice;

    private enum Deed
    {
        Murder,
        Theft,
        Lie,
    }

    private enum Stage
    {
        Hidden,
        Learned,
        Kept,
        Paid,
        Over,
    }

    private sealed class Secret(Deed deed, Figure culprit, Figure? victim, Realm realm, HistoryEvent act)
    {
        public Deed Deed { get; } = deed;

        public Figure Culprit { get; } = culprit;

        /// <summary>Null if it was the realm that was robbed.</summary>
        public Figure? Victim { get; } = victim;

        public Realm Realm { get; } = realm;

        public HistoryEvent Act { get; } = act;

        /// <summary>The office that a lie was about.</summary>
        public string? Office { get; init; }

        public Figure? Knower { get; set; }

        /// <summary>How the one who knows came to know, or what they did with it.</summary>
        public HistoryEvent? Last { get; set; }

        public Stage Stage { get; set; }

        /// <summary>The year in which something last became of it.</summary>
        public int Year { get; set; } = act.Year;

        public string Variant => Deed.ToString().ToLowerInvariant();
    }

    private Pcg32 Dice => _dice ??= State.Stream("chronicle_secrets");

    public void OnMurder(Figure murderer, Figure victim, HistoryEvent murder) => Hide(Deed.Murder, murderer, victim, murder);

    public void OnTheft(Figure thief, HistoryEvent theft) => Hide(Deed.Theft, thief, null, theft);

    public void OnLie(Figure liar, Figure victim, string office, HistoryEvent lie) => Hide(Deed.Lie, liar, victim, lie, office);

    /// <summary>The ruler has caught the thief without anyone's help.</summary>
    public void OnThiefCaught(Figure thief)
    {
        foreach (Secret secret in _secrets.Where(s => s.Deed == Deed.Theft && s.Culprit == thief))
        {
            secret.Stage = Stage.Over;
        }
    }

    private void Hide(Deed deed, Figure culprit, Figure? victim, HistoryEvent act, string? office = null)
    {
        if (IsLive(culprit.Realm))
        {
            _secrets.Add(new Secret(deed, culprit, victim, culprit.Realm, act) { Office = office });
        }
    }

    public void EndYear()
    {
        foreach (Secret secret in _secrets.ToArray())
        {
            if (secret.Stage == Stage.Over || secret.Year == Year || !secret.Culprit.IsAlive || secret.Culprit.IsBusy || secret.Knower is { IsBusy: true })
            {
                continue;
            }
            switch (secret.Stage)
            {
                case Stage.Hidden:
                    FindOut(secret);
                    break;
                case Stage.Learned:
                    Choose(secret, secret.Knower!);
                    break;
                case Stage.Kept:
                    if (secret.Knower!.Traits["piety"] >= 50 && Dice.ChancePermille(ConsciencePermille))
                    {
                        Reveal(secret, secret.Knower, late: true);
                    }
                    break;
                case Stage.Paid:
                    LiveWithDebt(secret, secret.Knower!);
                    break;
            }
        }
        _secrets.RemoveAll(s => s.Stage == Stage.Over);
    }

    /// <summary>A secret outlives the one who kept it, and sometimes the one it was about.</summary>
    public void OnDeath(Figure figure, HistoryEvent death)
    {
        foreach (Secret secret in _secrets.Where(s => s.Stage != Stage.Over).ToArray())
        {
            if (secret.Culprit == figure)
            {
                secret.Stage = Stage.Over;
                if (secret.Knower is { IsAlive: true } knower && Dice.ChancePermille(TellAfterDeathPermille))
                {
                    Tell("event.truth_told", 35, [("figure", knower), ("culprit", figure), .. VictimOf(secret)],
                        [("variant", secret.Variant + (knower == secret.Victim ? "_own" : ""))],
                        [secret.Act, secret.Last, death], knower.Home);
                }
            }
            else if (secret.Knower == figure)
            {
                PassOn(secret, figure, death);
            }
        }
    }

    // How it comes to light.

    private void FindOut(Secret secret)
    {
        Figure culprit = secret.Culprit;
        if (!Dice.ChancePermille(LearnPermille) || !IsLive(secret.Realm))
        {
            return;
        }
        // Those who live with someone see the most, and those who hate them look the hardest.
        int NearnessOf(Figure f) => (IsKin(f, culprit) ? 35 : 0) + (Bonds.FriendshipOf(f, culprit) / 3) + (Bonds.RivalryOf(f, culprit) / 3)
            + (secret.Victim is { } victim && (f == victim || IsKin(f, victim)) ? 25 : 0) + Dice.Range(0, 60);
        Figure? knower = Story.Offices.MembersOf(secret.Realm).Where(f => f != culprit && !f.IsBusy && _secrets.TrueForAll(s => s.Knower != f || s.Stage == Stage.Over))
            .MaxBy(NearnessOf);
        if (knower is null)
        {
            return;
        }
        string how = IsKin(knower, culprit) || Bonds.FriendshipOf(knower, culprit) > 0 ? "_close" : "";
        Learn(secret, knower, Tell("event.secret_learned", 35, [("figure", knower), ("other", culprit), .. VictimOf(secret)],
            [("variant", secret.Variant + (knower == secret.Victim ? "_own" : how))], [secret.Act], secret.Realm.Capital));
    }

    private void Learn(Secret secret, Figure knower, HistoryEvent how)
    {
        secret.Knower = knower;
        secret.Stage = Stage.Learned;
        secret.Year = Year;
        secret.Last = how;
    }

    private void PassOn(Secret secret, Figure old, HistoryEvent death)
    {
        // Whoever kills to be safe can never be sure that nothing was written down.
        bool isKilled = death.Type != "event.figure_died";
        Figure? heir = ((IEnumerable<Figure?>)Story.Court.ChildrenOf(old)).Append(Bonds.BestFriendOf(old))
            .FirstOrDefault(f => f is { IsAlive: true, IsRecluse: false } && f != secret.Culprit && Story.IsAdult(f));
        if (heir is null || !Dice.ChancePermille(LetterPermille))
        {
            // Nobody knows any more, but somebody may find out again.
            secret.Knower = null;
            secret.Stage = Stage.Hidden;
            return;
        }
        Learn(secret, heir, Tell("event.secret_passed", 35, [("figure", heir), ("old", old), ("other", secret.Culprit)],
            [("variant", isKilled ? "letter" : "deathbed")], [secret.Act, secret.Last, death], heir.Home));
    }

    // What they do with it.

    private void Choose(Secret secret, Figure knower)
    {
        Figure culprit = secret.Culprit;
        Dictionary<string, int> traits = knower.Traits;
        bool isKin = IsKin(knower, culprit);
        bool isWronged = secret.Victim is { } victim && (knower == victim || IsKin(knower, victim));
        int friendship = Bonds.FriendshipOf(knower, culprit);
        int rivalry = Bonds.RivalryOf(knower, culprit);
        int keep = 30 + (isKin ? 40 : 0) + friendship + ((100 - traits["bravery"]) / 3) - (isWronged ? 60 : 0) - (rivalry / 2) + Dice.Range(0, 30);
        int use = ((traits["greed"] + traits["ambition"]) / 2) + (traits["cruelty"] / 3) - (isKin ? 40 : 0) - friendship - (isWronged ? 40 : 0) + Dice.Range(0, 30);
        int tell = ((traits["piety"] + traits["bravery"]) / 2) + (rivalry / 2) + (isWronged ? 60 : 0) - (isKin ? 30 : 0) - (friendship / 2)
            - (IsRuler(culprit) ? 25 : 0) + Dice.Range(0, 30);
        if (tell >= use && tell >= keep)
        {
            Reveal(secret, knower, late: false);
        }
        else if (use >= keep && IsLive(culprit.Realm) && !culprit.IsExiled)
        {
            Blackmail(secret, knower, culprit);
        }
        else
        {
            secret.Last = Tell("event.secret_kept", 35, [("figure", knower), ("other", culprit)],
                [("variant", isKin ? "kin" : friendship > 0 ? "friend" : "afraid")], [secret.Act, secret.Last], knower.Home);
            secret.Stage = Stage.Kept;
            secret.Year = Year;
        }
    }

    private void Blackmail(Secret secret, Figure knower, Figure culprit)
    {
        Realm realm = culprit.Realm!;
        bool canServe = knower is { Office: null, IsExiled: false } && knower.Realm == realm && !IsRuler(knower) && realm.Ruler.IsAlive;
        string? office = !canServe ? null : IsRuler(culprit) ? Offices.Steward : culprit.Office;
        HistoryEvent demand = Tell("event.blackmail", 45, [("figure", knower), ("target", culprit), ("civ", realm)],
            office is null ? [("variant", "silver")] : [("variant", IsRuler(culprit) ? "seat" : "office"), ("position_key", office)],
            [secret.Act, secret.Last], realm.Capital);
        if (office is not null)
        {
            if (Offices.HolderOf(realm, office) is { } holder)
            {
                Story.Offices.Vacate(holder);
            }
            Story.Offices.Appoint(realm, office, demand, knower);
        }
        Story.Bonds.Strengthen(culprit, knower, Bonds.Rival, 50, demand);
        secret.Last = demand;
        secret.Stage = Stage.Paid;
        secret.Year = Year;
    }

    /// <summary>Who pays for silence may kill for it, or may one day rather be punished than pay.</summary>
    private void LiveWithDebt(Secret secret, Figure knower)
    {
        Figure culprit = secret.Culprit;
        if (culprit.Traits["cruelty"] >= Cruel && !culprit.IsHandless && !culprit.IsExiled && Dice.ChancePermille(MurderPermille))
        {
            if (Dice.ChancePermille(Math.Clamp(400 + (culprit.Traits["skill_lore"] - knower.Traits["skill_lore"]) * 3, 200, 700)))
            {
                HistoryEvent murder = Story.Kill(knower, "event.murdered", 50, [("murderer", culprit)], causes: [secret.Last]);
                OnMurder(culprit, knower, murder);
                return;
            }
            secret.Last = Tell("event.murder_failed", 40, [("figure", culprit), ("target", knower)], causes: [secret.Last], site: culprit.Home);
            Reveal(secret, knower, late: false);
        }
        else if (culprit.Traits["cruelty"] < Cruel && Dice.ChancePermille(ConfessPermille))
        {
            HistoryEvent confession = Tell("event.confessed", 45, [("figure", culprit), ("civ", secret.Realm), .. VictimOf(secret)], [("variant", secret.Variant)],
                [secret.Act, secret.Last], secret.Realm.Capital);
            Answer(secret, confession);
        }
    }

    // The truth.

    private void Reveal(Secret secret, Figure knower, bool late)
    {
        Figure culprit = secret.Culprit;
        HistoryEvent truth = Tell("event.secret_told", 50, [("figure", knower), ("target", culprit), ("civ", secret.Realm), .. VictimOf(secret)],
            [("variant", secret.Variant + (knower == secret.Victim ? "_own" : late ? "_late" : ""))], [secret.Act, secret.Last], secret.Realm.Capital);
        Story.Bonds.Strengthen(culprit, knower, Bonds.Rival, 50, truth);
        Realm realm = secret.Realm;
        Answer(secret, truth);
        // Nobody can judge a ruler, and a cruel one turns on the messenger.
        if (IsLive(realm) && realm.Ruler == culprit && knower.IsAlive && knower.Realm == realm && !knower.IsExiled && culprit.Traits["cruelty"] >= 50)
        {
            Story.Court.Exile(realm, knower, truth);
        }
    }

    /// <summary>What follows when everyone knows.</summary>
    private void Answer(Secret secret, HistoryEvent truth)
    {
        secret.Stage = Stage.Over;
        Figure culprit = secret.Culprit;
        Realm realm = secret.Realm;
        if (secret is { Deed: Deed.Murder, Victim: { } dead })
        {
            Story.Vows.OnMurderKnown(dead, culprit, truth);
        }
        if (!IsLive(realm) || culprit.Realm != realm || culprit.IsExiled || !culprit.IsAlive || IsRuler(culprit))
        {
            return; // out of reach
        }
        HistoryEvent? dismissal = Story.Offices.Dismiss(realm, culprit, truth);
        culprit.DisgracedYear = Year;
        if (secret.Deed == Deed.Lie)
        {
            Figure victim = secret.Victim!;
            if (victim is { IsAlive: true, Office: null, IsExiled: false, IsRecluse: false, IsBusy: false } && victim.Realm == realm && !IsRuler(victim)
                && Offices.HolderOf(realm, secret.Office!) is null && realm.Ruler.IsAlive)
            {
                Story.Offices.Appoint(realm, secret.Office!, truth, victim);
            }
            return;
        }
        Story.Ambitions.Punish(realm, culprit, dismissal ?? truth, secret.Deed == Deed.Murder ? "cause.murder" : "cause.theft", Dice);
    }

    private static (string, Subject)[] VictimOf(Secret secret) => secret.Victim is { } victim ? [("victim", victim)] : [("victim", secret.Realm)];

    /// <summary>Married, parent and child, or children of the same parent.</summary>
    private bool IsKin(Figure a, Figure b)
    {
        Figure[] ParentsOf(Figure f) => [.. State.Links.Where(l => l.Figure == f && l.Type == "link.parent").Select(l => l.Other)];
        Figure[] own = ParentsOf(a);
        Figure[] others = ParentsOf(b);
        return a.Spouse == b || own.Contains(b) || others.Contains(a) || own.Intersect(others).Any();
    }
}
