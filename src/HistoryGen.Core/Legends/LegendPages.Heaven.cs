using System.Text.Json;
using HistoryGen.Core.Definitions;

namespace HistoryGen.Core.Legends;

/// <summary>The gods, how mortals become one of them, and everyone who tried.</summary>
public sealed partial class LegendPages
{
    /// <summary>What happens to a mortal between the first step and the throne.</summary>
    private static readonly HashSet<string> ClimbEvents =
    [
        "event.path_taken", "event.hermit_found", "event.disciple_taken", "event.breakthrough", "event.breakthrough_failed",
        "event.heaven_challenged", "event.cast_down", "event.ascended",
    ];

    private AscensionRules Ascension => _plain.Ascension;

    private IEnumerable<Entry> ListHeaven()
    {
        Fact[] gods = [.. Facts["entity"].Where(e => e.Text("type") == "entity.deity")];
        IEnumerable<Entry> Gods(string section, bool fallen) => gods.Where(g => g.Has("ended_event_id") == fallen)
            .OrderByDescending(g => ValueOf(g, "since") ?? 0).ThenBy(g => g.Number("entity_id"))
            .Select(g => Row("entity", g.Number("entity_id"), AboutThrone(g), null, FilterKind.Gods) with { Section = section });

        Fact[] seekers = [.. Facts["cultivator"].OrderByDescending(c => c.Text("state_key") == "cultivation.ascended")
            .ThenByDescending(c => c.Number("stage")).ThenBy(c => c.Number("since_year")).ThenBy(c => c.Number("figure_id"))];
        IEnumerable<Entry> Seekers(string section, bool living) => seekers.Where(c => IsOnThePath(c) == living)
            .Select(c => Row("figure", c.Number("figure_id"), AboutSeeker(c), null, living ? [FilterKind.Living] : []) with { Section = section });
        Entry Step(string kind, int number, string key, string about) =>
            new(new LegendLine(LineKind.Row, LinkedText.Parse($"{LegendBook.Capitalize(Phrases[key])}\n{LegendBook.Capitalize(about)}"), new LegendRef(kind, number)), NoRealms, []);
        return
        [
            .. Gods("legends.thrones", fallen: false),
            .. Gods("legends.fallen_gods", fallen: true),
            .. Ascension.Ways.Select((w, i) => Step("way", i + 1, w.Key, AboutWay(w)) with { Section = "legends.ways" }),
            .. Ascension.Stages.Select((s, i) => Step("stage", i + 1, s.Key, AboutStage(s)) with { Section = "legends.stages" }),
            .. Seekers("legends.seekers_now", living: true),
            .. Seekers("legends.seekers_before", living: false),
        ];
    }

    private static bool IsOnThePath(Fact cultivator) => cultivator.Text("state_key") is "cultivation.walking" or "cultivation.mad";

    /// <summary>The domain, whether the god was a mortal, and who cast them down.</summary>
    private string AboutThrone(Fact god) => Phrases.Join(((string[])
    [
        AboutGod(god),
        ValueOf(god, "since") is not { } since ? ""
            : god.Has("ended_event_id") ? Phrases["legends.god_mortal"]
            : Phrases.Fill("legends.god_since", ("when", _plain.YearOf(since))),
        HeirOf(god) is { } heir
            ? Phrases.Fill("legends.cast_down_by", ("god", _plain.Display("entity", heir.Number("entity_id"))), ("when", _plain.YearOf(ValueOf(heir, "since")!.Value)))
            : "",
    ]).Where(p => p != ""));

    private string ThroneItem(Fact god) => Phrases.Fill("legends.with_note", ("name", _book.Display("entity", god.Number("entity_id"))), ("note", AboutThrone(god)));

    /// <summary>The god who took the throne of this one.</summary>
    private Fact? HeirOf(Fact god) =>
        Facts["entity"].FirstOrDefault(e => e.Text("type") == "entity.deity" && ValueOf(e, "replaced") == god.Number("entity_id"));

