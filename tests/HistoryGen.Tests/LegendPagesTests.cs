using HistoryGen.Core.Definitions;
using HistoryGen.Core.Legends;
using HistoryGen.Core.Schema;
using HistoryGen.Core.World;
using HistoryGen.Package;

namespace HistoryGen.Tests;

/// <summary>The legends as pages that point to one another.</summary>
public class LegendPagesTests
{
    /// <summary>Between them they have every kind of page: a new god, a mad cultivator, fallen realms and rebels.</summary>
    private static readonly WorldPackage[] Worlds =
    [
        .. new[] { new WorldSettings(12345), new WorldSettings(68), new WorldSettings(7) }.Select(s => WorldBuilder.Build(s, Reference.ReadDefinitions())),
    ];

    public static TheoryData<string> Languages => [.. Phrasebook.Languages];

    /// <summary>Who opens a world for the first time gets a story, a person and a war to begin with.</summary>
    [Theory]
    [InlineData(50, true)]
    [InlineData(300, false)] // A tale that is only sought when it is opened: to look for the novels of a long history takes too long for a first page.
    public void The_first_page_suggests_where_to_begin(int years, bool hasNovel)
    {
        LegendPages pages = Open(WorldBuilder.Build(new WorldSettings(12345), Reference.ReadDefinitions(), years), "en");
        LegendLine[] lines = [.. pages.List(Chapter.World, new LegendFilter(FilterKind.All)).Lines];
        LegendRef[] first = [.. lines.SkipWhile(l => l.Text.Text != "Where to begin").Skip(1).TakeWhile(l => l.Kind == LineKind.Row).Select(l => l.Target!.Value)];
        Assert.Equal(hasNovel ? "novel" : "tale", first[0].Kind);
        if (!hasNovel)
        {
            LegendLine best = pages.List(Chapter.Tales, new LegendFilter(FilterKind.All)).Lines.First(l => l.Target is { Kind: "tale" });
            Assert.Equal(pages.Open(best.Target!.Value).Write(), pages.Open(first[0]).Write());
            Assert.Contains("Their tale: ", pages.Open(new LegendRef("figure", best.Target.Value.Id)).Write());
        }
        Assert.Equal(["figure", "collection", "desk"], first.Skip(1).Select(t => t.Kind));
    }

    [Theory]
    [MemberData(nameof(Languages))]
    public void Every_link_leads_to_a_page_and_every_text_is_whole(string language)
    {
        foreach (WorldPackage world in Worlds)
        {
            LegendPages pages = Open(world, language);
            var seen = new HashSet<LegendRef>();
            var waiting = new Queue<LegendRef>([new LegendRef(Chapter.World)]);
            while (waiting.TryDequeue(out LegendRef target))
            {
                if (!seen.Add(target))
                {
                    continue;
                }
                LegendPage page = PageOf(pages, target);
                Assert.NotEmpty(page.Lines);
                foreach (LegendLine line in page.Lines)
                {
                    Assert.DoesNotMatch(@"\{\w+\}|[\uE000-\uE002]|\b(ui|legends|desk|theme|chart|tale|saga|oath|novel|portrait|look|habit|speech|keepsake|event|name|seed|race|cause|occupation|worker|guild|way|stage|price|state|goal|biome|change|wish|fade|sex)\.\w|^\W*$", line.Text.Text);
                    Assert.DoesNotMatch(@"(?i)\b([a-z]{3,}) \1\b", line.Text.Text); // "ajaran Ajaran"
                    Assert.All(line.Text.Links, l =>
                    {
                        Assert.InRange(l.End, l.Start + 1, line.Text.Text.Length);
                        Assert.NotEqual(target, l.Target);
                        waiting.Enqueue(l.Target);
                    });
                    if (line.Target is { } opened)
                    {
                        waiting.Enqueue(opened);
                    }
                }
            }
            // From the first page everything can be reached.
            foreach ((string kind, string table) in (ReadOnlySpan<(string, string)>)
                [
                    ("figure", "figure"), ("entity", "entity"), ("site", "site"), ("dynasty", "dynasty"),
                    ("artifact", "artifact"), ("collection", "event_collection"),
                    ("species", "species"), ("forebear", "forebear"),
                ])
            {
                Assert.Equal(world.Tables[table].Count, seen.Count(s => s.Kind == kind));
            }
        }
    }

