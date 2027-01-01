using HistoryGen.Core.Definitions;
using HistoryGen.Core.Legends;
using HistoryGen.Core.World;
using HistoryGen.Package;

namespace HistoryGen.Tests;

/// <summary>The outline of a novel is one plot with several voices, and says nothing that is not in the history.</summary>
public class NovelTests
{
    private const int Worlds = 48;

    /// <summary>Lazy, because the threads that build the worlds need this class to be initialised already.</summary>
    private static readonly Lazy<LegendBook[]> LazyBooks = new(() =>
    [
        .. Enumerable.Range(1, Worlds).AsParallel().AsOrdered().Select(seed => Open(WorldBuilder.Build(new WorldSettings(seed), Reference.ReadDefinitions()))),
    ]);

    private static IEnumerable<(LegendBook Book, Novel Novel)> All => LazyBooks.Value.SelectMany(b => b.FindNovels().Select(n => (b, n)));

    private static (LegendBook Book, Novel Novel) NovelOf(int seed) => All.First(n => n.Book == LazyBooks.Value[seed - 1]);

    private static int IdOf(Fact e) => e.Number("event_id");

    private static bool IsIn(LegendBook book, Fact e, int figure) => book.Facts.ParticipantsOf(e).Any(p => p.Text("kind") == "figure" && p.Number("ref_id") == figure);

    [Fact]
    public void Most_worlds_have_a_novel_with_several_voices()
    {
        Assert.True(All.Count() >= Worlds * 3 / 4);
        Assert.All(All, n =>
        {
            int[] voices = [.. n.Novel.Voices];
            Assert.InRange(voices.Distinct().Count(), 3, 4);
            Assert.All(voices, v => Assert.Contains(n.Novel.Chapters, c => c.Voice == v));
            Assert.Equal(n.Novel.Parts.Select(p => p.Kind).Distinct().Order(), n.Novel.Parts.Select(p => p.Kind));
        });
    }

    /// <summary>Every voice has met another before the end, so that it is one story and not three.</summary>
    [Fact]
    public void Every_voice_meets_another() => Assert.All(All, n =>
        Assert.All(n.Novel.Voices, v => Assert.Contains(n.Novel.Chapters.SelectMany(c => c.Scenes),
            s => IsIn(n.Book, s, v) && n.Novel.Voices.Any(o => o != v && IsIn(n.Book, s, o)))));

    [Fact]
    public void Each_scene_is_told_once_and_after_what_led_to_it() => Assert.All(All, n =>
    {
        Fact[] scenes = [.. n.Novel.Chapters.SelectMany(c => c.Scenes)];
        Assert.Equal(scenes.Length, scenes.Distinct().Count());
        Assert.Contains(n.Novel.Climax, scenes);
        for (int i = 0; i < scenes.Length; i++)
        {
            Assert.Empty(n.Book.Facts.CausesOf(scenes[i]).Intersect(scenes.Skip(i + 1)));
        }
        Assert.All(n.Novel.Chapters, c =>
        {
            Assert.NotEmpty(c.Scenes);
            Assert.Equal(c.Scenes.Select(IdOf).Order(), c.Scenes.Select(IdOf));
        });
    });

    [Fact]
    public void A_voice_is_alive_in_its_chapters() => Assert.All(All, n => Assert.All(n.Novel.Chapters.Where(c => c.Voice is not null), c =>
    {
        Fact figure = n.Book.Facts.Get("figure", c.Voice!.Value);
        Assert.True(c.Scenes[0].Number("year") > figure.Number("birth_year"));
        if (figure.NumberOrNull("death_event_id") is { } death && n.Book.Facts.Get("event", death).Text("type") != "event.ascended")
        {
            Assert.True(IdOf(c.Scenes[^1]) <= death);
        }
    }));