    private string AboutSeeker(Fact cultivator) => Phrases.Join(((string[])
    [
        Phrases[cultivator.Text("way_key")], Phrases[cultivator.Text("stage_key")],
        cultivator.Text("state_key") == "cultivation.mad" ? Phrases["cultivation.mad"] : "",
        _plain.LifeOf(Facts.Get("figure", cultivator.Number("figure_id"))),
    ]).Where(p => p != ""));

    private string AboutWay(Way way)
    {
        Fact[] seekers = [.. SeekersOf(way)];
        int risen = seekers.Count(HasRisen);
        return seekers.Length == 0
            ? Phrases["legends.way_unwalked"]
            : Phrases.Join(((string[])
            [
                Phrases.Fill("legends.way_walked", ("count", Phrases.Number(seekers.Length))),
                risen > 0 ? Phrases.Fill("legends.way_risen", ("count", Phrases.Number(risen))) : "",
            ]).Where(p => p != ""));
    }

    private string AboutStage(Stage stage) => Phrases.Fill("legends.stage_life", ("percent", stage.Life));

    private IEnumerable<Fact> SeekersOf(Way way) => Facts["cultivator"].Where(c => c.Text("way_key") == way.Key);

    private static bool HasRisen(Fact cultivator) => cultivator.Text("state_key") == "cultivation.ascended";

    private string WayLink(string key) => LinkedText.Mark(Phrases[key], new LegendRef("way", 1 + Array.FindIndex(Ascension.Ways, w => w.Key == key)));

    private string StageLink(string key) => LinkedText.Mark(Phrases[key], new LegendRef("stage", 1 + Array.FindIndex(Ascension.Stages, s => s.Key == key)));

    private string SeekerItem(Fact cultivator, string about) => Phrases.Fill("legends.with_note",
        ("name", _book.Display("figure", cultivator.Number("figure_id"))), ("note", about));

    private LegendPage TellWay(LegendRef self)
    {
        Way way = Ascension.Ways[self.Id - 1];
        Fact[] seekers = [.. SeekersOf(way).OrderByDescending(c => c.Number("stage")).ThenBy(c => c.Number("since_year"))];
        var page = new Page(Phrases, self);
        page.Begin(Chapter.Heaven, NameOf(Chapter.Heaven), Phrases[way.Key]);
        page.Add(LineKind.Body, Phrases[way.Key + "_about"]);
        page.AddField("legends.way_price", Phrases[way.Price.Replace("price.", "legends.price_", StringComparison.Ordinal)]);
        if (seekers.Length == 0)
        {
            page.Add(LineKind.Body, LegendBook.Capitalize(Phrases["legends.way_unwalked"]));
        }
        else
        {
            page.AddField("legends.way_count", Phrases.Number(seekers.Length));
            page.AddField("legends.way_mad", Phrases.Number(seekers.Count(c =>
                Facts.EventsOf("figure", c.Number("figure_id")).Any(e => e.Text("type") == "event.cultivator_mad"))));
        }
        page.AddItems("legends.way_gods", seekers.Where(HasRisen).Select(c => ThroneItem(Facts.Get("entity", c.Number("god_entity_id")))));
        page.AddItems("legends.seekers_now", seekers.Where(IsOnThePath).Select(c => SeekerItem(c, Phrases[c.Text("stage_key")])));
        page.AddItems("legends.way_schools", EntitiesOf("entity.school", way.Key));
        page.AddItems("legends.way_books", EntitiesOf("entity.canon", way.Key));
        return page.Finish();
    }

    private IEnumerable<string> EntitiesOf(string type, string way) => Facts["entity"].Where(e => e.Text("type") == type && e.Text("race_key") == way)
        .Select(e => LegendBook.Capitalize(_book.Display("entity", e.Number("entity_id"))));

