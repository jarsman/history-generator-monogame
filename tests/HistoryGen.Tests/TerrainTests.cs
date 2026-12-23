using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using HistoryGen.Core.World;
using HistoryGen.Package;

namespace HistoryGen.Tests;

public class TerrainTests
{
    [Fact]
    public void Lattice_hash_and_fade_match_the_reference()
    {
        Assert.Equal([0, 799249059, 2075437167],
            [IntNoise.Hash2(0, 0, 0), IntNoise.Hash2(12, -7, 123456789), IntNoise.Hash2(1000, 2000, 0xDEADBEEF)]);
        Assert.Equal([0, 6784, 32768, 65536],
            [IntNoise.Fade(0), IntNoise.Fade(16384), IntNoise.Fade(32768), IntNoise.Fade(65536)]);
    }

    [Fact]
    public void Noise_grid_matches_the_reference_bit_for_bit()
    {
        int[] grid = IntNoise.FbmGrid(32, 9, 4, 987654321, 3 * IntNoise.One, 5 * IntNoise.One);
        string hash = Convert.ToHexStringLower(SHA256.HashData(MemoryMarshal.AsBytes<int>(grid)));
        Assert.Equal("7e09dcc9f55d3ad058b2cd91b2d74c0385a992b0c6f75ff28ffaebea28b76a47", hash);
    }

    /// <summary>The gate of porting step 1: the same terrain as the Godot version.</summary>
    [Theory]
    [InlineData(12345, 129)]
    [InlineData(2026, 129)]
    [InlineData(777, 257)]
    public void Elevation_matches_the_golden_worlds(long seed, int size)
    {
        using var golden = JsonDocument.Parse(File.ReadAllText(Reference.GoldenFile));
        string? expected = golden.RootElement.GetProperty("worlds").GetProperty($"{seed}_{size}")
            .GetProperty("layers").GetProperty("elevation").GetString();
        Assert.Equal(expected, ContentHash.OfLayer(Heightmap.Generate(seed, size, landPercent: 40)));
    }
}
