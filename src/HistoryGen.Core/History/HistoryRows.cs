using HistoryGen.Core.Random;
using HistoryGen.Core.Schema;
using HistoryGen.Core.World;

namespace HistoryGen.Core.History;

/// <summary>
/// Turns a history into the rows of every table. Events get their final ids here,
/// 1, 2, 3, ... by date, so that the order of the ids is the order of reading.
/// </summary>
public sealed class HistoryRows
{
    private readonly HistoryState _state;
    private readonly HistoryEvent[] _events;
    private readonly int[] _eventIds;

    private HistoryRows(HistoryState state)
    {
        _state = state;
        _events = [.. state.Events.OrderBy(e => e.Year).ThenBy(e => e.Month).ThenBy(e => e.Order)];
        _eventIds = new int[_events.Length];
        for (int k = 0; k < _events.Length; k++)
        {
            _eventIds[_events[k].Order] = k + 1;
        }
    }

    /// <summary>All 27 tables. Those that only the chronicle fills are empty.</summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<DbValue[]>> Build(HistoryState state)
    {
        var rows = new HistoryRows(state);
        var tables = new Dictionary<string, IReadOnlyList<DbValue[]>>
        {
            ["region"] = WorldRows.Regions(state.Map),
            ["cell_resource"] = WorldRows.Deposits(state.Map),
            ["lang_word"] = Rows(state.Names.Words, w => [w.Language, w.Slot, w.Word]),
            ["event"] = Rows(rows._events, rows.Event),
            ["event_participant"] = Rows(rows._events.SelectMany(rows.Participants), r => r),
            ["event_cause"] = Rows(rows._events.SelectMany(rows.Causes), r => r),
            ["event_collection"] = Rows(state.Collections, c =>
                [c.Id, c.Type, c.Name.ToJson(), c.StartYear, c.EndYear, c.OutcomeKey]),
            ["entity"] = Rows(state.Entities, rows.Entity),
            ["entity_relation"] = Rows(state.Relations.OrderBy(r => r.A.Id).ThenBy(r => r.B.Id), r =>
                [r.A.Id, r.B.Id, r.Standing, r.SinceYear]),
            ["site"] = Rows(state.Sites, rows.Site),
            ["site_snapshot"] = Rows(state.Sites, s => [s.Id, 0, s.TotalPopulation, s.Wealth, Id(s.Owner)]),
            ["territory_run"] = Territory(state),
            ["figure"] = Rows(state.Figures, rows.Figure),
            ["figure_link"] = Rows(
                state.Links.OrderBy(l => l.Figure.Id).ThenBy(l => l.Other.Id).ThenBy(l => l.Type, StringComparer.Ordinal),
                l => [l.Figure.Id, l.Other.Id, l.Type, l.StartYear, DbValue.Null, DbValue.Null, DbValue.Null]),
            ["position_held"] = Rows(
                state.Positions.OrderBy(p => p.Figure.Id).ThenBy(p => p.Realm.Id)
                    .ThenBy(p => p.Key, StringComparer.Ordinal).ThenBy(p => p.StartYear),
                p => [p.Figure.Id, p.Realm.Id, p.Key, p.StartYear, Number(p.EndYear)]),
            ["dynasty"] = Rows(state.Dynasties, d =>
                [d.Id, d.Realm.Id, d.Founder.Id, d.Name.ToJson(), d.FoundedYear, Number(d.EndedYear), rows.EventId(d.FoundedEvent)]),
            ["artifact"] = Rows(state.Artifacts, rows.Artifact),
            ["story_seed"] = Rows(state.StorySeeds, rows.Seed),
            ["story_seed_party"] = Rows(
                state.StorySeeds.SelectMany(s => s.Parties, (s, p) => (s.Id, p.Role, p.Subject)),
                p => [p.Id, p.Role, p.Subject.Kind, p.Subject.Id]),
        };
        foreach (Table table in WorldSchema.Tables)
        {
            tables.TryAdd(table.Name, []);
        }
        return tables;
    }

