using System.Numerics;

namespace HistoryGen.Core.Random;

/// <summary>
/// PCG32 (pcg32_random_r, XSH-RR) by Melissa O'Neill, https://www.pcg-random.org.
/// Our own copy instead of System.Random, so the same seed gives the same world
/// forever, whatever the .NET version.
/// </summary>
public sealed class Pcg32
{
    private const ulong Multiplier = 6364136223846793005UL;

    private readonly ulong _increment;
    private ulong _state;

    /// <summary>Same as pcg32_srandom_r(initState, initSequence).</summary>
    public Pcg32(ulong initState, ulong initSequence)
    {
        _increment = (initSequence << 1) | 1;
        NextU32();
        _state = unchecked(_state + initState);
        NextU32();
    }

    /// <summary>Next uniform 32-bit value.</summary>
    public uint NextU32()
    {
        ulong old = _state;
        _state = unchecked(old * Multiplier + _increment);
        uint xorShifted = unchecked((uint)(((old >> 18) ^ old) >> 27));
        return BitOperations.RotateRight(xorShifted, (int)(old >> 59));
    }

    /// <summary>Uniform value in [0, bound), without modulo bias.</summary>
    public uint NextBounded(uint bound)
    {
        ArgumentOutOfRangeException.ThrowIfZero(bound);
        uint threshold = unchecked(0u - bound) % bound;
        while (true)
        {
            uint r = NextU32();
            if (r >= threshold)
            {
                return r % bound;
            }
        }
    }

    /// <summary>Uniform value in [low, high], both ends included.</summary>
    public int Range(int low, int high)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(low, high);
        ulong span = (ulong)((long)high - low + 1);
        // The whole int range is 2^32 wide, which no uint bound can hold; there every bit is drawn.
        return span == 1UL << 32 ? unchecked((int)NextU32()) : (int)(low + NextBounded((uint)span));
    }

    /// <summary>Uniform value in a range from a definition file.</summary>
    public int Range(IntRange range) => Range(range.Low, range.High);

    /// <summary>Uniform index into a list of this length.</summary>
    public int Index(int count) => (int)NextBounded((uint)count);

    /// <summary>True with probability permille / 1000. Below 0 it is never so, above 1000 always.</summary>
    public bool ChancePermille(int permille) => NextBounded(1000) < Math.Clamp(permille, 0, 1000);

    /// <summary>One element of a list that is not empty.</summary>
    public T Pick<T>(IReadOnlyList<T> items) => items[Index(items.Count)];
}
