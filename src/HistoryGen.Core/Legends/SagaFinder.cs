namespace HistoryGen.Core.Legends;

/// <summary>Finds the houses whose rulers hand a burden down to each other.</summary>
internal sealed class SagaFinder(Facts facts, Ties ties, TaleFinder tales)
{
    private const int LeastReigns = 3;

    /// <summary>Rulers who suffered the burden or did something about it.</summary>
    private const int LeastTouched = 2;

    /// <summary>A feud is common, so it takes more to make a story, and it is over after so many quiet years.</summary>
    private const int LeastTouchedByFeud = 3;
    private const int QuietYears = 15;

    /// <summary>In a longer story, reigns in which nothing came of the burden are left out.</summary>
    private const int MostReigns = 8;

    private const int MostScenes = 5;

    /// <summary>A life beside the throne is told if it has something to do with so many rulers, and enough of its own to tell.</summary>
    private const int LeastRulers = 2;
    private const int LeastOfLife = 4;
    private const int MostOfLife = 7;
    private const int Grave = 4;

    private static readonly HashSet<string> Thrones = ["event.dynasty_founded", "event.seized_throne", "event.succeeded"];

    private static readonly HashSet<string> Strikes = ["event.curse_death", "event.curse_hunger", "event.curse_whisper"];

    private static readonly HashSet<string> CurseEvents =
        [.. Strikes, "event.curse_defied", "event.curse_ended", "event.curse_returned", "event.oath_renewed", "event.oath_spurned"];

    /// <summary>Harm that divides a house, if both are of it.</summary>
    private static readonly HashSet<string> KinHarm =
    [
        "event.deposed", "event.executed", "event.exiled", "event.murdered", "event.rebellion", "event.slain_in_duel", "event.usurpation",
    ];

    /// <summary>The answer of a ruler to a plot is no crime against the family.</summary>
    private static readonly HashSet<string> Punishments = ["event.executed", "event.exiled"];

    /// <summary>What one realm does to another. The first role is the one who does it.</summary>
    private static readonly Dictionary<string, (string By, string To)> Hostile = new()
    {
        ["event.food_raid"] = ("civ", "victim"),
        ["event.grain_refused"] = ("civ", "to"),
        ["event.guest_slain"] = ("civ", "from"),
        ["event.raid"] = ("attacker", "defender"),
        ["event.site_captured"] = ("civ", "loser"),
        ["event.war_declared"] = ("attacker", "defender"),
    };

    /// <summary>What ends a feud, if nothing follows. A treaty alone does not.</summary>
    private static readonly Dictionary<string, (string By, string To)> Friendly = new()
    {
        ["event.alliance_formed"] = ("party_a", "party_b"),
        ["event.alliance_sworn"] = ("party_a", "party_b"),
        ["event.grain_given"] = ("civ", "to"),
        ["event.oath_renewed"] = ("civ", "to"),
    };

    private static readonly Dictionary<string, (string By, string To)> Treaties = new() { ["event.peace_treaty"] = ("party_a", "party_b") };

    /// <summary>One time on the throne, with the ids of the first event of it and of the first after it.</summary>
    private sealed record Term(int Ruler, int Start, int? End, int From, int Until);

    /// <summary>The best first, one for each house at most. Many worlds have none.</summary>
    public List<Saga> Find(int count) =>
    [
        .. facts["dynasty"].Select(Write).OfType<Saga>().OrderByDescending(s => s.Score).ThenBy(s => s.House).Take(count),
    ];

    private Saga? Write(Fact house)
    {
        int id = house.Number("dynasty_id");
        int realm = house.Number("entity_id");
        Term[] terms = TermsOf(id, realm);
        if (terms.Length < LeastReigns)
        {
            return null;
        }
        Fact[] events = [.. facts.ChronicleEvents.Where(e => IdOf(e) >= terms[0].From && IdOf(e) < terms[^1].Until)];
        return ((Saga?[])[WriteCurse(id, terms), WriteBlood(house, terms, events), .. EnemiesOf(realm, events).Select(e => WriteFeud(house, realm, e, terms, events))])
            .OfType<Saga>().MaxBy(s => s.Score);
    }

