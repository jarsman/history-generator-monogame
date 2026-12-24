namespace HistoryGen.Core.Legends;

/// <summary>The parts of a world's time, from the first pair of creatures until today.</summary>
public enum AgeKey
{
    /// <summary>From the first pair until the first of the peoples arose.</summary>
    FirstPair,

    /// <summary>All peoples arose and spread. Nothing they did is remembered.</summary>
    Peoples,

    /// <summary>From the deed of the first hero until the first realms.</summary>
    Heroes,

    /// <summary>From the first thing that is remembered until the chronicle begins: the backstory.</summary>
    Realms,

    /// <summary>From year 1 until today. It grows as a game goes on.</summary>
    Chronicles,
}

/// <summary>
/// One age of a world. An age starts where the one before it ends, so their years add up to
/// all the time since the first pair.
/// </summary>
/// <param name="Start">The year it starts after: 0 for an age that begins with year 1.</param>
/// <param name="End">The last year in it.</param>
public sealed record Age(AgeKey Key, int Start, int End)
{
    public int Years => End - Start;
}
