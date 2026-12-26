using HistoryGen.Core.History;
using HistoryGen.Core.Random;

namespace HistoryGen.Core.Chronicles;

/// <summary>Why someone leaves their life for the path of ascension.</summary>
/// <param name="Key">The text key of the reason, such as motive.grief.</param>
/// <param name="Lost">Who died, if that is the reason.</param>
/// <param name="Killer">Who killed them, if it was a person who still lives.</param>
/// <param name="Why">What happened to them, if it was one thing.</param>
internal sealed record Motive(string Key, Figure? Lost = null, Figure? Killer = null, HistoryEvent? Why = null);

/// <summary>
/// What ties those on the path of ascension to the life they left: the reason they went, what each
/// stage takes from them, and whom they still remember on the throne of heaven.
/// </summary>
internal sealed class MortalTies(Chronicle story) : Chapter(story)
{
    /// <summary>The first stage that has a price.</summary>
    private const int FirstPrice = 2;

    /// <summary>In permille, that a stage takes what the way always takes first.</summary>
    private const int WayOdds = 700;

    /// <summary>In permille, that a stage takes the memory of someone dear and not something else.</summary>
    private const int TieOdds = 400;

    /// <summary>In permille, that a nobody who sets out leaves a friend behind.</summary>
    private const int FriendOdds = 750;

    private const int MostDeeds = 3;

    /// <summary>In permille a year.</summary>
    private const int DeedOdds = 250;

    /// <summary>A god at least this cruel takes revenge.</summary>
    private const int Cruel = 50;

    private static readonly HashSet<string> Misfortunes =
    [
        "event.band_raid", "event.beast_attack", "event.cultivator_rampage", "event.disaster",
        "event.divine_wrath", "event.famine", "event.hunger_oath", "event.plague", "event.raid", "event.site_captured",
    ];

    private static readonly (string Type, string Role)[] Shames =
    [
        ("event.dismissed", "figure"), ("event.exiled", "figure"), ("event.duel_fought", "loser"),
        ("event.slander_exposed", "figure"), ("event.theft_foiled", "figure"),
    ];

    // Why they go.

    /// <summary>A loss first, then what befell them or their home, and else what they are like.</summary>
    public Motive FindMotive(Figure figure)
    {
        if (LossOf(figure) is { } loss)
        {
            return loss;
        }
        // The newest events are at the end, and in the chronicle no event is older than the one before it.
        IEnumerable<HistoryEvent> Recent(int years)
        {
            for (int i = State.Events.Count - 1; i >= 0 && State.Events[i].Year >= Math.Max(1, Year - years); i--)
            {
                yield return State.Events[i];
            }
        }
        if (Recent(10).FirstOrDefault(e => Shames.Any(s => s.Type == e.Type && Has(e, s.Role, figure))) is { } shame)
        {
            return new Motive("motive.shame", Why: shame);
        }
        if (Recent(10).FirstOrDefault(e => e.Type == "event.vision" && Has(e, "figure", figure)) is { } vision)
        {
            return new Motive("motive.vision", Why: vision);
        }
        if (Recent(8).FirstOrDefault(e => e.Site == figure.Home && Misfortunes.Contains(e.Type)) is { } misfortune)
        {
            return new Motive("motive.misfortune", Why: misfortune);
        }
        Dictionary<string, int> traits = figure.Traits;
        return new Motive(
            traits["ambition"] >= 65 ? "motive.power"
            : traits["piety"] <= 25 ? "motive.doubt"
            : traits["skill_lore"] >= 55 ? "motive.knowledge"
            : traits["piety"] >= 70 ? "motive.devotion"
            : traits["bravery"] <= 30 ? "motive.fear"
            : "motive.wonder");
    }

    /// <summary>Someone dear who died not long ago. A killing weighs more than an illness.</summary>
    public Motive? LossOf(Figure figure)
    {
        const int Memory = 12;
        Figure? lost = figure.Links
            .Where(l => l.Type is "link.spouse" or "link.child" or "link.parent" or "link.friend"
                && l.Other is { IsAlive: false, DeathEvent: { Type: not "event.ascended" } death }
                && death.Year >= Year - Memory && death.Year >= figure.BirthYear)
            .Select(l => l.Other)
            .OrderByDescending(o => KillerOf(o) is not null).ThenByDescending(o => o.DeathEvent!.Order).FirstOrDefault();
        if (lost is null)
        {
            return null;
        }
        Figure? killer = KillerOf(lost) is { IsAlive: true } k && k != figure ? k : null;
        return new Motive(killer is null ? "motive.grief" : "motive.wrong", lost, killer, lost.DeathEvent);
    }

