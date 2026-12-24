namespace HistoryGen.Core.Legends;

/// <summary>
/// The story of a ruling house over generations: a burden that goes from one ruler to the next, and what
/// each of them did with it. Like a tale, it holds only events that did happen.
/// </summary>
/// <param name="House">The id of the dynasty.</param>
/// <param name="Enemy">The realm that the feud is with, if the burden is one.</param>
/// <param name="Shadow">Someone who never ruled in the story, but whose life ran through more than one reign of it. Many stories have none.</param>
/// <param name="Origin">How it began, long before the first reign that is told or just before it.</param>
public sealed record Saga(int House, Burden Burden, int? Enemy, IReadOnlyList<Fact> Origin, IReadOnlyList<Reign> Reigns, Shadow? Shadow, int Score);

/// <summary>A life beside the throne that ties the reigns together.</summary>
/// <param name="Rulers">Those of the story they had to do with, in the order of the reigns.</param>
/// <param name="Scenes">What mattered in it and is not told with a reign, in the order of reading.</param>
public sealed record Shadow(int Figure, IReadOnlyList<int> Rulers, IReadOnlyList<Fact> Scenes);

/// <param name="Scenes">What mattered in it, in the order of reading. May be empty.</param>
/// <param name="End">Null if it goes on.</param>
public sealed record Reign(int Ruler, int Start, int? End, BurdenPart Part, IReadOnlyList<Fact> Scenes);

/// <summary>What goes from one ruler of a house to the next.</summary>
public enum Burden
{
    /// <summary>An old curse on the house.</summary>
    Curse,

    /// <summary>The house turns against itself.</summary>
    Blood,

    /// <summary>War with the same realm, again and again.</summary>
    Feud,
}

/// <summary>What a ruler did with the burden of the house.</summary>
public enum BurdenPart
{
    /// <summary>Nothing came of it in this reign.</summary>
    Carried,
    Suffered,

    /// <summary>Tried to end it, and could not.</summary>
    Tried,
    Worsened,
    Began,
    Ended,

    /// <summary>Brought back what one before them had ended.</summary>
    Returned,

    /// <summary>Came after the one who ended it, while it was gone.</summary>
    Free,
}
