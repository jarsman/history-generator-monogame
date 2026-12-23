using HistoryGen.Core.Random;

namespace HistoryGen.Tests;

/// <summary>The expected values come from the PCG demo and from the independent Python reference of the Godot version.</summary>
public class RandomTests
{
    [Fact]
    public void Pcg32_matches_the_published_values()
    {
        var rng = new Pcg32(42, 54);
        uint[] expected = [0xa15c02b7, 0x7b47f409, 0xba1d3330, 0x83d2f293, 0xbfa4784b, 0xcbed606e];
        Assert.Equal(expected, Draw(rng, 6));
    }

    [Fact]
    public void Range_gives_every_value_and_nothing_else()
    {
        var rng = new Pcg32(7, 7);
        var seen = Enumerable.Range(0, 2000).Select(_ => rng.Range(-3, 3)).ToHashSet();
        Assert.Equal(Enumerable.Range(-3, 7), seen.Order());
    }

    [Fact]
    public void Range_covers_all_integers_but_one()
    {
        var rng = new Pcg32(1, 1);
        for (int i = 0; i < 100; i++)
        {
            Assert.NotEqual(int.MinValue, rng.Range(int.MinValue + 1, int.MaxValue));
        }
    }

    [Theory]
    [InlineData(12345, "elevation", 0, 1137696531502771811)]
    [InlineData(-1, "history", 7, -7737682148983844191)]
    public void Hash64_matches_the_reference(long seed, string stage, long subId, long expected) =>
        Assert.Equal(expected, SeedStreams.Hash64(seed, stage, subId));

    [Fact]
    public void Streams_match_the_reference()
    {
        Assert.Equal([824506552, 383486575, 1719868808, 4068890670], Draw(SeedStreams.Stream(12345, "elevation"), 4));
        Assert.Equal([3802354601, 3301643914, 2099046220, 1405710446], Draw(SeedStreams.Stream(12345, "figure", 3), 4));
    }

    [Theory]
    [InlineData("Januar", -3313861276572320135)]
    [InlineData(" 12345 ", 12345)]
    [InlineData("-7", -7)]
    [InlineData("99999999999999999999", long.MaxValue)]
    [InlineData("-99999999999999999999", long.MinValue)]
    public void Seeds_from_text(string text, long expected) => Assert.Equal(expected, SeedStreams.SeedFromText(text));

    [Theory]
    [InlineData("")]
    [InlineData("-")]
    [InlineData("12a")]
    public void Text_that_is_no_number_is_hashed(string text) => Assert.NotEqual(0, SeedStreams.SeedFromText(text));

    private static uint[] Draw(Pcg32 rng, int count)
    {
        var values = new uint[count];
        for (int i = 0; i < count; i++)
        {
            values[i] = rng.NextU32();
        }
        return values;
    }
}