    /// <summary>The reader has seen the murder by then, and the voice has neither done it nor been told of it.</summary>
    [Fact]
    public void What_a_voice_does_not_know_is_hidden_from_them()
    {
        (LegendBook Book, Novel Novel, NovelChapter Chapter)[] hidden = [.. All.SelectMany(n => n.Novel.Chapters.Where(c => c.Hidden is not null).Select(c => (n.Book, n.Novel, c)))];
        Assert.NotEmpty(hidden);
        Assert.All(hidden, h =>
        {
            Fact murder = h.Chapter.Hidden!;
            Assert.Contains(murder, h.Novel.Chapters.TakeWhile(c => c != h.Chapter).Append(h.Chapter).SelectMany(c => c.Scenes));
            Assert.False(IsIn(h.Book, murder, h.Chapter.Voice!.Value));
            Assert.DoesNotContain(h.Book.Facts.EffectsOf(murder).Where(e => IdOf(e) <= IdOf(h.Chapter.Scenes[^1])),
                e => e.Text("type") is "event.murder_discovered" or "event.secret_told" or "event.confessed" or "event.truth_told"
                    || (e.Text("type") is "event.secret_learned" or "event.secret_passed" && IsIn(h.Book, e, h.Chapter.Voice.Value)));
        });
    }

    [Fact]
    public void What_comes_back_does_so_in_a_later_chapter_of_someone_else() => Assert.All(All, n =>
    {
        NovelChapter[] chapters = [.. n.Novel.Chapters];
        Assert.Contains(All.SelectMany(a => a.Novel.Chapters), c => c.Return is not null);
        for (int i = 0; i < chapters.Length; i++)
        {
            if (chapters[i].Return is { } later)
            {
                Assert.True(later > i);
                Assert.NotEqual(chapters[i].Voice, chapters[later].Voice);
                Assert.NotEmpty(chapters[i].Scenes.SelectMany(n.Book.Facts.EffectsOf).Intersect(chapters[later].Scenes));
            }
        }
    });

    /// <summary>Scenes and news are told in the years of their chapter, and nothing is told in two chapters.</summary>
    [Fact]
    public void News_belongs_to_the_years_of_its_chapter()
    {
        int news = 0;
        Assert.All(All, n =>
        {
            NovelChapter[] chapters = [.. n.Novel.Chapters];
            TalePart[] parts = [.. n.Book.Tell(n.Novel).Parts.Where(p => p.Heading.StartsWith("Chapter ", StringComparison.Ordinal))];
            Assert.Equal(chapters.Length, parts.Length);
            int[] told = [.. parts.SelectMany(p => p.Lines).Select(l => l.Event).OfType<int>()];
            Assert.Equal(told.Length, told.Distinct().Count());
            Assert.All(chapters.Zip(parts), c => Assert.All(c.Second.Lines.Where(l => !l.Text.StartsWith("Loss of ", StringComparison.Ordinal)).Select(l => l.Event).OfType<int>().Except(c.First.Scenes.Select(IdOf)), id =>
            {
                news++;
                Assert.InRange(n.Book.Facts.Get("event", id).Number("year"), c.First.Scenes[0].Number("year"), c.First.Scenes[^1].Number("year"));
            }));
        });
        Assert.True(news > Worlds);
    }

    /// <summary>In world 20 Grimulf drives out Ormgest, who is married to a sibling of the ruler.</summary>
    [Fact]
    public void A_chapter_tells_who_judged_their_own_family()
    {
        (LegendBook book, Novel novel) = NovelOf(20);
        TalePart chapter = book.Tell(novel).Parts.First(p => p.Heading.StartsWith("Chapter 7:", StringComparison.Ordinal));
        Assert.Contains(chapter.Lines, l => l.Text.Contains("Ormgest was driven out", StringComparison.Ordinal)
            && l.Text.Contains("It was Grimulf who gave the order. Ormgest had married Sighild, the sibling of Grimulf.", StringComparison.Ordinal));
    }

