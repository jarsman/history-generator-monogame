using HistoryGen.Core.Definitions;
using HistoryGen.Core.Legends;
using HistoryGen.Core.World;
using HistoryGen.Package;

namespace HistoryGen.Tests;

/// <summary>The story of an oath goes over a century or more, and says nothing that is not in the history.</summary>
public class OathStoryTests
{
    private const int Worlds = 8;

    /// <summary>It has an oath that was sworn a second time, and names its first two only when it is kept.</summary>
    private const int SwornAgain = 31027;

    private static readonly LegendBook[] Books =
    [
        .. Enumerable.Range(1, Worlds).Append(SwornAgain).AsParallel().AsOrdered().Select(seed => Open(WorldBuilder.Build(new WorldSettings(seed), Reference.ReadDefinitions(), years: 300))),
    ];

    private static (LegendBook Book, OathStory Story)[] All => [.. Books.SelectMany(b => b.FindOaths().Select(o => (b, o)))];

    [Fact]
    public void Some_long_histories_have_one()
    {
        Assert.True(Books.Count(b => b.FindOaths().Count > 0) >= Worlds / 4);
        Assert.Contains(All, s => s.Story.Kept.Count > 0);
        Assert.Contains(All, s => s.Story is { Broken: not null, Wars.Count: > 1 });
    }

    [Fact]
    public void All_that_is_told_belongs_to_the_oath() => Assert.All(All, s =>
    {
        (LegendBook book, OathStory story) = s;
        Assert.True(story.Years.To - story.Years.From >= 100);
        Assert.All(story.Kept, k => Assert.Contains(story.Oath, book.Facts.CausesOf(k)));
        if (story.Broken is { } broken)
        {
            Assert.Contains(story.Oath, book.Facts.CausesOf(broken));
            // Nobody holds to an oath that is broken.
            Assert.All(story.Kept, k => Assert.True(k.Number("event_id") < broken.Number("event_id")));
        }
        else
        {
            Assert.Empty(story.Wars);
        }
        Assert.All(story.Wars, w => Assert.Equal(new[] { story.Realms.Keeper, story.Realms.Other }.Order(),
            book.Facts.ParticipantsOf(w).Where(p => p.Text("role") is "attacker" or "defender").Select(p => p.Number("ref_id")).Order()));
    });

    [Fact]
    public void Every_oath_has_a_page_and_can_be_told_in_every_language()
    {
        foreach (string language in Phrasebook.Languages)
        {
            Phrasebook phrases = Phrasebook.Parse(Reference.ReadLocale(language));
            Assert.All(All, s =>
            {
                var book = new LegendBook(s.Book.Facts, HistoryDefinitions.Parse(Reference.ReadDefinitions()), phrases);
                TaleText text = book.Tell(s.Story);
                Assert.All(text.About.Append(text.Title).Concat(text.Parts.SelectMany(p => p.Lines.Select(l => l.Text).Append(p.Heading))),
                    t => Assert.DoesNotMatch(@"\{\w+\}|\b(oath|saga|tale|legends|event)\.\w", t));
                var pages = new LegendPages(book);
                var page = new LegendRef("oath", s.Story.Oath.Number("event_id"));
                Assert.Contains(pages.List(Chapter.Tales, new LegendFilter(FilterKind.All)).Lines, l => l.Target == page);
                Assert.NotEmpty(pages.Open(page).Lines);
            });
        }
    }

    private static LegendBook Open(WorldPackage world) =>
        new(new Facts(world.Tables), HistoryDefinitions.Parse(world.Definitions), Phrasebook.Parse(Reference.ReadLocale("en")));
}