    /// <summary>Those of the house who sat on the throne in the chronicle, each until the next one took it.</summary>
    private Term[] TermsOf(int house, int realm)
    {
        var starts = new List<(int Ruler, int Start, int? End, int From)>();
        foreach (Fact reign in ties.ReignsOf(realm).Where(r => (r.NumberOrNull("end_year") ?? facts.EndYear) >= 1 && facts.Get("figure", r.Number("figure_id")).NumberOrNull("dynasty_id") == house))
        {
            int ruler = reign.Number("figure_id");
            int from = facts.ChronicleOf(ruler).FirstOrDefault(e => Thrones.Contains(e.Text("type")) && e.Number("year") == reign.Number("start_year")
                && Is(e, "figure", "figure", ruler)) is { } crowned ? IdOf(crowned) : 0;
            starts.Add((ruler, reign.Number("start_year"), reign.NumberOrNull("end_year"), from));
        }
        starts = [.. starts.OrderBy(s => s.From).ThenBy(s => s.Start)];
        // A stranger may have ruled in between.
        int EndOf(int i) => i + 1 < starts.Count ? starts[i + 1].From
            : starts[i].End is { } end ? facts.ChronicleEvents.Where(e => e.Number("year") > end).Select(IdOf).DefaultIfEmpty(int.MaxValue).First() : int.MaxValue;
        return [.. starts.Select((s, i) => new Term(s.Ruler, s.Start, s.End, s.From, EndOf(i)))];
    }

    private Saga? WriteCurse(int house, Term[] terms)
    {
        if (CurseOf(house) is not { Length: > 0 } origin)
        {
            return null;
        }
        // A strike of hunger names the ruler and the realm, and not the house.
        Fact[] burden = [.. terms.SelectMany(t => facts.ChronicleOf(t.Ruler)).Concat(facts.EventsOf("dynasty", house)).Distinct()
            .Where(e => CurseEvents.Contains(e.Text("type"))).OrderBy(IdOf)];
        BurdenPart PartOf(Term term, Fact[] own)
        {
            bool Has(string type) => own.Any(e => e.Text("type") == type);
            return Has("event.curse_returned") ? BurdenPart.Returned
                : Has("event.oath_renewed") ? BurdenPart.Ended
                : Has("event.curse_defied") ? BurdenPart.Worsened
                : Has("event.oath_spurned") ? BurdenPart.Tried
                : own.Any(e => Strikes.Contains(e.Text("type"))) ? BurdenPart.Suffered
                : BurdenPart.Carried;
        }
        return Compose(house, Burden.Curse, null, origin, terms, burden, PartOf, 15);
    }

    private Saga? WriteBlood(Fact house, Term[] terms, Fact[] events)
    {
        int id = house.Number("dynasty_id");
        bool IsKin(int figure) => facts.Get("figure", figure).NumberOrNull("dynasty_id") == id;
        var harms = events.Where(e => KinHarm.Contains(e.Text("type"))).Select(e => (Event: e, Harm: tales.HarmIn(e)))
            .Where(h => h.Harm is var (by, to) && IsKin(by) && IsKin(to)).Select(h => (h.Event, h.Harm!.Value.By)).ToArray();
        var crimes = harms.Where(h => !Punishments.Contains(h.Event.Text("type"))).ToArray();
        if (harms.Length < LeastTouched || crimes.Length == 0)
        {
            return null;
        }
        int first = crimes[0].By;
        // Whoever takes the throne from a relative does it in the reign of that relative.
        BurdenPart PartOf(Term term, Fact[] own) =>
            crimes.Any(c => c.By == term.Ruler) ? term.Ruler == first ? BurdenPart.Began : BurdenPart.Worsened
            : own.Length > 0 ? BurdenPart.Suffered
            : BurdenPart.Carried;
        return Compose(id, Burden.Blood, null, OriginOf(house), terms, [.. harms.Select(h => h.Event)], PartOf, 8);
    }