    /// <summary>A writer who marries two people has to know what one of them will do to the other.</summary>
    [Fact]
    public void A_bond_that_ends_badly_is_announced_where_it_begins()
    {
        var bonds = All.SelectMany(n => n.Novel.Chapters.Select((c, i) => (n.Novel, Chapter: c, Index: i))).Where(c => c.Chapter.Bond is not null).ToArray();
        Assert.NotEmpty(bonds);
        Assert.All(bonds, c =>
        {
            Assert.True(c.Chapter.Bond!.Chapter > c.Index);
            Assert.Contains(c.Chapter.Bond.End, c.Novel.Chapters.ElementAt(c.Chapter.Bond.Chapter).Scenes);
        });
    }

    /// <summary>Scenes and other news stand in one order, by their events.</summary>
    [Fact]
    public void A_chapter_runs_in_the_order_of_time() => Assert.All(All, n => Assert.All(n.Book.Tell(n.Novel).Parts, p =>
    {
        int[] events = [.. p.Lines.Where(l => l.Event is not null).Select(l => l.Event!.Value)];
        Assert.True(p.Heading == n.Book.Phrases["novel.ties"] || events.SequenceEqual(events.Order()), p.Heading);
    }));

    /// <summary>The scenes leave some lives open. A writer learns how each of them went on, and nothing is told twice.</summary>
    [Fact]
    public void What_became_of_people_comes_after_their_last_scene()
    {
        int told = 0;
        foreach ((LegendBook book, Novel novel) in All)
        {
            IReadOnlyList<TalePart> parts = book.Tell(novel).Parts;
            if (parts.FirstOrDefault(p => p.Heading == book.Phrases["novel.fates"]) is not { } fates)
            {
                continue;
            }
            told++;
            int[] events = [.. fates.Lines.Where(l => l.Event is not null).Select(l => l.Event!.Value)];
            Assert.NotEmpty(events);
            Assert.Empty(events.Intersect(parts.Where(p => p != fates).SelectMany(p => p.Lines).Select(l => l.Event).OfType<int>()));
            Fact[] scenes = [.. novel.Chapters.SelectMany(c => c.Scenes)];
            Assert.All(events, id => Assert.Contains(book.Facts.ParticipantsOf(book.Facts.Get("event", id)).Where(p => p.Text("kind") == "figure").Select(p => p.Number("ref_id")),
                f => scenes.Where(s => IsIn(book, s, f)).Select(IdOf).DefaultIfEmpty(int.MaxValue).Max() < id));
        }
        Assert.True(told > Worlds / 2);
    }

    /// <summary>In world 12345 Dagveig is silent while Durik is blamed, and reaches his refuge two months after his death.</summary>
    [Fact]
    public void Who_comes_too_late_is_told()
    {
        LegendBook book = Open(WorldBuilder.Build(new WorldSettings(12345), Reference.ReadDefinitions()));
        IReadOnlyList<TalePart> parts = book.Tell(book.FindNovels()[0]).Parts;
        Assert.Contains(parts.Single(p => p.Heading == "What became of them").Lines, l => l.Text.StartsWith("Dagveig came too late to meet Durik, who had found refuge there in year 29.", StringComparison.Ordinal));
        Assert.Contains(parts[0].Lines, l => l.Text.StartsWith("Durik (carpenter; ", StringComparison.Ordinal));
    }

    /// <summary>Everything runs towards the climax, so most of the novel lies before it.</summary>
    [Fact]
    public void The_climax_comes_late() => Assert.All(All, n =>
    {
        Fact[] scenes = [.. n.Novel.Chapters.SelectMany(c => c.Scenes)];
        Assert.True(scenes.Count(s => IdOf(s) < IdOf(n.Novel.Climax)) >= scenes.Length / 2);
    });

    /// <summary>A reader can tell the voices apart: each looks, acts and speaks in a way of their own, and carries something else.</summary>
    [Fact]
    public void No_two_voices_are_alike() => Assert.All(All, n =>
    {
        string[] parts = [.. n.Novel.Voices.SelectMany(v => n.Book.PortraitOf(n.Book.Facts.Get("figure", v)).Split("; "))];
        Assert.Equal(n.Novel.Voices.Count() * 4, parts.Length);
        Assert.Equal(parts.Length, parts.Distinct().Count());
    });