    private static DbValue[][] Rows<T>(IEnumerable<T> items, Func<T, DbValue[]> row) => [.. items.Select(row)];

    private static DbValue Number(int? value) => value is { } number ? number : DbValue.Null;

    private static DbValue Id(Subject? subject) => Number(subject?.Id);

    private DbValue EventId(HistoryEvent? e) => e is null ? DbValue.Null : _eventIds[e.Order];

    private DbValue[] Event(HistoryEvent e) =>
    [
        _eventIds[e.Order],
        e.Type,
        (int)e.Era,
        e.Year,
        e.Month,
        (int)e.Precision,
        Number(e.Cell?.X),
        Number(e.Cell?.Y),
        Id(e.Site),
        CanonicalJson.Object(e.Details),
        Number(e.Collection?.Id),
        e.Importance,
    ];

    private IEnumerable<DbValue[]> Participants(HistoryEvent e) =>
        e.Participants.Distinct().Select(p => new DbValue[] { _eventIds[e.Order], p.Role, p.Subject.Kind, p.Subject.Id });

    private IEnumerable<DbValue[]> Causes(HistoryEvent e) =>
        e.Causes.Select(c => _eventIds[c.Order]).Order().Select(id => new DbValue[] { _eventIds[e.Order], id });

    private DbValue[] Entity(Entity e) =>
    [
        e.Id,
        e.Type,
        e.RaceKey,
        Id(e.Parent),
        e.Name.ToJson(),
        CanonicalJson.Object(e.Values),
        EventId(e.FoundedEvent),
        EventId(e.EndedEvent),
        Id((e as Realm)?.Capital),
    ];

    private DbValue[] Site(Site s) =>
    [
        s.Id,
        Id(s.Owner),
        s.X,
        s.Y,
        s.Type,
        s.State,
        CanonicalJson.Object(s.Population),
        EventId(s.FoundedEvent),
        EventId(s.RuinedEvent),
        SeedStreams.Hash64(_state.Map.Settings.Seed, "layout", s.Id),
        s.ThemeKey,
        s.Name.ToJson(),
    ];

    /// <summary>The realm and the goal of a figure are set by the chronicle.</summary>
    private DbValue[] Figure(Figure f) =>
    [
        f.Id,
        f.RaceKey,
        f.Sex,
        f.BirthYear,
        Number(f.DeathYear),
        EventId(f.DeathEvent),
        f.Name.ToJson(),
        CanonicalJson.Object(f.Traits),
        Id(f.Home),
        Id(f.House),
        DbValue.Null,
        DbValue.Null,
        DbValue.Null,
        DbValue.Null,
    ];

    private DbValue[] Artifact(Artifact a) =>
    [
        a.Id,
        a.Type,
        CanonicalJson.Row(a.Material),
        a.Quality,
        a.Creator.Id,
        EventId(a.CreatedEvent),
        a.Holder?.Kind,
        Id(a.Holder),
        a.LastSeen.X,
        a.LastSeen.Y,
        a.Name.ToJson(),
    ];

    private DbValue[] Seed(StorySeed s) =>
    [
        s.Id,
        s.Type,
        s.Importance,
        EventId(s.Cause),
        CanonicalJson.Object(s.Details),
        (int)Era.Backstory,
        "seed_status.open",
        DbValue.Null,
        DbValue.Null,
        DbValue.Null,
    ];

    /// <summary>Who owns which cells, as runs along each row of the map.</summary>
    private static List<DbValue[]> Territory(HistoryState state)
    {
        int size = state.Map.Size;
        var runs = new List<DbValue[]>();
        for (int y = 0; y < size; y++)
        {
            ReadOnlySpan<int> row = state.Territory.AsSpan(y * size, size);
            for (int start = 0; start < size;)
            {
                int length = row[start..].IndexOfAnyExcept(row[start]);
                int end = length < 0 ? size : start + length;
                if (row[start] > 0)
                {
                    runs.Add([row[start], y, start, end - 1]);
                }
                start = end;
            }
        }
        return runs;
    }
}
