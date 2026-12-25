using HistoryGen.Core.Random;

namespace HistoryGen.Core.World;

/// <summary>
/// Biomes, from the rules in biomes.json, and named regions: joined cells of one
/// biome. Small scraps of land merge into the neighbour they share the longest
/// border with, so history can speak of "the forest" without hundreds of specks.
/// </summary>
internal static class RegionBuilder
{
    private const int MinLandCells = 8;

    /// <summary>Meanings for region names. The order is part of the world format.</summary>
    private static readonly string[] NameSlots =
    [
        "slot.stone", "slot.crown", "slot.river", "slot.blood", "slot.oak", "slot.storm", "slot.wolf", "slot.ash",
        "slot.sun", "slot.moon", "slot.iron", "slot.raven", "slot.mist", "slot.thorn", "slot.gold", "slot.bone",
    ];

    public static void AssignBiomes(WorldMap map)
    {
        for (int i = 0; i < map.CellCount; i++)
        {
            map.Biome[i] = map.Definitions.BiomeFor(
                map.Water[i], map.Temperature[i], map.Rainfall[i], map.Elevation[i], map.Drainage[i]);
        }
    }

    public static void Build(WorldMap map)
    {
        var label = new int[map.CellCount];
        List<List<int>> patches = FindPatches(map, label);
        int[] parent = MergeScraps(map, label, patches);
        NumberRegions(map, label, patches, parent);
    }

    /// <summary>Joined cells of one biome, in the order of their first cell. Sets each cell's patch number.</summary>
    private static List<List<int>> FindPatches(WorldMap map, int[] label)
    {
        Array.Fill(label, -1);
        var patches = new List<List<int>>();
        for (int start = 0; start < label.Length; start++)
        {
            if (label[start] >= 0)
            {
                continue;
            }
            var cells = new List<int> { start };
            label[start] = patches.Count;
            for (int k = 0; k < cells.Count; k++)
            {
                foreach (int direction in WorldMap.Edges)
                {
                    int next = map.Neighbour(cells[k], direction);
                    if (next >= 0 && label[next] < 0 && map.Biome[next] == map.Biome[start])
                    {
                        label[next] = patches.Count;
                        cells.Add(next);
                    }
                }
            }
            patches.Add(cells);
        }
        return patches;
    }

    /// <summary>Joins small land patches to a neighbour. Returns each patch's parent; a root is its own parent.</summary>
    private static int[] MergeScraps(WorldMap map, int[] label, List<List<int>> patches)
    {
        int ocean = map.Definitions.BiomeId("biome.ocean");
        int lake = map.Definitions.BiomeId("biome.lake");
        bool IsWater(int patch) => map.Biome[patches[patch][0]] is var biome && (biome == ocean || biome == lake);

        int[] parent = [.. Enumerable.Range(0, patches.Count)];
        int[] count = [.. patches.Select(p => p.Count)];
        for (int patch = 0; patch < patches.Count; patch++)
        {
            int root = Root(parent, patch);
            if (count[root] >= MinLandCells || IsWater(patch))
            {
                continue;
            }
            // Sorted, so that of two equal borders the lowest number wins.
            var border = new SortedDictionary<int, int>();
            foreach (int cell in patches[patch])
            {
                foreach (int direction in WorldMap.Edges)
                {
                    int next = map.Neighbour(cell, direction);
                    if (next >= 0 && Root(parent, label[next]) is var other && other != root && !IsWater(other))
                    {
                        border[other] = border.GetValueOrDefault(other) + 1;
                    }
                }
            }
            int best = -1;
            int longest = 0;
            foreach ((int other, int length) in border)
            {
                if (length > longest)
                {
                    best = other;
                    longest = length;
                }
            }
            if (best >= 0)
            {
                parent[root] = best;
                count[best] += count[root];
            }
        }
        return parent;
    }

    /// <summary>Gives the regions their ids, 1, 2, 3, ... in the order of their first cell, and their names.</summary>
    private static void NumberRegions(WorldMap map, int[] label, List<List<int>> patches, int[] parent)
    {
        var idOfRoot = new Dictionary<int, int>();
        var regions = new List<Region>();
        var words = new HashSet<string>();
        for (int i = 0; i < label.Length; i++)
        {
            int root = Root(parent, label[i]);
            int x = i % map.Size;
            int y = i / map.Size;
            if (!idOfRoot.TryGetValue(root, out int id))
            {
                id = regions.Count + 1;
                idOfRoot[root] = id;
                regions.Add(new Region(id, map.Biome[patches[root][0]], 0, x, y, x, y, NameOf(map.Settings.Seed, id), WordOf(map, id, words)));
            }
            map.Region[i] = id;
            Region r = regions[id - 1];
            regions[id - 1] = r with
            {
                CellCount = r.CellCount + 1,
                MinX = Math.Min(r.MinX, x),
                MaxX = Math.Max(r.MaxX, x),
                MaxY = y,
            };
        }
        map.Regions = regions;
    }

    /// <summary>Two different meanings.</summary>
    private static string[] NameOf(long worldSeed, int id)
    {
        Pcg32 rng = SeedStreams.Stream(worldSeed, "region", id);
        uint count = (uint)NameSlots.Length;
        uint first = rng.NextBounded(count);
        uint second = (first + 1 + rng.NextBounded(count - 1)) % count;
        return [NameSlots[first], NameSlots[second]];
    }

    /// <summary>The natural name, such as Arden. Two regions share one only when there are no others left.</summary>
    private static string? WordOf(WorldMap map, int id, HashSet<string> taken)
    {
        if (map.Definitions.RegionNames is not { } names)
        {
            return null;
        }
        Pcg32 rng = SeedStreams.Stream(map.Settings.Seed, "word:region", id);
        string word = names.Make(rng);
        for (int attempt = 0; attempt < 60 && !taken.Add(word); attempt++)
        {
            word = names.Make(rng);
        }
        return word;
    }

    private static int Root(int[] parent, int patch)
    {
        while (parent[patch] != patch)
        {
            parent[patch] = parent[parent[patch]];
            patch = parent[patch];
        }
        return patch;
    }
}
