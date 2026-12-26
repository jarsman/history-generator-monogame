using System.Text.Json;
using HistoryGen.Core.History;
using HistoryGen.Core.Schema;

namespace HistoryGen.Core.Legends;

/// <summary>One row of a table, read by the names of its columns.</summary>
public sealed class Fact
{
    private readonly IReadOnlyDictionary<string, int> _columns;
    private readonly DbValue[] _values;

    internal Fact(IReadOnlyDictionary<string, int> columns, DbValue[] values) => (_columns, _values) = (columns, values);

    public bool Has(string column) => !_values[_columns[column]].IsNull;

    public int Number(string column) => (int)_values[_columns[column]].Number;

    /// <summary>A number that may need 64 bits, such as a seed.</summary>
    public long LongNumber(string column) => _values[_columns[column]].Number;

    public int? NumberOrNull(string column) => Has(column) ? Number(column) : null;

    public string Text(string column) => TextOrNull(column) ?? throw new InvalidOperationException($"There is no text in {column}.");

    public string? TextOrNull(string column) => _values[_columns[column]].Text;

    /// <summary>A column that holds a JSON object.</summary>
    public JsonElement Json(string column) => JsonElement.Parse(Text(column));
}

/// <summary>The tables of a world, with the lookups that telling its history needs.</summary>
public sealed class Facts
{
    private static readonly Dictionary<string, Dictionary<string, int>> ColumnsOf = WorldSchema.Tables.ToDictionary(
        t => t.Name, t => t.Columns.Select((c, i) => (c.Name, Index: i)).ToDictionary(c => c.Name, c => c.Index));

    private readonly Dictionary<string, Fact[]> _tables;
    private readonly Dictionary<string, Dictionary<int, Fact>> _byId = [];
    private readonly ILookup<int, Fact> _participants;
    private readonly ILookup<int, Fact> _seedParties;
    private readonly ILookup<int, Fact> _chronicleOf;
    private readonly Lazy<ILookup<(string Kind, int Id), Fact>> _eventsOf;
    private readonly Lazy<ILookup<int, int>> _causes;
    private readonly Lazy<ILookup<int, int>> _effects;

    /// <param name="tables">Rows by table name, from a world that was just made or from a world package.</param>
    public Facts(IReadOnlyDictionary<string, IReadOnlyList<DbValue[]>> tables)
    {
        _tables = tables.ToDictionary(t => t.Key, t => t.Value.Select(row => new Fact(ColumnsOf[t.Key], row)).ToArray());
        foreach ((string kind, string table, string id) in (ReadOnlySpan<(string, string, string)>)
            [
                ("entity", "entity", "entity_id"), ("site", "site", "site_id"), ("figure", "figure", "figure_id"),
                ("artifact", "artifact", "artifact_id"), ("dynasty", "dynasty", "dynasty_id"),
                ("collection", "event_collection", "collection_id"), ("event", "event", "event_id"),
                ("species", "species", "species_id"), ("forebear", "forebear", "forebear_id"), ("region", "region", "region_id"),
            ])
        {
            _byId[kind] = this[table].ToDictionary(row => row.Number(id));
        }
        _participants = this["event_participant"].ToLookup(p => p.Number("event_id"));
        _seedParties = this["story_seed_party"].ToLookup(p => p.Number("story_seed_id"));
        _chronicleOf = ChronicleEvents
            .SelectMany(e => ParticipantsOf(e).Where(p => p.Text("kind") == "figure").Select(p => p.Number("ref_id")).Distinct(),
                (e, figure) => (figure, e))
            .ToLookup(p => p.figure, p => p.e);
        _eventsOf = new(() => this["event"].SelectMany(SubjectsOf, (e, subject) => (subject, e)).ToLookup(p => p.subject, p => p.e));
        _causes = new(() => this["event_cause"].ToLookup(c => c.Number("event_id"), c => c.Number("cause_event_id")));
        _effects = new(() => this["event_cause"].ToLookup(c => c.Number("cause_event_id"), c => c.Number("event_id")));
        // Every year has a snapshot of every site, so the last one is now.
        EndYear = this["site_snapshot"].Select(s => s.Number("year")).DefaultIfEmpty().Max();
        Ages = [.. FindAges()];
    }

    /// <summary>The rows of a table.</summary>
    public IReadOnlyList<Fact> this[string table] => _tables[table];

    /// <summary>The last year that was played out: 50 after a chronicle, and 0 without one.</summary>
    public int EndYear { get; }

    /// <summary>The ages of the world, oldest first, without a gap between them.</summary>
    public IReadOnlyList<Age> Ages { get; }

    /// <summary>How long ago, seen from a year, the first pair was given life.</summary>
    public int YearsSinceFirstPair(int year) => year - (Ages.Count > 0 ? Ages[0].Start : 0);

    /// <summary>What happened after year 0, in the order of reading.</summary>
    public IEnumerable<Fact> ChronicleEvents => this["event"].Where(e => e.Number("era") == 1);

    /// <summary>How the peoples came to be, in the order of reading.</summary>
    public IEnumerable<Fact> OriginEvents => this["event"].Where(e => e.Number("era") == (int)Era.Origins);

    /// <summary>Realms, in the order of their ids. The fallen ones have an event that ended them.</summary>
    public IEnumerable<Fact> Realms => this["entity"].Where(e => e.Text("type") == "entity.civilization");

