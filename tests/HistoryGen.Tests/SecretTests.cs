using HistoryGen.Core.Definitions;
using HistoryGen.Core.Legends;
using HistoryGen.Core.World;
using HistoryGen.Package;

namespace HistoryGen.Tests;

/// <summary>Who knows a secret learned it from what was done, and it comes out once.</summary>
public class SecretTests
{
    private static readonly string[] Truths = ["event.secret_told", "event.confessed", "event.truth_told"];
    private static readonly string[] Uses = ["event.secret_kept", "event.blackmail", "event.secret_told", "event.truth_told"];
    private static readonly string[] Deeds = ["event.murdered", "event.embezzled", "event.slandered"];

    /// <summary>Lazy, because the threads that build the worlds need this class to be initialised already.</summary>
    private static readonly Lazy<LegendBook[]> LazyBooks = new(() =>
    [
        .. Enumerable.Range(1, 40).AsParallel().AsOrdered().Select(seed =>
        {
            WorldPackage world = WorldBuilder.Build(new WorldSettings(seed), Reference.ReadDefinitions());
            return new LegendBook(new Facts(world.Tables), HistoryDefinitions.Parse(world.Definitions), Phrasebook.Parse(Reference.ReadLocale("en")));
        }),
    ]);

    private static LegendBook[] Books => LazyBooks.Value;

    private static int Who(LegendBook book, Fact e, string role) => book.Facts.ParticipantsOf(e).First(p => p.Text("role") == role).Number("ref_id");

    private static IEnumerable<(LegendBook Book, Fact Event)> All(params string[] types) =>
        Books.SelectMany(b => b.Facts.ChronicleEvents.Where(e => types.Contains(e.Text("type"))).Select(e => (b, e)));

    [Fact]
    public void Secrets_are_learned_kept_sold_handed_down_and_told()
    {
        HashSet<string> seen = [.. All(["event.secret_learned", "event.secret_passed", "event.confessed", .. Uses]).Select(e => e.Event.Text("type"))];
        Assert.Equal(7, seen.Count);
        Assert.Equal(3, All("event.secret_learned").Select(e => e.Book.Facts.CausesOf(e.Event).First().Text("type")).Distinct().Count());
    }

    [Fact]
    public void Only_someone_who_learned_a_secret_can_use_it() => Assert.All(All(Uses), use =>
    {
        Facts facts = use.Book.Facts;
        int knower = Who(use.Book, use.Event, "figure");
        Fact deed = Assert.Single(facts.CausesOf(use.Event), c => Deeds.Contains(c.Text("type")) && facts.CausesOf(use.Event).All(o => o.Number("event_id") >= c.Number("event_id")));
        Assert.Contains(facts.EffectsOf(deed), e => e.Text("type") is "event.secret_learned" or "event.secret_passed"
            && Who(use.Book, e, "figure") == knower && e.Number("event_id") < use.Event.Number("event_id"));
    });

    /// <summary>The deed is the first cause: the death of a blackmailer can also lead to news about an older secret.</summary>
    [Fact]
    public void The_truth_comes_out_once() => Assert.All(All(Truths).GroupBy(t => (t.Book, Deed: t.Book.Facts.CausesOf(t.Event).Min(c => c.Number("event_id")))),
        truths => Assert.Single(truths));

    [Fact]
    public void Nobody_learns_a_secret_of_their_own() => Assert.All(All("event.secret_learned", "event.secret_passed"),
        e => Assert.NotEqual(Who(e.Book, e.Event, "figure"), Who(e.Book, e.Event, "other")));

    [Fact]
    public void Tales_of_secrets_begin_with_the_deed()
    {
        var tales = Books.SelectMany(b => b.FindTales(12).Select(t => (Book: b, Tale: t))).ToArray();
        Assert.Contains(tales, t => t.Tale.Kind == TaleKind.Blackmailer);
        Assert.Contains(tales, t => t.Tale.Kind == TaleKind.Keeper);
        Assert.All(tales, t => Assert.All(t.Tale.Scenes.Take(t.Tale.Epilogue).Where(e => Uses.Contains(e.Text("type"))),
            use => Assert.Contains(t.Book.Facts.CausesOf(use).First(c => Deeds.Contains(c.Text("type"))), t.Tale.Scenes)));
    }
}
