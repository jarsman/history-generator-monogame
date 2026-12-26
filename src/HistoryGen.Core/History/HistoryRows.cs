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
        _events = [.. ByDate(state.Events)];
        _eventIds = new int[_events.Length];
        for (int k = 0; k < _events.Length; k++)
        {
            _eventIds[_events[k].Order] = k + 1;
        }
    }

    /// <summary>All 32 tables. Those that only the chronicle fills are empty if there was none.</summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<DbValue[]>> Build(HistoryState state)
    {
        var rows = new HistoryRows(state);
        ChronicleRecords records = state.Records ?? new ChronicleRecords();
        var tables = new Dictionary<string, IReadOnlyList<DbValue[]>>
        {
            ["region"] = WorldRows.Regions(state.Map),
            ["cell_resource"] = WorldRows.Deposits(state.Map),
            ["lang_word"] = Rows(state.Names.Words, w => [w.Language, w.Slot, w.Word]),
            ["species"] = Rows(state.Species, rows.Species),
            ["forebear"] = Rows(state.Forebears, f =>
                [f.Id, f.Species.Id, f.Sex, f.Name.ToJson(), rows.EventId(f.FirstEvent)]),
            ["event"] = Rows(rows._events, rows.Event),
            ["event_participant"] = Rows(rows._events.SelectMany(rows.Participants), r => r),
            ["event_cause"] = Rows(rows._events.SelectMany(rows.Causes), r => r),
            ["event_collection"] = Rows(state.Collections, c =>
                [c.Id, c.Type, c.Name.ToJson(), c.StartYear, Number(c.EndYear), c.OutcomeKey]),
            ["entity"] = Rows(state.Entities, rows.Entity),
            ["entity_relation"] = Rows(state.Relations.OrderBy(r => r.A.Id).ThenBy(r => r.B.Id), r =>
                [r.A.Id, r.B.Id, r.Standing, r.SinceYear]),
            ["site"] = Rows(state.Sites, rows.Site),
            ["site_snapshot"] = state.Records is null
                ? Rows(state.Sites, s => [s.Id, 0, s.TotalPopulation, s.Wealth, Id(s.Owner)])
                : Rows(ById(records.Snapshots, s => s.Site.Id), s =>
                    [s.Site.Id, s.Year, s.Population, s.Wealth, Id(s.Owner)]),
            ["territory_run"] = Territory(state),
            ["figure"] = Rows(state.Figures, rows.Figure),
            ["figure_link"] = Rows(
                state.Links.OrderBy(l => l.Figure.Id).ThenBy(l => l.Other.Id).ThenBy(l => l.Type, StringComparer.Ordinal),
                l => [l.Figure.Id, l.Other.Id, l.Type, l.StartYear, Number(l.EndYear), Number(l.Strength), rows.EventId(l.Cause)]),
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
            ["realm_custom"] = Rows(state.AllRealms.OrderBy(r => r.Id).SelectMany(CustomsOf), c => [c.Realm.Id, c.Facet, c.Key]),
            ["realm_economy"] = Rows(ById(records.Books, b => b.Realm.Id), b =>
                [b.Realm.Id, b.Year, b.Treasury, b.Income, b.Expenses, b.Population]),
            ["trade_route"] = Rows(records.TradeRoutes, r =>
                [r.Id, r.From.Id, r.To.Id, r.Source.Id, r.Market.Id, r.GoodKey, r.Volume, r.StartYear, Number(r.EndYear),
                    rows.EventId(r.OpenedEvent), rows.EventId(r.ClosedEvent)]),
            ["market"] = Rows(records.Markets.OrderBy(m => m.Realm.Id).ThenBy(m => m.GoodKey, StringComparer.Ordinal), m =>
                [m.Realm.Id, m.GoodKey, m.Supply, m.Demand, m.Price]),
            ["site_output"] = Rows(records.SiteOutputs.OrderBy(o => o.Site.Id).ThenBy(o => o.GoodKey, StringComparer.Ordinal), o =>
                [o.Site.Id, o.GoodKey, o.Amount]),
            ["realm_occupation"] = Rows(records.Works.OrderBy(w => w.Realm.Id).ThenBy(w => w.Occupation.Key, StringComparer.Ordinal), w =>
                [w.Realm.Id, w.Occupation.Key, w.Workers, w.Since, Number(w.EndYear), rows.EventId(w.Event)]),
            ["site_occupation"] = Rows(records.SiteWorkers.OrderBy(w => w.Site.Id).ThenBy(w => w.OccupationKey, StringComparer.Ordinal), w =>
                [w.Site.Id, w.OccupationKey, w.Workers]),
            ["realm_tech"] = Rows(records.Technologies.OrderBy(t => t.Realm.Id).ThenBy(t => t.Key, StringComparer.Ordinal), t =>
                [t.Realm.Id, t.Key, t.Year, t.Means, rows.EventId(t.Event), Id(t.Source)]),
            ["realm_faith"] = Rows(ById(records.Faiths, f => f.Realm.Id), f =>
                [f.Realm.Id, f.Year, f.Faith.Id, f.Devotion, f.Favour]),
            ["holy_site"] = Rows(records.HolySites.OrderBy(h => h.Faith.Id).ThenBy(h => h.Site.Id), h =>
                [h.Faith.Id, h.Site.Id, h.Reason, h.Year, rows.EventId(h.Event)]),
            ["cultivator"] = Rows(records.Cultivators.OrderBy(c => c.Figure.Id), c =>
                [c.Figure.Id, c.StateKey, c.Stage + 1, state.Definitions.Chronicle.Ascension.Stages[c.Stage].Key, c.Talent, c.SetOut,
                    Id(c.Master?.Figure), c.Hermitage.X, c.Hermitage.Y, Id(c.God), c.Way.Key, Id(c.School), Id(c.Canon)]),
        };
        foreach (Table table in WorldSchema.Tables)
        {
            tables.TryAdd(table.Name, []);
        }
        return tables;
    }

    private static DbValue[][] Rows<T>(IEnumerable<T> items, Func<T, DbValue[]> row) => [.. items.Select(row)];

    private static HistoryEvent[] ByDate(IReadOnlyList<HistoryEvent> events)
    {
        // Year, month and order make one number each, which sorts much faster than three keys.
        long[] order = [.. events.Select(e => ((e.Year * 16L + e.Month) << 32) | (uint)e.Order)];
        Array.Sort(order);
        return [.. order.Select(o => events[(int)(o & uint.MaxValue)])];
    }

    /// <summary>Sorted by an id that counts from 1. Records with the same id stay in the order they were written, which is that of the years.</summary>
    private static T[] ById<T>(List<T> records, Func<T, int> idOf)
    {
        var next = new int[records.Count == 0 ? 1 : records.Max(idOf) + 2];
        foreach (T record in records)
        {
            next[idOf(record) + 1]++;
        }
        for (int id = 1; id < next.Length; id++)
        {
            next[id] += next[id - 1];
        }
        var sorted = new T[records.Count];
        foreach (T record in records)
        {
            sorted[next[idOf(record)]++] = record;
        }
        return sorted;
    }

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
        ValuesOf(e),
        EventId(e.FoundedEvent),
        EventId(e.EndedEvent),
        Id((e as Realm)?.Capital),
    ];

    private static string ValuesOf(Entity entity)
    {
        switch (entity)
        {
            case Faith { Gods: { Count: > 0 } gods } faith:
                return CanonicalJson.ObjectOfJson(
                    ("gods", CanonicalJson.Row([.. gods.Select(g => (DbValue)g.Id)])), ("piety", $"{faith.Piety}"));
            case Band band:
                return CanonicalJson.ObjectOfJson(
                    ("cell", CanonicalJson.Row(band.X, band.Y)),
                    ("site", band.Nest is { } nest ? $"{nest.Id}" : "null"),
                    ("strength", $"{band.KnownStrength}"));
            case Canon canon:
                return CanonicalJson.Object([("author", Id(canon.Author)), ("gift", canon.Gift.Key),
                    ("second", canon.Second is { } second ? second.Key : DbValue.Null), ("site", Id(canon.LostAt))]);
            case Guild guild:
                return CanonicalJson.Object([("founder", guild.Founder.Id), ("head", guild.Head.Id), ("site", guild.Seat.Id)]);
            case School school:
                return CanonicalJson.Object([("canon", Id(school.Canon)), ("founder", school.Founder.Id), ("head", school.Head.Figure.Id)]);
            case Deity { Ascent: { } ascent } god:
                return CanonicalJson.Object([("domain", god.Domain), ("mortal", ascent.Mortal.Id), ("replaced", ascent.Replaced.Id), ("since", ascent.Year)]);
            case Deity god:
                return CanonicalJson.Object([("domain", god.Domain)]);
            default:
                return CanonicalJson.Object(entity.Values);
        }
    }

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
        s.Livelihood?.Key,
    ];

    /// <summary>In the order of the facets.</summary>
    private static IEnumerable<(Realm Realm, string Facet, string Key)> CustomsOf(Realm realm)
    {
        if (realm.Customs is { } customs)
        {
            yield return (realm, "facet.burial", customs.Burial);
            yield return (realm, "facet.feast", customs.Feast.Key);
            yield return (realm, "facet.law", customs.Law.Key);
        }
        if (realm.Livelihood is { } way)
        {
            yield return (realm, "facet.livelihood", way.Key);
        }
    }

    private DbValue[] Figure(Figure f)
    {
        Goal? goal = f.IsAlive ? f.Goal : null;
        return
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
            Id(f.Realm),
            goal?.Key,
            goal?.Target?.Kind,
            Id(goal?.Target),
            f.Upbringing?.Key,
            f.Occupation?.Key,
        ];
    }

    private DbValue[] Species(Species s) =>
    [
        s.Id,
        Id(s.Parent),
        s.RaceKey,
        s.Name?.ToJson(),
        s.Shaper.Id,
        s.RegionId,
        s.Cell % _state.Map.Size,
        s.Cell / _state.Map.Size,
        s.BiomeKey,
        s.ChangeKey,
        s.EmergedYear,
        EventId(s.EmergedEvent),
        Number(s.EndedYear),
        EventId(s.EndedEvent),
    ];

    private DbValue[] Artifact(Artifact a) =>
    [
        a.Id,
        a.Type,
        CanonicalJson.Row(a.Material),
        a.Quality,
        Id(a.Creator),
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
        (int)s.Era,
        s.IsOpen ? "seed_status.open" : "seed_status.resolved",
        EventId(s.ResolvedEvent),
        Number(s.ResolvedEvent?.Year),
        s.OutcomeKey,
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