    /// <summary>A reader can say what a novel is about, and not every world tells the same one.</summary>
    [Fact]
    public void Novels_have_a_conflict_and_not_always_the_same()
    {
        NovelTheme[] themes = [.. All.Select(n => n.Novel.Theme)];
        Assert.True(themes.Count(t => t == NovelTheme.People) <= themes.Length / 12);
        Assert.All(themes.GroupBy(t => t), g => Assert.True(g.Count() <= themes.Length / 5, g.Key.ToString()));
    }

    /// <summary>Murders and thrones weigh more than hunger or a heresy, but do not push them out.</summary>
    [Fact]
    public void Every_conflict_leads_some_novel()
    {
        NovelTheme[] themes = [.. All.Select(n => n.Novel.Theme)];
        Assert.All(Enum.GetValues<NovelTheme>().Where(t => t != NovelTheme.People), t => Assert.Contains(t, themes));
    }

    /// <summary>A novel about a relic tells whose hands it went through, in the order of time, up to its last scene.</summary>
    [Fact]
    public void A_relic_has_a_way_of_its_own() => Assert.All(All.Where(n => n.Novel.Theme == NovelTheme.Relic), n =>
    {
        int relic = n.Book.Facts.ParticipantsOf(n.Novel.Climax).First(p => p.Text("kind") == "artifact").Number("ref_id");
        int last = n.Novel.Chapters.SelectMany(c => c.Scenes).Max(IdOf);
        int[] way = [.. n.Book.Facts.EventsOf("artifact", relic).Select(IdOf).Where(e => e <= last)];
        Assert.Contains(IdOf(n.Novel.Climax), way);
        Assert.Contains(n.Book.Tell(n.Novel).Parts, p => p.Lines.Select(l => l.Event ?? 0).SequenceEqual(way));
    });

    /// <summary>Someone who swears after a famine has only begun. What they do about it comes later.</summary>
    [Fact]
    public void An_oath_over_the_starved_is_no_climax() => Assert.All(All, n => Assert.NotEqual("event.hunger_oath", n.Novel.Climax.Text("type")));

    /// <summary>Whoever takes the throne for a starved child does it because of the hunger. In world 4 Ifan does.</summary>
    [Fact]
    public void A_throne_taken_for_the_starved_is_about_hunger()
    {
        Novel novel = NovelOf(4).Novel;
        Assert.Equal("event.usurpation", novel.Climax.Text("type"));
        Assert.Equal(NovelTheme.Hunger, novel.Theme);
        Assert.Contains(novel.Chapters.SelectMany(c => c.Scenes), s => s.Text("type") == "event.hunger_oath");
    }

    /// <summary>In world 14 Tharush is at home in Elmia at first, and lives among the Sharar Clans many years later.</summary>
    [Fact]
    public void A_chapter_is_set_where_its_voice_lived_then()
    {
        (LegendBook book, Novel novel) = NovelOf(14);
        TalePart[] parts = [.. book.Tell(novel).Parts];
        string SettingOf(string chapter) => parts.First(p => p.Heading.StartsWith(chapter, StringComparison.Ordinal)).Lines[0].Text;
        Assert.StartsWith("The setting is the Grove of Elmia.", SettingOf("Chapter 1: Tharush"), StringComparison.Ordinal);
        Assert.StartsWith("The setting is the Sharar Clans.", SettingOf("Chapter 11: Tharush"), StringComparison.Ordinal);
    }

    /// <summary>A relic is told of by the realm that lost it. In world 23 it is taken from the Hold of Gundrike.</summary>
    [Fact]
    public void A_relic_belongs_to_those_who_were_robbed() => Assert.Equal("The relic of the Hold of Gundrike", LazyBooks.Value[22].TitleOf(NovelOf(23).Novel));

