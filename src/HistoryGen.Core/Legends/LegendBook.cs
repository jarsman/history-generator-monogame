using System.Text.Json;
using HistoryGen.Core.Definitions;
using HistoryGen.Core.History;

namespace HistoryGen.Core.Legends;

/// <summary>How the names of people and places are shown.</summary>
public enum NameStyle
{
    /// <summary>"Edmund", the same for every reader. What has no such name shows its meaning.</summary>
    Natural,

    /// <summary>"Stonecrown", in the language of the reader.</summary>
    Translated,

    /// <summary>"Durak-Azun", in the language of those who gave the name.</summary>
    Native,

    Both,
}

/// <summary>
/// Tells the history of a world in one language. A world holds no sentences, only
/// facts: keys, meanings and numbers. They become text here, when someone reads them,
/// so one world reads in every language.
/// </summary>
public sealed partial class LegendBook
{
    private const string Unknown = "?";

    private readonly StoryFinders _finders;
    private readonly HistoryDefinitions _definitions;
    private readonly Dictionary<string, Dictionary<string, string>> _words;
    private readonly Dictionary<string, string> _joiners;
    private readonly Dictionary<string, string> _names = [];
    private readonly Dictionary<string, string> _creatureForms;

    public LegendBook(Facts facts, HistoryDefinitions definitions, Phrasebook phrases)
        : this(facts, definitions, phrases, new StoryFinders(facts))
    {
    }

    private LegendBook(Facts facts, HistoryDefinitions definitions, Phrasebook phrases, StoryFinders finders)
    {
        _finders = finders;
        Facts = facts;
        Phrases = phrases;
        _definitions = definitions;
        _words = facts["lang_word"].GroupBy(w => w.Text("lang_key"))
            .ToDictionary(g => g.Key, g => g.ToDictionary(w => w.Text("slot_key"), w => w.Text("word")));
        _joiners = definitions.Races.Select(r => r.Language).Append(definitions.CreatureLanguage)
            .ToDictionary(l => l.Key, l => l.Joiner);
        _creatureForms = definitions.Creatures.ToDictionary(c => c.Key, c => c.Form);
    }

    public Facts Facts { get; }

    public Phrasebook Phrases { get; }

    public NameStyle NameStyle { get; init; } = NameStyle.Natural;

    /// <summary>Whether each name in a text is marked with what it names, for <see cref="LinkedText"/> to read.</summary>
    public bool MarksNames { get; init; }

    /// <summary>The same book, with or without marks on the names. What one of them has found, the other need not search for.</summary>
    internal LegendBook WithMarks(bool marksNames) => new(Facts, _definitions, Phrases, _finders) { NameStyle = NameStyle, MarksNames = marksNames };

    // Names.

    /// <summary>The name in a name_slots column.</summary>
    public string NameOf(string nameSlots)
    {
        // The same names are told thousands of times in a long history.
        if (!_names.TryGetValue(nameSlots, out string? told))
        {
            _names[nameSlots] = told = TellName(Name.Parse(nameSlots));
        }
        return told;
    }

    private string TellName(Name name)
    {
        if (NameStyle == NameStyle.Natural && name.Word is not null)
        {
            return name.Word;
        }
        string second = Phrases[name.Second];
        string meaning = Phrases.Fill("name.pattern",
            ("a", Phrases[name.First]), ("b", second), ("b_lower", second.ToLowerInvariant()));
        if (NameStyle is NameStyle.Natural or NameStyle.Translated || !_words.TryGetValue(name.Language, out Dictionary<string, string>? words))
        {
            return meaning;
        }
        string joiner = _joiners.GetValueOrDefault(name.Language, "");
        string last = words.GetValueOrDefault(name.Second, Unknown);
        string native = Capitalize(words.GetValueOrDefault(name.First, Unknown)) + joiner + (joiner == "" ? last : Capitalize(last));
        return NameStyle == NameStyle.Native ? native : Phrases.Fill("name.both", ("native", native), ("meaning", meaning));
    }