    [Fact]
    public void Lists_hold_everything_and_can_be_narrowed()
    {
        WorldPackage world = Worlds[0];
        LegendPages pages = Open(world, "en");
        var facts = new Facts(world.Tables);
        int people = facts["figure"].Count(f => !Facts.IsBeast(f));
        int Rows(Chapter chapter, LegendFilter filter, string search = "") => pages.List(chapter, filter, search).Lines.Count(l => l.Target is not null);

        Assert.Equal(people, Rows(Chapter.People, new(FilterKind.All)));
        Assert.Equal(facts["figure"].Count(f => !Facts.IsBeast(f) && !f.Has("death_year")), Rows(Chapter.People, new(FilterKind.Living)));
        Assert.Equal(facts["event"].Count, Rows(Chapter.Timeline, new(FilterKind.All)));
        Assert.Equal(facts["event"].Count,
            pages.FiltersOf(Chapter.Timeline).Where(f => f.Kind == FilterKind.Age).Sum(f => Rows(Chapter.Timeline, f)));
        foreach (LegendFilter filter in pages.FiltersOf(Chapter.Timeline).Where(f => f.Kind == FilterKind.Realm))
        {
            Assert.Equal(facts.Events(realm: filter.Id).Count(), Rows(Chapter.Timeline, filter));
        }

        // The words of a search may stand anywhere, in any order and in any case.
        LegendLine first = pages.List(Chapter.People, new(FilterKind.All)).Lines.First(l => l.Target is not null);
        string[] words = first.Text.Text.ToUpperInvariant().Split([' ', '\n']);
        Assert.Contains(first.Target, pages.List(Chapter.People, new(FilterKind.All), $"{words[^1]} {words[0]}").Lines.Select(l => l.Target));
        Assert.Equal(0, Rows(Chapter.People, new(FilterKind.All), "no such person"));
    }

    /// <summary>The search over all chapters finds everyone and everything by name, and leads on to the lists.</summary>
    [Theory]
    [MemberData(nameof(Languages))]
    public void Everything_can_be_found_by_its_name(string language)
    {
        LegendPages pages = Open(Worlds[2], language);
        LegendPage Find(string search) => pages.List(Chapter.World, new(FilterKind.All), search);
        foreach (Chapter chapter in Enum.GetValues<Chapter>().Where(c => c is not (Chapter.World or Chapter.Tales or Chapter.Timeline)))
        {
            foreach (LegendLine row in pages.List(chapter, new(FilterKind.All)).Lines.Where(l => l.Kind == LineKind.Row))
            {
                LegendPage found = Find(row.Text.Text.Split('\n')[0].ToUpperInvariant());
                Assert.True(found.Lines.Any(l => l.Target == row.Target || l.Target == new LegendRef(chapter)), row.Text.Text);
            }
        }
        // The long chapters are not written for a search, only pointed to, until somebody opened them.
        LegendRef tales = new(Chapter.Tales);
        LegendPage nothing = Find("no such thing");
        Assert.Equal([tales, new LegendRef(Chapter.Timeline)], nothing.Lines.Select(l => l.Target).OfType<LegendRef>());
        LegendLine tale = pages.List(Chapter.Tales, new(FilterKind.All)).Lines.First(l => l.Kind == LineKind.Row);
        Assert.Contains(Find(tale.Text.Text.Split('\n')[0]).Lines, l => l.Target == tale.Target);
        Assert.DoesNotContain(Find("no such thing").Lines, l => l.Target == tales);
        // A search of spaces is none.
        Assert.Contains(Find("  ").Lines, l => l.Target == new LegendRef(Chapter.People));
    }

