namespace HistoryGen.Core.Legends;

/// <summary>
/// Weaves the outline of a novel from tales that share people and events. One tale leads, and others join it
/// as long as their heroes stand in each other's way.
/// </summary>
internal sealed class NovelFinder(Facts facts, Ties ties, TaleFinder tales)
{
    private const int LeastVoices = 3;
    private const int MostVoices = 4;

    /// <summary>So many of the best tales are tried as the one that leads.</summary>
    private const int Leads = 25;

    /// <summary>A voice brings at least so many scenes that nobody else has told.</summary>
    private const int LeastOwn = 4;

    private const int LeastScenes = 14;
    private const int MostScenes = 44;
    private const int MostInChapter = 4;

    /// <summary>Scenes further apart than this do not share a chapter.</summary>
    private const int ChapterYears = 3;

    /// <summary>A scene that means as much as this to someone is a heavy one.</summary>
    private const int Heavy = 4;

    /// <summary>What everything runs towards has to mean this much to someone, if there is such a scene.</summary>
    private const int Grave = 6;

    /// <summary>
    /// A murder or a duel weighs more than an old oath, and nearly every history has one. This much is added for what
    /// settles an oath, a curse or a theft, so that it wins if the stakes are close, and taken from
    /// what came to nothing.
    /// </summary>
    private const int Rare = 5;

    /// <summary>
    /// Murders, thrones and secrets are in nearly every history. A novel about something rarer is told instead of
    /// the best one if it is worth at least so many percent of it. The rarer, the less it has to be worth.
    /// </summary>
    private static readonly Dictionary<NovelTheme, int> Close = new()
    {
        [NovelTheme.Hunger] = 65,
        [NovelTheme.Heresy] = 70,
        [NovelTheme.Curse] = 65,
        [NovelTheme.Relic] = 65,
        [NovelTheme.Law] = 92,
        [NovelTheme.Oath] = 90,
        [NovelTheme.Heaven] = 95,
    };

    /// <summary>A novel about something that no earlier one is about is told instead of the best if it is worth so many percent of it.</summary>
    private const int Fresh = 70;

    /// <summary>A longer history has a novel for each age of about this length.</summary>
    private const int YearsOfAge = 200;

    /// <summary>So many other scenes are about the same thing as the climax of a rare novel.</summary>
    private const int LeastEchoes = 1;

    /// <summary>Someone younger cannot carry a chapter.</summary>
    private const int LeastAge = 6;

    /// <summary>What two voices do to each other makes a novel of tales that would only lie side by side.</summary>
    private const int Harm = 12;
    private const int Meeting = 6;

    /// <summary>A scene that two people both care about is a meeting.</summary>
    private const int Shared = 3;

    /// <summary>What a voice brings alone counts up to this.</summary>
    private const int MostOwn = 40;

    /// <summary>A chapter with fewer scenes than this has room for more.</summary>
    private const int FullChapter = 3;

    /// <summary>What only says that something else is about to happen.</summary>
    private static readonly string[] TooSmall = ["event.challenged"];

    /// <summary>What begins something can hurt a lot, but nothing runs towards it.</summary>
    private static readonly string[] Openings =
    [
        "event.ambition", "event.artifact_inherited", "event.befriended", "event.blackmail", "event.hunger_oath", "event.married", "event.path_taken", "event.plot_formed",
        "event.quarrel", "event.quest_begun", "event.fled_to", "event.secret_learned", "event.secret_passed", "event.vow", "event.vow_left",
    ];

    /// <summary>What an old oath, a curse or a stolen treasure comes to in the end.</summary>
    private static readonly string[] Settling =
    [
        "event.artifact_recovered", "event.curse_death", "event.curse_defied", "event.curse_returned", "event.oath_broken", "event.oath_kept",
        "event.oath_renewed", "event.vow_kept", "event.vow_lost",
    ];

    /// <summary>What came to nothing. Any other blow is a better end for it all if the stakes are close.</summary>
    private static readonly string[] Missed = ["event.murder_failed", "event.theft_foiled"];

    private static readonly string[] Truths = ["event.murder_discovered", "event.secret_told", "event.confessed", "event.truth_told"];
    private static readonly string[] Knowing = ["event.secret_learned", "event.secret_passed", "event.vow"];

