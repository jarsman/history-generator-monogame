using HistoryGen.Core.Definitions;

namespace HistoryGen.Core.World;

public enum Water : byte { Land, Ocean, Lake }

/// <summary>What to make a world from. The same settings always give the same world.</summary>
/// <param name="Size">Width and height in cells: 129 (Small), 257 (Medium) or 513 (Large).</param>
/// <param name="TempOffset">Climate in degrees Celsius: -8 for a cold world, 8 for a hot one.</param>
public sealed record WorldSettings(long Seed, int Size = 129, int LandPercent = 40, int TempOffset = 0);

/// <summary>
/// Every layer of a world while it is being made. Each layer has one value per
/// cell, row by row: index = y * Size + x.
/// </summary>
public sealed class WorldMap
{
    public const int NoFlow = GridCell.NoFlow;

    /// <summary>The four directions that share an edge: N, E, S, W.</summary>
    internal static readonly int[] Edges = [0, 2, 4, 6];

    /// <summary>The eight directions, in the order of the flow direction numbers: N, NE, E, SE, S, SW, W, NW.</summary>
    internal static readonly int[] AllDirections = [0, 1, 2, 3, 4, 5, 6, 7];

    private static readonly int[] StepX = [0, 1, 1, 1, 0, -1, -1, -1];
    private static readonly int[] StepY = [-1, -1, 0, 1, 1, 1, 0, -1];

    internal WorldMap(WorldSettings settings, WorldDefinitions definitions, int attempt)
    {
        Settings = settings;
        Definitions = definitions;
        Attempt = attempt;
        int n = settings.Size * settings.Size;
        Elevation = new int[n];
        Temperature = new int[n];
        Rainfall = new int[n];
        Drainage = new int[n];
        RiverFlow = new int[n];
        FlowDirection = new int[n];
        Biome = new int[n];
        Geology = new int[n];
        Region = new int[n];
        ResourceMask = new int[n];
        Savagery = new int[n];
        Strangeness = new int[n];
        Fertility = new int[n];
        Water = new Water[n];
    }

    public WorldSettings Settings { get; }

    public WorldDefinitions Definitions { get; }

    /// <summary>How many tries were rejected before this one.</summary>
    public int Attempt { get; }

    public int Size => Settings.Size;

    public int CellCount => Size * Size;

    public int[] Elevation { get; internal set; }

    public int[] Temperature { get; }

    public int[] Rainfall { get; }

    public int[] Drainage { get; }

    public int[] RiverFlow { get; }

    public int[] FlowDirection { get; }

    public int[] Biome { get; }

    public int[] Geology { get; }

    /// <summary>Region ids, counting from 1.</summary>
    public int[] Region { get; }

    public int[] ResourceMask { get; }

    public int[] Savagery { get; }

    public int[] Strangeness { get; }

    public int[] Fertility { get; }

    /// <summary>Not stored in the grid file, where the biome says the same.</summary>
    public Water[] Water { get; }

    /// <summary>In order of id.</summary>
    public IReadOnlyList<Region> Regions { get; internal set; } = [];

    public IReadOnlyList<Deposit> Deposits { get; internal set; } = [];

    public WaterStats Rivers { get; internal set; } = new(0, 0, 0, 0);

    /// <summary>Every stored layer with its name in the world format, for comparing worlds.</summary>
    public IReadOnlyList<(string Name, int[] Values)> Layers =>
    [
        ("elevation", Elevation),
        ("temperature", Temperature),
        ("rainfall", Rainfall),
        ("drainage", Drainage),
        ("river_flow", RiverFlow),
        ("flow_dir", FlowDirection),
        ("biome", Biome),
        ("geology", Geology),
        ("region", Region),
        ("resource_mask", ResourceMask),
        ("savagery", Savagery),
        ("strangeness", Strangeness),
        ("fertility", Fertility),
    ];

    /// <summary>The cells as they are stored in a world package.</summary>
    public GridCell[] ToCells()
    {
        var cells = new GridCell[CellCount];
        for (int i = 0; i < cells.Length; i++)
        {
            cells[i] = new GridCell
            {
                Elevation = (short)Math.Clamp(Elevation[i], short.MinValue, short.MaxValue),
                Temperature = (sbyte)Math.Clamp(Temperature[i], sbyte.MinValue, sbyte.MaxValue),
                Drainage = (byte)Drainage[i],
                Rainfall = (ushort)Rainfall[i],
                RiverFlow = (ushort)RiverFlow[i],
                BiomeId = (ushort)Biome[i],
                GeologyId = (ushort)Geology[i],
                RegionId = (uint)Region[i],
                ResourceMask = unchecked((uint)ResourceMask[i]),
                Savagery = (byte)Savagery[i],
                Strangeness = (byte)Strangeness[i],
                Fertility = (byte)Fertility[i],
                FlowDirection = (byte)FlowDirection[i],
            };
        }
        return cells;
    }

    /// <summary>The cell next to this one in a direction (0 = N, clockwise to 7 = NW), or -1 off the map.</summary>
    internal int Neighbour(int cell, int direction)
    {
        int x = cell % Size + StepX[direction];
        int y = cell / Size + StepY[direction];
        return x < 0 || y < 0 || x >= Size || y >= Size ? -1 : y * Size + x;
    }

    internal bool IsOnMapEdge(int cell)
    {
        int x = cell % Size;
        int y = cell / Size;
        return x == 0 || y == 0 || x == Size - 1 || y == Size - 1;
    }
}

/// <summary>A named area of one biome. The bounds are inclusive cell numbers.</summary>
/// <param name="NameSlots">Two keys of meanings; the player's language turns them into a name.</param>
/// <param name="Word">The natural name, the same for every reader.</param>
public sealed record Region(int Id, int BiomeId, int CellCount, int MinX, int MinY, int MaxX, int MaxY, string[] NameSlots, string? Word = null);

public sealed record Deposit(int X, int Y, string ResourceKey, int Abundance);

/// <param name="MaxFlow">Of the largest river, in tenths of cubic metres per second.</param>
public sealed record WaterStats(int Lakes, int RiverCells, int MaxFlow, int RiverMouths);
