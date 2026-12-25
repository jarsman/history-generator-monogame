using HistoryGen.Core.Definitions;
using HistoryGen.Core.Legends;
using HistoryGen.Core.World;
using HistoryGen.Package;

namespace HistoryGen.Tests;

/// <summary>The tales are found in the history, and say nothing that is not in it.</summary>
public class TaleTests
{
    private const int Worlds = 40;

    private static readonly LegendBook[] Books =
    [
        .. Enumerable.Range(1, Worlds).AsParallel().AsOrdered().Select(seed => Open(WorldBuilder.Build(new WorldSettings(seed), Reference.ReadDefinitions()))),
    ];

    [Fact]
    public void Almost_every_world_has_a_tale_and_there_are_many_kinds()
    {
        Assert.True(Books.Count(b => b.FindTales(3).Count == 3) >= Worlds * 9 / 10);
        Assert.True(Books.SelectMany(b => b.FindTales(3)).Select(t => t.Kind).Distinct().Count() >= 6);
    }

    [Fact]
    public void A_tale_has_a_hero_a_turning_point_and_scenes_in_order() => Assert.All(Books, book =>
    {
        IReadOnlyList<Tale> tales = book.FindTales(12);
        Assert.Equal(tales.Count, tales.Select(t => t.Hero).Distinct().Count());
        Assert.All(tales, tale =>
        {
            int[] order = [.. tale.Scenes.Select(s => s.Number("event_id"))];
            Assert.Equal(order.Distinct().Order(), order);
            Assert.InRange(tale.Turn, 0, tale.End);
            Assert.InRange(tale.End, tale.Turn, tale.Scenes.Count - 1);
            Assert.True(IsIn(book.Facts, tale.Scenes[tale.Turn], tale.Hero));
            Assert.All(tale.Cast, c => Assert.Contains(tale.Scenes, s => IsIn(book.Facts, s, c)));
            Assert.DoesNotContain(tale.Hero, tale.Cast);
        });
    });

    [Fact]
    public void Nothing_is_told_twice_in_a_row() => Assert.All(Books, book => Assert.All(book.FindTales(12), tale =>
    {
        string[] told = [.. tale.Scenes.Select(s => string.Join(' ', book.Facts.ParticipantsOf(s)
            .Select(p => $"{p.Text("role")} {p.Text("kind")} {p.Number("ref_id")}").Prepend(s.Text("type") + s.Text("params_json"))))];
        Assert.All(told.Zip(told.Skip(1)), pair => Assert.NotEqual(pair.First, pair.Second));
    }));

    [Fact]
    public void Some_tales_go_on_with_those_who_remained()
    {
        (LegendBook Book, Tale Tale)[] late = [.. Books.SelectMany(b => b.FindTales(12).Where(t => t.Epilogue < t.Scenes.Count).Select(t => (b, t)))];
        Assert.NotEmpty(late);
        Assert.All(late, l =>
        {
            Assert.InRange(l.Tale.Epilogue, l.Tale.End + 1, l.Tale.Scenes.Count - 1);
            Assert.True(l.Tale.Scenes[l.Tale.Epilogue].Number("year") >= l.Tale.Scenes[l.Tale.Epilogue - 1].Number("year") + 2);
            Assert.All(l.Tale.Scenes.Skip(l.Tale.Epilogue), e => Assert.Contains(l.Book.Facts.ParticipantsOf(e), p => p.Text("kind") == "figure"
                && l.Tale.Scenes.Take(l.Tale.Epilogue).Any(s => IsIn(l.Book.Facts, s, p.Number("ref_id")))));
        });
    }

    /// <summary>When someone breaks the law that another broke before, the tale says so.</summary>
    [Fact]
    public void Deeds_that_come_again_are_marked()
    {
        string mark = Books[0].Phrases.Fill("tale.echo", ("name", ""), ("years", "")).Trim().Split("  ")[0];
        Assert.Contains(Books.SelectMany(b => b.FindTales(12).SelectMany(t => b.Tell(t).Parts)).SelectMany(p => p.Lines), l => l.Text.Contains(mark, StringComparison.Ordinal));
    }

    /// <summary>Nobody is said to know of a murder only if nobody ever found out.</summary>
    [Fact]
    public void Secrets_are_secret()
    {
        int secrets = 0;
        foreach (LegendBook book in Books)
        {
            HashSet<string> known = [.. book.Facts.ChronicleEvents.Where(e => e.Text("type") is "event.murder_discovered" or "event.secret_learned"
                    && book.Facts.CausesOf(e).Any(c => c.Text("type") == "event.murdered"))
                .Select(e => NameIn(book, e, "victim"))];
            HashSet<string> murdered = [.. book.Facts.ChronicleEvents.Where(e => e.Text("type") == "event.murdered").Select(e => NameIn(book, e, "figure"))];
            foreach (string name in murdered)
            {
                string secret = book.Phrases.Fill("tale.secret_murder", ("name", name));
                bool isTold = book.FindTales(12).SelectMany(t => book.Tell(t).Parts).SelectMany(p => p.Lines).Any(l => l.Text == secret);
                Assert.False(isTold && known.Contains(name));
                secrets += isTold ? 1 : 0;
            }
        }
        Assert.True(secrets > 0);
    }

    [Fact]
    public void The_same_world_has_the_same_tales()
    {
        LegendBook again = Open(WorldBuilder.Build(new WorldSettings(1), Reference.ReadDefinitions()));
        Assert.Equal(LegendDocument.WriteTales(Books[0], 1), LegendDocument.WriteTales(again, 1));
    }

    private static string NameIn(LegendBook book, Fact e, string role) =>
        book.Display("figure", book.Facts.ParticipantsOf(e).First(p => p.Text("role") == role).Number("ref_id"));

    private static bool IsIn(Facts facts, Fact e, int figure) =>
        facts.ParticipantsOf(e).Any(p => p.Text("kind") == "figure" && p.Number("ref_id") == figure);

    private static LegendBook Open(WorldPackage world) =>
        new(new Facts(world.Tables), HistoryDefinitions.Parse(world.Definitions), Phrasebook.Parse(Reference.ReadLocale("en")));
}