    private ILookup<int, Fact>? _bonds;

    /// <summary>
    /// The best novel of each age of a long history, in the order of time. A history of up to two centuries is one age.
    /// Nobody is a voice in two of them. An age in which no tales are tied closely enough has none.
    /// </summary>
    public IReadOnlyList<Novel> Find()
    {
        int ages = Math.Max(1, (facts.EndYear + YearsOfAge - 1) / YearsOfAge);
        var novels = new List<Novel>();
        for (int age = 0; age < ages; age++)
        {
            HashSet<int> known = [.. novels.SelectMany(n => n.Voices)];
            Tale[] free = [.. tales.All.Where(t => !known.Contains(t.Hero))];
            Tale[] leads = ages == 1 ? free : [.. free.Where(t => (Math.Max(1, t.Scenes[t.Turn].Number("year")) - 1) * ages / facts.EndYear == age)];
            if (FindAmong(leads, free, [.. novels.Select(n => n.Theme)]) is { } novel)
            {
                novels.Add(novel);
            }
        }
        return novels;
    }

    /// <param name="leads">One of these leads the novel. The best come first.</param>
    /// <param name="all">Anyone who may join it.</param>
    /// <param name="themes">What the novels of earlier ages are about.</param>
    private Novel? FindAmong(Tale[] leads, Tale[] all, HashSet<NovelTheme> themes)
    {
        (Tale[] Strands, int Score)[] found = [.. leads.Take(Leads).Select(lead => Gather(lead, all)).Where(g => g.Strands.Length >= LeastVoices)
            .OrderByDescending(g => g.Score)];
        if (found.Length == 0 || Weave(found[0].Strands) is not { } best)
        {
            return null;
        }
        // What is rare gives way only to something rarer.
        int limit = IsRare(best) && !themes.Contains(best.Theme) ? Close[best.Theme] : int.MaxValue;
        int least = Close.Values.Min();
        (Novel Novel, int Worth)[] others = [.. found.Skip(1).Select(g => (g.Strands, Worth: g.Score * 100 / found[0].Score)).TakeWhile(g => g.Worth >= least)
            .Select(g => (Novel: Weave(g.Strands)!, g.Worth)).Where(g => g.Novel is not null && !themes.Contains(g.Novel.Theme))];
        return others.Where(g => IsRare(g.Novel) && g.Worth >= Close[g.Novel.Theme] && Close[g.Novel.Theme] < limit).OrderBy(g => Close[g.Novel.Theme]).Select(g => g.Novel).FirstOrDefault()
            ?? (themes.Contains(best.Theme) ? others.Where(g => g.Worth >= Fresh).Select(g => g.Novel).FirstOrDefault() : null) ?? best;
    }

    /// <summary>Whether a novel is about something rare from early on, and not only in its last great scene.</summary>
    private bool IsRare(Novel novel)
    {
        if (!Close.ContainsKey(novel.Theme))
        {
            return false;
        }
        HashSet<(string, int)> matter = MatterOf(novel.Climax, novel.Theme);
        return novel.Chapters.SelectMany(c => c.Scenes).Count(s => s != novel.Climax && NovelThemes.Of(s, facts) == novel.Theme && MatterOf(s, novel.Theme).Overlaps(matter)) >= LeastEchoes;
    }

    /// <summary>
    /// What a scene has to share with another to be about the same thing: the relic, the realm that starves or keeps
    /// a law, the teaching, the cursed house, or those who swore.
    /// </summary>
    private HashSet<(string, int)> MatterOf(Fact scene, NovelTheme theme)
    {
        string[] kinds = theme switch
        {
            NovelTheme.Relic => ["artifact"],
            NovelTheme.Hunger => ["entity"],
            NovelTheme.Heresy => ["figure", "entity"],
            _ => ["figure", "dynasty"],
        };
        return [.. facts.ParticipantsOf(scene).Select(p => (p.Text("kind"), p.Number("ref_id"))).Where(p => kinds.Contains(p.Item1))];
    }

