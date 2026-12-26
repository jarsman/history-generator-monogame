namespace HistoryGen.Core.Cities;

/// <summary>What stands or lies in a city that a traveller would ask about.</summary>
public enum LandmarkKind
{
    Market,
    Castle,
    Temple,
    Hall,
    Guild,
    University,
    Shrine,
    Harbour,
    PlagueField,
    Battlefield,

    /// <summary>Where dwarves dig.</summary>
    Mine,
}

/// <summary>How a place is built, which its people decide.</summary>
public enum PlanStyle
{
    /// <summary>Streets and houses.</summary>
    Town,

    /// <summary>Halls and galleries inside a mountain.</summary>
    Hall,

    /// <summary>Homes in great trees.</summary>
    Grove,

    /// <summary>Tents around fires.</summary>
    Camp,
}

public enum MarkKind
{
    /// <summary>The crown of a great tree.</summary>
    Canopy,
    Trunk,
    Fire,
    Ore,
}

/// <summary>Something round.</summary>
public sealed record Mark(MarkKind Kind, Spot Place, int Radius);

/// <param name="Shapes">Its buildings. Those that touch are one building.</param>
/// <param name="Event">The event it comes from, or 0.</param>
/// <param name="Entity">The guild, or 0.</param>
public sealed record Landmark(LandmarkKind Kind, Spot Place, IReadOnlyList<Spot[]> Shapes, int Event = 0, int Entity = 0);

/// <summary>Where most people of one trade live, or most people of one race that is not that of the city.</summary>
/// <param name="Key">An occupation or a race.</param>
public sealed record Quarter(string Key, int People, Spot Place, int Wards);

/// <param name="Era">In which part of the city's life its ward was first built, an index in <see cref="CityPlan.Eras"/>.</param>
/// <param name="IsEmpty">Whether nobody lives there any more.</param>
public sealed record House(Spot[] Shape, int Era, bool IsEmpty);

/// <param name="Year">When it was built.</param>
/// <param name="IsOutgrown">Whether the city has a newer wall further out.</param>
public sealed record Wall(int Year, int Event, bool IsOutgrown, IReadOnlyList<(Spot From, Spot To)> Sides, IReadOnlyList<Spot> Towers, IReadOnlyList<(Spot Place, Spot Way)> Gates);

/// <param name="Site">Where it goes to.</param>
/// <param name="Bridges">The places where it crosses the river, with its direction there.</param>
public sealed record Road(int Site, Spot[] Line, IReadOnlyList<(Spot Place, Spot Way)> Bridges);

/// <param name="Tint">0 to 3, for the crop.</param>
public sealed record Field(Spot[] Shape, int Tint);

/// <summary>
/// The plan of a city as its history made it. It is worked out from a finished world and changes nothing in it.
/// All lengths are in tenths of a metre.
/// </summary>
public sealed class CityPlan
{
    /// <summary>The houses of each era, the oldest darkest.</summary>
    private static readonly string[] EraColors = ["#7d2f2b", "#b5533c", "#d98a55", "#ebb98a", "#f3dcc0"];

    public PlanStyle Style { get; init; }

    public required CityStory Story { get; init; }

    /// <summary>From the middle to each side of the plan.</summary>
    public required int Half { get; init; }

    /// <summary>The year in which each part of the city's life began, the first of them 0 or earlier.</summary>
    public required IReadOnlyList<int> Eras { get; init; }

    public required string BiomeKey { get; init; }

    /// <summary>The land outside of a mountain, if the place lies inside one.</summary>
    public IReadOnlyList<Spot[]> Open { get; init; } = [];

    /// <summary>Crowns come before the trunks under them.</summary>
    public IReadOnlyList<Mark> Marks { get; init; } = [];

    /// <summary>Tunnels of a mine, or bridges between trees.</summary>
    public IReadOnlyList<(Spot From, Spot To)> Paths { get; init; } = [];

    /// <summary>The ground of each ward, with its streets. In a mountain, the floors of its rooms.</summary>
    public required IReadOnlyList<Spot[]> Wards { get; init; }

    public required IReadOnlyList<House> Houses { get; init; }

    public required IReadOnlyList<Landmark> Landmarks { get; init; }

    public required IReadOnlyList<Quarter> Quarters { get; init; }

    /// <summary>The oldest first.</summary>
    public required IReadOnlyList<Wall> Walls { get; init; }

    public required IReadOnlyList<Road> Roads { get; init; }

    public required IReadOnlyList<Field> Fields { get; init; }

    public required IReadOnlyList<Spot> Trees { get; init; }

    /// <summary>The sea or a lake, in pieces.</summary>
    public required IReadOnlyList<Spot[]> Water { get; init; }

    public required IReadOnlyList<(Spot From, Spot To)> Shore { get; init; }

    public required IReadOnlyList<(Spot From, Spot To)> River { get; init; }

    public required int RiverWidth { get; init; }

    public required IReadOnlyList<Spot[]> Piers { get; init; }

    /// <summary>The colour of a wall: stone, wood or thorns.</summary>
    public string ColorOf(Wall wall) => (Style, wall.IsOutgrown) switch
    {
        (PlanStyle.Grove, true) => "#8a9a78",
        (PlanStyle.Grove, false) => "#2f4a2c",
        (PlanStyle.Camp, true) => "#a08c74",
        (PlanStyle.Camp, false) => "#5a3d28",
        (_, true) => "#77727a",
        _ => "#2b2a33",
    };

    /// <summary>The colour of the houses of an era, as in "#7d2f2b".</summary>
    public string ColorOf(int era) => Eras.Count switch
    {
        1 => EraColors[1],
        2 => EraColors[era * 2 + 1],
        3 => EraColors[era + 1],
        _ => EraColors[era],
    };
}
