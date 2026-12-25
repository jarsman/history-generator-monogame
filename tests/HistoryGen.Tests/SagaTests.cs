using HistoryGen.Core.Definitions;
using HistoryGen.Core.Legends;
using HistoryGen.Core.World;
using HistoryGen.Package;

namespace HistoryGen.Tests;

/// <summary>The story of a house goes from ruler to ruler, and says nothing that is not in the history.</summary>
public class SagaTests
{
    private const int Worlds = 40;

    private static readonly LegendBook[] Books =
    [
        .. Enumerable.Range(1, Worlds).AsParallel().AsOrdered().Select(seed => Open(WorldBuilder.Build(new WorldSettings(seed), Reference.ReadDefinitions()))),
    ];

    private static IEnumerable<(LegendBook Book, Saga Saga)> All => Books.SelectMany(b => b.FindSagas(3).Select(s => (b, s)));

    [Fact]
    public void Many_worlds_have_a_saga_of_every_burden()
    {
        Assert.True(Books.Count(b => b.FindSagas(3).Count > 0) >= Worlds / 2);
        Assert.Equal(Enum.GetValues<Burden>(), All.Select(s => s.Saga.Burden).Distinct().Order());
        Assert.Equal(Enum.GetValues<BurdenPart>().Except([BurdenPart.Tried]),
            All.SelectMany(s => s.Saga.Reigns).Select(r => r.Part).Except([BurdenPart.Tried]).Distinct().Order());
    }

    [Fact]
    public void Reigns_are_of_one_house_and_follow_each_other() => Assert.All(All, s =>
    {
        (LegendBook book, Saga saga) = s;
        Assert.True(saga.Reigns.Count >= 3);
        Assert.All(saga.Reigns, r => Assert.Equal(saga.House, book.Facts.Get("figure", r.Ruler).Number("dynasty_id")));
        Assert.All(saga.Reigns.Zip(saga.Reigns.Skip(1)), p => Assert.True(p.First.End <= p.Second.Start));
        // No event is told in two reigns, and all are in the order of reading.
        int[] told = [.. saga.Reigns.SelectMany(r => r.Scenes).Select(e => e.Number("event_id"))];
        Assert.Equal(told.Distinct().Order(), told);
        Assert.All(saga.Reigns, r => Assert.All(r.Scenes, e => Assert.InRange(e.Number("year"), Math.Max(1, r.Start), r.End ?? int.MaxValue)));
    });

    /// <summary>Who stands beside the throne never sat on it in the story, met each ruler named, and did what is told of them.</summary>
    [Fact]
    public void The_shadow_of_the_throne_ties_reigns_together()
    {
        (LegendBook Book, Saga Saga)[] told = [.. All.Where(s => s.Saga.Shadow is not null)];
        Assert.True(told.Length * 4 >= All.Count());
        Assert.All(told, s =>
        {
            Shadow shadow = s.Saga.Shadow!;
            Assert.DoesNotContain(shadow.Figure, s.Saga.Reigns.Select(r => r.Ruler));
            Assert.True(shadow.Rulers.Distinct().Count() >= 2);
            Fact[] life = [.. s.Book.Facts.ChronicleOf(shadow.Figure)];
            Assert.All(shadow.Rulers, r => Assert.Contains(life, e => s.Book.Facts.ParticipantsOf(e).Any(p => p.Text("kind") == "figure" && p.Number("ref_id") == r)));
            Assert.All(shadow.Scenes, e => Assert.True(life.Contains(e) || life.Any(l => s.Book.Facts.CausesOf(l).Contains(e)))); // or what led to it
            Assert.Empty(shadow.Scenes.Intersect(s.Saga.Reigns.SelectMany(r => r.Scenes)));
            int[] order = [.. shadow.Scenes.Select(e => e.Number("event_id"))];
            Assert.Equal(order.Distinct().Order(), order);
        });
    }

    /// <summary>Only who swore the oath again is said to have ended a curse, and only who broke it to have brought it back. It does not strike after that.</summary>
    [Fact]
    public void What_is_said_of_a_curse_is_true() => Assert.All(All.Where(s => s.Saga.Burden == Burden.Curse), s =>
    {
        (LegendBook book, Saga saga) = s;
        foreach (Reign reign in saga.Reigns)
        {
            // Someone who lost the throne and came back has two reigns, each with its own part.
            string[] deeds = [.. book.Facts.ChronicleOf(reign.Ruler).Where(e => e.Number("year") >= reign.Start && e.Number("year") <= (reign.End ?? int.MaxValue) && book.Facts.ParticipantsOf(e)
                .Any(p => p.Text("role") == "figure" && p.Number("ref_id") == reign.Ruler)).Select(e => e.Text("type"))];
            Assert.Equal(reign.Part == BurdenPart.Ended, deeds.Contains("event.oath_renewed"));
            Assert.Equal(reign.Part == BurdenPart.Returned, deeds.Contains("event.curse_returned"));
            Assert.False(reign.Part is BurdenPart.Free or BurdenPart.Carried && deeds.Contains("event.curse_death"));
        }
    });

    [Fact]
    public void Every_saga_can_be_told_in_every_language()
    {
        foreach (Phrasebook phrases in Phrasebook.Languages.Select(l => Phrasebook.Parse(Reference.ReadLocale(l))))
        {
            Assert.All(All, s =>
            {
                TaleText text = new LegendBook(s.Book.Facts, HistoryDefinitions.Parse(Reference.ReadDefinitions()), phrases).Tell(s.Saga);
                Assert.All(text.Parts.SelectMany(p => p.Lines).Select(l => l.Text).Append(text.Title).Concat(text.About),
                    t => Assert.DoesNotMatch(@"\{\w+\}|\b(saga|tale|legends|event)\.\w", t));
            });
        }
    }

    private static LegendBook Open(WorldPackage world) =>
        new(new Facts(world.Tables), HistoryDefinitions.Parse(world.Definitions), Phrasebook.Parse(Reference.ReadLocale("en")));
}
