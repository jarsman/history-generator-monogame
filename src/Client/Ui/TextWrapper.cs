namespace Client.Ui;

/// <summary>Breaks text into lines that fit a width.</summary>
public static class TextWrapper
{
    // These may not begin a line in Chinese; the last ones may not end one.
    private const string NotFirst = "，。、；：？！）》」』”’·…,.;:?!)%";
    private const string NotLast = "（《「『“‘(";

    /// <summary>
    /// Breaks at spaces, and between Chinese characters, which have none between words.
    /// A word that is too long for a line of its own is cut.
    /// </summary>
    /// <param name="measure">How wide a piece of text is.</param>
    public static IEnumerable<string> Wrap(string text, float width, Func<string, float> measure)
    {
        foreach (string paragraph in text.Split('\n'))
        {
            string line = "";
            foreach (string piece in PiecesOf(paragraph))
            {
                if (line == "" || measure((line + piece).TrimEnd()) <= width)
                {
                    line += piece;
                }
                else
                {
                    yield return line.TrimEnd();
                    line = piece.TrimStart();
                }
                while (line.Length > 1 && measure(line.TrimEnd()) > width)
                {
                    int fits = line.Length - 1;
                    while (fits > 1 && measure(line[..fits]) > width)
                    {
                        fits--;
                    }
                    yield return line[..fits];
                    line = line[fits..];
                }
            }
            yield return line.TrimEnd();
        }
    }

    /// <summary>The parts of a text that must stay together, each with the spaces after it.</summary>
    private static IEnumerable<string> PiecesOf(string text)
    {
        int start = 0;
        for (int i = 1; i < text.Length; i++)
        {
            if (CanBreakBetween(text[i - 1], text[i]))
            {
                yield return text[start..i];
                start = i;
            }
        }
        if (text.Length > 0)
        {
            yield return text[start..];
        }
    }

    private static bool CanBreakBetween(char before, char after)
    {
        if (after == ' ' || NotFirst.Contains(after) || NotLast.Contains(before))
        {
            return false;
        }
        return before == ' ' || IsChinese(before) || IsChinese(after);
    }

    private static bool IsChinese(char c) => c is >= '\u2E80' and <= '\u9FFF' or >= '\uFF00' and <= '\uFF60';
}