    public IEnumerable<Fact> LivingRealms => Realms.Where(r => !r.Has("ended_event_id"));

    /// <param name="kind">entity, site, figure, artifact, dynasty, collection, event, species, forebear or region.</param>
    public Fact? Find(string kind, int id) => _byId[kind].GetValueOrDefault(id);

    public Fact Get(string kind, int id) =>
        Find(kind, id) ?? throw new KeyNotFoundException($"The world has no {kind} with the id {id}.");

    public IEnumerable<Fact> ParticipantsOf(Fact e) => _participants[e.Number("event_id")];

    public IEnumerable<Fact> PartiesOf(Fact seed) => _seedParties[seed.Number("story_seed_id")];

    /// <summary>The events of the chronicle that a figure took part in.</summary>
    public IEnumerable<Fact> ChronicleOf(int figure) => _chronicleOf[figure];

    /// <summary>Everything that someone or something took part in, before year 1 and after, in the order of reading.</summary>
    /// <param name="kind">entity, site, figure, artifact, dynasty, collection, species or forebear.</param>
    public IEnumerable<Fact> EventsOf(string kind, int id) => _eventsOf.Value[(kind, id)];

    /// <summary>The events that led to this one.</summary>
    public IEnumerable<Fact> CausesOf(Fact e) => _causes.Value[e.Number("event_id")].Select(id => Get("event", id));

    /// <summary>The events that this one led to.</summary>
    public IEnumerable<Fact> EffectsOf(Fact e) => _effects.Value[e.Number("event_id")].Order().Select(id => Get("event", id));

    /// <summary>Events in the order of reading.</summary>
    /// <param name="realm">Only what happened to this realm or to its ruling houses.</param>
    /// <param name="site">Only what happened at this site or was about it.</param>
    public IEnumerable<Fact> Events(int minImportance = 0, int? realm = null, int? site = null) => this["event"].Where(e =>
        e.Number("importance") >= minImportance
        && (realm is not { } r || ParticipantsOf(e).Any(p => BelongsTo(p, r)))
        && (site is not { } s || e.NumberOrNull("site_id") == s || ParticipantsOf(e).Any(p => Is(p, "site", s))));

    /// <summary>The site nearest to a cell, if there is one at most so many cells away in each direction.</summary>
    public Fact? SiteNear(int x, int y, int reach = 1)
    {
        int X(Fact site) => site.Number("cell_x") - x;
        int Y(Fact site) => site.Number("cell_y") - y;
        return this["site"].Where(s => Math.Abs(X(s)) <= reach && Math.Abs(Y(s)) <= reach)
            .MinBy(s => X(s) * X(s) + Y(s) * Y(s));
    }

    public static bool IsBeast(Fact figure) => figure.Text("race_key").StartsWith("creature.", StringComparison.Ordinal);

    /// <summary>The age that an event belongs to.</summary>
    public Age AgeOf(Fact e) => Ages.LastOrDefault(a => e.Number("year") >= a.Start + (a.Key == AgeKey.Chronicles ? 1 : 0)) ?? Ages[0];

    private IEnumerable<Age> FindAges()
    {
        int? FirstYear(IEnumerable<int> years) => years.Select(y => (int?)y).Min();
        (AgeKey Key, int? Start)[] starts =
        [
            (AgeKey.FirstPair, FirstYear(OriginEvents.Select(e => e.Number("year")))),
            (AgeKey.Peoples, FirstYear(this["species"].Where(s => s.Has("race_key")).Select(s => s.Number("emerged_year")))),
            (AgeKey.Heroes, FirstYear(OriginEvents.Where(e => e.Text("type") == "event.hero_deed").Select(e => e.Number("year")))),
            (AgeKey.Realms, FirstYear(this["event"].Where(e => e.Number("era") == (int)Era.Backstory).Select(e => e.Number("year")))),
            (AgeKey.Chronicles, EndYear > 0 ? 0 : null),
        ];
        (AgeKey Key, int Start)[] known = [.. starts.Where(s => s.Start is not null).Select(s => (s.Key, s.Start!.Value))];
        return known.Select((s, i) => new Age(s.Key, s.Start, i + 1 < known.Length ? known[i + 1].Start : EndYear));
    }

    /// <summary>All that an event is about: who took part, where it was and in which war.</summary>
    private HashSet<(string Kind, int Id)> SubjectsOf(Fact e)
    {
        HashSet<(string, int)> subjects = [.. ParticipantsOf(e).Select(p => (p.Text("kind"), p.Number("ref_id")))];
        foreach ((string kind, string column) in (ReadOnlySpan<(string, string)>)[("site", "site_id"), ("collection", "collection_id")])
        {
            if (e.NumberOrNull(column) is { } id)
            {
                subjects.Add((kind, id));
            }
        }
        return subjects;
    }

    private static bool Is(Fact participant, string kind, int id) =>
        participant.Text("kind") == kind && participant.Number("ref_id") == id;

    private bool BelongsTo(Fact participant, int realm)
    {
        int id = participant.Number("ref_id");
        int? house = participant.Text("kind") switch
        {
            "entity" => null,
            "figure" => Get("figure", id).NumberOrNull("dynasty_id"),
            "dynasty" => id,
            _ => null,
        };
        return Is(participant, "entity", realm) || (house is { } h && Get("dynasty", h).Number("entity_id") == realm);
    }
}