    /// <summary>Every name in a text says who it is, in every language, and an event or a list opens at once.</summary>
    [Theory]
    [InlineData("en")]
    [InlineData("id")]
    [InlineData("zh_Hans")]
    public void Every_name_has_a_card(string language)
    {
        LegendPages pages = Open(Worlds[0], language);
        var facts = new Facts(Worlds[0].Tables);
        LegendRef[] names =
        [
            .. facts["figure"].Select(f => new LegendRef("figure", f.Number("figure_id"))), .. facts["entity"].Select(e => new LegendRef("entity", e.Number("entity_id"))),
            .. facts["site"].Select(s => new LegendRef("site", s.Number("site_id"))), .. facts["dynasty"].Select(d => new LegendRef("dynasty", d.Number("dynasty_id"))),
            .. facts["event_collection"].Select(w => new LegendRef("collection", w.Number("collection_id"))), .. facts["artifact"].Select(a => new LegendRef("artifact", a.Number("artifact_id"))),
        ];
        Assert.All(names, name =>
        {
            LegendCard card = pages.Introduce(name)!;
            Assert.Equal(pages.Open(name).Lines.First(l => l.Kind == LineKind.Title).Text.Text, card.Name);
            Assert.NotEqual("", card.About);
            Assert.DoesNotContain(card.Name + card.About + card.Deed, c => c is >= '\uE000' and <= '\uE002' or '\n');
        });
        Assert.Null(pages.Introduce(new LegendRef(Chapter.People)));
        Assert.Null(pages.Introduce(new LegendRef("event", 1)));
        Assert.Null(pages.Introduce(new LegendRef("age", 0)));
    }

    /// <summary>The numbers beside the events of a war are those of its places on the map.</summary>
    [Fact]
    public void The_places_of_a_war_are_numbered_in_order()
    {
        var facts = new Facts(Worlds[0].Tables);
        LegendPages pages = Open(Worlds[0], "en");
        LegendPage[] wars = [.. facts["event_collection"].Select(w => pages.Open(new LegendRef("collection", w.Number("collection_id")))).Where(p => p.Route is not null)];
        Assert.NotEmpty(wars);
        Assert.All(wars, page =>
        {
            LegendRoute route = page.Route!;
            Assert.Equal(Enumerable.Range(1, route.Stops.Count), route.Stops.Select(s => s.Number));
            Assert.Equal(route.Stops.Select(s => new LegendRef("site", s.SiteId)), route.Text.Links.Select(l => l.Target));
            Assert.Equal(route.Stops.Select(s => s.Number), page.Lines.Select(l => l.Stop).Where(s => s > 0).Distinct());
            Assert.NotNull(page.Year);
            Assert.All(page.Lines.Where(l => l.Stop > 0), l =>
                Assert.Equal(facts.Get("event", l.Target!.Value.Id).Number("site_id"), route.Stops[l.Stop - 1].SiteId));
        });
    }

    /// <summary>While the years go by, the greatest event of a span of them is told. Its page leads back to its year.</summary>
    [Fact]
    public void The_greatest_event_of_some_years_is_found()
    {
        var facts = new Facts(Worlds[0].Tables);
        LegendPages pages = Open(Worlds[0], "en");
        LegendNews news = pages.GreatestEvent(0, facts.EndYear)!;
        Fact told = facts.Get("event", news.Line.Target!.Value.Id);
        Assert.Equal(facts.ChronicleEvents.Max(e => e.Number("importance")), told.Number("importance"));
        LegendPage page = pages.Open(news.Line.Target.Value);
        Assert.Equal((told.Number("year"), news.Cell), (page.Year, page.Cell));
        Assert.Null(pages.GreatestEvent(facts.EndYear, facts.EndYear));
        Assert.Equal(facts.EndYear, pages.List(Chapter.World, new(FilterKind.All)).Year);
        Assert.Null(pages.List(Chapter.People, new(FilterKind.All)).Year);
    }

