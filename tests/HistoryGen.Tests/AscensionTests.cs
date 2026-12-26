using System.Text.Json;
using HistoryGen.Core.Definitions;
using HistoryGen.Core.Legends;
using HistoryGen.Core.World;
using HistoryGen.Package;

namespace HistoryGen.Tests;

/// <summary>Those who walk the path of ascension have a reason, pay a price, and remember who they were.</summary>
public class AscensionTests
{
    private const int Worlds = 32;

    /// <summary>Long enough for many mortals to become gods.</summary>
    private const int Years = 200;

    private static readonly LegendBook[] Books =
    [
        .. Enumerable.Range(1, Worlds).AsParallel().AsOrdered().Select(seed => new LegendBook(
            new Facts(WorldBuilder.Build(new WorldSettings(seed), Reference.ReadDefinitions(), Years).Tables),
            HistoryDefinitions.Parse(Reference.ReadDefinitions()), Phrasebook.Parse(Reference.ReadLocale("en")))),
    ];

    [Fact]
    public void Everyone_who_sets_out_has_a_reason()
    {
        string?[] motives = [.. EventsOf("event.path_taken").Select(e => DetailOf(e.Event, "motive_key"))];
        Assert.All(motives, Assert.NotNull);
        Assert.Superset(new HashSet<string>(["motive.grief", "motive.wrong", "motive.shame", "motive.power", "motive.misfortune"]), motives.OfType<string>().ToHashSet());
    }

    [Fact]
    public void Nobody_pays_the_same_price_twice()
    {
        var paid = new HashSet<(LegendBook, int, string)>();
        foreach ((LegendBook book, Fact e) in EventsOf("event.breakthrough"))
        {
            if (DetailOf(e, "price_key") is { } price)
            {
                Assert.True(paid.Add((book, SubjectIn(book, e, "figure"), price)));
            }
        }
        Assert.Equal(4, paid.Select(p => p.Item3).Distinct().Count());
    }

    [Fact]
    public void A_new_god_turns_to_the_life_before()
    {
        (LegendBook Book, Fact Event)[] deeds = [.. EventsOf("event.god_remembers")];
        Assert.Superset(new HashSet<string>(["forgotten", "gift"]), deeds.Select(d => DetailOf(d.Event, "variant")!).ToHashSet());
        Assert.All(deeds, d =>
        {
            Fact god = d.Book.Facts.Get("entity", SubjectIn(d.Book, d.Event, "god"));
            int mortal = god.Json("values_json").GetProperty("mortal").GetInt32();
            Assert.Equal("event.ascended", d.Book.Facts.Get("event", d.Book.Facts.Get("figure", mortal).Number("death_event_id")).Text("type"));
        });
        // The one the god hunts, alive or dead, did kill the one who was lost.
        (LegendBook Book, Fact Event)[] revenge = [.. deeds.Where(d => DetailOf(d.Event, "variant") is "vengeance" or "blood_debt" or "too_late")];
        Assert.NotEmpty(revenge);
        Assert.All(revenge, d =>
        {
            int death = d.Book.Facts.Get("figure", SubjectIn(d.Book, d.Event, "lost")).Number("death_event_id");
            Assert.Contains(d.Book.Facts.ParticipantsOf(d.Book.Facts.Get("event", death)),
                p => p.Text("kind") == "figure" && p.Number("ref_id") == SubjectIn(d.Book, d.Event, DetailOf(d.Event, "variant") == "vengeance" ? "figure" : "killer"));
        });
    }

    [Fact]
    public void The_tale_of_a_god_does_not_end_with_the_throne()
    {
        (LegendBook Book, Tale Tale)[] tales = [.. Books.SelectMany(b => b.FindTales(12).Where(t => t.Kind == TaleKind.Ascended).Select(t => (b, t)))];
        Assert.NotEmpty(tales);
        Assert.All(tales, t => Assert.Contains(t.Tale.Scenes, s => s.Text("type") == "event.god_fallen"));
    }

    [Fact]
    public void Every_way_is_walked_and_can_lead_to_a_throne()
    {
        ILookup<string, Fact> walkers = Books.SelectMany(b => b.Facts["cultivator"]).ToLookup(c => c.Text("way_key"));
        Assert.Equal(["way.blood", "way.incense", "way.stillness", "way.sword"], walkers.Select(w => w.Key).Order(StringComparer.Ordinal));
        int all = walkers.Sum(w => w.Count());
        Assert.All(walkers, way =>
        {
            Assert.True(way.Count() >= all / 20 && way.Count() <= all / 2, string.Join(" ", walkers.Select(w => $"{w.Key}={w.Count()}")));
            Assert.Contains(way, c => c.Text("state_key") == "cultivation.ascended");
        });
    }

