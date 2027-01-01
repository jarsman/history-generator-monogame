using System.Text.Json;

namespace HistoryGen.Core.Legends;

/// <summary>The outline of a novel: tales that run into each other, chapter by chapter.</summary>
public sealed partial class LegendBook
{
    private const int MostLooseEnds = 6;

    /// <summary>People beside the voices who are introduced.</summary>
    private const int MostOthers = 5;

    /// <summary>People who are introduced in the chapter where they first matter, at most.</summary>
    private const int MostNewcomers = 2;

    /// <summary>What a chapter says about families, and about what else happened, at most.</summary>
    private const int MostKin = 4;
    private const int MostMeanwhile = 4;

    /// <summary>The dead of a family that a chapter mourns, at most.</summary>
    private const int MostLosses = 3;

    /// <summary>What became of someone after their last scene, at most, and what became of everyone.</summary>
    private const int MostFates = 2;
    private const int MostFatesInAll = 8;

    /// <summary>Who comes to where someone else found refuge comes too late if that one died at most so many years before.</summary>
    private const int LateYears = 3;

    /// <summary>What changes the course of a life after its last scene, besides death.</summary>
    private static readonly HashSet<string> Turns =
        ["event.ascended", "event.defected", "event.exiled", "event.fled_to", "event.vow_kept", "event.vow_left", "event.vow_lost", "event.vow_refused"];

    /// <summary>Whose death weighs the most comes first.</summary>
    private static readonly Tie[] Mourned = [Tie.Spouse, Tie.Child, Tie.Parent, Tie.Sibling];

    /// <summary>Events less important than this are no news, unless they are about people of the chapter.</summary>
    private const int LeastNews = 35;

    /// <summary>What happens to people of the chapter is worth more, and so is what happens in the month of a scene.</summary>
    private const int TheirNews = 40;
    private const int SameMonth = 25;

    /// <summary>What happens all the time, or says nothing by itself.</summary>
    private static readonly HashSet<string> NoNews =
    [
        "event.ambition", "event.appointed", "event.artifact_inherited", "event.band_gathered", "event.breakthrough", "event.challenged", "event.dismissed", "event.duel_fought",
        "event.dynasty_founded", "event.figure_born", "event.new_age", "event.preached", "event.quest_begun", "event.site_grew", "event.tech_spread",
        "event.trade_route_closed", "event.trade_route_opened", "event.won_favour",
    ];

    private static readonly string[] SettingFacets = ["facet.feast", "facet.burial", "facet.law"];

    private IReadOnlyList<Novel>? _novels;

    /// <summary>
    /// The best novel that lies in the history, or in each age of about two centuries if it is a long one, in the order of time.
    /// A quiet world may have none.
    /// </summary>
    public IReadOnlyList<Novel> FindNovels() => _novels ??= new NovelFinder(Facts, Ties, Finder).Find();

    /// <summary>Named after its theme, and after the realm where most of its chapters happen, or the one that lost the relic.</summary>
    public string TitleOf(Novel novel)
    {
        int? realm = (novel.Theme == NovelTheme.Relic ? RobbedIn(novel.Climax) : null) ?? novel.Chapters.Select(RealmOf).OfType<int>().GroupBy(r => r).MaxBy(g => g.Count())?.Key;
        return realm is null ? Phrases["novel.title"] : Sentence("novel.title_" + novel.Theme.ToString().ToLowerInvariant(), ("civ", Display("entity", realm.Value)));
    }

    /// <summary>The realm that is robbed in a scene, itself or one of its people. Null if nobody is.</summary>
    private int? RobbedIn(Fact scene) => Facts.ParticipantsOf(scene).FirstOrDefault(p => p.Text("role") == "victim") is not { } victim ? null
        : victim.Text("kind") == "figure" ? HomeOf(victim.Number("ref_id"), scene) : victim.Number("ref_id");

