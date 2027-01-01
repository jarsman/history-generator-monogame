namespace HistoryGen.Core.Legends;

/// <summary>A great event, to tell while the years go by.</summary>
/// <param name="Cell">Where on the map it was, if anybody knows.</param>
public sealed record LegendNews(int Year, LegendLine Line, (int X, int Y)? Cell);

/// <summary>The great events of the chronicle.</summary>
public sealed partial class LegendPages
{
    /// <summary>Events at least this important are told while the years go by, such as the beginning of a war or the fall of a realm.</summary>
    private const int Great = 70;

    private Fact[]? _greatEvents;

    /// <summary>The most important great event after one year and up to the end of another. Of several, the first. Null if there was none.</summary>
    public LegendNews? GreatestEvent(int after, int upTo)
    {
        _greatEvents ??= [.. Facts.ChronicleEvents.Where(e => e.Number("importance") >= Great)];
        return _greatEvents.Where(e => e.Number("year") > after && e.Number("year") <= upTo).MaxBy(e => e.Number("importance")) is { } e
            ? new LegendNews(e.Number("year"), LineOf(e), PlaceOf(e))
            : null;
    }
}