    /// <summary>Each theme has a title of its own, in every language.</summary>
    [Fact]
    public void Every_theme_has_a_title() => Assert.All(Phrasebook.Languages, language =>
    {
        Phrasebook phrases = Phrasebook.Parse(Reference.ReadLocale(language));
        string[] titles = [.. Enum.GetNames<NovelTheme>().Select(t => phrases["novel.title_" + t.ToLowerInvariant()])];
        Assert.Equal(titles.Length, titles.Distinct().Count());
        Assert.All(titles, t => Assert.Contains("{civ}", t));
    });

    /// <summary>A feud that lasts for twenty years does not begin for nothing.</summary>
    [Fact]
    public void Most_quarrels_have_a_reason()
    {
        string[] quarrels = [.. All.SelectMany(n => n.Book.Tell(n.Novel).Parts.SelectMany(p => p.Lines).Select(l => l.Text)).Where(l => l.Contains("quarrelled at the court"))];
        Assert.NotEmpty(quarrels);
        Assert.True(quarrels.Count(q => q.Contains("stood in the way") || q.Contains("feared the gods") || q.Contains("had no patience") || q.Contains("closest to the throne")) >= quarrels.Length * 3 / 4);
    }

    /// <summary>Rivals remember their earlier fights.</summary>
    [Fact]
    public void A_fight_after_other_fights_says_how_those_went()
    {
        string[] fights = [.. All.SelectMany(n => n.Book.Tell(n.Novel).Parts.SelectMany(p => p.Lines).Select(l => l.Text)).Where(l => l.Contains(" in single combat") || l.Contains(" fought again, and "))];
        Assert.All((string[])["once before.", "times before, and never lost.", "Until then it had always been", " fights before."],
            how => Assert.Contains(fights, f => f.Contains(how)));
        Assert.DoesNotContain(fights, f => f.Contains("had won 0"));
    }

    /// <summary>A writer has to know who a voice has to do with. In world 7 the smith Asha would be only a name.</summary>
    [Fact]
    public void Newcomers_are_introduced_once()
    {
        Assert.All(All, n =>
        {
            string[] names = [.. n.Book.Tell(n.Novel).Parts.SelectMany(p => p.Lines).Select(l => l.Text).Where(l => l.StartsWith("New here: ", StringComparison.Ordinal))];
            Assert.Equal(names.Length, names.Distinct().Count());
        });
        (LegendBook book, Novel novel) = NovelOf(7);
        Assert.Contains(book.Tell(novel).Parts.SelectMany(p => p.Lines), l => l.Text.StartsWith("New here: Asha (", StringComparison.Ordinal) && l.Text.EndsWith("; once made Blooddawn", StringComparison.Ordinal));
    }

    /// <summary>A newcomer comes before the scene they enter with, and shares no look, habit or keepsake with someone who was introduced.</summary>
    [Fact]
    public void Newcomers_enter_before_their_scene()
    {
        (LegendBook book, Novel novel) = NovelOf(6);
        TalePart[] parts = [.. book.Tell(novel).Parts];
        string[] chapter = [.. parts.First(p => p.Heading.StartsWith("Chapter 1:", StringComparison.Ordinal)).Lines.Select(l => l.Text)];
        int entrance = Array.FindIndex(chapter, l => l.StartsWith("New here: Yrsa (", StringComparison.Ordinal));
        Assert.True(entrance >= 0);
        Assert.Equal(entrance + 1, Array.FindIndex(chapter, l => l.Contains("Yrsa made Solveig champion", StringComparison.Ordinal)));
        Assert.Single(parts.SelectMany(p => p.Lines), l => l.Text.Contains("key to a door that was walled up", StringComparison.Ordinal));
        Assert.DoesNotContain(parts.SelectMany(p => p.Lines), l => l.Text.StartsWith("Meanwhile: Then,", StringComparison.Ordinal));
    }

