namespace HistoryGen.Core.Legends;

/// <summary>Who or what a name stands for, in short, for a reader who does not want to leave the page.</summary>
/// <param name="Deed">The greatest event it took part in, or null if none is told of it.</param>
public sealed record LegendCard(string Name, string About, string? Deed);

/// <summary>One of the places on a route.</summary>
/// <param name="Number">Counts from 1.</param>
public readonly record struct LegendStop(int Number, int SiteId, int X, int Y);

/// <summary>Where a war, a life or a tale took place, in order. Each place counts once, when it comes first.</summary>
/// <param name="Text">Names the places.</param>
public sealed record LegendRoute(IReadOnlyList<LegendStop> Stops, LinkedText Text);

public sealed partial class LegendPages
{
    /// <summary>More places than this would only clutter a map. The later ones have no number.</summary>
    private const int MostStops = 12;

    /// <summary>The chapters whose rows say who somebody is. The contents page writes them anyway.</summary>
    private static readonly Chapter[] Introducing =
        [Chapter.Realms, Chapter.Places, Chapter.Houses, Chapter.Wars, Chapter.Relics, Chapter.Heaven, Chapter.Faiths, Chapter.Schools, Chapter.Occupations, Chapter.Monsters, Chapter.Origins];

    private Dictionary<LegendRef, string>? _rows;

    /// <summary>A few words about something with a name. Null for what has none, such as an event or a chapter.</summary>
    public LegendCard? Introduce(LegendRef target)
    {
        string? row = target.Kind == "figure" && Facts.Get("figure", target.Id) is { } figure && !Facts.IsBeast(figure)
            ? $"{_plain.Display("figure", target.Id)}\n{AboutPerson(figure)}"
            : RowOf(target);
        if (row?.Split('\n', 2) is not [var name, var about])
        {
            return null;
        }
        Fact? greatest = Facts.EventsOf(target.Kind, target.Id).MaxBy(e => e.Number("importance"));
        return new LegendCard(LegendBook.Capitalize(name), LegendBook.Capitalize(about), greatest is null ? null : _plain.Tell(greatest));
    }

    private string? RowOf(LegendRef target)
    {
        if (_rows is null)
        {
            _rows = [];
            foreach (LegendLine line in Introducing.SelectMany(EntriesOf).Select(e => e.Line))
            {
                _rows.TryAdd(line.Target!.Value, line.Text.Text);
            }
        }
        return _rows.GetValueOrDefault(target);
    }

    /// <summary>Numbers the places of the events on a page, from a line on. With only one place there is no route.</summary>
    /// <param name="name">Whose route it is.</param>
    private void AddRoute(Page page, int from, string name)
    {
        var stops = new List<LegendStop>();
        var lines = new List<(int Line, int Stop)>();
        for (int i = from; i < page.Lines.Count; i++)
        {
            if (page.Lines[i].Target is not { Kind: "event" } target || Facts.Get("event", target.Id).NumberOrNull("site_id") is not { } id)
            {
                continue;
            }
            int stop = stops.FindIndex(s => s.SiteId == id);
            if (stop < 0 && stops.Count < MostStops)
            {
                (int x, int y) = CellOf(Facts.Get("site", id));
                stops.Add(new LegendStop(stops.Count + 1, id, x, y));
                stop = stops.Count - 1;
            }
            if (stop >= 0)
            {
                lines.Add((i, stop + 1));
            }
        }
        if (stops.Count < 2)
        {
            return;
        }
        foreach ((int line, int stop) in lines)
        {
            page.Lines[line] = page.Lines[line] with { Stop = stop };
        }
        // The map of their own time. What came before the chronicle has none.
        int[] years = [.. lines.Select(l => Facts.Get("event", page.Lines[l.Line].Target!.Value.Id).Number("year"))];
        page.Year ??= years.FirstOrDefault(y => y >= 1, years[0]);
        // A number stays on one line with its place.
        string places = Phrases.Join(stops.Select(s =>
            $"{s.Number}\u00A0{LinkedText.Mark(_plain.NameOf(Facts.Get("site", s.SiteId).Text("name_slots")), new LegendRef("site", s.SiteId))}"));
        page.Route = new LegendRoute(stops, LinkedText.Parse(Phrases.Fill("legends.route", ("name", LegendBook.Capitalize(name)), ("places", places))));
    }
}
