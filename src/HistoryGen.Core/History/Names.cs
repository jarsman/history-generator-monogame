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
public sealed record Name(string Language, string First, string Second)
{
    /// <summary>As stored in every name_slots column but that of regions.</summary>
    public string ToJson()
    {
        var output = new StringBuilder("{\"lang\":");
        CanonicalJson.AppendString(output, Language);
        output.Append(",\"slots\":");
        CanonicalJson.AppendRow(output, [First, Second]);
        return output.Append('}').ToString();
    }

    /// <summary>Reads any name_slots column. The language is empty for a region, which has only a translated name.</summary>
    public static Name Parse(string json)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        JsonElement root = document.RootElement;
        bool hasLanguage = root.ValueKind == JsonValueKind.Object;
        JsonElement slots = hasLanguage ? root.GetProperty("slots") : root;
        return new Name(hasLanguage ? root.GetProperty("lang").GetString()! : "", slots[0].GetString()!, slots[1].GetString()!);
    }
}

/// <summary>Makes the languages of a world, and names that are not taken yet.</summary>
public sealed class Names
{
    private readonly HistoryDefinitions _definitions;
    private readonly Dictionary<string, Race> _raceByLanguage;
    private readonly Dictionary<string, HashSet<(string, string)>> _taken = [];
    private readonly Dictionary<string, Dictionary<string, string>> _words = [];

    public Names(long worldSeed, HistoryDefinitions definitions)
    {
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
    public Name Pick(string kind, Pcg32 rng, string pool, Language language)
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
        return new Name(language.Key, first, second);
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
