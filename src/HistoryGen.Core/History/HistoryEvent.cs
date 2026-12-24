using HistoryGen.Core.Schema;

namespace HistoryGen.Core.History;

public enum DatePrecision { Exact, Decade, Century, Millennium }

/// <summary>The numbers are stored in the database. The origins came first, but were added last.</summary>
public enum Era { Backstory, Chronicle, Origins }

/// <summary>
/// One thing that happened. Its type is a text key: the sentence is made later,
/// in the player's language, from the subjects and the details.
/// </summary>
public sealed class HistoryEvent
{
    /// <summary>The order in which events were made, which breaks ties between events of one month.</summary>
    public required int Order { get; init; }

    public required string Type { get; init; }

    public Era Era { get; init; }

    /// <summary>0 is now, and -250 is 250 years ago.</summary>
    public required int Year { get; init; }

    /// <summary>1 to 12, or 0 if the date is not known that well.</summary>
    public int Month { get; internal set; }

    public DatePrecision Precision => PrecisionOf(Year);

    public required (string Role, Subject Subject)[] Participants { get; init; }

    public required (string Key, DbValue Value)[] Details { get; init; }

    /// <summary>0 to 100.</summary>
    public required int Importance { get; init; }

    public Site? Site { get; init; }

    /// <summary>The place on the map: the site, or for a war the capital it is about.</summary>
    public (int X, int Y)? Cell { get; init; }

    public EventCollection? Collection { get; init; }

    public List<HistoryEvent> Causes { get; } = [];

    /// <summary>
    /// The last 60 years are known exactly, 300 years to the decade, older
    /// times to the century, and the origins to the millennium. The limits keep rounded dates in order.
    /// </summary>
    public static DatePrecision PrecisionOf(int year) => year switch
    {
        >= -60 => DatePrecision.Exact,
        >= -300 => DatePrecision.Decade,
        >= -10_000 => DatePrecision.Century,
        _ => DatePrecision.Millennium,
    };
}
