namespace HistoryGen.Core.Legends;

/// <summary>The desk of a writer: stories by what they are about, and the outline of a story of their own.</summary>
public sealed partial class LegendPages
{
    /// <summary>The page where the draft lies.</summary>
    public static readonly LegendRef Desk = new("desk", 0);

    /// <summary>The desk after the tales were looked for, which takes a while in a long history.</summary>
    public static readonly LegendRef Themed = new("themes", 0);

    /// <summary>A link to the stories about one theme. The id is that of the filter in the list of tales.</summary>
    public const string ThemeKind = "theme";

    /// <summary>So many of those who are in the moments but were not kept are named.</summary>
    private const int MostOthers = 12;

    /// <summary>What the writer has taken so far.</summary>
    public StoryDraft Draft { get; init; } = new();

    /// <summary>The themes that the stories of this world have, those with the most first.</summary>
    private IEnumerable<(LegendFilter Filter, int Count)> Themes => EntriesOf(Chapter.Tales).Select(e => e.Theme).OfType<NovelTheme>().CountBy(t => t)
        .OrderByDescending(t => t.Value).ThenBy(t => t.Key).Select(t => (new LegendFilter(FilterKind.Theme, (int)t.Key), t.Value));

    /// <summary>Looks for the tales, and shows the desk with their themes.</summary>
    private LegendPage FindThemes()
    {
        EntriesOf(Chapter.Tales);
        return TellDesk();
    }

    private LegendPage TellDesk()
    {
        var page = new Page(Phrases, null);
        page.Add(LineKind.Title, Phrases["desk.title"]);
        Fact[] moments = [.. Facts["event"].Where(e => Draft.Moments.Contains(e.Number("event_id")))];
        page.Add(LineKind.Body, moments.Length == 0 && Draft.Kept.Count == 0 ? Phrases["desk.empty"]
            : Phrases.Fill("desk.counted", ("moments", moments.Length), ("kept", Draft.Kept.Count)));

        page.Add(LineKind.Heading, Phrases["desk.themes"]);
        // To look for the tales of a long history takes a while, so the writer has to ask for them.
        page.Add(LineKind.Body, _entries.ContainsKey(Chapter.Tales) || Facts.EndYear <= MostYearsToSearch
            ? Phrases.Join(Themes.Select(t => LinkedText.Mark(Phrases.Fill("legends.counted", ("chapter", NameOf(t.Filter)), ("count", t.Count)), new LegendRef(ThemeKind, t.Filter.Id))))
            : LinkedText.Mark(Phrases["desk.find_tales"], Themed));

        if (moments.Length > 0)
        {
            page.Add(LineKind.Heading, Phrases["desk.outline"]);
            int from = page.Lines.Count;
            page.Lines.AddRange(moments.Select(e => LineOf(e)));
            AddRoute(page, from, Phrases["desk.title"]);
        }
        if (Draft.Kept.Count > 0)
        {
            page.Add(LineKind.Heading, Phrases["desk.kept"]);
            foreach ((LegendRef kept, LegendCard card) in Draft.Kept.Select(k => (k, Introduce(k)!)))
            {
                page.Add(LineKind.Row, $"{card.Name}\n{card.About}", kept);
            }
        }
        int[] people = [.. moments.SelectMany(Facts.ParticipantsOf).Where(p => p.Text("kind") == "figure").Select(p => p.Number("ref_id")).CountBy(p => p).OrderByDescending(p => p.Value).Select(p => p.Key)];
        int[] others = [.. people.Where(p => !Draft.Has(new LegendRef("figure", p))).Take(MostOthers)];
        if (others.Length > 0)
        {
            page.Add(LineKind.Heading, Phrases["desk.others"]);
            page.Add(LineKind.Body, Phrases.Join(others.Select(p => _book.Display("figure", p))));
        }
        HashSet<int> cast = [.. people, .. Draft.Kept.Where(k => k.Kind == "figure").Select(k => k.Id)];
        if (_tales.IsValueCreated)
        {
            page.AddItems("tale.open", _tales.Value.Where(t => cast.Contains(t.Hero)).SelectMany(_book.OpenEndsOf).Distinct());
        }
        return page.Finish();
    }

    /// <summary>The outline as plain text, with the note at its end.</summary>
    /// <param name="world">Names the world, so that it can be found again.</param>
    public string WriteDraft(string world)
    {
        LegendPage desk = TellDesk();
        string text = (desk with { Lines = WithoutThemes(desk.Lines) }).Write();
        string note = Draft.Note.Trim() is { Length: > 0 } written ? $"\n{Phrases["desk.note"]}\n{written}\n" : "";
        return $"{text}{note}\n{world}\n";
    }

    /// <summary>The way to other stories is of no use outside the viewer.</summary>
    private LegendLine[] WithoutThemes(IReadOnlyList<LegendLine> lines)
    {
        int heading = lines.TakeWhile(l => l.Text.Text != Phrases["desk.themes"]).Count();
        return [.. lines.Take(heading), .. lines.Skip(heading + 2)];
    }
}
