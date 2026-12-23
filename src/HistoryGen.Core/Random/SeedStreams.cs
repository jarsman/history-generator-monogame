using System.Buffers.Binary;
using System.Text;

namespace HistoryGen.Core.Random;

/// <summary>
/// Gives every stage and sub-id its own random stream:
/// stream = hash(world seed, stage name, sub-id). Drawing more numbers in one
/// stream never shifts another, so changing one pass does not reshuffle the rest.
/// Stage names are part of the world format: renaming one changes every world.
/// </summary>
public static class SeedStreams
{
    private const ulong FnvOffset = 14695981039346656037UL;
    private const ulong FnvPrime = 1099511628211UL;
    private const ulong Golden = 0x9E3779B97F4A7C15UL;

    /// <summary>A fresh generator for this stage and sub-id.</summary>
    public static Pcg32 Stream(long worldSeed, string stage, long subId = 0)
    {
        ulong h = unchecked((ulong)Hash64(worldSeed, stage, subId));
        return new Pcg32(h, Mix64(unchecked(h + Golden)));
    }

    /// <summary>
    /// 64-bit hash of (world seed, stage, sub-id). Signed, because that is how
    /// the world database stores it (site.layout_seed).
    /// </summary>
    public static long Hash64(long worldSeed, string stage, long subId = 0)
    {
        Span<byte> number = stackalloc byte[8];
        ulong h = Fnv1a(Encoding.UTF8.GetBytes(stage), FnvOffset);
        BinaryPrimitives.WriteInt64LittleEndian(number, worldSeed);
        h = Fnv1a(number, h);
        BinaryPrimitives.WriteInt64LittleEndian(number, subId);
        h = Fnv1a(number, h);
        return unchecked((long)Mix64(h));
    }

    /// <summary>
    /// Turns what the player typed into a seed. A whole number is used as it is
    /// (held to the 64-bit range); any other text is hashed.
    /// </summary>
    public static long SeedFromText(string text)
    {
        string t = text.Trim();
        int digits = t.StartsWith('-') || t.StartsWith('+') ? 1 : 0;
        if (t.Length > digits && t.AsSpan(digits).IndexOfAnyExceptInRange('0', '9') < 0)
        {
            var value = System.Numerics.BigInteger.Parse(t, System.Globalization.CultureInfo.InvariantCulture);
            return (long)System.Numerics.BigInteger.Clamp(value, long.MinValue, long.MaxValue);
        }
        return unchecked((long)Mix64(Fnv1a(Encoding.UTF8.GetBytes(t), FnvOffset)));
    }

    /// <summary>SplitMix64 finalizer: spreads every input bit over the output.</summary>
    private static ulong Mix64(ulong z)
    {
        unchecked
        {
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }
    }

    private static ulong Fnv1a(ReadOnlySpan<byte> bytes, ulong h)
    {
        foreach (byte b in bytes)
        {
            h = unchecked((h ^ b) * FnvPrime);
        }
        return h;
    }
}