    [Fact]
    public void In_a_thousand_years_no_way_dies_out_and_heaven_stays_open()
    {
        const int Long = 1000;
        Facts[] worlds =
        [
            .. Enumerable.Range(1, 12).AsParallel().AsOrdered().Select(seed =>
                new Facts(WorldBuilder.Build(new WorldSettings(seed), Reference.ReadDefinitions(), Long).Tables)),
        ];
        // The last centuries are where one way or the found books used to crowd out the rest.
        Fact[] late = [.. worlds.SelectMany(w => w["cultivator"]).Where(c => c.Number("since_year") > Long / 2)];
        Assert.All(late.GroupBy(c => c.Text("way_key")), way => Assert.InRange(way.Count() * 100 / late.Length, 10, 45));
        Assert.Equal(4, late.Select(c => c.Text("way_key")).Distinct().Count());

        Fact[] events = [.. worlds.SelectMany(w => w.ChronicleEvents)];
        Fact[] leaving = [.. events.Where(e => e.Text("type") == "event.path_taken" && e.Number("year") > Long / 2)];
        Assert.InRange(leaving.Count(e => DetailOf(e, "motive_key") == "motive.book") * 100 / leaving.Length, 10, 45);

        int[] thrones = [.. events.Where(e => e.Text("type") == "event.ascended").Select(e => e.Number("year"))];
        Assert.InRange(thrones.Length / worlds.Length, 5, 16);
        Assert.InRange(thrones.Count(y => y > Long / 2) * 100 / thrones.Length, 35, 65);
    }

    [Fact]
    public void Schools_have_a_whole_life()
    {
        Assert.All((string[])["event.school_founded", "event.school_split", "event.school_banned", "event.school_feud", "event.slain_in_feud", "event.purge_repelled"],
            type => Assert.NotEmpty(EventsOf(type)));
        Assert.Equal(["ascended", "died", "mad"], EventsOf("event.school_passed").Select(e => DetailOf(e.Event, "variant")!).Distinct().Order(StringComparer.Ordinal));
        Assert.Equal(["empty", "purged"], EventsOf("event.school_ended").Select(e => DetailOf(e.Event, "variant")!).Distinct().Order(StringComparer.Ordinal));
        // A branch teaches the way of the school it left.
        Assert.All(EventsOf("event.school_split"), e =>
            Assert.Equal(e.Book.Facts.Get("entity", SubjectIn(e.Book, e.Event, "old_school")).Text("race_key"),
                e.Book.Facts.Get("entity", SubjectIn(e.Book, e.Event, "school")).Text("race_key")));
    }

    [Fact]
    public void Books_are_written_lost_and_found_again()
    {
        Assert.All((string[])["event.canon_remembered", "event.canon_written", "event.canon_taught", "event.canon_lost"], type => Assert.NotEmpty(EventsOf(type)));
        Assert.Equal(["ancient", "lost"], EventsOf("event.canon_found").Select(e => DetailOf(e.Event, "variant")!).Distinct().Order(StringComparer.Ordinal));
        Assert.Contains(EventsOf("event.school_split"), e => DetailOf(e.Event, "variant") == "heresy");
        // Only a lost book can be found, and only a book that is read can be lost.
        foreach (LegendBook book in Books)
        {
            foreach (Fact canon in book.Facts["entity"].Where(e => e.Text("type") == "entity.canon"))
            {
                bool isLost = false;
                foreach (Fact e in book.Facts.EventsOf("entity", canon.Number("entity_id")))
                {
                    string type = e.Text("type");
                    if (type is "event.canon_remembered" or "event.canon_lost")
                    {
                        Assert.False(isLost);
                        isLost = true;
                    }
                    else if (type == "event.canon_found")
                    {
                        Assert.True(isLost);
                        isLost = false;
                    }
                }
                Assert.Equal(isLost, canon.Json("values_json").GetProperty("site").ValueKind == JsonValueKind.Number);
            }
        }
    }

    private static IEnumerable<(LegendBook Book, Fact Event)> EventsOf(string type) =>
        Books.SelectMany(b => b.Facts.ChronicleEvents.Where(e => e.Text("type") == type).Select(e => (b, e)));

    private static int SubjectIn(LegendBook book, Fact e, string role) =>
        book.Facts.ParticipantsOf(e).First(p => p.Text("role") == role).Number("ref_id");

    private static string? DetailOf(Fact e, string key) =>
        e.Json("params_json").TryGetProperty(key, out JsonElement value) ? value.GetString() : null;
}