    /// <summary>Whoever has the name comes before those whose text only mentions it.</summary>
    [Fact]
    public void A_search_puts_names_first()
    {
        LegendPages pages = Open(WorldBuilder.Build(new WorldSettings(7), Reference.ReadDefinitions(), 300), "en");
        LegendLine[] found = [.. pages.List(Chapter.World, new(FilterKind.All), "ragvor").Lines];
        LegendLine first = found.First(l => l.Kind == LineKind.Row);
        Assert.Equal("figure", first.Target!.Value.Kind);
        Assert.StartsWith("Ragvor", first.Text.Text, StringComparison.Ordinal);
        // The world for new readers begins with a story that is easy to follow.
        Invitation invitation = pages.FindFirstStory()!;
        Assert.Equal(("Ragvor", "Ragvor and the Old Curse"), (invitation.Name, invitation.Title));
        Assert.True(pages.Open(invitation.Target).Lines.Count > 10);
    }

    /// <summary>The chapter of the gods has every god and everyone who tried to become one, each once and under the right heading.</summary>
    [Fact]
    public void The_chapter_of_the_gods_holds_every_god_and_every_seeker()
    {
        foreach (WorldPackage world in Worlds)
        {
            var facts = new Facts(world.Tables);
            LegendPages pages = Open(world, "en");
            LegendLine[] lines = [.. pages.List(Chapter.Heaven, new(FilterKind.All)).Lines];
            LegendRef[] Under(string heading) =>
                [.. lines.SkipWhile(l => l.Kind != LineKind.Heading || l.Text.Text != heading).Skip(1).TakeWhile(l => l.Kind == LineKind.Row).Select(l => l.Target!.Value)];
            IEnumerable<LegendRef> Gods(bool fallen) => facts["entity"].Where(e => e.Text("type") == "entity.deity" && e.Has("ended_event_id") == fallen)
                .Select(e => new LegendRef("entity", e.Number("entity_id")));
            IEnumerable<LegendRef> Seekers(params string[] states) => facts["cultivator"].Where(c => states.Contains(c.Text("state_key")))
                .Select(c => new LegendRef("figure", c.Number("figure_id")));

            Assert.Equivalent(Gods(false), Under("On the thrones of heaven"), strict: true);
            Assert.Equivalent(Gods(true), Under("Fallen gods"), strict: true);
            Assert.Equal(4, Under("The ways to heaven").Length);
            Assert.Equal(5, Under("The stages, from the first to the last").Length);
            Assert.Equivalent(Seekers("cultivation.walking", "cultivation.mad"), Under("On the path today"), strict: true);
            Assert.Equivalent(Seekers("cultivation.dead", "cultivation.ascended"), Under("Those who walked it before"), strict: true);
            Assert.Equal(Gods(false).Count() + Gods(true).Count(), pages.List(Chapter.Heaven, new(FilterKind.Gods)).Lines.Count(l => l.Target is not null));
        }
    }

    /// <summary>The page of a god who was a mortal tells the way up, and who lost the throne to them points to them.</summary>
    [Fact]
    public void A_god_who_was_a_mortal_shows_the_climb()
    {
        var facts = new Facts(Worlds[0].Tables);
        LegendPages pages = Open(Worlds[0], "en");
        Fact seeker = facts["cultivator"].First(c => c.Text("state_key") == "cultivation.ascended");
        LegendRef god = new("entity", seeker.Number("god_entity_id"));
        LegendLine[] climb = [.. pages.Open(god).Lines.SkipWhile(l => l.Text.Text != "The climb to heaven").Skip(1).TakeWhile(l => l.Kind == LineKind.Item)];
        Assert.Equal("event.ascended", facts.Get("event", climb[^1].Target!.Value.Id).Text("type"));
        Assert.True(climb.Length >= seeker.Number("stage"));
        LegendRef fallen = new("entity", facts.Get("entity", god.Id).Json("values_json").GetProperty("replaced").GetInt32());
        Assert.Contains(pages.Open(fallen).Lines, l => l.Text.Links.Any(k => k.Target == god) && l.Text.Text.StartsWith("Lost the throne to", StringComparison.Ordinal));
    }

