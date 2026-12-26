using HistoryGen.Core.Legends;

namespace HistoryGen.Core.Cities;

/// <param name="Place">Where its number stands.</param>
/// <param name="Lines">What history says about it.</param>
public sealed record CityEntry(Spot Place, string Title, IReadOnlyList<string> Lines);

/// <param name="IsRoad">Whether it says where a road goes, and is not the name of a quarter.</param>
public sealed record CityLabel(Spot Place, string Text, bool IsRoad);

/// <summary>The words that go with the plan of a city, in the language of a book.</summary>
public sealed class CityLegend
{
    private readonly CityPlan _plan;
    private readonly LegendBook _book;

    /// <param name="marksNames">Whether <see cref="LinkedText.Parse"/> shall find the names in the entries.</param>
    public CityLegend(CityPlan plan, LegendBook book, bool marksNames = false)
    {
        _plan = plan;
        _book = book.WithMarks(marksNames);
        Entries = [.. DescribeAll()];
        LegendBook plain = book.WithMarks(false);
        Labels =
        [
            .. plan.Roads.Select(r => new CityLabel(
                r.Line.First(p => Math.Max(Math.Abs(p.X), Math.Abs(p.Y)) < plan.Half * 93 / 100),
                Phrases.Fill("city.road", ("name", plain.NameOf(Facts.Get("site", r.Site).Text("name_slots")))), IsRoad: true)),
            .. plan.Quarters.OrderByDescending(q => q.Wards).ThenByDescending(q => q.People)
                .Select(q => new CityLabel(q.Place, LegendBook.Capitalize(Phrases[q.Key]), IsRoad: false)),
        ];
    }

    /// <summary>What the numbers on the plan stand for, from 1.</summary>
    public IReadOnlyList<CityEntry> Entries { get; }

    /// <summary>The names on the plan, the most important first, as there may not be room for all.</summary>
    public IReadOnlyList<CityLabel> Labels { get; }

    private Facts Facts => _book.Facts;

    private Phrasebook Phrases => _book.Phrases;

    /// <summary>The years in which the houses of one colour were first built.</summary>
    public string NameOfEra(int era) =>
        _plan.Eras.Count == 1 ? Phrases.Fill("city.era", ("from", _plan.Story.People[0].Year), ("to", _plan.Story.People[^1].Year))
        : era == 0 ? Phrases.Fill("city.era_first", ("year", _plan.Eras[1]))
        : era + 1 == _plan.Eras.Count ? Phrases.Fill("city.era_last", ("year", _plan.Eras[era]))
        : Phrases.Fill("city.era", ("from", _plan.Eras[era]), ("to", _plan.Eras[era + 1]));

    private IEnumerable<CityEntry> DescribeAll()
    {
        foreach (Landmark landmark in _plan.Landmarks)
        {
            (string title, string[] lines) = Describe(landmark);
            // Above the building, not on it.
            int top = landmark.Kind is LandmarkKind.Market or LandmarkKind.Castle || landmark.Shapes.Count == 0 ? landmark.Place.Y
                : landmark.Shapes.Min(s => s.Min(p => p.Y)) - _plan.Half / 42;
            yield return new CityEntry(landmark.Place with { Y = landmark.Kind == LandmarkKind.Castle ? top - 300 : top }, title, lines);
        }
        foreach (Wall wall in _plan.Walls.Where(w => w.Sides.Count > 0))
        {
            // On the longest piece, away from the gates.
            (Spot a, Spot b) = wall.Sides.MaxBy(s => (s.To - s.From).SquaredLength);
            yield return new CityEntry(new Spot((a.X + b.X) / 2, (a.Y + b.Y) / 2), Named(wall.IsOutgrown ? "city.old_wall" : "city.wall"),
                [Phrases.Fill("city.wall_about", ("year", wall.Year), ("people", Phrases.Number(_plan.Story.PeopleIn(wall.Year))))]);
        }
    }