    /// <summary>In world 10 Neleth talks Mairan out of an office and gets it.</summary>
    [Fact]
    public void A_lost_office_goes_to_someone()
    {
        (LegendBook book, Novel novel) = NovelOf(10);
        string[] lines = [.. book.Tell(novel).Parts.SelectMany(p => p.Lines).Select(l => l.Text)];
        Assert.Contains(lines, l => l.Contains("stripped Mairan of the office", StringComparison.Ordinal) && l.Contains("The office went to Neleth.", StringComparison.Ordinal));
        Assert.Contains(lines, l => l.Contains("Neleth had hoped to be marshal, but Mairan was chosen.", StringComparison.Ordinal));
    }

    /// <summary>What someone does is not news to them.</summary>
    [Fact]
    public void News_is_about_others() => Assert.All(All, n =>
    {
        TalePart[] parts = [.. n.Book.Tell(n.Novel).Parts.Where(p => p.Heading.StartsWith("Chapter ", StringComparison.Ordinal))];
        Assert.All(n.Novel.Chapters.Zip(parts), c => Assert.All(c.Second.Lines.Where(l => l.Text.StartsWith("Meanwhile", StringComparison.Ordinal)),
            l => Assert.DoesNotContain(n.Book.Facts.ParticipantsOf(n.Book.Facts.Get("event", l.Event!.Value)),
                p => p.Text("kind") == "figure" && p.Number("ref_id") == c.First.Voice)));
    });

    /// <summary>The last thing a reader hears is the last scene, or what came of it, and not what happened elsewhere.</summary>
    [Fact]
    public void A_novel_ends_with_its_last_scene() => Assert.All(All, n =>
    {
        TalePart end = n.Book.Tell(n.Novel).Parts.Last(p => p.Heading.StartsWith("Chapter ", StringComparison.Ordinal));
        Fact last = n.Novel.Chapters.Last().Scenes[^1];
        Assert.All(end.Lines.Where(l => l.Event > IdOf(last)), l => Assert.Contains(last, n.Book.Facts.CausesOf(n.Book.Facts.Get("event", l.Event!.Value))));
    });

    /// <summary>Whoever writes a voice knows whom they lost since their last chapter, even if the history hardly speaks of it.</summary>
    [Fact]
    public void A_chapter_mourns_the_family_of_its_voice()
    {
        int losses = 0;
        Assert.All(All, n =>
        {
            NovelChapter[] chapters = [.. n.Novel.Chapters];
            TalePart[] parts = [.. n.Book.Tell(n.Novel).Parts.Where(p => p.Heading.StartsWith("Chapter ", StringComparison.Ordinal))];
            for (int i = 0; i < chapters.Length; i++)
            {
                foreach ((string Text, int? Event) line in parts[i].Lines.Where(l => l.Text.StartsWith("Loss of ", StringComparison.Ordinal)))
                {
                    int loss = line.Event!.Value;
                    Assert.Equal(loss < IdOf(chapters[i].Scenes[0]), line.Text.Contains(", before this chapter: ", StringComparison.Ordinal));
                    losses++;
                    int voice = chapters[i].Voice!.Value;
                    Fact since = chapters.Take(i).LastOrDefault(c => c.Voice == voice)?.Scenes[^1] ?? chapters[i].Scenes[0];
                    Assert.InRange(loss, IdOf(since) + 1, IdOf(chapters[i].Scenes[^1]) - 1);
                    Assert.Contains(n.Book.Facts["figure"], f => f.NumberOrNull("death_event_id") == loss && f.Number("figure_id") != voice);
                }
            }
        });
        Assert.True(losses >= Worlds / 2, $"{losses} losses");
    }

    /// <summary>A monster is more than a name when someone comes for it.</summary>
    [Fact]
    public void A_slain_monster_has_a_past()
    {
        string[] hunts = [.. All.SelectMany(n => n.Book.Tell(n.Novel).Parts.SelectMany(p => p.Lines).Select(l => l.Text)).Where(l => l.Contains(" slew "))];
        Assert.NotEmpty(hunts);
        Assert.Contains(hunts, h => h.Contains("had lain there for"));
    }