    /// <summary>From the first pair until today there is one line of time, and each event is in one age of it.</summary>
    [Fact]
    public void The_ages_follow_each_other_from_the_first_pair_until_today()
    {
        Assert.All(Worlds, world =>
        {
            var facts = new Facts(world.Tables);
            Assert.Equal(Enum.GetValues<AgeKey>(), facts.Ages.Select(a => a.Key));
            Assert.Equal(facts.Get("event", facts["species"][0].Number("emerged_event_id")).Number("year"), facts.Ages[0].Start);
            Assert.Equal(facts.EndYear, facts.Ages[^1].End);
            Assert.All(facts.Ages, a => Assert.True(a.Years > 0));
            Assert.All(facts.Ages.Skip(1).Zip(facts.Ages), pair => Assert.Equal(pair.Second.End, pair.First.Start));
            Assert.Equal(facts.EndYear, facts.Ages[^1].Years);
            Assert.Equal(facts.YearsSinceFirstPair(facts.EndYear), facts.Ages.Sum(a => a.Years));
            Assert.All(facts.ChronicleEvents, e => Assert.Equal(AgeKey.Chronicles, facts.AgeOf(e).Key));
            Assert.All(facts["event"].Where(e => e.Number("era") == 0), e => Assert.Equal(AgeKey.Realms, facts.AgeOf(e).Key));
            Assert.All(facts.OriginEvents, e => Assert.True(facts.AgeOf(e).Key <= AgeKey.Heroes));
        });
    }

    [Fact]
    public void Causes_and_effects_point_to_each_other()
    {
        var facts = new Facts(Worlds[0].Tables);
        LegendPages pages = Open(Worlds[0], "en");
        Fact link = facts["event_cause"][0];
        LegendRef cause = new("event", link.Number("cause_event_id"));
        LegendRef effect = new("event", link.Number("event_id"));
        Assert.Contains(pages.Open(cause).Lines, l => l.Target == effect);
        Assert.Contains(pages.Open(effect).Lines, l => l.Target == cause);
    }

    [Fact]
    public void Marks_change_nothing_but_the_links()
    {
        WorldPackage world = Worlds[0];
        var facts = new Facts(world.Tables);
        HistoryDefinitions history = HistoryDefinitions.Parse(world.Definitions);
        foreach (Phrasebook phrases in Phrasebook.Languages.Select(l => Phrasebook.Parse(Reference.ReadLocale(l))))
        {
            var plain = new LegendBook(facts, history, phrases);
            var marked = new LegendBook(facts, history, phrases) { MarksNames = true };
            foreach (Fact e in facts["event"])
            {
                LinkedText text = LinkedText.Parse(marked.Tell(e));
                Assert.Equal(plain.Tell(e), text.Text);
                Assert.All(text.Links, l => Assert.Equal(
                    plain.Display(l.Target.Kind, l.Target.Id), text.Text.Substring(l.Start, l.Length), ignoreCase: true));
            }
        }
    }

    /// <summary>A founder who loses the throne without a child, and founds another house later, leaves the first one empty.</summary>
    [Fact]
    public void A_house_without_members_has_a_page_with_its_founder()
    {
        WorldPackage world = Worlds[0];
        DbValue[] house = world.Tables["dynasty"][0];
        int column = WorldSchema.Tables.Single(t => t.Name == "figure").Columns.ToList().FindIndex(c => c.Name == "dynasty_id");
        var tables = new Dictionary<string, IReadOnlyList<DbValue[]>>(world.Tables)
        {
            ["figure"] = [.. world.Tables["figure"].Select(f => f[column].IsNull || f[column].Number != house[0].Number ? f : [.. f[..column], DbValue.Null, .. f[(column + 1)..]])],
        };
        var pages = new LegendPages(new LegendBook(
            new Facts(tables), HistoryDefinitions.Parse(world.Definitions), Phrasebook.Parse(Reference.ReadLocale("en"))));

        LegendLine life = Assert.Single(pages.Open(new LegendRef("dynasty", (int)house[0].Number)).Lines, l => l.Life is not null);
        Assert.Equal(world.Tables["figure"].First(f => f[0].Number == house[2].Number)[3].Number, life.Life!.Born);
    }

