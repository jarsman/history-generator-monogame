namespace HistoryGen.Core.Legends;

/// <summary>A person to meet first, for who does not know a single name yet.</summary>
/// <param name="Title">The title of their story.</param>
/// <param name="Turn">What happened at the turning point of it, in one sentence.</param>
/// <param name="Target">The story.</param>
public sealed record Invitation(string Name, string Title, string Turn, LegendRef Target);

/// <summary>The ways into the legends for who does not know where to look.</summary>
public sealed partial class LegendPages
{
    /// <summary>How many of a chapter a search over all of them shows. The rest are in the list of the chapter.</summary>
    private const int MostFoundOfChapter = 5;

    /// <summary>The hero of the best tale, or null in a world without one.</summary>
    public Invitation? FindFirstStory() => _tales.Value is [var tale, ..]
        ? new(_plain.Display("figure", tale.Hero), _plain.TitleOf(tale), _plain.Tell(tale.Scenes[tale.Turn]), new LegendRef("tale", tale.Hero))
        : null;

    /// <summary>
    /// Seeks what the page of any tale needs, so that whoever opens the first one does not wait: the voices of a
    /// novel look the same in every tale, so the novels have to be known.
    /// </summary>
    public void PrepareStories() => _plain.FindNovels();

    private static string[] WordsOf(string search) => search.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

    private static bool HasAll(string text, string[] words) => words.All(w => text.Contains(w, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// What has all these words, from every chapter. Those that have them in their names come first.
    /// The stories and the events take a while to write in a long history. Until a reader has opened them, only the way to search there is shown.
    /// </summary>
    private LegendPage Find(string search, string[] words)
    {
        var page = new Page(Phrases, null);
        page.Lines.Add(new LegendLine(LineKind.Title, new LinkedText(Phrases.Fill("legends.found", ("search", search.Trim())), [])));
        var found = new List<(Chapter Chapter, Entry[] Entries, int Named)>();
        var unwritten = new List<Chapter>();
        foreach (Chapter chapter in Enum.GetValues<Chapter>().Where(c => c != Chapter.World))
        {
            if (chapter is Chapter.Tales or Chapter.Timeline && !_entries.ContainsKey(chapter))
            {
                unwritten.Add(chapter);
                continue;
            }
            ILookup<bool, Entry> hits = EntriesOf(chapter).Where(e => HasAll(e.Line.Text.Text, words)).ToLookup(e => HasAll(NameIn(e.Line), words));
            if (hits.Count > 0)
            {
                found.Add((chapter, [.. hits[true], .. hits[false]], hits[true].Count()));
            }
        }
        if (found.Count == 0)
        {
            page.Add(LineKind.Body, Phrases["legends.nothing_found"]);
        }
        foreach ((Chapter chapter, Entry[] entries, _) in found.OrderBy(f => f.Named == 0))
        {
            page.Add(LineKind.Heading, Phrases.Fill("legends.counted", ("chapter", NameOf(chapter)), ("count", entries.Length)));
            page.Lines.AddRange(entries.Take(MostFoundOfChapter).Select(e => e.Line with { Level = 0 }));
            if (entries.Length > MostFoundOfChapter)
            {
                page.Add(LineKind.Row, Phrases.Fill("legends.show_all", ("count", entries.Length)), new LegendRef(chapter));
            }
        }
        if (unwritten.Count > 0)
        {
            page.Add(LineKind.Heading, Phrases["legends.search_further"]);
            foreach (Chapter chapter in unwritten)
            {
                page.Add(LineKind.Row, $"{NameOf(chapter)}\n{Phrases[$"legends.{chapter.ToString().ToLowerInvariant()}_hint"]}", new LegendRef(chapter));
            }
        }
        return page.Finish();
    }

    /// <summary>The first line of a row. An event has no name.</summary>
    private static string NameIn(LegendLine line) => line.Kind == LineKind.Row ? line.Text.Text.Split('\n')[0] : "";
}
