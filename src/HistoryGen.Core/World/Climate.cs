using HistoryGen.Core.Random;

namespace HistoryGen.Core.World;

/// <summary>
/// Temperature and rainfall. The map runs from a pole at the top (latitude 90)
/// to the equator at the bottom. Winds pick up moisture over water, drop it over
/// land and rising slopes, and leave a dry rain shadow behind mountains.
/// </summary>
internal static class Climate
{
    /// <summary>Mean temperature at sea level, at latitude 0, 15, 30, ... 90.</summary>
    private static readonly int[] TemperatureByLatitude = [27, 25, 20, 13, 4, -7, -20];

    /// <summary>
    /// How wet each latitude is, permille, at 0, 10, 20, ... 90: a wet equator,
    /// dry subtropics near 30, wet middle latitudes, dry poles.
    /// </summary>
    private static readonly int[] RainByLatitude = [1000, 950, 650, 380, 650, 820, 760, 480, 320, 220];

    /// <summary>6.5 degrees Celsius colder per 1000 m.</summary>
    private const int LapsePer10Km = 65;

    public static void SetTemperature(WorldMap map)
    {
        int size = map.Size;
        Pcg32 rng = SeedStreams.Stream(map.Settings.Seed, "temperature");
        int[] noise = IntNoise.Layer(rng, size, Math.Max(size / 4, 4), 3);
        for (int y = 0; y < size; y++)
        {
            int atSeaLevel = LookUp(TemperatureByLatitude, Latitude(y, size)) + map.Settings.TempOffset;
            for (int x = 0; x < size; x++)
            {
                int i = y * size + x;
                int t = atSeaLevel + noise[i] * 3 / 40000;
                int elevation = map.Elevation[i];
                if (elevation > 0 && map.Water[i] != Water.Ocean)
                {
                    t -= elevation * LapsePer10Km / 10000;
                }
                map.Temperature[i] = Math.Clamp(t, -60, 60);
            }
        }
    }

    public static void SetRainfall(WorldMap map)
    {
        int size = map.Size;
        Pcg32 rng = SeedStreams.Stream(map.Settings.Seed, "rainfall");
        int[] noise = IntNoise.Layer(rng, size, Math.Max(size / 5, 4), 3);

        int[] raw = SweepWinds(map);
        // The sweep works row by row and leaves streaks.
        int radius = Math.Max(size / 64, 1);
        raw = BoxBlur(BoxBlur(raw, size, radius), size, radius);

        int scale = 34 * size / 129;
        for (int y = 0; y < size; y++)
        {
            int wetness = LookUp(RainByLatitude, Latitude(y, size));
            for (int x = 0; x < size; x++)
            {
                int i = y * size + x;
                long rain = (long)raw[i] * scale * wetness / 1000;
                rain = rain * (1000 + noise[i] * 250 / 40000) / 1000;
                map.Rainfall[i] = (int)Math.Clamp(rain, 0, ushort.MaxValue);
            }
        }
    }

    /// <summary>Follows the wind along every row and notes how much rain falls in each cell.</summary>
    private static int[] SweepWinds(WorldMap map)
    {
        int size = map.Size;
        // Losses per cell shrink with a larger world, so every size has the same climate pattern.
        int dropPermille = Math.Clamp(25 * 129 / size, 4, 40);
        var raw = new int[map.CellCount];
        for (int y = 0; y < size; y++)
        {
            int wind = WindDirection(Latitude(y, size));
            int x = wind > 0 ? 0 : size - 1;
            int moisture = 0;
            int previousElevation = 0;
            for (int k = 0; k < size; k++, x += wind)
            {
                int i = y * size + x;
                int rain;
                if (map.Water[i] != Water.Land)
                {
                    // Warm water evaporates more.
                    int most = Math.Clamp(900 + 70 * map.Temperature[i], 250, 3000);
                    moisture += (most - moisture) / 3;
                    rain = moisture * dropPermille / 1000;
                    previousElevation = 0;
                }
                else
                {
                    int elevation = map.Elevation[i];
                    int rise = Math.Clamp(elevation - Math.Max(previousElevation, 0), 0, 600);
                    rain = Math.Min(moisture * dropPermille / 1000 + moisture * rise / 3000, moisture);
                    moisture -= rain;
                    moisture += rain * 40 / 100; // plants give some of it back
                    previousElevation = elevation;
                }
                raw[i] = rain;
            }
        }
        return raw;
    }

    /// <summary>Latitude of a row, in tenths of a degree.</summary>
    private static int Latitude(int y, int size) => 900 * (size - 1 - y) / Math.Max(size - 1, 1);

    /// <summary>-1 blows west (trade winds and polar easterlies), 1 blows east (between 30 and 60 degrees).</summary>
    private static int WindDirection(int latitude) => latitude is < 300 or >= 600 ? -1 : 1;

    /// <summary>Straight lines between table entries spread evenly over latitude 0 to 90.</summary>
    private static int LookUp(int[] table, int latitude)
    {
        int steps = table.Length - 1;
        int position = latitude * steps; // 900 per step
        int k = Math.Min(position / 900, steps - 1);
        int rest = position - k * 900;
        return table[k] + (table[k + 1] - table[k]) * rest / 900;
    }

    /// <summary>Averages each cell with its surroundings, first along rows, then along columns.</summary>
    private static int[] BoxBlur(int[] source, int size, int radius)
    {
        var rows = new int[source.Length];
        var result = new int[source.Length];
        for (int line = 0; line < size; line++)
        {
            BlurLine(source, rows, line * size, 1, size, radius);
        }
        for (int line = 0; line < size; line++)
        {
            BlurLine(rows, result, line, size, size, radius);
        }
        return result;
    }

    private static void BlurLine(int[] source, int[] target, int start, int step, int length, int radius)
    {
        int At(int k) => source[start + Math.Clamp(k, 0, length - 1) * step];

        int sum = 0;
        for (int k = -radius; k <= radius; k++)
        {
            sum += At(k);
        }
        for (int k = 0; k < length; k++)
        {
            target[start + k * step] = sum / (2 * radius + 1);
            sum += At(k + radius + 1) - At(k - radius);
        }
    }
}