    private static LegendPages Open(WorldPackage world, string language) => new(new LegendBook(
        new Facts(world.Tables), HistoryDefinitions.Parse(world.Definitions), Phrasebook.Parse(Reference.ReadLocale(language))));

    /// <summary>Every story is about something, and every theme on offer has a story.</summary>
    [Fact]
    public void Stories_can_be_narrowed_to_a_theme()
    {
        foreach (WorldPackage world in Worlds)
        {
            LegendPages pages = Open(world, "en");
            LegendFilter[] themes = [.. pages.FiltersOf(Chapter.Tales).Where(f => f.Kind == FilterKind.Theme)];
            Assert.True(themes.Length > 3);
            LegendRef?[] all = [.. Targets(pages, new LegendFilter(FilterKind.All))];
            LegendRef?[][] parts = [.. themes.Select(t => Targets(pages, t))];
            Assert.All(parts, Assert.NotEmpty);
            Assert.Equal(all.ToHashSet(), parts.SelectMany(p => p).ToHashSet());
            Assert.Equal(all.Length, parts.Sum(p => p.Length));
        }

        static LegendRef?[] Targets(LegendPages pages, LegendFilter filter) =>
            [.. pages.List(Chapter.Tales, filter).Lines.Where(l => l.Kind == LineKind.Row).Select(l => l.Target)];
    }

    /// <summary>The desk has what the writer took, in the order it happened, and it can be taken along with the note.</summary>
    [Theory]
    [MemberData(nameof(Languages))]
    public void A_story_of_ones_own_is_put_in_order(string language)
    {
        LegendPages pages = Open(Worlds[0], language);
        var facts = new Facts(Worlds[0].Tables);
        LegendLine[] empty = [.. pages.Open(LegendPages.Desk).Lines];
        Assert.DoesNotContain(empty, l => l.Kind == LineKind.Item);

        int[] events = [.. facts["event"].Where(e => e.Number("year") > 0).Select(e => e.Number("event_id")).Where((_, i) => i % 500 == 0).Take(5)];
        var person = new LegendRef("figure", facts["figure"][^1].Number("figure_id"));
        foreach (int id in events.Reverse())
        {
            pages.Draft.Toggle(new LegendRef("event", id));
        }
        pages.Draft.Toggle(person);
        pages.Draft.Note = "A cold hall.";
        LegendPage desk = pages.Open(LegendPages.Desk);
        Assert.Equal(events, desk.Lines.Where(l => l.Target is { Kind: "event" }).Select(l => l.Target!.Value.Id));
        Assert.Contains(desk.Lines, l => l.Kind == LineKind.Row && l.Target == person);
        Assert.All(desk.Lines, l => Assert.DoesNotMatch(@"\{\w+\}|\b(desk|theme)\.\w", l.Text.Text));

        string text = pages.WriteDraft("World 12345");
        Assert.Contains("A cold hall.", text, StringComparison.Ordinal);
        Assert.EndsWith("World 12345\n", text, StringComparison.Ordinal);
        Assert.DoesNotMatch("[\uE000-\uE002]", text);
        Assert.DoesNotContain(pages.Phrases["desk.themes"], text, StringComparison.Ordinal);
    }