    private Figure? KillerOf(Figure dead) => dead.DeathEvent!.Participants
        .Where(p => p.Role is "slayer" or "usurper" or "murderer" || (p.Role == "ruler" && dead.DeathEvent.Type == "event.martyred"))
        .Select(p => p.Subject).OfType<Figure>().FirstOrDefault(f => f != dead && Story.RaceOf(f) is not null);

    /// <summary>Even a nobody had a friend, who is still there when the nobody becomes a god.</summary>
    public void LeaveBehind(Cultivator cultivator)
    {
        Figure figure = cultivator.Figure;
        if (figure.Bonds.Count > 0 || figure.Links.Count > 0 || !IsLive(figure.Realm)
            || !cultivator.Dice.ChancePermille(FriendOdds))
        {
            return;
        }
        int age = Math.Max(figure.Realm.Race.MaturityAge, Story.AgeOf(figure) - cultivator.Dice.Range(0, 4));
        cultivator.LeftBehind = Story.AddPerson(figure.Realm, age, figure.Home!);
        Story.Bonds.Strengthen(figure, cultivator.LeftBehind, Bonds.Friend, 90, cultivator.LastEvent);
    }

    // What it costs.

    /// <summary>What the stage a cultivator reaches takes from them. Each thing can be lost only once.</summary>
    public (string Key, Figure? Left)? PriceOf(Cultivator cultivator)
    {
        if (cultivator.Stage + 1 < FirstPrice)
        {
            return null;
        }
        Figure figure = cultivator.Figure;
        HashSet<string> paid = cultivator.Paid;
        if (cultivator.Dice.ChancePermille(WayOdds) && !paid.Contains(cultivator.Way.Price))
        {
            Figure? dear = cultivator.Way.Price == "price.tie" ? DearestOf(cultivator) : null;
            if (cultivator.Way.Price != "price.tie" || dear is not null)
            {
                return (cultivator.Way.Price, dear);
            }
        }
        if (cultivator.Forgotten is null && DearestOf(cultivator) is { } dearest && cultivator.Dice.ChancePermille(TieOdds))
        {
            return ("price.tie", dearest);
        }
        return figure.Traits["piety"] >= 50 && !paid.Contains("price.faith") ? ("price.faith", null)
            : figure.Traits["cruelty"] < Cruel && !paid.Contains("price.mercy") ? ("price.mercy", null)
            : !paid.Contains("price.joy") ? ("price.joy", null)
            : null;
    }

    public void Pay(Cultivator cultivator, string price, Figure? left, HistoryEvent breakthrough)
    {
        Figure figure = cultivator.Figure;
        cultivator.Paid.Add(price);
        switch (price)
        {
            case "price.tie":
                cultivator.Forgotten = left;
                Story.Bonds.Strengthen(left!, figure, Bonds.Rival, 30, breakthrough);
                break;
            case "price.faith":
                figure.Traits["piety"] = 0;
                break;
            case "price.mercy":
                figure.Traits["cruelty"] = Math.Min(100, figure.Traits["cruelty"] + 50);
                break;
        }
    }

    private Figure? DearestOf(Cultivator cultivator)
    {
        Figure figure = cultivator.Figure;
        return Bonds.BestFriendOf(figure) ?? (cultivator.LeftBehind is { IsAlive: true } left ? left : null) ?? (figure.Spouse is { IsAlive: true } spouse ? spouse : KinOf(figure, "link.child").FirstOrDefault());
    }

    // Whom they remember.

