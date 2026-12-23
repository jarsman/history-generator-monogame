using HistoryGen.Core.Random;

namespace HistoryGen.Core.World;

/// <summary>
/// The sea, drainage basins, lakes, rivers and soil drainage. Every queue is
/// worked through in a fixed order, so ties always break the same way.
/// </summary>
internal static class Hydrology
{
    private const int LakeMinCells = 3;
    private const int LakeMinDepth = 2;

    /// <summary>A basin with less rain than this (mm per year) stays dry.</summary>
    private const int LakeMinRain = 300;

    /// <summary>A cell is a river from this flow up, in tenths of cubic metres per second.</summary>
    private const int RiverMinFlow = 5;

    /// <summary>Where water goes from every cell.</summary>
    /// <param name="Filled">Height of the surface once every hollow is filled up to where it spills over.</param>
    /// <param name="Receiver">The next cell downstream, or -1.</param>
    /// <param name="Order">All cells but the ocean, downstream before upstream.</param>
    public sealed record Drainage(int[] Filled, int[] Receiver, List<int> Order);

    /// <summary>The ocean is the water joined to the edge of the map. Other cells below sea level may become lakes.</summary>
    public static void MarkOcean(WorldMap map)
    {
        var open = new Stack<int>();
        for (int i = 0; i < map.CellCount; i++)
        {
            if (map.IsOnMapEdge(i) && map.Elevation[i] < 0)
            {
                map.Water[i] = Water.Ocean;
                open.Push(i);
            }
        }
        while (open.TryPop(out int cell))
        {
            foreach (int direction in WorldMap.Edges)
            {
                int next = map.Neighbour(cell, direction);
                if (next >= 0 && map.Water[next] == Water.Land && map.Elevation[next] < 0)
                {
                    map.Water[next] = Water.Ocean;
                    open.Push(next);
                }
            }
        }
    }

    /// <summary>
    /// Priority flood (Barnes et al. 2014) with one queue per metre of height. It
    /// gives every cell a way to the sea or off the map, and sets the flow directions.
    /// </summary>
    public static Drainage Route(WorldMap map)
    {
        int n = map.CellCount;
        var filled = new int[n];
        var receiver = new int[n];
        var visited = new bool[n];
        Array.Fill(receiver, -1);
        Array.Fill(map.FlowDirection, WorldMap.NoFlow);
        var queues = new List<int>?[Math.Max(map.Elevation.Max(), 0) + 1];
        List<int> QueueAt(int level) => queues[level] ??= [];

        for (int i = 0; i < n; i++)
        {
            if (map.Water[i] == Water.Ocean)
            {
                visited[i] = true;
                if (HasNeighbourOutsideOcean(map, i))
                {
                    QueueAt(0).Add(i);
                }
            }
            else if (map.IsOnMapEdge(i))
            {
                visited[i] = true;
                filled[i] = Math.Max(map.Elevation[i], 0);
                QueueAt(filled[i]).Add(i);
            }
        }

        var order = new List<int>(n);
        for (int level = 0; level < queues.Length; level++)
        {
            if (queues[level] is not { } queue)
            {
                continue;
            }
            // The queue grows while it is worked through.
            for (int k = 0; k < queue.Count; k++)
            {
                int cell = queue[k];
                if (map.Water[cell] != Water.Ocean)
                {
                    order.Add(cell);
                }
                foreach (int direction in WorldMap.AllDirections)
                {
                    int next = map.Neighbour(cell, direction);
                    if (next < 0 || visited[next])
                    {
                        continue;
                    }
                    visited[next] = true;
                    filled[next] = Math.Max(map.Elevation[next], level);
                    receiver[next] = cell;
                    map.FlowDirection[next] = (direction + 4) % 8; // back towards this cell
                    QueueAt(filled[next]).Add(next);
                }
            }
            queues[level] = null;
        }
        return new Drainage(filled, receiver, order);
    }