    /// <summary>A name with its kind: "the Kingdom of Stonecrown", "the village of Ashmere", "Vyrax the Wyrm".</summary>
    /// <param name="kind">entity, site, figure, artifact, dynasty, collection, species or forebear.</param>
    public string Display(string kind, int id)
    {
        if (Facts.Find(kind, id) is not { } fact)
        {
            return Unknown;
        }
        string? form = kind switch
        {
            "entity" => FormOfEntity(fact),
            "site" => _definitions.SiteType(fact.Text("type")).Form,
            "figure" => _creatureForms.GetValueOrDefault(fact.Text("race_key")),
            "dynasty" => "houseform",
            "collection" => "warform",
            "species" when !fact.Has("race_key") => "speciesform",
            _ => null,
        };
        string name = fact.TextOrNull("name_slots") is { } slots ? NameOf(slots) : Phrases[fact.Text("race_key")];
        string shown = form is null ? name : Phrases.Fill(form, ("name", name), ("work", form == "guildform" ? Phrases[fact.Text("race_key")] : ""));
        return MarksNames ? LinkedText.Mark(shown, new LegendRef(kind, id)) : shown;
    }

    // Events.

    /// <summary>"Year 12, month 3" in the chronicle, and "about 250 years ago" before it.</summary>
    public string DateOf(Fact e) => e.Number("year") >= 1
        ? Phrases.Fill("date.exact", ("year", e.Number("year")), ("month", e.Number("month")))
        : AgoOf(e.Number("year"), (DatePrecision)e.Number("date_precision"));

    /// <summary>How long ago a year before the chronicle was.</summary>
    public string AgoOf(int year, DatePrecision precision)
    {
        int ago = Facts.EndYear - year;
        switch (precision)
        {
            case DatePrecision.Decade:
                return Phrases.Fill("date.about_ago", ("years", Phrases.Number(Math.Max(10, (ago + 5) / 10 * 10))));
            case DatePrecision.Century:
                return Phrases.Fill("date.about_ago", ("years", Phrases.Number(Math.Max(50, (ago + 25) / 50 * 50))));
            case DatePrecision.Millennium:
                return Phrases.Fill("date.thousands_ago", ("thousands", (ago + 500) / 1000));
            default:
                return ago switch
                {
                    0 => Phrases["date.this_year"],
                    1 => Phrases["date.one_year_ago"],
                    _ => Phrases.Fill("date.years_ago", ("years", ago)),
                };
        }
    }

    public string Tell(Fact e) => Tell(e, DateOf(e));

    /// <summary>The details of events that can be large numbers. A year is not one: nobody writes "year 1,000".</summary>
    private static readonly HashSet<string> Counts = ["amount", "casualties", "deaths", "refugees"];

