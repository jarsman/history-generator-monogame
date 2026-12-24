using HistoryGen.Core.Definitions;
using HistoryGen.Core.Legends;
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
                    Assert.DoesNotMatch(@"\{\w+\}|[\uE000-\uE002]|\b(ui|legends|event|name|seed|race|cause|state|goal|biome|change|wish|fade|sex)\.\w|^\W*$", line.Text.Text);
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
            Rows(Chapter.Timeline, new(FilterKind.Chronicle)) + Rows(Chapter.Timeline, new(FilterKind.Backstory)));
        foreach (LegendFilter filter in pages.FiltersOf(Chapter.Timeline).Where(f => f.Kind == FilterKind.Realm))
        {
            Assert.Equal(facts.Events(realm: filter.Realm).Count(), Rows(Chapter.Timeline, filter));
        }

        // The words of a search may stand anywhere, in any order and in any case.
        LegendLine first = pages.List(Chapter.People, new(FilterKind.All)).Lines.First(l => l.Target is not null);
        string[] words = first.Text.Text.ToUpperInvariant().Split([' ', '\n']);
        Assert.Contains(first.Target, pages.List(Chapter.People, new(FilterKind.All), $"{words[^1]} {words[0]}").Lines.Select(l => l.Target));
        Assert.Equal(0, Rows(Chapter.People, new(FilterKind.All), "no such person"));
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

    private static LegendPages Open(WorldPackage world, string language) => new(new LegendBook(
        new Facts(world.Tables), HistoryDefinitions.Parse(world.Definitions), Phrasebook.Parse(Reference.ReadLocale(language))));

    private static LegendPage PageOf(LegendPages pages, LegendRef target) => target.Chapter is { } chapter
        ? pages.List(chapter, chapter == Chapter.Timeline ? new LegendFilter(FilterKind.All) : pages.FiltersOf(chapter)[0])
        : pages.Open(target);
}
