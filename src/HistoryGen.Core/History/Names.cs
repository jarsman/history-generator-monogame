using System.Text;
using System.Text.Json;
using HistoryGen.Core.Definitions;
using HistoryGen.Core.Random;
using HistoryGen.Core.Schema;

namespace HistoryGen.Core.History;

/// <summary>
/// A name is two meanings and a language. It can be shown translated
/// ("Stonecrown"), or in the words of that language ("Durak-Azun").
/// </summary>
/// <param name="Word">The natural name ("Edmund"), the same for every reader. Null for what keeps a name with a meaning, such as a sword.</param>
public sealed record Name(string Language, string First, string Second, string? Word = null)
{
    /// <summary>As stored in every name_slots column but that of regions.</summary>
    public string ToJson()
    {
        var output = new StringBuilder("{\"lang\":");
        CanonicalJson.AppendString(output, Language);
        output.Append(",\"slots\":");
        CanonicalJson.AppendRow(output, [First, Second]);
        if (Word is not null)
        {
            output.Append(",\"word\":");
            CanonicalJson.AppendString(output, Word);
        }
        return output.Append('}').ToString();
    }

    /// <summary>Reads any name_slots column. The language is empty for a region, which has only a translated name.</summary>
    public static Name Parse(string json)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        JsonElement root = document.RootElement;
        bool hasLanguage = root.ValueKind == JsonValueKind.Object;
        JsonElement slots = hasLanguage ? root.GetProperty("slots") : root;
        string? word = hasLanguage
            ? root.TryGetProperty("word", out JsonElement natural) ? natural.GetString() : null
            : slots.GetArrayLength() > 2 ? slots[2].GetString() : null;
        return new Name(hasLanguage ? root.GetProperty("lang").GetString()! : "", slots[0].GetString()!, slots[1].GetString()!, word);
    }
}

/// <summary>Makes the languages of a world, and names that are not taken yet.</summary>
public sealed class Names
{
    private readonly HistoryDefinitions _definitions;
    private readonly Dictionary<string, Race> _raceByLanguage;
    private readonly Dictionary<string, HashSet<(string, string)>> _taken = [];
    private readonly Dictionary<string, Dictionary<string, string>> _words = [];
    private readonly HashSet<string> _takenWords = [];
    private readonly long _worldSeed;

    public Names(long worldSeed, HistoryDefinitions definitions)
    {
        _worldSeed = worldSeed;
        _definitions = definitions;
        _raceByLanguage = definitions.Races.ToDictionary(r => r.Language.Key);
        foreach (Language language in definitions.Races.Select(r => r.Language).Append(definitions.CreatureLanguage))
        {
            _words[language.Key] = MakeWords(worldSeed, language, definitions.NameSlots);
        }
    }

    /// <summary>The word for every meaning in every language, sorted.</summary>
    public IEnumerable<(string Language, string Slot, string Word)> Words =>
        from language in _words.OrderBy(l => l.Key, StringComparer.Ordinal)
        from word in language.Value.OrderBy(w => w.Key, StringComparer.Ordinal)
        select (language.Key, word.Key, word.Value);

    /// <param name="kind">What gets the name. Two things of one kind do not share a name while there are others left.</param>
    /// <param name="pool">Where the meanings come from: place, person, house, beast, faith, artifact or war.</param>
    /// <param name="style">Which natural names to choose from, such as male or place. Null to go by the meaning alone.</param>
    public Name Pick(string kind, Pcg32 rng, string pool, Language language, string? style = null)
    {
        if (!_taken.TryGetValue(kind, out HashSet<(string, string)>? taken))
        {
            _taken[kind] = taken = [];
        }
        NamePool from = _raceByLanguage.GetValueOrDefault(language.Key)?.NamePools?.GetValueOrDefault(pool)
            ?? _definitions.NamePools[pool];
        string first = "";
        string second = "";
        for (int attempt = 0; attempt < 40; attempt++)
        {
            first = rng.Pick(from.First);
            second = rng.Pick(from.Second);
            for (int retry = 0; retry < 8 && second == first; retry++)
            {
                second = rng.Pick(from.Second);
            }
            if (taken.Add((first, second)))
            {
                break;
            }
        }
        var name = new Name(language.Key, first, second);
        return style is null ? name : WithWord(name, kind, style);
    }

    /// <summary>The same name with a natural one.</summary>
    internal Name WithWord(Name name, string kind, string style) =>
        name with { Word = PickWord($"word:{kind}:{name.First}:{name.Second}", name.Language, style) };

    /// <summary>A natural name that nothing else in the world has.</summary>
    /// <param name="stream">Its own random stream, so that the names never change what happens.</param>
    private string? PickWord(string stream, string language, string style)
    {
        if (_definitions.NaturalNames.GetValueOrDefault(language)?.GetValueOrDefault(style) is not { } names)
        {
            return null;
        }
        Pcg32 rng = SeedStreams.Stream(_worldSeed, stream);
        string word = "";
        for (int attempt = 0; attempt < 60; attempt++)
        {
            word = names.Make(rng);
            if (_takenWords.Add(word))
            {
                return word;
            }
        }
        // All are taken: as in life, someone is named after another.
        return word;
    }

    private static Dictionary<string, string> MakeWords(long worldSeed, Language language, IReadOnlyList<string> slots)
    {
        Pcg32 rng = SeedStreams.Stream(worldSeed, "lang:" + language.Key);
        var words = new Dictionary<string, string>();
        var used = new HashSet<string>();
        foreach (string slot in slots)
        {
            string word = "";
            for (int attempt = 0; attempt < 30; attempt++)
            {
                word = MakeWord(rng, language);
                if (word.Length >= 3 && !used.Contains(word))
                {
                    break;
                }
            }
            if (used.Contains(word))
            {
                word += used.Count; // almost never needed
            }
            used.Add(word);
            words[slot] = word;
        }
        return words;
    }

    private static string MakeWord(Pcg32 rng, Language language)
    {
        var word = new StringBuilder();
        int syllables = rng.Range(language.Syllables);
        for (int k = 0; k < syllables; k++)
        {
            word.Append(rng.Pick(language.Onsets)).Append(rng.Pick(language.Nuclei));
            // Mostly the last syllable has a coda, so that words can be pronounced.
            if (k == syllables - 1 || rng.ChancePermille(250))
            {
                word.Append(rng.Pick(language.Codas));
            }
        }
        return word.ToString();
    }
}
