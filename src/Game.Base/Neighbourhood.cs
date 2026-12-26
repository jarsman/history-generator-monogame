using HistoryGen.Core.Legends;

namespace Game.Base;

/// <summary>What speaks for a place to settle.</summary>
public enum SpotKind
{
    /// <summary>Good soil, with water.</summary>
    Fertile,

    /// <summary>Ore, stone or salt in the ground.</summary>
    Rich,

    /// <summary>Between two realms that cannot stand each other.</summary>
    Border,

    /// <summary>A ruin next door.</summary>
    Ruin,

    /// <summary>The player found it on the map.</summary>
    Picked,
}

public sealed record Spot(int X, int Y, SpotKind Kind);

/// <summary>How far away something is, and where.</summary>
/// <param name="Cells">The distance in cells.</param>
/// <param name="Direction">0 is north, then clockwise to 7, north-west.</param>
public readonly record struct Way(int Cells, int Direction);

/// <summary>The realm that a neighbour likes least.</summary>
/// <param name="Standing">-100 to -1.</param>
/// <param name="Reason">The last thing that one of them did to the other, if the world knows of any.</param>
public sealed record Grudge(int Realm, int Standing, Fact? Reason);

/// <param name="Site">Its nearest site.</param>
/// <param name="Livelihood">How most of its people live, as a key.</param>
/// <param name="Gods">Whom it prays to, by entity id.</param>
public sealed record Neighbour(
    int Realm, int Site, Way Way, int People, int? Ruler, string? Livelihood, int? Faith, IReadOnlyList<int> Gods, Grudge? Grudge);

/// <param name="Fall">What left it in ruins.</param>
/// <param name="Relics">What still lies there, by artifact id.</param>
public sealed record RuinNearby(int Site, Way Way, Fact Fall, IReadOnlyList<int> Relics);

public sealed record BeastNearby(int Figure, int Lair, Way Way);

/// <param name="Resources">What lies in the ground nearby, by key, the most first.</param>
/// <param name="Owner">The realm that calls the place its own.</param>
/// <param name="Rumours">Open story seeds about the neighbours or a site nearby.</param>
public sealed record Neighbourhood(
    int Region, int? Owner, IReadOnlyList<(string Key, int Units)> Resources, IReadOnlyList<Neighbour> Neighbours,
    RuinNearby? Ruin, BeastNearby? Beast, IReadOnlyList<Fact> Rumours);

public enum ChangeKind
{
    /// <summary>The land of the base belongs to another realm now, or to none.</summary>
    Land,
    Ruler,
    People,
    Standing,

    /// <summary>The realm is no more.</summary>
    Fall,
}

/// <summary>Something that is no longer as it was, about one neighbour. What From and To mean depends on the kind.</summary>
/// <param name="Other">For a standing, the realm it is about.</param>
public sealed record Change(ChangeKind Kind, int? Realm, int? From, int? To, int? Other = null);

/// <summary>What the years brought.</summary>
/// <param name="Events">What happened to the neighbours or nearby, in the order of time.</param>
public sealed record News(int FromYear, int ToYear, IReadOnlyList<Change> Changes, IReadOnlyList<Fact> Events);
