using HistoryGen.Core.Random;

namespace HistoryGen.Core.World;

/// <summary>
/// Integer-only gradient noise (Perlin style) and fBm. Floats can round
/// differently between compilers and CPUs; integers cannot, so every platform
/// gets the same bits. Fixed point with 16 fractional bits (One = 1.0).
/// </summary>
public static class IntNoise
{
    public const long One = 1L << Shift;

    private const int Shift = 16;
    private const long Mask = One - 1;
    private const long Mask32 = 0xFFFFFFFF;

    /// <summary>Diagonal gradient component, 65536 / sqrt(2) rounded.</summary>
    private const long Diagonal = 46341;

    /// <summary>32-bit hash of a lattice point.</summary>
    public static long Hash2(long x, long y, long seed)
    {
        long h = ((x & 0xFFFFF) * 374761393 + (y & 0xFFFFF) * 668265263 + (seed & Mask32)) & Mask32;
        h = ((h ^ (h >> 13)) * 1274126177) & Mask32;
        h = ((h ^ (h >> 16)) * 73244475) & Mask32;
        return h ^ (h >> 16);
    }

    /// <summary>Smootherstep 6t^5 - 15t^4 + 10t^3, t in [0, One].</summary>
    public static long Fade(long t)
    {
        long cubed = (((t * t) >> Shift) * t) >> Shift;
        long inner = ((t * (6 * t - 15 * One)) >> Shift) + 10 * One;
        return (cubed * inner) >> Shift;
    }

    /// <summary>
    /// A size x size grid of fBm noise, row by row, about -46000 to 46000 per cell.
    /// Each octave doubles the frequency and halves the weight.
    /// </summary>
    /// <param name="periodCells">Wavelength of the first octave, in cells.</param>
    /// <param name="offsetX">Lattice offset in fixed point.</param>
    /// <param name="offsetY">Lattice offset in fixed point.</param>
    public static int[] FbmGrid(int size, int periodCells, int octaves, long seed, long offsetX = 0, long offsetY = 0)
    {
        var grid = new int[size * size];
        long totalWeight = 0;
        for (int octave = 0; octave < octaves; octave++)
        {
            long weight = 1L << (octaves - 1 - octave);
            totalWeight += weight;
            long step = Math.Max((One << octave) / Math.Max(periodCells, 1), 1);
            long octaveSeed = Hash2(octave, 7919, seed);
            AddOctave(grid, size, step, octaveSeed, offsetX + octave * 1013 * One, offsetY + octave * 2027 * One, weight);
        }
        for (int i = 0; i < grid.Length; i++)
        {
            grid[i] = (int)(grid[i] / totalWeight);
        }
        return grid;
    }

    /// <summary>An fBm layer with its seed and offsets drawn from a stream.</summary>
    public static int[] Layer(Pcg32 rng, int size, int periodCells, int octaves)
    {
        long seed = rng.NextU32();
        long offsetX = rng.Range(0, 4000) * One;
        long offsetY = rng.Range(0, 4000) * One;
        return FbmGrid(size, periodCells, octaves, seed, offsetX, offsetY);
    }

    /// <summary>Maps a noise value (about -46000 to 46000) to 0..100.</summary>
    public static int ToPercent(int noise) => Math.Clamp(50 + noise * 50 / 40000, 0, 100);

    private static void AddOctave(int[] grid, int size, long step, long seed, long offsetX, long offsetY, long weight)
    {
        for (int y = 0; y < size; y++)
        {
            long py = y * step + offsetY;
            long cellY = py >> Shift;
            long fy = py & Mask;
            long blendY = Fade(fy);
            long lastCellX = -1;
            long h00 = 0, h10 = 0, h01 = 0, h11 = 0;
            for (int x = 0; x < size; x++)
            {
                long px = x * step + offsetX;
                long cellX = px >> Shift;
                if (cellX != lastCellX)
                {
                    lastCellX = cellX;
                    h00 = Hash2(cellX, cellY, seed);
                    h10 = Hash2(cellX + 1, cellY, seed);
                    h01 = Hash2(cellX, cellY + 1, seed);
                    h11 = Hash2(cellX + 1, cellY + 1, seed);
                }
                long fx = px & Mask;
                long blendX = Fade(fx);
                long a = Gradient(h00, fx, fy);
                long b = Gradient(h10, fx - One, fy);
                long c = Gradient(h01, fx, fy - One);
                long d = Gradient(h11, fx - One, fy - One);
                long top = a + (((b - a) * blendX) >> Shift);
                long bottom = c + (((d - c) * blendX) >> Shift);
                grid[y * size + x] += (int)((top + (((bottom - top) * blendY) >> Shift)) * weight);
            }
        }
    }

    /// <summary>Dot product of the gradient picked by a hash with (dx, dy).</summary>
    private static long Gradient(long hash, long dx, long dy) => (hash & 7) switch
    {
        0 => dx,
        1 => -dx,
        2 => dy,
        3 => -dy,
        4 => ((dx + dy) * Diagonal) >> Shift,
        5 => ((dy - dx) * Diagonal) >> Shift,
        6 => ((dx - dy) * Diagonal) >> Shift,
        _ => ((-dx - dy) * Diagonal) >> Shift,
    };
}