    /// <summary>When a treasury passes on at once, the story of a life tells it in one line that still names every relic.</summary>
    [Fact]
    public void Relics_that_pass_on_together_are_told_together()
    {
        WorldPackage world = WorldBuilder.Build(new WorldSettings(7), Reference.ReadDefinitions(), 300); // a treasury takes time to fill
        LegendPages pages = Open(world, "en");
        var facts = new Facts(world.Tables);
        var most = facts["event"].Where(e => e.Text("type") == "event.artifact_inherited" && facts.ParticipantsOf(e).Any(p => p.Text("role") == "figure"))
            .GroupBy(e => (Heir: facts.ParticipantsOf(e).First(p => p.Text("role") == "figure").Number("ref_id"), Year: e.Number("year"), Month: e.NumberOrNull("month")))
            .MaxBy(g => g.Count())!;
        Assert.True(most.Count() > 2);
        LegendLine[] lines = [.. pages.Open(new LegendRef("figure", most.Key.Heir)).Lines];
        LegendLine line = Assert.Single(lines, l => l.Text.Text.Contains($"The same goes for {most.Count() - 1} more", StringComparison.Ordinal));
        Assert.Superset(most.Select(e => new LegendRef("artifact", facts.ParticipantsOf(e).First(p => p.Text("kind") == "artifact").Number("ref_id"))).ToHashSet(),
            line.Text.Links.Select(l => l.Target).ToHashSet());
    }

    [Theory]
    [MemberData(nameof(Languages))]
    public void A_novel_knows_where_its_chapters_begin(string language)
    {
        LegendPages pages = Open(Worlds[2], language);
        LegendLine row = pages.List(Chapter.Tales, new LegendFilter(FilterKind.All)).Lines.First(l => l.Target is { Kind: "novel" });
        LegendPage page = pages.Open(row.Target!.Value);
        Assert.True(page.Chapters.Count > 5);
        Assert.Equal(page.Chapters.Order().Distinct(), page.Chapters);
        Assert.All(page.Chapters.Select((line, i) => (page.Lines[line], i + 1)), c =>
        {
            Assert.Equal(LineKind.Heading, c.Item1.Kind);
            Assert.Contains($"{c.Item2}", c.Item1.Text.Text, StringComparison.Ordinal);
        });
    }

    /// <summary>The story comes before the list of those who are in it.</summary>
    [Fact]
    public void A_tale_begins_with_its_story()
    {
        LegendPages pages = Open(Worlds[2], "en");
        string[] headings = [.. pages.Open(pages.FindFirstStory()!.Target).Lines.Where(l => l.Kind == LineKind.Heading).Select(l => l.Text.Text)];
        Assert.Equal("How it began", headings[0]);
        Assert.Equal("Those around them", headings[^1]);
    }

    [Fact]
    public void All_moments_of_a_page_can_be_picked_at_once()
    {
        var draft = new StoryDraft();
        draft.ToggleAll([1, 2]);
        draft.ToggleAll([2, 3]);
        Assert.Equal([1, 2, 3], draft.Moments.Order());
        draft.ToggleAll([1, 3]);
        Assert.Equal([2], draft.Moments);
    }

    /// <summary>A draft is the same after it was saved, and what the world does not have is left out.</summary>
    [Fact]
    public void A_draft_can_be_saved()
    {
        var facts = new Facts(Worlds[0].Tables);
        var draft = new StoryDraft();
        int changes = 0;
        draft.Changed += () => changes++;
        draft.Toggle(new LegendRef("site", 1));
        draft.Toggle(new LegendRef("figure", 1));
        draft.Toggle(new LegendRef("site", 1));
        draft.Toggle(new LegendRef("figure", 99999999));
        draft.Toggle(new LegendRef("event", 3));
        draft.Note = "\"Why?\"\nBecause.";
        Assert.Equal(6, changes);
        Assert.Throws<ArgumentException>(() => draft.Toggle(new LegendRef("species", 1)));

        StoryDraft read = StoryDraft.Parse(draft.ToText(), facts)!;
        Assert.Equal([new LegendRef("figure", 1)], read.Kept);
        Assert.Equal([3], read.Moments);
        Assert.Equal(draft.Note, read.Note);
        Assert.All(["", "{}", "[]", "{\"note\":1}", "null"], t => Assert.Null(StoryDraft.Parse(t, facts)));
    }