    /// <param name="when">Stands in the place of the date, such as "two years later".</param>
    /// <param name="isRepeated">Whether the reader was told of the same before, so that few words are enough.</param>
    private string Tell(Fact e, string when, bool isRepeated = false)
    {
        var values = new Dictionary<string, string> { ["date"] = when };
        var roles = new HashSet<string>();
        foreach (Fact participant in Facts.ParticipantsOf(e))
        {
            string role = participant.Text("role");
            roles.Add(role);
            values[role] = Display(participant);
        }
        if (!roles.Contains("site") && e.NumberOrNull("site_id") is { } site)
        {
            values["site"] = Display("site", site);
        }
        if (e.NumberOrNull("collection_id") is { } war)
        {
            values["war"] = Display("collection", war);
        }
        JsonProperty[] details = [.. e.Json("params_json").EnumerateObject()];
        foreach (JsonProperty detail in details.Where(d => !IsKey(d)))
        {
            values[detail.Name] = Counts.Contains(detail.Name) && detail.Value.TryGetInt32(out int count) ? Phrases.Number(count) : detail.Value.ToString();
        }
        if (Array.Find(details, d => d.Name == "region_id") is { Value.ValueKind: JsonValueKind.Number } region)
        {
            values["region"] = NameOf(Facts.Get("region", region.Value.GetInt32()).Text("name_slots"));
        }
        // The text of a key may have places of its own, such as "{party_a} won".
        foreach (JsonProperty detail in details.Where(IsKey))
        {
            values[detail.Name[..^"_key".Length]] = Phrases.Fill(detail.Value.GetString()!, values);
        }
        string template = TemplateOf(e, details, roles);
        // A language that has no short text yet tells it in full.
        if (isRepeated && e.Text("type").Replace("event.", "again.", StringComparison.Ordinal) is var again && Phrases.Has(again))
        {
            return Capitalize(Phrases.Fill(again, values));
        }
        // The one who was slain may long be buried.
        bool isLate = template == "event.vow.avenge" && Facts.CausesOf(e).Select(c => c.Number("year")).DefaultIfEmpty(e.Number("year")).Min() < e.Number("year");
        return Capitalize(Phrases.Fill(isLate ? template + "_late" : template, values));
    }

    // Story seeds.

    /// <summary>A tension of the world, as a sentence.</summary>
    public string TellSeed(Fact seed)
    {
        Dictionary<string, string> values = Facts.PartiesOf(seed).ToDictionary(p => p.Text("role"), Display);
        string type = seed.Text("type");
        return Capitalize(Phrases.Fill(type == "seed.lost_relic" && !values.ContainsKey("site") ? type + ".wilds" : type, values));
    }

    private static bool IsKey(JsonProperty detail) => detail.Name.EndsWith("_key", StringComparison.Ordinal);

    /// <summary>Some events are told in other words, by how they came about or by how much is known.</summary>
    private string TemplateOf(Fact e) => TemplateOf(e, [.. e.Json("params_json").EnumerateObject()], [.. Facts.ParticipantsOf(e).Select(p => p.Text("role"))]);

    private static string TemplateOf(Fact e, JsonProperty[] details, HashSet<string> roles)
    {
        string type = e.Text("type");
        foreach (string choice in (ReadOnlySpan<string>)["variant", "how_key"])
        {
            if (Array.Find(details, d => d.Name == choice) is { Value.ValueKind: JsonValueKind.String } detail)
            {
                string value = detail.Value.GetString()!;
                return type + "." + (choice == "how_key" ? Site.WithoutPrefix(value) : value);
            }
        }
        if (type == "event.figure_born" && !roles.Contains("parent2"))
        {
            return type + (roles.Contains("parent") ? ".one_parent" : ".no_parent");
        }
        if (type == "event.embezzlement_discovered" && Array.Exists(details, d => d.Name == "amount" && d.Value.GetInt64() == 0))
        {
            return type + ".in_time";
        }
        return type;
    }

    public static string Capitalize(string text)
    {
        int first = LinkedText.StartOf(text);
        return first >= text.Length ? text : text[..first] + char.ToUpperInvariant(text[first]) + text[(first + 1)..];
    }

    private string Display(Fact party) => Display(party.Text("kind"), party.Number("ref_id"));

    private string? FormOfEntity(Fact entity) => entity.Text("type") switch
    {
        "entity.religion" => "faithform",
        "entity.deity" => null,
        "entity.band" => "bandform." + Site.WithoutPrefix(entity.Text("race_key")),
        "entity.canon" => "canonform",
        "entity.guild" => "guildform",
        "entity.school" => "schoolform." + Site.WithoutPrefix(entity.Text("race_key")),
        _ => _definitions.FindRace(entity.Text("race_key"))?.CivForm ?? "civform.kingdom",
    };

    private string Sentence(string key, params (string Name, Word Value)[] values) => Capitalize(Phrases.Fill(key, values));
}