    /// <summary>Puts water in hollows that are deep, large and wet enough. Returns how many lakes there are.</summary>
    public static int FillLakes(WorldMap map, Drainage drainage)
    {
        int[] filled = drainage.Filled;
        var seen = new bool[map.CellCount];
        int lakes = 0;
        for (int start = 0; start < map.CellCount; start++)
        {
            bool IsHollow(int cell) => !seen[cell] && map.Water[cell] == Water.Land && filled[cell] > map.Elevation[cell];

            if (!IsHollow(start))
            {
                continue;
            }
            int level = filled[start];
            var cells = new List<int> { start };
            seen[start] = true;
            int depth = 0;
            long rain = 0;
            for (int k = 0; k < cells.Count; k++)
            {
                int cell = cells[k];
                depth = Math.Max(depth, level - map.Elevation[cell]);
                rain += map.Rainfall[cell];
                foreach (int direction in WorldMap.AllDirections)
                {
                    int next = map.Neighbour(cell, direction);
                    if (next >= 0 && filled[next] == level && IsHollow(next))
                    {
                        seen[next] = true;
                        cells.Add(next);
                    }
                }
            }
            if (cells.Count >= LakeMinCells && depth >= LakeMinDepth && rain / cells.Count >= LakeMinRain)
            {
                lakes++;
                foreach (int cell in cells)
                {
                    map.Water[cell] = Water.Lake;
                }
            }
        }
        return lakes;
    }

    /// <summary>Adds up the runoff downstream and marks the rivers.</summary>
    public static WaterStats RunRivers(WorldMap map, Drainage drainage, int lakes)
    {
        int[] receiver = drainage.Receiver;
        // In 1000 cubic metres per year: 1 mm of runoff on a cell of about 1 square km.
        var runoff = new long[map.CellCount];
        for (int i = 0; i < runoff.Length; i++)
        {
            if (map.Water[i] != Water.Ocean)
            {
                // More of the rain runs off in cold places, less in hot ones.
                int permille = Math.Clamp(600 - map.Temperature[i] * 15, 150, 700);
                runoff[i] = map.Rainfall[i] * permille / 1000;
            }
        }
        for (int k = drainage.Order.Count - 1; k >= 0; k--)
        {
            int cell = drainage.Order[k];
            int next = receiver[cell];
            if (next >= 0 && map.Water[next] != Water.Ocean)
            {
                runoff[next] += runoff[cell];
            }
        }

        int riverCells = 0;
        int maxFlow = 0;
        int mouths = 0;
        for (int i = 0; i < runoff.Length; i++)
        {
            // A year has 31,536,000 seconds, and the flow is in tenths.
            int flow = (int)(runoff[i] / 3154);
            if (map.Water[i] != Water.Land || flow < RiverMinFlow)
            {
                continue;
            }
            map.RiverFlow[i] = Math.Min(flow, ushort.MaxValue);
            riverCells++;
            maxFlow = Math.Max(maxFlow, flow);
            if (receiver[i] < 0 || map.Water[receiver[i]] == Water.Ocean)
            {
                mouths++;
            }
        }
        return new WaterStats(lakes, riverCells, maxFlow, mouths);
    }

    /// <summary>0 to 100: steep ground drains well, flat lowland stays wet.</summary>
    public static void SetSoilDrainage(WorldMap map)
    {
        int size = map.Size;
        Pcg32 rng = SeedStreams.Stream(map.Settings.Seed, "drainage");
        int[] noise = IntNoise.Layer(rng, size, Math.Max(size / 6, 4), 3);
        for (int i = 0; i < map.CellCount; i++)
        {
            if (map.Water[i] != Water.Land)
            {
                map.Drainage[i] = 0;
                continue;
            }
            int slope = 0;
            foreach (int direction in WorldMap.AllDirections)
            {
                int next = map.Neighbour(i, direction);
                if (next >= 0)
                {
                    slope = Math.Max(slope, Math.Abs(map.Elevation[i] - Math.Max(map.Elevation[next], 0)));
                }
            }
            map.Drainage[i] = Math.Clamp(24 + slope / 6 + noise[i] * 35 / 40000, 0, 100);
        }
    }

    private static bool HasNeighbourOutsideOcean(WorldMap map, int cell)
    {
        foreach (int direction in WorldMap.AllDirections)
        {
            int next = map.Neighbour(cell, direction);
            if (next >= 0 && map.Water[next] != Water.Ocean)
            {
                return true;
            }
        }
        return false;
    }
}