    /// <summary>Adds the tale that brings the most to those that are there, until none brings enough.</summary>
    private (Tale[] Strands, int Score) Gather(Tale lead, Tale[] all)
    {
        List<Tale> strands = [lead];
        HashSet<Fact> told = [.. lead.Scenes];
        int score = Math.Min(MostOwn, lead.Score);
        while (strands.Count < MostVoices)
        {
            // Whoever never meets a voice cannot join.
            HashSet<int> near = [.. strands.SelectMany(s => facts.ChronicleOf(s.Hero).Where(e => tales.WeightOf(e, s.Hero) >= Shared)).SelectMany(tales.WeightsIn).Select(w => w.Figure)];
            (Tale Tale, int Gain) next = all.Where(t => near.Contains(t.Hero) && strands.TrueForAll(s => s.Hero != t.Hero)).Select(t => (t, GainOf(t, strands, told)))
                .OrderByDescending(t => t.Item2).ThenBy(t => t.t.Hero).FirstOrDefault();
            if (next.Gain <= 0)
            {
                break;
            }
            strands.Add(next.Tale);
            told.UnionWith(next.Tale.Scenes);
            score += next.Gain;
        }
        return ([.. strands], score);
    }

    /// <summary>What a tale adds: scenes of its own, and what its hero has to do with the voices. 0 if it does not belong.</summary>
    private int GainOf(Tale tale, List<Tale> strands, HashSet<Fact> told)
    {
        Fact[] meetings = [.. facts.ChronicleOf(tale.Hero).Where(e => tales.WeightOf(e, tale.Hero) >= Shared
            && strands.Exists(s => tales.WeightOf(e, s.Hero) >= Shared))];
        int[] own = [.. tale.Scenes.Where(s => !told.Contains(s)).Select(s => tales.WeightOf(s, tale.Hero)).Where(w => w > 0)];
        if (own.Length < LeastOwn)
        {
            return 0;
        }
        int harms = meetings.Count(e => tales.HarmIn(e) is { } harm && (harm.By == tale.Hero || harm.To == tale.Hero)
            && strands.Exists(s => s.Hero == harm.By || s.Hero == harm.To));
        // To meet once in passing is not enough.
        return meetings.Length + harms < 2 ? 0 : Math.Min(MostOwn, own.Sum()) + (Meeting * meetings.Length) + (Harm * harms);
    }

    private Novel? Weave(Tale[] strands)
    {
        int[] voices = [.. strands.Select(s => s.Hero)];
        Fact[] scenes = ChooseScenes(strands, voices);
        Fact[] old = [.. scenes.Where(s => s.Number("era") != 1 || voices.All(v => BornIn(v) > s.Number("year") - LeastAge))];
        Fact[] plot = [.. scenes.Except(old)];
        if (plot.Length < LeastScenes)
        {
            return null;
        }
        int climax = FindClimax(plot, strands, voices);
        int knot = FindKnot(plot, strands, voices, climax);
        int year = plot[climax].Number("year");
        int after = Array.FindIndex(plot, climax, s => s.Number("year") > year + 1) is >= 0 and var i ? i : plot.Length;
        (int? Voice, Fact Scene)[] seen = [.. ChooseVoices(plot, strands, voices)];

        (NovelPartKind Kind, List<(int? Voice, List<Fact> Scenes)> Chapters)[] parts =
        [
            (NovelPartKind.Prologue, old.Length == 0 ? [] : [(null, [.. old])]),
            (NovelPartKind.Beginning, Divide(seen[..knot])),
            (NovelPartKind.Knot, Divide(seen[knot..climax])),
            (NovelPartKind.Reckoning, Divide(seen[climax..after])),
            (NovelPartKind.After, Divide(seen[after..])),
        ];
        (int? Voice, List<Fact> Scenes)[] order = [.. parts.SelectMany(p => p.Chapters)];
        FillThin(order, voices);
        var chapterOf = new Dictionary<Fact, int>();
        for (int c = 0; c < order.Length; c++)
        {
            order[c].Scenes.ForEach(s => chapterOf[s] = c);
        }
        var warned = new HashSet<(int?, Fact)>();
        var chapters = new List<NovelChapter>();
        foreach ((int? voice, List<Fact> own) in order)
        {
            Fact? hidden = voice is { } v ? order.Take(chapters.Count + 1).SelectMany(c => c.Scenes).FirstOrDefault(s => IsHidden(s, v, own[^1]) && !warned.Contains((v, s))) : null;
            if (hidden is not null)
            {
                warned.Add((voice, hidden));
            }
            chapters.Add(new(voice, own, hidden, ReturnOf(own, chapters.Count, chapterOf, order), BondIn(own, chapters.Count, order)));
        }
        int first = 0;
        var told = new List<NovelPart>();
        foreach ((NovelPartKind kind, List<(int?, List<Fact>)> some) in parts.Where(p => p.Chapters.Count > 0))
        {
            told.Add(new(kind, chapters.GetRange(first, some.Count)));
            first += some.Count;
        }
        return new Novel(strands, told, plot[climax], NovelThemes.Of(plot[climax], facts));
    }