    private Saga? WriteFeud(Fact house, int realm, int enemy, Term[] terms, Fact[] events)
    {
        bool IsBetween(Fact e, Dictionary<string, (string By, string To)> kinds) => kinds.TryGetValue(e.Text("type"), out (string By, string To) roles)
            && ((Is(e, roles.By, "entity", realm) && Is(e, roles.To, "entity", enemy)) || (Is(e, roles.By, "entity", enemy) && Is(e, roles.To, "entity", realm)));
        Fact[] harms = [.. events.Where(e => IsBetween(e, Hostile))];
        // Without a war it is only bad neighbours.
        if (harms.Count(e => e.Text("type") == "event.war_declared") < LeastTouched)
        {
            return null;
        }
        Fact last = harms[^1];
        int? fall = facts.Get("entity", enemy).NumberOrNull("ended_event_id");
        Fact? end = events.FirstOrDefault(e => IdOf(e) > IdOf(last) && (IdOf(e) == fall || IsBetween(e, Friendly)
            || (e.Number("year") <= facts.EndYear - QuietYears && IsBetween(e, Treaties))));
        // A ruler can inherit a war, and fall in it, without anything new between the two realms.
        (int From, int To)[] wars = [.. harms.Where(e => e.Text("type") == "event.war_declared" && e.Has("collection_id"))
            .Select(e => (IdOf(e), events.Where(o => o.NumberOrNull("collection_id") == e.Number("collection_id")).Max(IdOf)))];
        BurdenPart PartOf(Term term, Fact[] own)
        {
            bool attacked = own.Any(e => Hostile.TryGetValue(e.Text("type"), out (string By, string To) roles) && Is(e, roles.By, "entity", realm));
            return end is not null && own.Contains(end) ? BurdenPart.Ended
                : own.Contains(harms[0]) ? BurdenPart.Began
                : attacked ? BurdenPart.Worsened
                : own.Length > 0 || wars.Any(w => w.From < term.Until && w.To >= term.From) ? BurdenPart.Suffered
                : BurdenPart.Carried;
        }
        return Compose(house.Number("dynasty_id"), Burden.Feud, enemy, OriginOf(house), terms, end is null ? harms : [.. harms, end], PartOf, 0);
    }

    /// <summary>How the house came to the throne, or how the curse came to it, which is older.</summary>
    private Fact[] OriginOf(Fact house)
    {
        if (CurseOf(house.Number("dynasty_id")) is { Length: > 0 } curse)
        {
            return curse;
        }
        return house.NumberOrNull("founded_event_id") is { } id && facts.Get("event", id) is var founded && founded.Number("era") != 1 ? [founded] : [];
    }

    private Fact[] CurseOf(int house) =>
        facts.EventsOf("dynasty", house).FirstOrDefault(e => e.Text("type") == "event.curse_borne") is { } borne
            && facts.CausesOf(borne).FirstOrDefault(c => c.Text("type") == "event.cursed") is { } cursed ? [.. facts.CausesOf(cursed), cursed, borne] : [];

    private IEnumerable<int> EnemiesOf(int realm, Fact[] events) => events.Where(e => e.Text("type") == "event.war_declared")
        .Select(e => (A: EntityIn(e, "attacker"), B: EntityIn(e, "defender"))).Where(w => w.A == realm || w.B == realm)
        .Select(w => w.A == realm ? w.B : w.A).OfType<int>().Distinct();

    /// <param name="burden">The events that belong to it, in the order of reading.</param>
    /// <param name="partOf">What a ruler did with it, from those that fall in the reign.</param>
    private Saga? Compose(int house, Burden kind, int? enemy, Fact[] origin, Term[] terms, Fact[] burden, Func<Term, Fact[], BurdenPart> partOf, int bonus)
    {
        var reigns = new List<Reign>();
        foreach (Term term in terms)
        {
            Fact[] own = [.. burden.Where(e => IdOf(e) >= term.From && IdOf(e) < term.Until)];
            BurdenPart part = partOf(term, own);
            part = part == BurdenPart.Carried && reigns.FindLast(r => r.Part is BurdenPart.Ended or BurdenPart.Returned)?.Part == BurdenPart.Ended ? BurdenPart.Free : part;
            reigns.Add(new Reign(term.Ruler, term.Start, term.End, part, ScenesOf(term, own)));
        }
        int touched = reigns.Count(r => r.Part is not (BurdenPart.Carried or BurdenPart.Free));
        if (touched < (kind == Burden.Feud ? LeastTouchedByFeud : LeastTouched))
        {
            return null;
        }
        int parts = reigns.Select(r => r.Part).Distinct().Count();
        int score = bonus + (touched * 10) + (parts * 5) + (8 * reigns.Count(r => r.Part is BurdenPart.Ended or BurdenPart.Returned));
        if (reigns.Count > MostReigns)
        {
            reigns = [.. reigns.Where((r, i) => r.Part != BurdenPart.Carried || i == reigns.Count - 1)];
        }
        return new Saga(house, kind, enemy, origin, reigns, FindShadow(terms, reigns), score);
    }

