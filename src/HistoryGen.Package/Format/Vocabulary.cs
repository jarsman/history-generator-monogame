using System.Text.Json;
using System.Text.Json.Serialization;
using HistoryGen.Core.Legends;
using HistoryGen.Core.Schema;

namespace HistoryGen.Package.Format;

/// <summary>What worlds say: the keys in each column, and who and what each type of event and story seed comes with.</summary>
/// <remarks>
/// It is learned by reading many worlds, and kept in docs/world-format.json for tools and games.
/// Nothing is ever taken out by learning, so what is rare stays in it.
/// </remarks>
public sealed class Vocabulary
{
    /// <summary>The keys seen in each column that holds keys, by "table.column".</summary>
    public SortedDictionary<string, SortedSet<string>> Columns { get; init; } = new(StringComparer.Ordinal);

    public SortedDictionary<string, Shape> Events { get; init; } = new(StringComparer.Ordinal);

    public SortedDictionary<string, Shape> StorySeeds { get; init; } = new(StringComparer.Ordinal);

    public static Vocabulary Parse(string json) =>
        JsonSerializer.Deserialize(json, VocabularyJson.Default.Vocabulary) ?? throw new JsonException("The vocabulary is empty.");

    public string ToJson() => JsonSerializer.Serialize(this, VocabularyJson.Default.Vocabulary).ReplaceLineEndings("\n") + "\n";

    /// <summary>Whether a column holds keys, and not a name, a number or JSON.</summary>
    public static bool HoldsKeys(Column column) =>
        column.Type == ColumnType.Text && column.Name is not ("name_slots" or "word") && !column.Name.EndsWith("_json", StringComparison.Ordinal);

    /// <summary>Adds what is new in a world.</summary>
    public void Learn(IReadOnlyDictionary<string, IReadOnlyList<DbValue[]>> tables)
    {
        foreach (Table table in WorldSchema.Tables)
        {
            foreach ((int index, Column column) in table.Columns.Index().Where(c => HoldsKeys(c.Item)))
            {
                string name = $"{table.Name}.{column.Name}";
                if (!Columns.TryGetValue(name, out SortedSet<string>? keys))
                {
                    Columns[name] = keys = new SortedSet<string>(StringComparer.Ordinal);
                }
                keys.UnionWith(tables[table.Name].Select(row => row[index].Text).OfType<string>().Distinct());
            }
        }
        var facts = new Facts(tables);
        foreach (Fact e in facts["event"])
        {
            ShapeOf(Events, e).Learn(e, facts.ParticipantsOf(e));
        }
        foreach (Fact seed in facts["story_seed"])
        {
            ShapeOf(StorySeeds, seed).Learn(seed, facts.PartiesOf(seed));
        }
    }

    private static Shape ShapeOf(SortedDictionary<string, Shape> shapes, Fact fact)
    {
        string type = fact.Text("type");
        if (!shapes.TryGetValue(type, out Shape? shape))
        {
            shapes[type] = shape = new Shape();
        }
        return shape;
    }

    /// <summary>What comes with one type of event or story seed.</summary>
    public sealed class Shape
    {
        public SortedSet<int> Eras { get; init; } = [];

        /// <summary>Who takes part, by role.</summary>
        public SortedDictionary<string, Part> Roles { get; init; } = new(StringComparer.Ordinal);

        /// <summary>The members of params_json.</summary>
        public SortedDictionary<string, Part> Details { get; init; } = new(StringComparer.Ordinal);

        internal void Learn(Fact fact, IEnumerable<Fact> parties)
        {
            bool isNew = Eras.Count == 0;
            Eras.Add(fact.Number("era"));
            Learn(Roles, isNew, parties.Select(p => (p.Text("role"), p.Text("kind"), (string?)null)));
            Learn(Details, isNew, fact.Json("params_json").EnumerateObject().Select(d => d.Value.ValueKind == JsonValueKind.Number
                ? (d.Name, "number", null)
                : (d.Name, "key", d.Value.GetString())));
        }

        private static void Learn(SortedDictionary<string, Part> parts, bool isNew, IEnumerable<(string Name, string Kind, string? Value)> found)
        {
            HashSet<string> missing = [.. parts.Keys];
            foreach ((string name, string kind, string? value) in found)
            {
                missing.Remove(name);
                if (!parts.TryGetValue(name, out Part? part))
                {
                    parts[name] = part = new Part { IsOptional = !isNew };
                }
                part.Kinds.Add(kind);
                if (value is not null)
                {
                    (part.Values ??= new SortedSet<string>(StringComparer.Ordinal)).Add(value);
                }
            }
            foreach (string name in missing)
            {
                parts[name].IsOptional = true;
            }
        }
    }

    public sealed class Part
    {
        /// <summary>The tables it can point into; for a detail "number" or "key".</summary>
        public SortedSet<string> Kinds { get; init; } = new(StringComparer.Ordinal);

        /// <summary>Whether it is sometimes missing.</summary>
        [JsonPropertyName("optional")]
        public bool IsOptional { get; set; }

        public SortedSet<string>? Values { get; set; }
    }
}

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower, WriteIndented = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault)]
[JsonSerializable(typeof(Vocabulary))]
internal sealed partial class VocabularyJson : JsonSerializerContext;
