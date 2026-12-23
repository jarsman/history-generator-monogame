using HistoryGen.Core.Random;

namespace HistoryGen.Core.World;

/// <summary>
/// Elevation pass: fBm noise plus ridged noise for mountain ranges, as whole
/// metres relative to sea level, one value per cell, row by row.
/// </summary>
public static class Heightmap
{
    /// <param name="attempt">
    /// Above 0 when an earlier attempt gave a world that is not playable. It picks
    /// another sub-stream, so the retry is deterministic too.
    /// </param>
    public static int[] Generate(long worldSeed, int size, int landPercent, int attempt = 0)
    {
        Pcg32 rng = SeedStreams.Stream(worldSeed, "elevation", attempt);
        int[] basis = IntNoise.Layer(rng, size, size * 2 / 5, 6);
        int[] ridges = IntNoise.Layer(rng, size, size / 3, 4);
        int[] mask = IntNoise.Layer(rng, size, size / 2, 2);

        int[] raw = RawHeights(size, basis, ridges, mask);
        return ToMetres(raw, landPercent);
    }

    /// <summary>Height in noise units, falling off near the edges so the world is mostly surrounded by ocean.</summary>
    private static int[] RawHeights(int size, int[] basis, int[] ridges, int[] mask)
    {
        var raw = new int[size * size];
        int span = Math.Max(size - 1, 1);
        for (int y = 0; y < size; y++)
        {
            // Distances from the middle are in permille of half the map.
            int dy = Math.Abs(2 * y - span) * 1000 / span;
            for (int x = 0; x < size; x++)
            {
                int i = y * size + x;
                int dx = Math.Abs(2 * x - span) * 1000 / span;
                int falloff = Math.Clamp((Math.Max(dx, dy) - 600) * 1000 / 400, 0, 1000);
                // Highest where the ridge layer crosses zero, which is along lines.
                long ridge = Math.Max(0, 14000 - Math.Abs(ridges[i]));
                ridge = ridge * ridge / 14000;
                // Mountains rise where the land is already high and the mask allows it.
                long weight = Math.Clamp((basis[i] + 4000L) * 1000 / 16000, 0, 1000)
                    * Math.Clamp((mask[i] + 8000L) * 1000 / 16000, 0, 1000) / 1000;
                raw[i] = (int)(basis[i] + ridge * weight * 15 / 10000 - falloff * 50);
            }
        }
        return raw;
    }

    /// <summary>
    /// Sets sea level so that landPercent of the cells lie above it. Land follows
    /// a curve (mostly low, few peaks) up to about 4000 m; the sea goes as deep.
    /// </summary>
    private static int[] ToMetres(int[] raw, int landPercent)
    {
        int n = raw.Length;
        int[] sorted = [.. raw];
        Array.Sort(sorted);
        long seaLevel = sorted[Math.Clamp((int)((long)n * (100 - landPercent) / 100), 0, n - 1)];
        long top = Math.Max(sorted[n - 1] - seaLevel, 1);
        long bottom = Math.Max(seaLevel - sorted[0], 1);

        var elevation = new int[n];
        for (int i = 0; i < n; i++)
        {
            long v = raw[i] - seaLevel;
            elevation[i] = (int)(v >= 0
                ? 4000 * (v * top + 3 * v * v) / (4 * top * top)
                : v * 4000 / bottom - 1); // water is always below 0
        }
        return elevation;
    }
}
