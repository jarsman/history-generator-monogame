using System.Globalization;
using System.Text;

namespace HistoryGen.Core.Legends;

/// <summary>Something that has a page of its own in the legends.</summary>
/// <param name="Kind">entity, site, figure, artifact, dynasty, collection, species, forebear or event, as in the tables, or occupation, way, stage, age, chapter, tale, saga, oath or novel.</param>
public readonly record struct LegendRef(string Kind, int Id)
{
    private const string ChapterKind = "chapter";

    public LegendRef(Chapter chapter)
        : this(ChapterKind, (int)chapter)
    {
    }

    /// <summary>The list this points to, if it is not one thing.</summary>
    public Chapter? Chapter => Kind == ChapterKind ? (Chapter)Id : null;

    /// <summary>Whether the page of it tells a story from its beginning to its end.</summary>
    public bool IsStory => Kind is "tale" or "saga" or "oath" or "novel";
}

/// <summary>A name in a text, from its first character.</summary>
public readonly record struct NameLink(int Start, int Length, LegendRef Target)
{
    public int End => Start + Length;
}

/// <summary>A text, and what the names in it stand for.</summary>
public sealed record LinkedText(string Text, IReadOnlyList<NameLink> Links)
{
    // A marked name is Open "figure:12" Middle "Stonecrown" Close. No text or font uses these characters.
    private const char Open = '\uE000';
    private const char Middle = '\uE001';
    private const char Close = '\uE002';

    /// <param name="marked">A text from a <see cref="LegendBook"/> that marks names. Names never lie in one another.</param>
    /// <param name="self">The names of this are not made links, as its page is where the text stands.</param>
    public static LinkedText Parse(string marked, LegendRef? self = null)
    {
        var text = new StringBuilder(marked.Length);
        var links = new List<NameLink>();
        int done = 0;
        while (marked.IndexOf(Open, done) is >= 0 and var open)
        {
            int middle = marked.IndexOf(Middle, open);
            int close = marked.IndexOf(Close, middle);
            int colon = marked.IndexOf(':', open);
            var target = new LegendRef(marked[(open + 1)..colon], int.Parse(marked.AsSpan(colon + 1, middle - colon - 1), CultureInfo.InvariantCulture));
            text.Append(marked, done, open - done);
            if (target != self)
            {
                links.Add(new NameLink(text.Length, close - middle - 1, target));
            }
            text.Append(marked, middle + 1, close - middle - 1);
            done = close + 1;
        }
        return new LinkedText(text.Append(marked, done, marked.Length - done).ToString(), links);
    }

    internal static string Mark(string name, LegendRef target) =>
        string.Create(CultureInfo.InvariantCulture, $"{Open}{target.Kind}:{target.Id}{Middle}{name}{Close}");

    /// <summary>Where the first character to read is.</summary>
    internal static int StartOf(string marked) => marked.StartsWith(Open) ? marked.IndexOf(Middle) + 1 : 0;
}
