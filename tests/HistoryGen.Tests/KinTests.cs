using HistoryGen.Core.Definitions;
using HistoryGen.Core.Legends;
using HistoryGen.Core.World;
using HistoryGen.Package;

namespace HistoryGen.Tests;

/// <summary>Marriage, graves and lost hands leave their mark on what people do and on how it is told.</summary>
public class KinTests
{
    private static readonly Phrasebook English = Phrasebook.Parse(Reference.ReadLocale("en"));

    /// <summary>Lazy, because the threads that build the worlds need this class to be initialised already.</summary>
    private static readonly Lazy<LegendBook[]> LazyBooks = new(() =>
    [
        .. Enumerable.Range(1, 40).AsParallel().AsOrdered().Select(seed =>
        {
            WorldPackage world = WorldBuilder.Build(new WorldSettings(seed), Reference.ReadDefinitions());
            return new LegendBook(new Facts(world.Tables), HistoryDefinitions.Parse(world.Definitions), English);
        }),
    ]);

    private static LegendBook[] Books => LazyBooks.Value;

    private static string VariantOf(Fact e) => e.Json("params_json").TryGetProperty("variant", out var variant) ? variant.GetString()! : "";

    private static int? Who(LegendBook book, Fact e, string role) =>
        book.Facts.ParticipantsOf(e).FirstOrDefault(p => p.Text("role") == role && p.Text("kind") == "figure")?.Number("ref_id");

    private static IEnumerable<(LegendBook Book, Fact Event)> All(string type) =>
        Books.SelectMany(b => b.Facts.ChronicleEvents.Where(e => e.Text("type") == type).Select(e => (b, e)));

    [Fact]
    public void A_boundary_stone_is_moved_for_a_grave_only_by_the_widowed()
    {
        var moved = All("event.law_broken").Where(e => Who(e.Book, e.Event, "grave") is not null).ToArray();
        Assert.NotEmpty(moved);
        Assert.All(moved, m =>
        {
            (LegendBook book, Fact crime) = m;
            Fact dead = book.Facts.Get("figure", Who(book, crime, "grave")!.Value);
            Assert.True(dead.Number("death_year") <= crime.Number("year"));
            Assert.Equal(dead.Number("dynasty_id"), book.Facts.Get("figure", Who(book, crime, "victim")!.Value).Number("dynasty_id"));
            Assert.Contains(book.Facts["figure_link"], l => l.Text("link_type") == "link.spouse"
                && l.Number("figure_id") == Who(book, crime, "figure") && l.Number("other_figure_id") == dead.Number("figure_id"));
        });
    }

    [Fact]
    public void Nobody_loses_a_third_hand_and_who_has_none_kills_nobody()
    {
        var lost = All("event.law_enforced").Where(e => VariantOf(e.Event) is "hand" or "last_hand")
            .GroupBy(e => (e.Book, Who(e.Book, e.Event, "figure"))).ToArray();
        Assert.NotEmpty(lost);
        Assert.All(lost, g => Assert.Equal(((string[])["hand", "last_hand"]).Take(g.Count()), g.Select(e => VariantOf(e.Event))));
        Assert.All(lost.Where(g => g.Count() == 2), g => Assert.DoesNotContain(g.Key.Book.Facts.ChronicleOf(g.Key.Item2!.Value),
            e => e.Number("event_id") > g.Last().Event.Number("event_id") && e.Text("type") is "event.murdered" or "event.murder_failed"
                && (Who(g.Key.Book, e, "murderer") ?? Who(g.Key.Book, e, "figure")) == g.Key.Item2));
    }

    [Fact]
    public void An_exile_does_not_flee_from_the_realm_that_drove_them_out()
    {
        Assert.Contains(All("event.fled_to"), e => VariantOf(e.Event) == "exile");
        Assert.All(All("event.fled_to"), e =>
        {
            Fact? before = e.Book.Facts.ChronicleOf(Who(e.Book, e.Event, "figure")!.Value).LastOrDefault(b => b.Number("event_id") < e.Event.Number("event_id")
                && b.Text("type") is "event.exiled" or "event.name_cleared" or "event.vow_kept" or "event.fled_to" or "event.rebellion" or "event.seized_throne");
            Assert.True(before?.Text("type") != "event.exiled" || VariantOf(e.Event) == "exile");
        });
    }

    [Fact]
    public void Tales_tell_the_family_by_marriage_and_the_office_of_the_dead()
    {
        string all = string.Concat(Books.SelectMany(b => b.FindTales(12).Select(b.Tell)).SelectMany(t => t.Parts).SelectMany(p => p.Lines).Select(l => l.Text + "\n"));
        Assert.Contains("the sibling of", all);
        Assert.Contains("It had once been the office of", all);
        Assert.Contains("fought with one hand", all);
    }

    [Fact]
    public void A_judgement_is_told_with_its_crime_and_the_end_of_a_regency_with_its_beginning()
    {
        var scenes = Books.SelectMany(b => b.FindSagas(3).SelectMany(s => s.Reigns.Select(r => (Book: b, r.Scenes)))).ToArray();
        Assert.All(scenes, s => Assert.All(s.Scenes.Where(e => e.Text("type") is "event.law_pardoned" or "event.regency_ended"), e =>
            Assert.All(s.Book.Facts.CausesOf(e).Where(c => c.Number("event_id") > s.Scenes[0].Number("event_id")), c =>
                Assert.True(s.Scenes.Contains(c), $"{e.Text("type")} in year {e.Number("year")} is told without {c.Text("type")}, world {Array.IndexOf(Books, s.Book) + 1}"))));
    }
}