    /// <summary>The one whose life did the most to tie the reigns together, or null.</summary>
    private Shadow? FindShadow(Term[] terms, List<Reign> reigns)
    {
        HashSet<int> told = [.. reigns.SelectMany(r => r.Scenes).Select(IdOf)];
        int[] rulers = [.. reigns.Select(r => r.Ruler)];
        // With whom each of the others shared an event while that ruler was on the throne.
        var met = new Dictionary<int, HashSet<int>>();
        foreach (Term term in terms.Where(t => rulers.Contains(t.Ruler)))
        {
            foreach (int other in facts.ChronicleOf(term.Ruler).Where(e => IdOf(e) >= term.From && IdOf(e) < term.Until).SelectMany(tales.PeopleIn)
                .Where(p => !Array.Exists(terms, t => t.Ruler == p)))
            {
                if (!met.TryGetValue(other, out HashSet<int>? known))
                {
                    met[other] = known = [];
                }
                known.Add(term.Ruler);
            }
        }
        (Shadow Shadow, int Score)? best = null;
        foreach ((int figure, HashSet<int> known) in met.Where(m => m.Value.Count >= LeastRulers).OrderBy(m => m.Key))
        {
            int? death = facts.Get("figure", figure).NumberOrNull("death_event_id");
            // What they did with or to a ruler ties the reigns together, and the rest is only their own.
            bool IsShared(Fact e) => tales.PeopleIn(e).Any(known.Contains);
            Fact[] own = [.. facts.ChronicleOf(figure).Where(e => tales.WeightOf(e, figure) > 2)];
            if (own.Count(IsShared) < LeastRulers)
            {
                continue;
            }
            (Fact Event, int Weight)[] life =
            [
                .. facts.ChronicleOf(figure).Where(e => !told.Contains(IdOf(e)))
                    .Select(e => (Event: e, Weight: Math.Max(tales.WeightOf(e, figure), IdOf(e) == death ? Grave : 0))).Where(e => e.Weight > 2)
                    .Select(e => (e.Event, Weight: e.Weight + (IsShared(e.Event) ? Grave : 0)))
                    .OrderByDescending(e => IdOf(e.Event) == death).ThenByDescending(e => e.Weight).ThenBy(e => IdOf(e.Event))
                    .DistinctBy(e => e.Event.Text("type")).Take(MostOfLife),
            ];
            int score = life.Sum(e => e.Weight) + (own.Count(IsShared) * Grave) + (known.Count * 8);
            if (life.Length >= LeastOfLife && score > (best?.Score ?? 0))
            {
                best = (new Shadow(figure, [.. rulers.Where(known.Contains).Distinct()], [.. WithPremises(life.Select(e => e.Event)).Where(e => !told.Contains(IdOf(e))).OrderBy(IdOf)]), score);
            }
        }
        return best?.Shadow;
    }

    /// <summary>What the burden did in a reign, the rest that mattered most to the ruler, and how it ended.</summary>
    private Fact[] ScenesOf(Term term, Fact[] burden)
    {
        const int OfBurden = 20;
        const int Death = 15;
        var weights = new Dictionary<Fact, int>();
        // The same thing again and again is told twice.
        foreach (Fact e in burden.GroupBy(e => e.Text("type")).SelectMany(g => g.Take(2)))
        {
            weights[e] = OfBurden + e.Number("importance") / 10;
        }
        foreach (Fact e in facts.ChronicleOf(term.Ruler).Where(e => IdOf(e) > term.From && IdOf(e) < term.Until && !Thrones.Contains(e.Text("type")))
            .OrderByDescending(e => tales.WeightOf(e, term.Ruler)).ThenBy(IdOf).DistinctBy(e => e.Text("type")))
        {
            weights.TryAdd(e, tales.WeightOf(e, term.Ruler));
        }
        if (facts.Get("figure", term.Ruler).NumberOrNull("death_event_id") is { } death && death >= term.From && death < term.Until)
        {
            weights[facts.Get("event", death)] = OfBurden + Death;
        }
        return
        [
            .. WithPremises(weights.Where(w => w.Value > 2).OrderByDescending(w => w.Value).ThenBy(w => IdOf(w.Key)).Take(MostScenes).Select(w => w.Key))
                .Where(e => IdOf(e) >= term.From).OrderBy(IdOf),
        ];
    }

    private IEnumerable<Fact> WithPremises(IEnumerable<Fact> scenes) => scenes.SelectMany(e => tales.PremisesOf(e).Append(e)).Distinct();

    private int? EntityIn(Fact e, string role) => facts.ParticipantsOf(e).FirstOrDefault(p => p.Text("role") == role && p.Text("kind") == "entity")?.Number("ref_id");

    private bool Is(Fact e, string role, string kind, int id) =>
        facts.ParticipantsOf(e).Any(p => p.Text("role") == role && p.Text("kind") == kind && p.Number("ref_id") == id);

    private static int IdOf(Fact e) => e.Number("event_id");
}
