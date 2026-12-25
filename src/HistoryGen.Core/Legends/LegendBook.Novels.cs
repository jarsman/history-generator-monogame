namespace HistoryGen.Core.Legends;

/// <summary>The outline of a novel: tales that run into each other, chapter by chapter.</summary>
public sealed partial class LegendBook
{
    private const int MostLooseEnds = 6;

    private static readonly Dictionary<string, string> TitlesOfNovels = new()
    {
        ["event.ascended"] = "heaven",
        ["event.artifact_stolen"] = "relic",
        ["event.artifact_recovered"] = "relic",
        ["event.blackmail"] = "secret",
        ["event.blackmail_ended"] = "secret",
        ["event.burial_quarrel"] = "law",
        ["event.canon_written"] = "heaven",
        ["event.confessed"] = "secret",
        ["event.curse_death"] = "curse",
        ["event.curse_defied"] = "curse",
        ["event.curse_returned"] = "curse",
        ["event.curse_whisper"] = "curse",
        ["event.deposed"] = "throne",
        ["event.guest_slain"] = "law",
        ["event.heaven_challenged"] = "heaven",
        ["event.law_broken"] = "law",
        ["event.murdered"] = "blood",
        ["event.oath_broken"] = "oath",
        ["event.oath_renewed"] = "oath",
        ["event.rebellion"] = "throne",
        ["event.regency_kept"] = "throne",
        ["event.regent_ousted"] = "throne",
        ["event.rite_defied"] = "law",
        ["event.secret_told"] = "secret",
        ["event.seized_throne"] = "throne",
        ["event.slain_in_duel"] = "blood",
        ["event.slain_in_feud"] = "blood",
        ["event.truth_told"] = "secret",
        ["event.usurpation"] = "throne",
        ["event.vow"] = "oath",
        ["event.vow_kept"] = "oath",
        ["event.vow_left"] = "oath",
        ["event.vow_lost"] = "oath",
        ["event.wrongly_blamed"] = "secret",
    };

    private Novel? _novel;
    private bool _hasSoughtNovel;

    /// <summary>The best novel that lies in the history. A quiet world may have none.</summary>
    public Novel? FindNovel()
    {
        if (!_hasSoughtNovel)
        {
            (_novel, _hasSoughtNovel) = (new NovelFinder(Facts, Ties, Finder).Find(), true);
        }
        return _novel;
    }

    /// <summary>Named after what it runs towards, and after the realm where most of its voices live.</summary>
    public string TitleOf(Novel novel)
    {
        string what = TitlesOfNovels.GetValueOrDefault(novel.Climax.Text("type"), "people");
        int? realm = novel.Voices.Select(v => Facts.Get("figure", v).NumberOrNull("entity_id")).OfType<int>().GroupBy(r => r).MaxBy(g => g.Count())?.Key;
        return realm is null ? Phrases["novel.title"] : Sentence("novel.title_" + what, ("civ", Display("entity", realm.Value)));
    }

    /// <summary>How long it is, whose eyes it is told through and when, in one line.</summary>
    public string Summarize(Novel novel) => Sentence("novel.about", ("count", novel.Chapters.Count()), ("names", Phrases.Join(novel.Voices.Select(v => Display("figure", v)))),
        ("term", TermOf(novel.Chapters.SelectMany(c => c.Scenes).First(s => s.Number("era") == 1).Number("year"), novel.Chapters.SelectMany(c => c.Scenes).Max(s => s.Number("year")))));

    public TaleText Tell(Novel novel)
    {
        NovelChapter[] chapters = [.. novel.Chapters];
        int climax = Array.FindIndex(chapters, c => c.Scenes.Contains(novel.Climax));
        List<TalePart> parts =
        [
            new(Phrases["novel.voices"], [.. novel.Strands.Select(s => (IntroduceVoice(s), (int?)null))]),
            new(Phrases["novel.ties"], [.. TellMeetings(novel)]),
        ];
        var reader = new Reader();
        var wanted = new Dictionary<int, string>();
        int number = 0;
        foreach (NovelPart part in novel.Parts)
        {
            string name = part.Kind.ToString().ToLowerInvariant();
            parts.Add(new(Phrases["novel." + name], [(Phrases[$"novel.{name}_about"], null)]) { HoldsParts = true });
            foreach (NovelChapter chapter in part.Chapters)
            {
                parts.Add(new(HeadingOf(chapter, ++number), [.. TellChapter(novel, chapter, chapters, reader, wanted)]));
            }
        }
        string[] open = [.. novel.Strands.SelectMany(s => OpenEndsOf(s).Take(MostOpenEnds)).Distinct().Take(MostLooseEnds)];
        if (open.Length > 0)
        {
            parts.Add(new(Phrases["tale.open"], [.. open.Select(t => (t, (int?)null))]));
        }
        return new TaleText(TitleOf(novel), [Summarize(novel), Sentence("novel.climax", ("number", climax + 1), ("event", Tell(novel.Climax)))], parts);
    }