    /// <summary>
    /// The living who mattered to a mortal who is about to become a god, those with an account to settle first.
    /// It has to be asked before they leave the world, as that ends all bonds.
    /// </summary>
    public void Remember(Cultivator cultivator)
    {
        Figure figure = cultivator.Figure;
        var remembered = new List<(Figure Figure, string Tie)>();
        void Add(Figure? other, string tie)
        {
            if (other is { IsAlive: true } && other != figure && !remembered.Exists(r => r.Figure == other))
            {
                remembered.Add((other, tie));
            }
        }
        if (cultivator.Motive?.Killer is { DeathEvent: not { Type: "event.ascended" } } killer)
        {
            remembered.Add((killer, "tie.killer")); // even if they are dead by now
        }
        Add(cultivator.Forgotten, "tie.forgotten");
        foreach (Figure rival in Bonds.Of(figure, Bonds.Rival).Take(1))
        {
            Add(rival, "tie.rival");
        }
        Add(figure.Spouse, "tie.spouse");
        foreach ((string link, string tie) in (ReadOnlySpan<(string, string)>)
            [("link.child", "tie.child"), ("link.parent", "tie.parent"), ("link.master", "tie.master"), ("link.disciple", "tie.disciple")])
        {
            Add(KinOf(figure, link).FirstOrDefault(), tie);
        }
        Add(Bonds.BestFriendOf(figure), "tie.friend");
        Add(cultivator.LeftBehind, "tie.friend");
        cultivator.Remembered.AddRange(remembered);
    }

    /// <summary>In some years a new god turns to someone from the life before.</summary>
    public void LookBack(Cultivator cultivator)
    {
        cultivator.Remembered.RemoveAll(r => !r.Figure.IsAlive && r.Tie != "tie.killer");
        if (cultivator.God is not { EndedEvent: null } god || cultivator.Deeds == MostDeeds || cultivator.Remembered.Count == 0
            || !cultivator.Dice.ChancePermille(DeedOdds))
        {
            return;
        }
        (Figure figure, string tie) = cultivator.Remembered[0];
        cultivator.Remembered.RemoveAt(0);
        cultivator.Deeds++;
        HistoryEvent ascent = cultivator.LastEvent!;
        if (tie == "tie.killer")
        {
            Avenge(cultivator, god, figure);
        }
        else if (tie == "tie.rival" && cultivator.Figure.Traits["cruelty"] >= Cruel)
        {
            Story.Kill(figure, "event.god_remembers", 75, [("god", god)], [("variant", "old_enemy")], [ascent]);
        }
        else
        {
            string variant = tie switch { "tie.forgotten" => "forgotten", "tie.rival" => "mercy", _ => "gift" };
            Tell("event.god_remembers", 60, [("figure", figure), ("god", god)], [("variant", variant), ("tie_key", tie)], [ascent], figure.Home);
            // Who was not known by the god they had loved will not pray again.
            figure.Traits["piety"] = variant == "forgotten" ? 0 : 100;
            if (variant == "gift")
            {
                figure.Renown += 30;
            }
        }
    }

    /// <summary>The wrong that made a mortal set out is paid for, if there is still someone to pay.</summary>
    private void Avenge(Cultivator cultivator, Deity god, Figure killer)
    {
        Figure lost = cultivator.Motive!.Lost!;
        HistoryEvent?[] causes = [cultivator.LastEvent, cultivator.Motive.Why, killer.DeathEvent];
        if (killer.IsAlive)
        {
            Story.Kill(killer, "event.god_remembers", 80, [("god", god), ("lost", lost)], [("variant", "vengeance")], causes);
        }
        else if (cultivator.Figure.Traits["cruelty"] >= Cruel
            && KinOf(killer, "link.child").FirstOrDefault(c => c != cultivator.Figure) is { } child)
        {
            Story.Kill(child, "event.god_remembers", 80, [("god", god), ("lost", lost), ("killer", killer)], [("variant", "blood_debt")], causes);
        }
        else
        {
            Tell("event.god_remembers", 60, [("god", god), ("lost", lost), ("killer", killer)], [("variant", "too_late")], causes, killer.Home);
        }
    }

    private IEnumerable<Figure> KinOf(Figure figure, string link) =>
        figure.Links.Where(l => l.Type == link && l.Other.IsAlive).Select(l => l.Other);

    private static bool Has(HistoryEvent e, string role, Figure figure) => Array.Exists(e.Participants, p => p.Role == role && p.Subject == figure);
}