    private LegendPage TellStage(LegendRef self)
    {
        Stage stage = Ascension.Stages[self.Id - 1];
        Fact[] here = [.. Facts["cultivator"].Where(c => c.Text("stage_key") == stage.Key).OrderBy(c => c.Number("since_year"))];
        var page = new Page(Phrases, self);
        page.Begin(Chapter.Heaven, NameOf(Chapter.Heaven), Phrases[stage.Key]);
        page.Add(LineKind.Body, Phrases[stage.Key + "_about"]);
        page.Add(LineKind.Body, LegendBook.Capitalize(AboutStage(stage)));
        page.AddField("legends.stage_next", self.Id < Ascension.Stages.Length ? StageLink(Ascension.Stages[self.Id].Key) : "");
        page.AddField("legends.stage_ended", Phrases.Number(here.Count(c => c.Text("state_key") == "cultivation.dead")));
        page.AddItems("legends.seekers_now", here.Where(IsOnThePath).Select(c => SeekerItem(c, Phrases[c.Text("way_key")])));
        return page.Finish();
    }

    private LegendPage TellGod(LegendRef self)
    {
        Fact god = Facts.Get("entity", self.Id);
        var page = new Page(Phrases, self);
        page.Begin(Chapter.Heaven, NameOf(Chapter.Heaven), _plain.Display("entity", self.Id));
        page.Add(LineKind.Body, LegendBook.Capitalize(AboutGod(god)));
        page.AddField("legends.faith", god.NumberOrNull("parent_entity_id") is { } faith ? _book.Display("entity", faith) : "");
        page.AddField("legends.once_mortal", ValueOf(god, "mortal") is { } mortal ? _book.Display("figure", mortal) : "");
        page.AddField("legends.throne_from", ValueOf(god, "replaced") is { } replaced ? _book.Display("entity", replaced) : "");
        page.AddField("legends.throne_lost", HeirOf(god) is { } heir ? _book.Display("entity", heir.Number("entity_id")) : "");
        page.AddItems("legends.followers", Facts["entity"].Where(f => f.Text("type") == "entity.religion" && GodsOf(f).Contains(self.Id))
            .SelectMany(f => FollowersOf(f.Number("entity_id"))).Select(TellFollower));
        if (ValueOf(god, "mortal") is { } climber)
        {
            page.Add(LineKind.Heading, Phrases["legends.climb"]);
            page.Lines.AddRange(Facts.EventsOf("figure", climber).Where(e => IsClimbOf(e, climber)).Select(e => LineOf(e, self)));
        }
        AddStory(page, Facts.EventsOf("entity", self.Id).Where(e => e.Text("type") != "event.ascended" || ValueOf(god, "mortal") is null
            || e.Number("event_id") != god.NumberOrNull("founded_event_id")), self);
        return page.Finish();
    }

    /// <summary>Whether the event is a step of this mortal, and not of a disciple or a master.</summary>
    private bool IsClimbOf(Fact e, int figure) => ClimbEvents.Contains(e.Text("type"))
        && Facts.ParticipantsOf(e).Any(p => p.Text("role") == "figure" && p.Text("kind") == "figure" && p.Number("ref_id") == figure);

    /// <summary>"Foundation (year 6), Golden Core (year 11)": the stages someone reached, or "".</summary>
    private string StagesOf(int figure) => Phrases.Join(Facts.EventsOf("figure", figure)
        .Where(e => e.Text("type") == "event.breakthrough" && IsClimbOf(e, figure))
        .Select(e => Phrases.Fill("legends.with_note",
            ("name", StageLink(e.Json("params_json").GetProperty("stage_key").GetString()!)), ("note", _plain.YearOf(e.Number("year"))))));

    private static IEnumerable<int> GodsOf(Fact faith) =>
        faith.Json("values_json").TryGetProperty("gods", out JsonElement gods) ? gods.EnumerateArray().Select(g => g.GetInt32()) : [];

    private string TellFollower(Fact follower) => LegendBook.Capitalize(Phrases.Fill("ui.follower_item",
        ("civ", _book.Display("entity", follower.Number("entity_id"))), ("devotion", follower.Number("devotion")), ("favour", follower.Number("favour"))));
}