    private (string Title, string[] Lines) Describe(Landmark landmark)
    {
        CityStory story = _plan.Story;
        Fact? cause = landmark.Event == 0 ? null : Facts.Get("event", landmark.Event);
        string Party(string role, string kind) => cause is not null && story.PartyOf(cause, role) is { } id ? _book.Display(kind, id) : "";
        string realm = story.Realm is { } owner ? _book.Display("entity", owner.Number("entity_id")) : "";
        int year = cause?.Number("year") ?? 0;
        switch (landmark.Kind)
        {
            case LandmarkKind.Market:
                var lines = new List<string>();
                if (cause is not null)
                {
                    lines.Add(Phrases.Fill("city.market_about", ("ago", When(cause))));
                }
                if (story.Events("event.site_sacked").LastOrDefault() is { } sack && story.PartyOf(sack, "attacker") is { } attacker)
                {
                    lines.Add(LegendBook.Capitalize(Phrases.Fill("city.sacked", ("attacker", _book.Display("entity", attacker)), ("ago", When(sack)))));
                }
                return (Named("city.market"), [.. lines]);
            case LandmarkKind.Castle:
                return (Named("city.castle"), [story.CapitalSince is > 0 and var since
                    ? Phrases.Fill("city.castle_about", ("realm", realm), ("year", since)) : Phrases.Fill("city.castle_old", ("realm", realm))]);
            case LandmarkKind.Temple or LandmarkKind.Hall:
                string builder = Party("ruler", "figure");
                Fact? faith = Facts["realm_faith"].LastOrDefault(f => story.Realm is { } r && f.Number("entity_id") == r.Number("entity_id") && f.Number("year") <= year);
                return (landmark.Kind == LandmarkKind.Hall ? Phrases["city.hall"] : faith is null ? Phrases["city.temple"]
                    : Phrases.Fill("city.temple_of", ("faith", _book.Display("entity", faith.Number("faith_entity_id")))),
                    [builder == "" ? Phrases.Fill("city.built", ("year", year)) : Phrases.Fill("city.built_by", ("year", year), ("name", builder))]);
            case LandmarkKind.Guild:
                return (LegendBook.Capitalize(_book.Display("entity", landmark.Entity)),
                    cause is null ? [] : [Phrases.Fill("city.guild_about", ("year", year), ("name", Party("figure", "figure")))]);
            case LandmarkKind.University:
                return (Phrases["city.university"], [Phrases.Fill("city.university_about", ("number", WorkersOf("occupation.professor")))]);
            case LandmarkKind.Shrine:
                return (Phrases.Fill("city.shrine", ("name", Party("figure", "figure"))), [Phrases.Fill("city.shrine_about", ("year", year))]);
            case LandmarkKind.Harbour:
                return (Phrases["city.harbour"], [Phrases.Fill("city.harbour_about",
                    ("number", WorkersOf("occupation.boatwright", "occupation.navigator", "occupation.fisher")))]);
            case LandmarkKind.PlagueField:
                Fact[] plagues = [.. story.Events("event.plague").Where(e => e.Number("year") > 0)];
                return (Named("city.plague"), [Phrases.Fill("city.plague_about", ("count", plagues.Length), ("year", year))]);
            case LandmarkKind.Mine:
                return (Phrases["city.mine"], [Phrases.Fill("city.mine_about", ("number", WorkersOf("occupation.miner")))]);
            default:
                return (Phrases["city.battlefield"], [Phrases.Fill("city.battlefield_about", ("year", year), ("victor", Party("victor", "entity")),
                    ("loser", Party("loser", "entity")), ("number", Phrases.Number(cause!.Json("params_json").GetProperty("casualties").GetInt32())))]);
        }
    }

    /// <summary>Dwarves, elves and orcs have their own words for some things.</summary>
    private string Named(string key) => Phrases[_plan.Style switch
    {
        PlanStyle.Hall => key + ".hall",
        PlanStyle.Grove => key + ".grove",
        PlanStyle.Camp => key + ".camp",
        _ => key,
    }];

    /// <summary>What the colours of the homes mean.</summary>
    public string AboutColors => Named("city.growth_about");

    public string NameOfEmpty => Named("city.empty");

    private string When(Fact e) => _book.DateOf(e);

    private string WorkersOf(params string[] trades) => Phrases.Number(_plan.Story.Trades.Where(t => trades.Contains(t.Key)).Sum(t => t.Workers));
}