    [Fact]
    public void Parts_stand_above_their_chapters() => Assert.All(All, n =>
    {
        LegendLine[] lines = [.. new LegendPages(n.Book).Open(new LegendRef("novel", n.Novel.Strands[0].Hero)).Lines];
        Assert.Equal(n.Novel.Parts.Count(), lines.Count(l => l.Kind == LineKind.PartHeading));
        Assert.All(lines.Index().Where(l => l.Item.Kind == LineKind.PartHeading), l => Assert.Equal(LineKind.Heading, lines[l.Index + 2].Kind));
    });

    [Fact]
    public void Every_novel_can_be_told_in_every_language()
    {
        foreach (Phrasebook phrases in Phrasebook.Languages.Select(l => Phrasebook.Parse(Reference.ReadLocale(l))))
        {
            Assert.All(All, n =>
            {
                TaleText text = new LegendBook(n.Book.Facts, HistoryDefinitions.Parse(Reference.ReadDefinitions()), phrases).Tell(n.Novel);
                Assert.All(text.Parts.SelectMany(p => p.Lines).Select(l => l.Text).Append(text.Title).Concat(text.About).Concat(text.Parts.Select(p => p.Heading)),
                    t => Assert.DoesNotMatch(@"\{\w+\}|\b(novel|saga|tale|legends|event|goal|portrait|look|habit|speech|keepsake)\.\w", t));
            });
        }
    }

    private static LegendBook Open(WorldPackage world) =>
        new(new Facts(world.Tables), HistoryDefinitions.Parse(world.Definitions), Phrasebook.Parse(Reference.ReadLocale("en")));

    /// <summary>A long history has a novel for each age of two centuries, each with other voices, and its events can be read by century.</summary>
    [Fact]
    public void A_long_history_has_a_novel_for_each_age()
    {
        LegendBook[] books = [.. Enumerable.Range(1, 4).AsParallel().AsOrdered().Select(seed => new LegendBook(
            new Facts(WorldBuilder.Build(new WorldSettings(seed), Reference.ReadDefinitions(), 1000).Tables),
            HistoryDefinitions.Parse(Reference.ReadDefinitions()), Phrasebook.Parse(Reference.ReadLocale("en"))))];
        foreach (LegendBook book in books)
        {
            IReadOnlyList<Novel> novels = book.FindNovels();
            Assert.InRange(novels.Count, 3, 5);
            int[] voices = [.. novels.SelectMany(n => n.Voices)];
            Assert.Equal(voices.Length, voices.Distinct().Count());
            Assert.True(novels.Select(n => n.Theme).Distinct().Count() >= 3);

            var pages = new LegendPages(book);
            LegendFilter[] centuries = [.. pages.FiltersOf(Chapter.Timeline).Where(f => f.Kind == FilterKind.Century)];
            Assert.Equal(10, centuries.Length);
            Assert.Equal(book.Facts.ChronicleEvents.Count(), centuries.Sum(c => pages.List(Chapter.Timeline, c).Lines.Count(l => l.Target?.Kind == "event")));
        }
    }

    /// <summary>The same ruler shuts the same granaries five times in this novel. Only the first time takes all the words.</summary>
    [Theory]
    [InlineData("en", 1)]
    [InlineData("id", 5)] // It has no short texts yet, so nothing may be missing.
    public void What_comes_again_is_told_in_few_words(string language, int inFull)
    {
        WorldPackage world = WorldBuilder.Build(new WorldSettings(12345), Reference.ReadDefinitions(), 300);
        var book = new LegendBook(new Facts(world.Tables), HistoryDefinitions.Parse(world.Definitions), Phrasebook.Parse(Reference.ReadLocale(language)));
        string[] lines = [.. book.Tell(book.FindNovels()[0]).Parts.SelectMany(p => p.Lines).Select(l => l.Text)];
        string mark = language == "en" ? "and kept the food for the court" : book.Phrases["event.granary_shut"].Split("{civ}")[1].Split("{deaths}")[0];
        Assert.Equal(inFull, lines.Count(l => l.Contains(mark, StringComparison.Ordinal)));
    }
}