    /// <summary>What the voices do and suffer, and what it follows from. The fates of others are left to their own tales.</summary>
    private Fact[] ChooseScenes(Tale[] strands, int[] voices)
    {
        int WeightFor(Fact e) => voices.Max(v => tales.WeightOf(e, v));
        HashSet<Fact> all = [.. strands.SelectMany(s => s.Scenes)];
        // Where two voices meet is told, even if it was too small for their own tales.
        all.UnionWith(voices.SelectMany(facts.ChronicleOf).Where(e => voices.Count(v => tales.WeightOf(e, v) >= Shared) > 1));
        HashSet<Fact> kept = [.. all.Where(e => WeightFor(e) > 1).OrderByDescending(WeightFor).ThenByDescending(e => voices.Count(v => tales.WeightOf(e, v) > 0))
            .ThenBy(IdOf).Take(MostScenes)];
        kept.UnionWith(kept.SelectMany(facts.CausesOf).Where(all.Contains).ToArray());
        tales.AddPremises(kept);
        kept.UnionWith(all.Where(e => e.Number("era") != 1));
        // What nobody who still lives has a part in, and what leads to nothing, is no scene for them.
        kept.RemoveWhere(e => VoicesAt(e, voices) is { Length: > 0 } there && there.All(v => tales.WeightOf(e, v) == 0) && !facts.EffectsOf(e).Any(kept.Contains));
        return [.. tales.WithoutRepeats(kept.OrderBy(IdOf))];
    }

    /// <summary>The scene well past the middle, and not at the very end, in which the most is at stake for the most voices.</summary>
    private int FindClimax(Fact[] plot, Tale[] strands, int[] voices)
    {
        int StakesOf(Fact e) => voices.Sum(v => tales.WeightOf(e, v)) + (strands.Any(s => s.Scenes[s.Turn] == e) ? Heavy : 0)
            + (Meeting * (voices.Count(v => tales.WeightOf(e, v) >= Shared) - 1)) + (Settling.Contains(e.Text("type")) ? Rare : 0) - (Missed.Contains(e.Text("type")) ? Rare : 0);
        int from = plot.Length * 3 / 5;
        return Enumerable.Range(from, plot.Length - from - 2).OrderBy(i => Openings.Contains(plot[i].Text("type")))
            .ThenByDescending(i => voices.Max(v => tales.WeightOf(plot[i], v)) >= Grave).ThenByDescending(i => StakesOf(plot[i])).First();
    }

    /// <summary>The first heavy blow after the opening. From there on nobody can go back.</summary>
    private int FindKnot(Fact[] plot, Tale[] strands, int[] voices, int climax)
    {
        int from = plot.Length / 5;
        int found = Array.FindIndex(plot, from, climax - from, e => strands.Any(s => s.Scenes[s.Turn] == e)
            || (tales.HarmIn(e) is { } harm && voices.Contains(harm.By) && voices.Contains(harm.To) && voices.Max(v => tales.WeightOf(e, v)) > Heavy));
        return found >= 0 ? found : (from + climax) / 2;
    }

