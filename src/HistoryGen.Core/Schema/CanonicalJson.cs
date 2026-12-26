using System.Buffers;
using System.Globalization;
using System.Text;

namespace HistoryGen.Core.Schema;

/// <summary>
/// Writes a row the way the first version of the generator did (Godot's
/// JSON.stringify: no spaces, few escapes). The content hash is taken over this
/// text, so it must never change. System.Text.Json escapes more characters.
/// </summary>
public static class CanonicalJson
{
    private static readonly SearchValues<char> Escaped = SearchValues.Create("\\\"\b\f\n\r\t\v");

    /// <summary>A short list as text, such as a name or the bounds of a region.</summary>
    public static string Row(params ReadOnlySpan<DbValue> values)
    {
        var output = new StringBuilder();
        AppendRow(output, values);
        return output.ToString();
    }

    /// <summary>A flat object as text, such as the details of an event. The keys are sorted.</summary>
    public static string Object(IEnumerable<(string Key, DbValue Value)> members)
    {
        var output = new StringBuilder("{");
        foreach ((string key, DbValue value) in members.OrderBy(m => m.Key, StringComparer.Ordinal))
        {
            if (output.Length > 1)
            {
                output.Append(',');
            }
            AppendString(output, key);
            output.Append(':');
            AppendValue(output, value);
        }
        return output.Append('}').ToString();
    }

    public static string Object(IEnumerable<KeyValuePair<string, int>> members) =>
        Object(members.Select(m => (m.Key, (DbValue)m.Value)));

    /// <summary>A flat object whose values are JSON text already, for the few that hold a list. The keys must be sorted.</summary>
    public static string ObjectOfJson(params ReadOnlySpan<(string Key, string Json)> members)
    {
        var output = new StringBuilder("{");
        foreach ((string key, string json) in members)
        {
            if (output.Length > 1)
            {
                output.Append(',');
            }
            AppendString(output, key);
            output.Append(':').Append(json);
        }
        return output.Append('}').ToString();
    }

    public static void AppendRow(StringBuilder output, ReadOnlySpan<DbValue> row)
    {
        output.Append('[');
        for (int i = 0; i < row.Length; i++)
        {
            if (i > 0)
            {
                output.Append(',');
            }
            AppendValue(output, row[i]);
        }
        output.Append(']');
    }

    private static void AppendValue(StringBuilder output, DbValue value)
    {
        if (value.IsNull)
        {
            output.Append("null");
        }
        else if (value.Text is { } text)
        {
            AppendString(output, text);
        }
        else
        {
            Span<char> digits = stackalloc char[20];
            value.Number.TryFormat(digits, out int length, provider: CultureInfo.InvariantCulture);
            output.Append(digits[..length]);
        }
    }

    public static void AppendString(StringBuilder output, string text)
    {
        output.Append('"');
        if (text.AsSpan().IndexOfAny(Escaped) < 0)
        {
            output.Append(text).Append('"');
            return;
        }
        foreach (char c in text)
        {
            _ = c switch
            {
                '\\' => output.Append("\\\\"),
                '"' => output.Append("\\\""),
                '\b' => output.Append("\\b"),
                '\f' => output.Append("\\f"),
                '\n' => output.Append("\\n"),
                '\r' => output.Append("\\r"),
                '\t' => output.Append("\\t"),
                '\v' => output.Append("\\v"),
                _ => output.Append(c),
            };
        }
        output.Append('"');
    }
}