    /// <summary>"Gerbert (monarch of Sarenna; brave; aged 30). Wants to: avenge a death".</summary>
    private string IntroduceVoice(Tale strand)
    {
        Fact figure = Facts.Get("figure", strand.Hero);
        string note = string.Join(Phrases["tale.note_sep"], ((string[])[OfficeOf(strand.Hero), CharacterOf(figure), LifeOf(figure)]).Where(n => n != ""));
        string who = Phrases.Fill("legends.with_note", ("name", Display("figure", strand.Hero)), ("note", note));
        string wants = WantsOf(strand);
        return Capitalize(wants == "" ? who : Phrases.Fill("novel.voice", ("who", who),
            ("wants", Phrases.Fill("legends.field", ("label", Phrases["legends.goal"]), ("value", wants)))));
    }

    /// <summary>How often each two voices meet, and what weighed the most between them.</summary>
    private IEnumerable<(string, int?)> TellMeetings(Novel novel)
    {
        int[] voices = [.. novel.Voices];
        Fact[] scenes = [.. novel.Chapters.SelectMany(c => c.Scenes)];
        for (int i = 0; i < voices.Length; i++)
        {
            foreach (int other in voices.Skip(i + 1))
            {
                (int a, int b) = (voices[i], other);
                Fact[] shared = [.. scenes.Where(s => IsIn(s, a) && IsIn(s, b))];
                if (shared.Length > 0)
                {
                    Fact top = shared.MaxBy(s => Finder.WeightOf(s, a) + Finder.WeightOf(s, b))!;
                    yield return (Sentence(shared.Length == 1 ? "novel.meet_once" : "novel.meet", ("a", Display("figure", a)), ("b", Display("figure", b)),
                        ("count", shared.Length), ("event", Tell(top))), top.Number("event_id"));
                }
            }
        }
    }

    private string HeadingOf(NovelChapter chapter, int number)
    {
        string who = chapter.Voice is { } voice ? WithMarks(false).Display("figure", voice) : Phrases["novel.nobody"];
        if (chapter.Scenes[0].Number("era") != 1)
        {
            return Phrases.Fill("novel.old_chapter", ("number", number));
        }
        (int from, int to) = (chapter.Scenes[0].Number("year"), chapter.Scenes[^1].Number("year"));
        return Phrases.Fill("novel.chapter", ("number", number), ("name", who), ("term", from == to ? YearOf(from) : TermOf(from, to)));
    }

    /// <param name="wanted">What each voice was last said to want.</param>
    private IEnumerable<(string, int?)> TellChapter(Novel novel, NovelChapter chapter, NovelChapter[] all, Reader reader, Dictionary<int, string> wanted)
    {
        if (chapter.Voice is { } voice && WishAt(voice, chapter.Scenes[0]) is { } wish && wanted.GetValueOrDefault(voice) != wish)
        {
            wanted[voice] = wish;
            if (wish != "")
            {
                yield return (Sentence("novel.wants", ("name", Display("figure", voice)), ("goal", Phrases[wish])), null);
            }
        }
        // A chapter is told as a tale of its voice, with the other voices around it.
        int hero = chapter.Voice ?? novel.Strands[0].Hero;
        int[] cast = chapter.Voice is null ? [] : [.. novel.Voices.Where(v => v != hero)];
        string[] scenes = TellScenes(new Tale(hero, TaleKind.Other, chapter.Scenes, 0, chapter.Scenes.Count - 1, chapter.Scenes.Count, cast, 0), reader);
        for (int i = 0; i < scenes.Length; i++)
        {
            yield return (scenes[i], chapter.Scenes[i].Number("event_id"));
        }
        if (chapter.Hidden is { } murder && chapter.Voice is { } unaware)
        {
            yield return (Sentence("novel.hidden", ("name", Display("figure", unaware)), ("murderer", Display("figure", WhoIs(murder, "murderer")!.Value)),
                ("victim", Display("figure", WhoIs(murder, "figure")!.Value))), null);
        }
        if (chapter.Return is { } later)
        {
            yield return (Sentence("novel.return", ("number", later + 1), ("name", Display("figure", all[later].Voice!.Value))), null);
        }
    }

    /// <summary>What someone had last set out for before a scene, or "" if that is over.</summary>
    private string WishAt(int figure, Fact scene)
    {
        Fact? last = Facts.ChronicleOf(figure).LastOrDefault(e => e.Number("event_id") < scene.Number("event_id")
            && (GoalIn(e, figure) != "" || (WhoIs(e, "figure") == figure && e.Text("type") is "event.vow_kept" or "event.vow_left" or "event.vow_lost")));
        return last is null ? "" : GoalIn(last, figure);
    }
}
