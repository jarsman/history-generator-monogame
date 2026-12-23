using HistoryGen.Core.Definitions;
using HistoryGen.Core.Random;

namespace HistoryGen.Core.World;

/// <summary>Rock, ores and other deposits, soil fertility, and the savagery and strangeness of the land.</summary>
internal static class Ground
{
    private const int Sedimentary = 0;
    private const int Intrusive = 1;
    private const int Extrusive = 2;
    private const int Metamorphic = 3;

    public static void SetGeology(WorldMap map)
    {
        int size = map.Size;
        Pcg32 rng = SeedStreams.Stream(map.Settings.Seed, "geology");
        int[] volcanic = IntNoise.Layer(rng, size, Math.Max(size / 5, 4), 2);
        int[] tectonic = IntNoise.Layer(rng, size, Math.Max(size / 4, 4), 2);
        for (int i = 0; i < map.CellCount; i++)
        {
            map.Geology[i] = map.Water[i] == Water.Ocean ? Sedimentary
                : volcanic[i] > 21000 ? Extrusive
                : map.Elevation[i] >= 1400 ? (tectonic[i] > 0 ? Metamorphic : Intrusive)
                : tectonic[i] > 23000 ? Intrusive
                : tectonic[i] < -25000 ? Metamorphic
                : Sedimentary;
        }
    }

    /// <summary>
    /// Every resource rolls per cell with its own hash, so a new resource never
    /// moves the others. A shared richness makes the deposits come in clusters.
    /// </summary>
    public static void PlaceResources(WorldMap map)
    {
        int size = map.Size;
        Pcg32 rng = SeedStreams.Stream(map.Settings.Seed, "resources");
        int[] richness = IntNoise.Layer(rng, size, Math.Max(size / 8, 4), 2);
        long salt = rng.NextU32();
        var deposits = new List<Deposit>();
        for (int i = 0; i < map.CellCount; i++)
        {
            if (map.Water[i] != Water.Land)
            {
                continue;
            }
            int x = i % size;
            int y = i / size;
            int rich = IntNoise.ToPercent(richness[i]); // 50 is normal
            foreach (ResourceDefinition resource in map.Definitions.ResourcesByGeology[map.Geology[i]])
            {
                long roll = IntNoise.Hash2(x, y, salt ^ (resource.Bit * 0x9E3779B1L));
                if (roll % 1000 >= resource.Permille * rich * rich / 2500)
                {
                    continue;
                }
                map.ResourceMask[i] |= 1 << resource.Bit;
                int low = resource.Abundance[0];
                int choices = resource.Abundance[1] - low + 1;
                deposits.Add(new Deposit(x, y, resource.Key, (int)(low + (roll >> 10) % choices)));
            }
        }
        map.Deposits = deposits;
    }

    /// <summary>0 to 100: the biome's own fertility, better beside fresh water, worse on steep or soaked ground.</summary>
    public static void SetFertility(WorldMap map)
    {
        int size = map.Size;
        Pcg32 rng = SeedStreams.Stream(map.Settings.Seed, "fertility");
        int[] noise = IntNoise.Layer(rng, size, Math.Max(size / 10, 4), 2);
        for (int i = 0; i < map.CellCount; i++)
        {
            if (map.Water[i] != Water.Land)
            {
                map.Fertility[i] = 0;
                continue;
            }
            int fertility = map.Definitions.Biomes[map.Biome[i]].Fertility;
            if (IsBesideFreshWater(map, i))
            {
                fertility += 25;
            }
            int drainage = map.Drainage[i];
            if (drainage < 15)
            {
                fertility -= 10;
            }
            else if (drainage > 75)
            {
                fertility -= drainage - 75;
            }
            map.Fertility[i] = Math.Clamp(fertility + noise[i] * 12 / 40000, 0, 100);
        }
    }

    /// <summary>Two general fields, 0 to 100, for the history and the games to use.</summary>
    public static void SetCharacter(WorldMap map)
    {
        int size = map.Size;
        long seed = map.Settings.Seed;
        int[] savagery = IntNoise.Layer(SeedStreams.Stream(seed, "savagery"), size, Math.Max(size / 4, 4), 3);
        int[] strangeness = IntNoise.Layer(SeedStreams.Stream(seed, "strangeness"), size, Math.Max(size / 3, 4), 3);
        for (int i = 0; i < map.CellCount; i++)
        {
            map.Savagery[i] = IntNoise.ToPercent(savagery[i]);
            map.Strangeness[i] = IntNoise.ToPercent(strangeness[i]);
        }
    }

    private static bool IsBesideFreshWater(WorldMap map, int cell)
    {
        if (map.RiverFlow[cell] > 0)
        {
            return true;
        }
        foreach (int direction in WorldMap.AllDirections)
        {
            int next = map.Neighbour(cell, direction);
            if (next >= 0 && (map.RiverFlow[next] > 0 || map.Water[next] == Water.Lake))
            {
                return true;
            }
        }
        return false;
    }
}