    /// <summary>How long it is, whose eyes it is told through and when, in one line.</summary>
    public string Summarize(Novel novel) => Sentence("novel.about", ("count", novel.Chapters.Count()), ("names", Phrases.Join(novel.Voices.Select(v => Display("figure", v)))),
        ("term", TermOf(novel.Chapters.SelectMany(c => c.Scenes).First(s => s.Number("era") == 1).Number("year"), novel.Chapters.SelectMany(c => c.Scenes).Max(s => s.Number("year")))));

    public TaleText Tell(Novel novel)
    {
        NovelChapter[] chapters = [.. novel.Chapters];
        int climax = Array.FindIndex(chapters, c => c.Scenes.Contains(novel.Climax));
        var reader = new Reader();
        reader.Traits.UnionWith(novel.Voices.SelectMany(v => PartsOf(Facts.Get("figure", v))));
        List<TalePart> parts =
        [
            new(Phrases["novel.voices"], [.. novel.Strands.SelectMany(s => (string[])[IntroduceVoice(s), Portray(Facts.Get("figure", s.Hero))]).Select(t => (t, (int?)null))]),
            new(Phrases["novel.others"], [.. FindOthers(novel).Select(o => (IntroduceOther(Facts.Get("figure", o), reader), (int?)null))]),
            new(Phrases["novel.ties"], [.. TellMeetings(novel)]),
            .. TellRelic(novel),
        ];
        parts.RemoveAll(p => p.Lines.Count == 0);
        var wanted = new Dictionary<int, string>();
        // Nothing that a chapter tells is news beside another one.
        HashSet<int> told = [.. chapters.SelectMany(c => c.Scenes).Select(s => s.Number("event_id"))];
        var seenRealms = new HashSet<int>();
        HashSet<int> met = [.. novel.Voices, .. FindOthers(novel)];
        int number = 0;
        foreach (NovelPart part in novel.Parts)
        {
            string name = part.Kind.ToString().ToLowerInvariant();
            parts.Add(new(Phrases["novel." + name], [(Phrases[$"novel.{name}_about"], null)]) { HoldsParts = true });
            foreach (NovelChapter chapter in part.Chapters)
            {
                parts.Add(new(HeadingOf(chapter, ++number), [.. TellChapter(novel, chapter, chapters, reader, wanted, told, seenRealms, met)]));
            }
        }
        (string, int?)[] fates = [.. TellFates(novel, told)];
        if (fates.Length > 0)
        {
            parts.Add(new(Phrases["novel.fates"], fates));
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
        string note = string.Join(Phrases["tale.note_sep"], ((string[])[OfficeOf(strand.Hero), WorkOf(figure), CharacterOf(figure), MasteryOf(figure), LifeOf(figure)]).Where(n => n != ""));
        string who = Phrases.Fill("legends.with_note", ("name", Display("figure", strand.Hero)), ("note", note));
        string wants = WantsOf(strand);
        return Capitalize(wants == "" ? who : Phrases.Fill("novel.voice", ("who", who),
            ("wants", Phrases.Fill("legends.field", ("label", Phrases["legends.goal"]), ("value", wants)))));
    }

    /// <summary>Those who are in the most scenes without being a voice.</summary>
    private int[] FindOthers(Novel novel) => [.. novel.Chapters.SelectMany(c => c.Scenes).Where(s => s.Number("era") == 1).SelectMany(Finder.PeopleIn)
        .Except(novel.Voices).Distinct().Select(p => (Id: p, Scenes: novel.Chapters.SelectMany(c => c.Scenes).Count(s => IsIn(s, p))))
        .Where(p => p.Scenes > 1).OrderByDescending(p => p.Scenes).ThenBy(p => p.Id).Take(MostOthers).Select(p => p.Id)];

    /// <summary>Someone who enters with a scene. A maker is known for the best thing they had made by then.</summary>
    private string IntroduceNewcomer(int newcomer, Fact scene, Reader reader)
    {
        string who = IntroduceOther(Facts.Get("figure", newcomer), reader);
        Fact? work = Facts["artifact"].Where(a => a.NumberOrNull("creator_figure_id") == newcomer && a.NumberOrNull("created_event_id") is { } made
            && made < scene.Number("event_id")).MaxBy(a => a.Number("quality"));
        return work is null ? who : Phrases.Fill("novel.maker", ("who", who), ("artifact", Display("artifact", work.Number("artifact_id"))));
    }

    /// <summary>Whether a scene is the figure's own birth: they need no introduction before they are born.</summary>
    private bool IsBirthOf(Fact scene, int figure) => scene.Text("type") == "event.figure_born" && WhoIs(scene, "figure") == figure;

    private string IntroduceOther(Fact figure, Reader reader)
    {
        string note = string.Join(Phrases["tale.note_sep"], ((string[])[OfficeOf(figure.Number("figure_id")), WorkOf(figure), CharacterOf(figure), MasteryOf(figure), LifeOf(figure)]).Where(n => n != ""));
        string who = Phrases.Fill("legends.with_note", ("name", Display("figure", figure.Number("figure_id"))), ("note", note));
        string portrait = PortrayBriefly(figure, reader.Traits);
        // Late in a long novel others may have had it all.
        return Capitalize(portrait == "" ? who : Phrases.Fill("novel.other", ("who", who), ("portrait", Capitalize(portrait))));
    }

    /// <summary>What someone does better than nearly everyone, or "".</summary>
    private string MasteryOf(Fact figure)
    {
        if (IsSmallChild(figure))
        {
            return "";
        }
        JsonElement values = figure.Json("traits_json");
        return Phrases.Join(Skills.Where(s => values.GetProperty(s).GetInt32() >= Master).Select(s => Phrases["novel.master_" + s]));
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

    /// <summary>
    /// The way of the relic that a novel is about, from hand to hand. Some of it happens to people who are in no chapter.
    /// </summary>
    private IEnumerable<TalePart> TellRelic(Novel novel)
    {
        if (novel.Theme != NovelTheme.Relic || Facts.ParticipantsOf(novel.Climax).FirstOrDefault(p => p.Text("kind") == "artifact")?.Number("ref_id") is not { } relic)
        {
            yield break;
        }
        int last = novel.Chapters.SelectMany(c => c.Scenes).Max(s => s.Number("event_id"));
        yield return new(Phrases.Fill("novel.relic", ("artifact", WithMarks(false).Display("artifact", relic))),
            [.. Facts.EventsOf("artifact", relic).Where(e => e.Number("event_id") <= last).Select(e => (Tell(e), (int?)e.Number("event_id")))]);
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
    /// <param name="told">Events that have their place in the novel, or were news in it.</param>
    /// <param name="seenRealms">Realms that the reader has been to.</param>
    /// <param name="met">People who were introduced.</param>
    private IEnumerable<(string, int?)> TellChapter(
        Novel novel, NovelChapter chapter, NovelChapter[] chapters, Reader reader, Dictionary<int, string> wanted, HashSet<int> told, HashSet<int> seenRealms, HashSet<int> met)
    {
        int? realm = RealmOf(chapter);
        foreach (string setting in realm is { } place && seenRealms.Add(place) ? DescribeSetting(place) : [])
        {
            yield return (setting, null);
        }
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
        // What else happened stands among the scenes, in the order of time. It is news only if the voice had no part in it.
        HashSet<Fact> news = chapter.Voice is { } eyes ? [.. NewsDuring(chapter, chapters, eyes, realm, told)] : [];
        Dictionary<Fact, (int Dead, Tie Tie)> losses = chapter.Voice is { } mourner ? FindLosses(chapter, chapters, mourner, news, told) : [];
        news.ExceptWith(losses.Keys);
        Fact[] all = [.. chapter.Scenes.Concat(news).Concat(losses.Keys).OrderBy(e => e.Number("event_id"))];
        string[] texts = TellScenes(new Tale(hero, TaleKind.Other, all, 0, all.Length - 1, all.Length, cast, 0), reader, [.. news, .. losses.Keys]);
        int[] newcomers = FindNewcomers(chapter, met);
        for (int i = 0; i < all.Length; i++)
        {
            foreach (int newcomer in newcomers.Where(n => IsIn(all[i], n) && !IsBirthOf(all[i], n) && met.Add(n)))
            {
                yield return (Phrases.Fill("legends.field", ("label", Phrases["novel.newcomer"]), ("value", IntroduceNewcomer(newcomer, all[i], reader))), null);
            }
            if (losses.TryGetValue(all[i], out (int Dead, Tie Tie) loss))
            {
                reader.Known.Add((Math.Min(loss.Dead, hero), Math.Max(loss.Dead, hero), Known.Tie));
                // Who it was comes first, for the story of a death can be long. A death since the last chapter is a look back.
                string whose = Phrases["novel.lost_" + loss.Tie.ToString().ToLowerInvariant()];
                string label = all[i].Number("event_id") < chapter.Scenes[0].Number("event_id") ? Phrases.Fill("novel.lost_before", ("loss", whose)) : whose;
                yield return (Phrases.Fill("legends.field", ("label", label), ("value", texts[i])), all[i].Number("event_id"));
                continue;
            }
            yield return (news.Contains(all[i]) && !Finder.PeopleIn(all[i]).Contains(chapter.Voice!.Value) ? Phrases.Fill("legends.field", ("label", Phrases["novel.meanwhile"]), ("value", texts[i])) : texts[i], all[i].Number("event_id"));
        }
        string kin = string.Join(' ', TellKin(novel, chapter, realm, reader));
        if (kin != "")
        {
            yield return (Phrases.Fill("legends.field", ("label", Phrases["novel.family"]), ("value", kin)), null);
        }
        if (chapter.Hidden is { } murder && chapter.Voice is { } unaware)
        {
            yield return (Sentence("novel.hidden", ("name", Display("figure", unaware)), ("murderer", Display("figure", WhoIs(murder, "murderer")!.Value)),
                ("victim", Display("figure", WhoIs(murder, "figure")!.Value))), null);
        }
        if (chapter.Bond is { } bond)
        {
            string end = Tell(bond.End);
            if (bond.End.Text("type") is "event.executed" or "event.exiled" && Finder.HarmIn(bond.End) is { } harm)
            {
                end = Phrases.Fill("tale.two_sentences", ("a", end), ("b", Sentence("tale.by_order", ("name", Display("figure", harm.By)))));
            }
            // Some friendships only fade, long before the end.
            if (Facts["figure_link"].FirstOrDefault(l => l.Text("link_type") == "link.friend" && l.Number("figure_id") == bond.A && l.Number("other_figure_id") == bond.B)
                ?.NumberOrNull("end_year") is { } faded && faded < bond.End.Number("year"))
            {
                end = Phrases.Fill("tale.two_sentences", ("a", end), ("b", Sentence("novel.faded", ("year", faded))));
            }
            yield return (Sentence("novel.bond", ("a", Display("figure", bond.A)), ("b", Display("figure", bond.B)), ("number", bond.Chapter + 1), ("event", end)), null);
        }
        if (chapter.Return is { } later)
        {
            yield return (Sentence("novel.return", ("number", later + 1), ("name", Display("figure", chapters[later].Voice!.Value))), null);
        }
    }

    /// <summary>
    /// Those a voice has to do with for the first time and who are not introduced yet. Whoever writes the chapter has
    /// to know who they are.
    /// </summary>
    private int[] FindNewcomers(NovelChapter chapter, HashSet<int> met) => chapter.Voice is not { } voice ? [] :
        [.. chapter.Scenes.Where(s => IsIn(s, voice)).SelectMany(s => Finder.PeopleIn(s).Select(p => (Id: p, Weight: Finder.WeightOf(s, p))))
            .Where(p => !met.Contains(p.Id)).GroupBy(p => p.Id).OrderByDescending(g => g.Max(p => p.Weight)).ThenBy(g => g.Key).Take(MostNewcomers).Select(g => g.Key)];

    /// <summary>The realm in which a chapter happens: the one most of its scenes are about, or else that of its voice.</summary>
    private int? RealmOf(NovelChapter chapter) => chapter.Scenes.Where(s => s.Number("era") == 1).SelectMany(Facts.ParticipantsOf)
        .Where(p => p.Text("role") == "civ").GroupBy(p => p.Number("ref_id")).MaxBy(g => g.Count())?.Key
        ?? (chapter.Voice is { } voice ? HomeOf(voice, chapter.Scenes[0]) : null);

    /// <summary>Whose realm someone lived in at the time of a scene. The history knows only their last one, and each time they left.</summary>
    private int? HomeOf(int figure, Fact scene) => Facts.ChronicleOf(figure)
        .Where(e => e.Number("event_id") > scene.Number("event_id") && e.Text("type") is "event.fled_to" or "event.defected" && WhoIs(e, "figure") == figure)
        .Select(e => Facts.ParticipantsOf(e).First(p => p.Text("role") == "from").Number("ref_id")).Cast<int?>().FirstOrDefault()
        ?? Facts.Get("figure", figure).NumberOrNull("entity_id");

    /// <summary>How a people lives, feasts, buries its dead and judges, a line for each. Nothing if it is not known.</summary>
    private IEnumerable<string> DescribeSetting(int realm)
    {
        Dictionary<string, string> customs = Facts["realm_custom"].Where(c => c.Number("entity_id") == realm).ToDictionary(c => c.Text("facet"), c => c.Text("custom_key"));
        if (customs.TryGetValue("facet.livelihood", out string? way))
        {
            yield return Sentence("novel.setting", ("civ", Display("entity", realm)), ("livelihood", Phrases[way]));
        }
        foreach (string facet in SettingFacets.Where(customs.ContainsKey))
        {
            yield return Phrases.Fill("legends.field", ("label", Phrases[facet]), ("value", Phrases[customs[facet]]));
        }
    }

    /// <summary>
    /// Blood and marriage between those in a chapter, the voices and the ruler, as far as the reader does not know of
    /// it. That a judge was married to the one they condemned can change what a chapter is about.
    /// </summary>
    private IEnumerable<string> TellKin(Novel novel, NovelChapter chapter, int? realm, Reader reader)
    {
        int left = MostKin;
        foreach (Fact scene in chapter.Scenes)
        {
            int year = scene.Number("year");
            int[] here = [.. Finder.PeopleIn(scene)];
            int? ruler = realm is { } r ? Ties.RulerOf(r, year) : null;
            int[] others = [.. here.Concat(ruler is { } one ? [one] : []).Concat(novel.Voices).Distinct()];
            foreach ((int a, int b) in here.SelectMany(a => others.Where(o => o != a).Select(o => (a, o))))
            {
                Tie tie = Ties.Between(a, b, year);
                // Two parents who are both in the chapter fit into one sentence.
                if (left > 0 && tie is Tie.Child && others.FirstOrDefault(o => o != a && o != b && Ties.Between(a, o, year) == Tie.Child) is > 0 and var second
                    && !reader.Known.Contains((Math.Min(a, b), Math.Max(a, b), Known.Tie)) && reader.Known.Add((Math.Min(a, second), Math.Max(a, second), Known.Tie)))
                {
                    left--;
                    reader.Known.Add((Math.Min(a, b), Math.Max(a, b), Known.Tie));
                    yield return Sentence("tale.were_childofboth", ("a", Display("figure", a)), ("b", Display("figure", b)), ("c", Display("figure", second)));
                }
                else if (left > 0 && tie is Tie.Spouse or Tie.Parent or Tie.Child or Tie.Sibling && reader.Known.Add((Math.Min(a, b), Math.Max(a, b), Known.Tie)))
                {
                    left--;
                    yield return Sentence("tale.were_" + tie.ToString().ToLowerInvariant(), ("a", Display("figure", a)), ("b", Display("figure", b)));
                }
            }
        }
    }

    /// <summary>
    /// What else happened in the years of a chapter, in its realm or to its people. More fits into a chapter
    /// that takes years.
    /// </summary>
    private Fact[] NewsDuring(NovelChapter chapter, NovelChapter[] chapters, int voice, int? realm, HashSet<int> told)
    {
        (int from, int to) = (chapter.Scenes[0].Number("year"), chapter.Scenes[^1].Number("year"));
        HashSet<int> people = [.. chapter.Scenes.SelectMany(Finder.PeopleIn), voice];
        HashSet<(int, int)> months = [.. chapter.Scenes.Select(s => (s.Number("year"), s.Number("month")))];
        int WorthOf(Fact e) => e.Number("importance") + (Finder.PeopleIn(e).Any(people.Contains) ? TheirNews : 0)
            + (months.Contains((e.Number("year"), e.Number("month"))) ? SameMonth : 0);
        bool IsNear(Fact e) => Finder.PeopleIn(e).Any(people.Contains)
            || (e.Number("importance") >= LeastNews && Facts.ParticipantsOf(e).Any(p => p.Text("kind") == "entity" && p.Number("ref_id") == realm));
        int last = chapter.Scenes[^1].Number("event_id");
        // What follows from a scene that is still to come would give it away. Chapters can overlap in time.
        Fact[] ahead = [.. chapters.SkipWhile(c => c != chapter).Skip(1).SelectMany(c => c.Scenes)];
        bool GivesAway(Fact e) => Facts.CausesOf(e).Any(c => c.Number("event_id") > last || ahead.Contains(c))
            || (Finder.PeopleIn(e).ToArray() is var who && ahead.Any(s => s.Number("event_id") < e.Number("event_id") && Finder.PeopleIn(s).Any(who.Contains)));
        Fact[] news =
        [
            .. Facts.ChronicleEvents.Where(e => e.Number("year") >= from && e.Number("year") <= to && !NoNews.Contains(e.Text("type"))
                    && !told.Contains(e.Number("event_id")) && IsNear(e)
                    && !GivesAway(e)
                    // The novel ends with a scene or with what follows from it, and not with what happened elsewhere.
                    && (chapter != chapters[^1] || e.Number("event_id") < last || Facts.CausesOf(e).Contains(chapter.Scenes[^1])))
                .OrderByDescending(WorthOf).ThenBy(e => e.Number("event_id")).DistinctBy(e => e.Text("type"))
                .Take(Math.Min(MostMeanwhile, 1 + ((to - from) / 2))).OrderBy(e => e.Number("event_id")),
        ];
        told.UnionWith(news.Select(e => e.Number("event_id")));
        return news;
    }

    /// <summary>
    /// Deaths in the family of a voice, during a chapter or since their last one. The history may think little of
    /// such a death, but whoever writes the voice has to know that a wife or a mother is gone.
    /// </summary>
    private Dictionary<Fact, (int Dead, Tie Tie)> FindLosses(NovelChapter chapter, NovelChapter[] chapters, int voice, HashSet<Fact> news, HashSet<int> told)
    {
        int last = chapter.Scenes[^1].Number("event_id");
        NovelChapter? before = chapters.TakeWhile(c => c != chapter).LastOrDefault(c => c.Voice == voice);
        int since = (before?.Scenes[^1] ?? chapter.Scenes[0]).Number("event_id");
        HashSet<Fact> ahead = [.. chapters.SkipWhile(c => c != chapter).Skip(1).SelectMany(c => c.Scenes)];
        var losses = new List<(Fact Death, int Dead, Tie Tie)>();
        foreach (int kin in Facts["figure_link"].Where(l => l.Number("figure_id") == voice || l.Number("other_figure_id") == voice)
            .Select(l => l.Number("figure_id") == voice ? l.Number("other_figure_id") : l.Number("figure_id"))
            .Concat(Ties.SiblingsOf(voice)).Distinct())
        {
            if (Facts.Get("figure", kin).NumberOrNull("death_event_id") is not { } id || id <= since || id >= last)
            {
                continue;
            }
            Fact death = Facts.Get("event", id);
            // A death with a place of its own in the novel is not told here, nor is one that gives away why it came.
            if ((told.Contains(id) && !news.Contains(death)) || Facts.CausesOf(death).Any(ahead.Contains))
            {
                continue;
            }
            Tie tie = Ties.Between(kin, voice, death.Number("year"));
            if (Mourned.Contains(tie))
            {
                losses.Add((death, kin, tie));
            }
        }
        var chosen = losses.OrderBy(l => Array.IndexOf(Mourned, l.Tie)).ThenBy(l => l.Dead).DistinctBy(l => l.Death).Take(MostLosses).ToDictionary(l => l.Death, l => (l.Dead, l.Tie));
        told.UnionWith(chosen.Keys.Select(d => d.Number("event_id")));
        return chosen;
    }

    /// <summary>
    /// What became of the voices and of the others who matter after their last scene, in the order of time. The scenes
    /// leave out what no longer moves the plot, but a writer has to know how each life went on.
    /// </summary>
    /// <param name="told">Events that have their place in the novel, or were news in it.</param>
    private IEnumerable<(string, int?)> TellFates(Novel novel, HashSet<int> told)
    {
        int[] people = [.. novel.Voices, .. FindOthers(novel)];
        Fact[] scenes = [.. novel.Chapters.SelectMany(c => c.Scenes)];
        Fact[] fates =
        [
            .. people.SelectMany(p =>
                {
                    int last = scenes.Where(s => IsIn(s, p)).Max(s => s.Number("event_id"));
                    int? death = Facts.Get("figure", p).NumberOrNull("death_event_id");
                    return Facts.ChronicleOf(p).Where(e => e.Number("event_id") is var id && id > last && !told.Contains(id)
                        && (id == death || (Turns.Contains(e.Text("type")) && WhoIs(e, "figure") == p))).TakeLast(MostFates);
                })
                .Distinct().Take(MostFatesInAll).OrderBy(e => e.Number("event_id")),
        ];
        foreach (Fact fate in fates)
        {
            yield return (Tell(fate), fate.Number("event_id"));
            if (FindMissed(fate, people) is var (late, missed, since, death))
            {
                yield return (Sentence("novel.too_late", ("a", Display("figure", late)), ("b", Display("figure", missed)), ("year", since), ("event", Tell(death))), null);
            }
        }
    }

    /// <summary>One of the people who had found refuge where another now comes, and who died shortly before. Null if nobody did.</summary>
    private (int Late, int Missed, int Since, Fact Death)? FindMissed(Fact arrival, int[] people)
    {
        if (RefugeIn(arrival) is not { } realm || WhoIs(arrival, "figure") is not { } late)
        {
            return null;
        }
        foreach (int other in people.Where(p => p != late))
        {
            // Where they last found refuge is where they would have been.
            if (Facts.Get("figure", other).NumberOrNull("death_event_id") is { } id && id < arrival.Number("event_id")
                && Facts.Get("event", id) is var death && arrival.Number("year") - death.Number("year") <= LateYears
                && Facts.ChronicleOf(other).LastOrDefault(e => RefugeIn(e) is not null && WhoIs(e, "figure") == other) is { } refuge && RefugeIn(refuge) == realm)
            {
                return (late, other, refuge.Number("year"), death);
            }
        }
        return null;
    }

    /// <summary>The realm that takes someone in, if an event tells of that.</summary>
    private int? RefugeIn(Fact e) => e.Text("type") is "event.fled_to" or "event.defected" ? Facts.ParticipantsOf(e).FirstOrDefault(p => p.Text("role") == "civ")?.Number("ref_id") : null;

    /// <summary>What someone had last set out for before a scene, or "" if that is over.</summary>
    private string WishAt(int figure, Fact scene)
    {
        Fact? last = Facts.ChronicleOf(figure).LastOrDefault(e => e.Number("event_id") < scene.Number("event_id")
            && (GoalIn(e, figure) != "" || (WhoIs(e, "figure") == figure && e.Text("type") is "event.vow_kept" or "event.vow_left" or "event.vow_lost")));
        return last is null ? "" : GoalIn(last, figure);
    }
}