    /// <summary>
    /// Each scene goes to the one it means the most to. If it means as good as the same to two, the one who
    /// had less of the novel so far gets it.
    /// </summary>
    private IEnumerable<(int? Voice, Fact Scene)> ChooseVoices(Fact[] plot, Tale[] strands, int[] voices)
    {
        Dictionary<int, int> shares = voices.ToDictionary(v => v, _ => 0);
        foreach (Fact scene in plot)
        {
            (int Voice, int Weight)[] there = [.. VoicesAt(scene, voices).Select(v => (v, tales.WeightOf(scene, v)))];
            int most = there.Select(t => t.Weight).DefaultIfEmpty().Max();
            // Someone who is not there hears of it. The first whom it touches later, or else the one to whose tale it belongs.
            Fact[] later = most > 0 ? [] : [.. facts.EffectsOf(scene).Where(plot.Contains).Reverse()];
            int[] able = most > 0 ? [.. there.Where(t => t.Weight >= Math.Max(1, most - 1)).Select(t => t.Voice)]
                : [.. there.Select(t => t.Voice).OrderByDescending(v => Array.FindLastIndex(later, e => tales.WeightOf(e, v) > 0)).ThenByDescending(v => strands.First(s => s.Hero == v).Scenes.Contains(scene)).Take(1)];
            int? voice = able.Length == 0 ? null : able.MinBy(v => shares[v]);
            if (voice is { } chosen)
            {
                shares[chosen]++;
            }
            yield return (voice, scene);
        }
    }

    /// <summary>
    /// Chapters of a few scenes with one voice. Two voices may take turns, but nothing is told before what led
    /// to it, and nobody is met later than they already were.
    /// </summary>
    private List<(int? Voice, List<Fact> Scenes)> Divide(ReadOnlySpan<(int? Voice, Fact Scene)> seen)
    {
        var chapters = new List<(int? Voice, List<Fact> Scenes)>();
        foreach ((int? voice, Fact scene) in seen)
        {
            int open = chapters.FindLastIndex(c => c.Voice == voice);
            HashSet<int> people = [.. tales.PeopleIn(scene)];
            HashSet<Fact> causes = [.. facts.CausesOf(scene)];
            if (open >= 0 && chapters[open].Scenes.Count < MostInChapter && scene.Number("year") - chapters[open].Scenes[^1].Number("year") <= ChapterYears
                && chapters.Skip(open + 1).SelectMany(c => c.Scenes).All(s => !causes.Contains(s) && !tales.PeopleIn(s).Any(people.Contains)))
            {
                chapters[open].Scenes.Add(scene);
            }
            else
            {
                chapters.Add((voice, [scene]));
            }
        }
        return chapters;
    }

    /// <summary>
    /// A chapter of a single scene has too little to tell. It gets smaller things that its voice went through close
    /// to it, as long as they fall between the chapters around it.
    /// </summary>
    private void FillThin((int? Voice, List<Fact> Scenes)[] order, int[] voices)
    {
        HashSet<Fact> told = [.. order.SelectMany(c => c.Scenes)];
        for (int c = 0; c < order.Length; c++)
        {
            (int? voice, List<Fact> scenes) = order[c];
            if (voice is not { } v || scenes.Count >= FullChapter)
            {
                continue;
            }
            int from = order.Take(c).SelectMany(o => o.Scenes).Select(IdOf).DefaultIfEmpty(int.MinValue).Max();
            int to = order.Skip(c + 1).SelectMany(o => o.Scenes).Select(IdOf).DefaultIfEmpty(int.MaxValue).Min();
            // After the last scene of the novel comes only what follows from it.
            Fact? end = c == order.Length - 1 ? scenes[^1] : null;
            (int first, int last) = (scenes[0].Number("year") - ChapterYears, scenes[^1].Number("year") + ChapterYears);
            HashSet<string> types = [.. scenes.Select(s => s.Text("type")), .. TooSmall];
            Fact[] more = [.. facts.ChronicleOf(v).Where(e => IdOf(e) > from && IdOf(e) < to && e.Number("year") >= first && e.Number("year") <= last
                    && !told.Contains(e) && !types.Contains(e.Text("type")) && VoicesAt(e, voices).Contains(v)
                    && (end is null || IdOf(e) < IdOf(end) || facts.CausesOf(e).Contains(end)))
                .OrderByDescending(e => tales.WeightOf(e, v)).ThenByDescending(e => e.Number("importance")).ThenBy(IdOf)
                .DistinctBy(e => e.Text("type")).Take(FullChapter - scenes.Count)];
            told.UnionWith(more);
            scenes.AddRange(more);
            scenes.Sort((a, b) => IdOf(a).CompareTo(IdOf(b)));
        }
    }

