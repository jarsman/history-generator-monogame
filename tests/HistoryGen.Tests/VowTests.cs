using HistoryGen.Core.Definitions;
using HistoryGen.Core.Legends;
using HistoryGen.Core.World;
using HistoryGen.Package;

namespace HistoryGen.Tests;

/// <summary>A vow is born from something that happened, is made once in a life, and ends at most once.</summary>
public class VowTests
{
    private static readonly string[] Ends = ["event.vow_kept", "event.vow_left", "event.vow_lost"];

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

    private static string VariantOf(Fact e) => e.Json("params_json").GetProperty("variant").GetString()!;

    private static int Who(LegendBook book, Fact e, string role) => book.Facts.ParticipantsOf(e).First(p => p.Text("role") == role).Number("ref_id");

    private static IEnumerable<(LegendBook Book, Fact Event)> All(params string[] types) =>
        Books.SelectMany(b => b.Facts.ChronicleEvents.Where(e => types.Contains(e.Text("type"))).Select(e => (b, e)));

    [Fact]
    public void Every_kind_of_vow_is_made_and_can_be_kept()
    {
        HashSet<string> made = [.. All("event.vow").Select(e => VariantOf(e.Event))];
        HashSet<string> kept = [.. All("event.vow_kept").Select(e => VariantOf(e.Event))];
        Assert.All((string[])["avenge", "avenge_child", "peace", "return", "return_proud"], v => Assert.Contains(v, made));
        Assert.All((string[])["avenge", "peace", "return"], v => Assert.Contains(v, kept));
        Assert.NotEmpty(All("event.vow_left"));
        Assert.NotEmpty(All("event.vow_lost"));
    }

    [Fact]
    public void A_vow_has_a_cause_and_is_made_once_in_a_life()
    {
        var vows = All("event.vow").ToArray();
        Assert.All(vows, v => Assert.NotEmpty(v.Book.Facts.CausesOf(v.Event)));
        Assert.All(vows.GroupBy(v => (v.Book, Who(v.Book, v.Event, "figure"))), g => Assert.Single(g));
    }

    [Fact]
    public void A_vow_ends_at_most_once_and_by_the_one_who_made_it()
    {
        Assert.All(All("event.vow"), v => Assert.True(v.Book.Facts.EffectsOf(v.Event).Count(e => Ends.Contains(e.Text("type"))) <= 1));
        Assert.All(All(Ends), end =>
        {
            Fact oath = Assert.Single(end.Book.Facts.CausesOf(end.Event), c => c.Text("type") == "event.vow");
            Assert.Equal(Who(end.Book, oath, "figure"), Who(end.Book, end.Event, "figure"));
        });
    }

    [Fact]
    public void Revenge_is_kept_by_a_killing_and_lost_when_the_enemy_dies_another_way()
    {
        Assert.All(All("event.vow_kept").Where(e => VariantOf(e.Event) == "avenge"), e =>
        {
            Fact enemy = e.Book.Facts.Get("figure", Who(e.Book, e.Event, "target"));
            Assert.Contains(e.Book.Facts.CausesOf(e.Event), c => c.Number("event_id") == enemy.Number("death_event_id"));
        });
        Assert.All(All("event.vow_left").Where(e => VariantOf(e.Event) == "spared"), e =>
        {
            Fact enemy = e.Book.Facts.Get("figure", Who(e.Book, e.Event, "target"));
            Assert.True(enemy.NumberOrNull("death_event_id") is not { } death || death > e.Event.Number("event_id"));
        });
    }

    [Fact]
    public void Nobody_stops_waiting_for_the_place_they_live_in()
    {
        Assert.All(All("event.vow_left").Where(e => VariantOf(e.Event).StartsWith("settled", StringComparison.Ordinal)),
            e => Assert.NotEqual(Who(e.Book, e.Event, "civ"), Who(e.Book, e.Event, "from")));
    }

    [Fact]
    public void Tales_tell_the_vow_before_its_end()
    {
        Tale[][] tales = [.. Books.Select(b => b.FindTales(12).ToArray())];
        Assert.Contains(tales.SelectMany(t => t), t => t.Kind == TaleKind.VowKept);
        Assert.Contains(tales.SelectMany(t => t), t => t.Kind == TaleKind.VowLeft);
        Assert.Contains(tales.SelectMany(t => t), t => t.Kind == TaleKind.VowLost);
        for (int i = 0; i < tales.Length; i++)
        {
            Facts facts = Books[i].Facts;
            Assert.All(tales[i].SelectMany(t => t.Scenes.Take(t.Epilogue).Where(e => Ends.Contains(e.Text("type"))).Select(e => (t, e))),
                x => Assert.Contains(facts.CausesOf(x.e).First(c => c.Text("type") == "event.vow"), x.t.Scenes));
        }
    }
}