    /// <summary>Each member of a house stands in its tree once, below a parent, with a bar that fits on the line of years.</summary>
    [Fact]
    public void A_house_is_shown_as_a_tree_of_lives()
    {
        WorldPackage world = Worlds[2];
        LegendPages pages = Open(world, "en");
        var facts = new Facts(world.Tables);
        foreach (int house in facts["dynasty"].Select(d => d.Number("dynasty_id")))
        {
            LegendLine[] tree = [.. pages.Open(new LegendRef("dynasty", house)).Lines.Where(l => l.Life is not null)];
            Assert.Equal(facts["figure"].Where(f => f.NumberOrNull("dynasty_id") == house).Select(f => f.Number("figure_id")).Order(),
                tree.Select(l => l.Text.Links[0].Target.Id).Order());
            for (int i = 0; i < tree.Length; i++)
            {
                LegendLife life = tree[i].Life!;
                Assert.Equal(tree[i].Level, life.Branches.Count);
                Assert.InRange(life.Born, life.From, life.To);
                Assert.InRange(life.Died ?? life.To, life.Born, life.To);
                // A branch that goes on leads to a later line of its level, before the tree gets back above it.
                for (int level = 0; level < life.Branches.Count; level++)
                {
                    LegendLine? next = tree.Skip(i + 1).FirstOrDefault(l => l.Level <= level + 1);
                    Assert.Equal(life.Branches[level], next?.Level == level + 1);
                }
            }
        }
    }

    /// <summary>The chart of all realms has every town of every year, and at its end those of today.</summary>
    [Fact]
    public void Charts_show_how_realms_grew()
    {
        LegendPages pages = Open(WorldBuilder.Build(new WorldSettings(7), Reference.ReadDefinitions(), 300), "en");
        LegendPage page = pages.List(Chapter.Realms, new LegendFilter(FilterKind.All));
        LegendChart chart = Assert.Single(page.Lines, l => l.Chart is not null).Chart!;
        Assert.Equal(300, chart.LastYear);
        Assert.InRange(chart.Series.Count, 2, 8);
        Assert.Equal(chart.Series.Select(s => s.Realm), page.Lines.Where(l => l.Key.IsKey).Select(l => l.Key.Realm));
        Assert.All(chart.Series, s => Assert.Equal(301, s.Values.Count));

        foreach (LegendRef realm in page.Lines.Where(l => l.Key is { IsKey: true, Realm: not null }).Select(l => l.Text.Links[0].Target))
        {
            LegendChart people = Assert.Single(pages.Open(realm).Lines, l => l.Chart is not null).Chart!;
            Assert.Equal(300, people.LastYear);
            Assert.All(people.Wars, w => Assert.InRange(w.From, 0, w.To));
        }
        Assert.DoesNotContain("Pick a year", page.Write(), StringComparison.Ordinal);
    }

    /// <summary>What a reader takes along has the title first, every sentence of the story, and no marks.</summary>
    [Fact]
    public void A_story_can_be_written_as_plain_text()
    {
        LegendPages pages = Open(Worlds[0], "en");
        LegendRef[] stories = [.. pages.List(Chapter.Tales, new LegendFilter(FilterKind.All)).Lines.Select(l => l.Target).OfType<LegendRef>()];
        Assert.NotEmpty(stories);
        Assert.All(stories, s =>
        {
            Assert.True(s.IsStory);
            LegendPage page = pages.Open(s);
            string text = page.Write();
            Assert.StartsWith(page.Lines.First(l => l.Kind == LineKind.Title).Text.Text + "\n", text, StringComparison.Ordinal);
            Assert.All(page.Lines.Where(l => l.Kind is LineKind.Item or LineKind.Body).Skip(1), l => Assert.Contains(l.Text.Text, text, StringComparison.Ordinal));
            Assert.DoesNotMatch("[\uE000-\uE002]", text);
        });
        Assert.False(new LegendRef("figure", 1).IsStory);
    }

    private static LegendPage PageOf(LegendPages pages, LegendRef target) => target.Chapter is { } chapter
        ? pages.List(chapter, chapter == Chapter.Timeline ? new LegendFilter(FilterKind.All) : pages.FiltersOf(chapter)[0])
        : target.Kind == LegendPages.ThemeKind ? pages.List(Chapter.Tales, new LegendFilter(FilterKind.Theme, target.Id))
        : pages.Open(target);
}
