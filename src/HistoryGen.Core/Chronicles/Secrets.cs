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

    /// <summary>The chance in a year that someone speaks whose silence has cost another dearly. For kin it is half.</summary>
    private const int SorryPermille = 350;

    /// <summary>The chance in a year that a realm that wants a murderer takes the wrong one, and for how many years it looks.</summary>
    private const int BlamePermille = 150;
    private const int YearsOfSearch = 8;

    /// <summary>The chance in a year that someone thinks of the one who was cast out in place of another.</summary>
    private const int RememberPermille = 500;

    private const int FindProofPermille = 450;
    private const int GrowClosePermille = 60;

    /// <summary>Whoever is crueller than this feels nothing when others pay for their silence.</summary>
    private const int Heartless = 75;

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

        /// <summary>The last one who knew and died with it. What they had is still somewhere.</summary>
        public Figure? Old { get; set; }

        /// <summary>The knife was found, and it goes from hand to hand.</summary>
        public bool HasProof { get; set; }

        /// <summary>The one who was cast out for it, and had not done it.</summary>
        public Figure? Blamed { get; set; }

        public HistoryEvent? Blame { get; set; }

        /// <summary>Someone else has paid for the silence, and the one who kept it knows.</summary>
        public bool IsSorry { get; set; }

        /// <summary>How the one who knows came to know, or what they did with it.</summary>
        public HistoryEvent? Last { get; set; }

        public Stage Stage { get; set; }

        /// <summary>The year in which something last became of it.</summary>
        public int Year { get; set; } = act.Year;

        public string Variant => Deed.ToString().ToLowerInvariant();
    }

    private Pcg32 Dice => _dice ??= State.Stream("chronicle_secrets");

    public void OnMurder(Figure murderer, Figure victim, HistoryEvent murder)
    {
        OnKilled(murderer, victim, murder);
        Hide(Deed.Murder, murderer, victim, murder);
    }

    /// <summary>Whoever knew what the murderer was, and said nothing, has a part in the next death.</summary>
    public void OnKilled(Figure murderer, Figure victim, HistoryEvent murder)
    {
        foreach (Secret secret in _secrets.Where(s => s.Culprit == murderer && s.Stage is Stage.Kept or Stage.Paid && s.Knower != victim).ToArray())
        {
            Weigh(secret, victim, murder, "death");
        }
    }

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
        // Nobody is left to tell when the realm is gone.
        _secrets.RemoveAll(s => !IsLive(s.Realm));
        foreach (Secret secret in _secrets.Where(s => s is { Deed: Deed.Murder, Blamed: null } && s.Stage != Stage.Over && Year - s.Act.Year is > 0 and <= YearsOfSearch).ToArray())
        {
            if (Dice.ChancePermille(BlamePermille))
            {
                BlameAnother(secret);
            }
        }
        foreach (Secret secret in _secrets.ToArray())
        {
            if (secret.Stage == Stage.Over || secret.Year == Year || !secret.Culprit.IsAlive || secret.Culprit.IsBusy || secret.Knower is { IsBusy: true })
            {
                continue;
            }
            if (secret.Stage is Stage.Kept or Stage.Paid && !secret.IsSorry && InnocentOf(secret) is { IsAlive: true } innocent && Dice.ChancePermille(RememberPermille)
                && Weigh(secret, innocent, secret.Blame ?? secret.Act, secret.Deed == Deed.Lie ? "lie" : "exile"))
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
                    LiveWithSilence(secret, secret.Knower!);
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
                    HistoryEvent truth = Tell("event.truth_told", 35, [("figure", knower), ("culprit", figure), .. VictimOf(secret)],
                        [("variant", secret.Variant + (knower == secret.Victim ? "_own" : ""))],
                        [secret.Act, secret.Last, death], knower.Home);
                    ClearName(secret, truth);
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
            + (secret.Victim is { } victim && (f == victim || IsKin(f, victim)) ? 25 : 0) + (secret.Old is { } dead && IsKin(f, dead) ? 30 : 0) + Dice.Range(0, 60);
        Figure? knower = Story.Offices.MembersOf(secret.Realm).Where(f => f != culprit && !f.IsBusy && _secrets.TrueForAll(s => s.Knower != f || s.Stage == Stage.Over))
            .MaxBy(NearnessOf);
        if (knower is null)
        {
            return;
        }
        // The one it was done to, those who live with the culprit, whoever goes through what the last one left behind, or chance.
        string how = knower == secret.Victim ? "_own" : IsKin(knower, culprit) || Bonds.FriendshipOf(knower, culprit) > 0 ? "_close"
            : secret.Old is null ? "" : secret.HasProof ? "_again" : "_papers";
        Figure? old = how is "_again" or "_papers" ? secret.Old : null;
        secret.HasProof |= secret.Deed == Deed.Murder && how == "";
        Learn(secret, knower, Tell("event.secret_learned", 35,
            [("figure", knower), ("other", culprit), .. VictimOf(secret), .. old is null ? [] : new (string, Subject)[] { ("old", old) }],
            [("variant", secret.Variant + how)], [secret.Act, old?.DeathEvent], secret.Realm.Capital));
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
            (secret.Knower, secret.Old, secret.IsSorry) = (null, old, false);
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
            - (IsRuler(culprit) ? 25 : 0) + (secret.Blamed is not null && traits["cruelty"] < Heartless ? 35 : 0) + Dice.Range(0, 30);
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
        bool canServe = knower is { Office: null, IsExiled: false } && knower.Realm == realm && !IsRuler(knower)
            && knower != realm.Regent && realm.Ruler.IsAlive;
        string? office = !canServe ? null : IsRuler(culprit) ? Offices.Steward : culprit.Office is { } own && Offices.CanServeAs(knower, own) ? own : null;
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
        // With nobody else can either of them speak so openly.
        if (Bonds.FriendshipOf(culprit, knower) > 0 || (culprit.Realm == knower.Realm && Year - secret.Year >= 2
            && Math.Abs(culprit.Traits["cruelty"] - knower.Traits["cruelty"]) <= 40 && Dice.ChancePermille(GrowClosePermille)))
        {
            secret.Last = Tell("event.blackmail_ended", 40, [("figure", knower), ("target", culprit)], causes: [secret.Act, secret.Last], site: culprit.Home);
            Story.Bonds.Strengthen(culprit, knower, Bonds.Friend, 45, secret.Last);
            secret.Stage = Stage.Kept;
            secret.Year = Year;
        }
        else if (WantsToSilence(culprit))
        {
            Silence(secret, knower);
        }
        else if (culprit.Traits["cruelty"] < Cruel && Dice.ChancePermille(ConfessPermille))
        {
            HistoryEvent confession = Tell("event.confessed", 45, [("figure", culprit), ("civ", secret.Realm), .. VictimOf(secret)], [("variant", secret.Variant)],
                [secret.Act, secret.Last], secret.Realm.Capital);
            Answer(secret, confession);
        }
    }

    /// <summary>Someone who told nobody may still speak, and someone cast out has nothing left to lose by it.</summary>
    private void LiveWithSilence(Secret secret, Figure knower)
    {
        if ((knower.IsExiled || knower.HasFled) && !IsKin(knower, secret.Culprit) && WantsToSilence(secret.Culprit))
        {
            Silence(secret, knower);
            return;
        }
        int odds = secret.IsSorry ? SorryPermille / (IsKin(knower, secret.Culprit) ? 2 : 1) : knower.Traits["piety"] >= 50 ? ConsciencePermille : 0;
        if (Dice.ChancePermille(odds))
        {
            Reveal(secret, knower, late: true);
        }
    }

    private bool WantsToSilence(Figure culprit) => Story.IsAdult(culprit) && culprit.Traits["cruelty"] >= Cruel && !culprit.IsHandless && !culprit.IsExiled && Dice.ChancePermille(MurderPermille);

    private void Silence(Secret secret, Figure knower)
    {
        Figure culprit = secret.Culprit;
        if (!Dice.ChancePermille(Math.Clamp(400 + (culprit.Traits["skill_lore"] - knower.Traits["skill_lore"]) * 3, 200, 700)))
        {
            secret.Last = Tell("event.murder_failed", 40, [("figure", culprit), ("target", knower)], causes: [secret.Last], site: culprit.Home);
            Reveal(secret, knower, late: false);
            return;
        }
        HistoryEvent murder = Story.Kill(knower, "event.murdered", 50, [("murderer", culprit)], causes: [secret.Last]);
        if (secret is { HasProof: true, Stage: Stage.Hidden })
        {
            bool isFound = Dice.ChancePermille(FindProofPermille);
            Tell("event.proof_sought", 30, [("figure", culprit), ("old", knower)], [("variant", isFound ? "found" : "missed")], [secret.Act, murder], knower.Home);
            if (isFound)
            {
                secret.Stage = Stage.Over;
            }
        }
        OnMurder(culprit, knower, murder);
    }

    // What silence costs others.

    /// <summary>A realm with a dead body wants a murderer, and an old enemy of the dead will do.</summary>
    private void BlameAnother(Secret secret)
    {
        Realm realm = secret.Realm;
        Figure victim = secret.Victim!;
        if (!IsLive(realm))
        {
            return;
        }
        bool CanBeBlamed(Figure f) => f is { IsAlive: true, IsExiled: false, IsRecluse: false, IsBusy: false } && f.Realm == realm && f != secret.Culprit && f != secret.Knower
            && !IsRuler(f) && f != realm.Regent && Story.IsAdult(f);
        Figure? enemy = State.Links.Where(l => l.Figure == victim && l.Type == Bonds.Rival).OrderByDescending(l => l.Strength).ThenBy(l => l.Other.Id).Select(l => l.Other)
            .FirstOrDefault(CanBeBlamed);
        // If the dead had none, the ruler has.
        Figure ruler = Regents.VoiceOf(realm);
        if ((enemy ?? Array.Find(Bonds.Of(ruler, Bonds.Rival), CanBeBlamed)) is not { } suspect)
        {
            return;
        }
        secret.Blamed = suspect;
        secret.Blame = Tell("event.wrongly_blamed", 45, [("figure", suspect), ("victim", victim), ("civ", realm), ("ruler", ruler)],
            [("variant", enemy is null ? "ruler" : "enemy")], [secret.Act], realm.Capital);
        Story.Court.Exile(realm, suspect, secret.Blame);
        if (secret.Stage is Stage.Learned or Stage.Kept or Stage.Paid)
        {
            Weigh(secret, suspect, secret.Blame, "blame");
        }
    }

    /// <summary>The one who suffers as long as nobody speaks. Whoever was lied about does not keep that to themselves.</summary>
    private static Figure? InnocentOf(Secret secret) => secret.Deed == Deed.Lie && secret.Victim != secret.Knower ? secret.Victim : secret.Blamed;

    /// <summary>False if it does not touch the one who knows.</summary>
    private bool Weigh(Secret secret, Figure other, HistoryEvent harm, string variant)
    {
        if (secret.IsSorry || secret.Knower is not { IsAlive: true } knower || knower.Traits["cruelty"] >= Heartless)
        {
            return false;
        }
        secret.Last = Tell("event.silence_weighed", 40, [("figure", knower), ("other", secret.Culprit), ("victim", other)], [("variant", variant)],
            [secret.Act, secret.Last, harm], knower.Home);
        secret.IsSorry = true;
        secret.Stage = Stage.Kept;
        secret.Year = Year;
        return true;
    }

    /// <summary>The truth opens the gate for the one who was cast out in place of another.</summary>
    private void ClearName(Secret secret, HistoryEvent truth)
    {
        Realm realm = secret.Realm;
        if (secret.Blamed is not { IsAlive: true } innocent || !IsLive(realm) || realm.Ruler == secret.Culprit)
        {
            return;
        }
        // Whoever has found a new home stays there, unless they swore to come back.
        bool comesHome = !IsRuler(innocent) && !innocent.IsRecluse && !innocent.IsBusy
            && ((innocent.Realm == realm && innocent.IsExiled) || (innocent.Realm != realm && innocent.Vow is { IsOpen: true, Wish: Wish.Return } vow && vow.Target == realm));
        if (innocent.Realm == realm && !comesHome)
        {
            return;
        }
        Tell("event.name_cleared", 45, [("figure", innocent), ("civ", realm)], [("variant", comesHome ? "home" : "away")], [secret.Blame, truth], realm.Capital);
        if (comesHome)
        {
            Story.Offices.Vacate(innocent);
            (innocent.Realm, innocent.Home) = (realm, realm.Capital);
            (innocent.IsExiled, innocent.HasFled) = (false, false);
        }
        innocent.BanishedBy.Remove(realm);
    }

    // The truth.

    private void Reveal(Secret secret, Figure knower, bool late)
    {
        Figure culprit = secret.Culprit;
        HistoryEvent truth = Tell("event.secret_told", 50, [("figure", knower), ("target", culprit), ("civ", secret.Realm), .. VictimOf(secret)],
            [("variant", secret.Variant + (knower == secret.Victim ? "_own" : secret.IsSorry ? "_sorry" : late ? "_late" : ""))], [secret.Act, secret.Last], secret.Realm.Capital);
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
            ClearName(secret, truth);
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
