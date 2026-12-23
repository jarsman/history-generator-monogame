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
    /// <summary>A short list as text, such as a name or the bounds of a region.</summary>
    public static string Row(params ReadOnlySpan<DbValue> values)
    {
        var output = new StringBuilder();
        AppendRow(output, values);
        return output.ToString();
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
            if (row[i].IsNull)
            {
                output.Append("null");
            }
            else if (row[i].Text is { } text)
            {
                AppendString(output, text);
            }
            else
            {
                output.Append(CultureInfo.InvariantCulture, $"{row[i].Number}");
            }
        }
        output.Append(']');
    }

    public static void AppendString(StringBuilder output, string text)
    {
        output.Append('"');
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