    /// <summary>A murder that touches the voice, while they do not know whose deed it was at the time of a scene.</summary>
    private bool IsHidden(Fact murder, int voice, Fact now)
    {
        if (murder.Text("type") != "event.murdered" || IdOf(murder) > IdOf(now) || tales.PeopleIn(murder).Contains(voice))
        {
            return false;
        }
        Fact[] since = [.. facts.EffectsOf(murder).Where(e => IdOf(e) <= IdOf(now))];
        if (since.Any(e => Truths.Contains(e.Text("type")) || (Knowing.Contains(e.Text("type")) && tales.PeopleIn(e).Contains(voice))))
        {
            return false;
        }
        return since.Any(e => e.Text("type") == "event.wrongly_blamed" && tales.WeightOf(e, voice) > 0)
            || tales.PeopleIn(murder).Any(p => ties.Between(p, voice, murder.Number("year")) is not (Tie.None or Tie.Rival));
    }

    /// <summary>The later chapter with the heaviest consequence of this one, seen through other eyes.</summary>
    private int? ReturnOf(List<Fact> scenes, int self, Dictionary<Fact, int> chapterOf, (int? Voice, List<Fact> Scenes)[] order) => scenes.SelectMany(facts.EffectsOf)
        .Where(e => chapterOf.TryGetValue(e, out int c) && c > self + 1 && order[c].Voice is { } other && other != order[self].Voice && tales.WeightOf(e, other) >= Heavy)
        .OrderByDescending(e => tales.WeightOf(e, order[chapterOf[e]].Voice!.Value)).ThenBy(IdOf).Select(e => (int?)chapterOf[e]).FirstOrDefault();

    /// <summary>
    /// A marriage or friendship that begins in a chapter, with the worst that one of the two does to the other later on.
    /// A writer has to know of it from the start.
    /// </summary>
    private NovelBond? BondIn(List<Fact> scenes, int self, (int? Voice, List<Fact> Scenes)[] order)
    {
        var worst = new List<(NovelBond Bond, int Weight)>();
        foreach ((int a, int b) in scenes.SelectMany(BondsOf).Distinct())
        {
            for (int c = self + 1; c < order.Length; c++)
            {
                foreach (Fact e in order[c].Scenes.Where(e => IsBetrayal(e, a, b)))
                {
                    worst.Add((new NovelBond(a, b, c, e), Math.Max(tales.WeightOf(e, a), tales.WeightOf(e, b))));
                }
            }
        }
        return worst.OrderByDescending(w => w.Weight).ThenByDescending(w => w.Bond.Chapter).Select(w => w.Bond).FirstOrDefault();
    }

    private IEnumerable<(int, int)> BondsOf(Fact scene)
    {
        int id = IdOf(scene);
        if (scene.Text("type") is "event.married" or "event.befriended" && tales.PeopleIn(scene).ToArray() is [var one, var other])
        {
            return [(Math.Min(one, other), Math.Max(one, other))];
        }
        _bonds ??= facts["figure_link"].Where(l => l.Text("link_type") is "link.friend" or "link.spouse" && l.Has("cause_event_id")).ToLookup(l => l.Number("cause_event_id"));
        return _bonds[id]
            .Select(l => (l.Number("figure_id"), l.Number("other_figure_id"))).Select(p => (Math.Min(p.Item1, p.Item2), Math.Max(p.Item1, p.Item2)));
    }

    /// <summary>Whether one of two does the other grave harm, or loses all memory of them.</summary>
    private bool IsBetrayal(Fact e, int a, int b) => tales.HarmIn(e) is { } harm
        ? (harm == (a, b) || harm == (b, a)) && Math.Max(tales.WeightOf(e, a), tales.WeightOf(e, b)) >= Heavy
        : facts.ParticipantsOf(e).Any(p => p.Text("role") == "left") && facts.ParticipantsOf(e).Count(p => p.Text("kind") == "figure" && p.Number("ref_id") is var f && (f == a || f == b)) == 2;

    /// <summary>Those old enough and still in the world when a scene happens.</summary>
    private int[] VoicesAt(Fact scene, int[] voices) => [.. voices.Where(v => BornIn(v) + LeastAge <= scene.Number("year")
        && (facts.Get("figure", v).NumberOrNull("death_event_id") is not { } death || IdOf(scene) <= death || facts.Get("event", death).Text("type") == "event.ascended"))];

    private int BornIn(int figure) => facts.Get("figure", figure).Number("birth_year");

    private static int IdOf(Fact e) => e.Number("event_id");
}
