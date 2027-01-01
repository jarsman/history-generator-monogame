using System.Text;

namespace HistoryGen.Core.Legends;

/// <summary>The texts of one language, by key, from a locale/*.po file.</summary>
public sealed class Phrasebook
{
    private readonly Dictionary<string, string> _texts = [];

    private Phrasebook()
    {
    }

    /// <summary>The languages the texts exist in. Each is the name of a file in locale/.</summary>
    public static IReadOnlyList<string> Languages { get; } = ["en", "zh_Hans", "id"];

    public IReadOnlyCollection<string> Keys => _texts.Keys;

    /// <summary>The text of a key, or the key itself if there is none, so that a gap can be seen.</summary>
    public string this[string key] => _texts.GetValueOrDefault(key, key);

    /// <summary>Whether there is a text for a key. One that is left empty in the file still waits for a translation.</summary>
    public bool Has(string key) => _texts.ContainsKey(key);

    /// <param name="po">The contents of a gettext file. Plural forms are not used.</param>
    public static Phrasebook Parse(string po)
    {
        var book = new Phrasebook();
        var key = new StringBuilder();
        var text = new StringBuilder();
        StringBuilder? current = null;
        foreach (string raw in po.Split('\n'))
        {
            string line = raw.Trim();
            if (line.StartsWith("msgid ", StringComparison.Ordinal))
            {
                book.Add(key, text);
                current = key;
            }
            else if (line.StartsWith("msgstr ", StringComparison.Ordinal))
            {
                current = text;
            }
            else if (!line.StartsWith('"'))
            {
                continue; // a comment, or an empty line
            }
            if (current is null)
            {
                throw new FormatException($"A text comes before the first msgid: {line}");
            }
            AppendQuoted(current, line);
        }
        book.Add(key, text);
        return book;
    }

    /// <summary>The text of a key with each {name} replaced. A name without a value stays as it is.</summary>
    public string Fill(string key, IReadOnlyDictionary<string, string> values)
    {
        string text = this[key];
        var output = new StringBuilder();
        int done = 0;
        while (text.IndexOf('{', done) is >= 0 and var open && text.IndexOf('}', open) is >= 0 and var close)
        {
            output.Append(text, done, open - done);
            output.Append(values.GetValueOrDefault(text[(open + 1)..close]) ?? text[open..(close + 1)]);
            done = close + 1;
        }
        return output.Append(text, done, text.Length - done).ToString();
    }

    /// <inheritdoc cref="Fill(string, IReadOnlyDictionary{string, string})"/>
    public string Fill(string key, params (string Name, Word Value)[] values) =>
        Fill(key, values.ToDictionary(v => v.Name, v => v.Value.Text));

    /// <summary>A large number with its thousands apart: "392,969", or "392.969" in Indonesian.</summary>
    public string Number(int number) => number.ToString("#,0", new System.Globalization.NumberFormatInfo { NumberGroupSeparator = this["number.separator"] });

    /// <summary>A list in one line.</summary>
    public string Join(IEnumerable<string> items) => string.Join(this["ui.list_sep"], items);

    private static void AppendQuoted(StringBuilder output, string line)
    {
        int first = line.IndexOf('"');
        int last = line.LastIndexOf('"');
        if (last <= first)
        {
            throw new FormatException($"A text without quotes: {line}");
        }
        for (int i = first + 1; i < last; i++)
        {
            char c = line[i];
            if (c == '\\' && i + 1 < last)
            {
                i++;
                c = line[i] switch
                {
                    'n' => '\n',
                    't' => '\t',
                    var other => other,
                };
            }
            output.Append(c);
        }
    }

    private void Add(StringBuilder key, StringBuilder text)
    {
        if (key.Length > 0 && text.Length > 0 && !_texts.TryAdd(key.ToString(), text.ToString()))
        {
            throw new FormatException($"The key {key} is there twice.");
        }
        key.Clear();
        text.Clear();
    }
}

/// <summary>What fills a place in a text: words or a whole number.</summary>
public readonly record struct Word(string Text)
{
    public static implicit operator Word(string text) => new(text);

    public static implicit operator Word(int number) => new(number.ToString(System.Globalization.CultureInfo.InvariantCulture));
}
