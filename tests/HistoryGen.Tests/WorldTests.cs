using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using HistoryGen.Core.Definitions;
using HistoryGen.Core.World;
using HistoryGen.Package;

namespace HistoryGen.Tests;

public class WorldTests
{
    private static readonly WorldDefinitions Definitions = WorldDefinitions.Parse(Reference.ReadDefinitions());

    /// <summary>The Godot version knew no natural names, so its regions are compared without.</summary>
    private static readonly WorldDefinitions GodotDefinitions = WorldDefinitions.Parse(Reference.WithoutNaturalNames());

    /// <summary>The gate of porting step 2: all 13 layers are the same as in the Godot version.</summary>
    [Theory]
    [InlineData(12345, 129)]
    [InlineData(2026, 129)]
    [InlineData(777, 257)]
    public void Land_matches_the_golden_worlds(long seed, int size)
    {
        using var golden = JsonDocument.Parse(File.ReadAllText(Reference.GoldenFile));
        JsonElement expected = golden.RootElement.GetProperty("worlds").GetProperty($"{seed}_{size}");
        WorldMap map = WorldGenerator.Generate(new WorldSettings(seed, size), GodotDefinitions);
        Assert.Equal(
            expected.GetProperty("layers").EnumerateObject().Select(l => $"{l.Name} {l.Value.GetString()}").Order(StringComparer.Ordinal),
            map.Layers.Select(l => $"{l.Name} {ContentHash.OfLayer(l.Values)}").Order(StringComparer.Ordinal));
        JsonElement tables = expected.GetProperty("tables");
        Assert.Equal(tables.GetProperty("region").GetString(), ContentHash.OfTable("region", WorldRows.Regions(map)));
        Assert.Equal(tables.GetProperty("cell_resource").GetString(), ContentHash.OfTable("cell_resource", WorldRows.Deposits(map)));
    }

    /// <summary>Other seeds, sizes, land shares and climates, and worlds that needed more than one attempt.</summary>
    [Fact]
    public void Land_matches_the_Godot_version_for_many_other_settings()
    {
        using var reference = JsonDocument.Parse(File.ReadAllText(Reference.WorldsFile));
        var expected = reference.RootElement.GetProperty("worlds").EnumerateObject().ToArray();
        Assert.True(expected.Length > 100);
        string[] different = [.. expected.AsParallel().AsOrdered().Where(w => !Matches(w)).Select(w => w.Name)];
        Assert.Empty(different);
    }

    [Fact]
    public void Cells_match_the_grid_of_a_whole_world()
    {
        WorldPackage world = WorldPackageFolder.Read(Reference.World);
        WorldMap map = WorldGenerator.Generate(new WorldSettings(12345), Definitions);
        Assert.Equal(world.Cells, map.ToCells());
    }

    [Fact]
    public void Broken_definitions_say_which_file_is_wrong()
    {
        var files = new Dictionary<string, string>(Reference.ReadDefinitions());
        files["geology"] = files["geology"].Replace("\"id\": 0", "\"id\": 0.5");
        Assert.Contains("geology.json", Assert.Throws<DefinitionException>(() => WorldDefinitions.Parse(files)).Message);
        files.Remove("biomes");
        Assert.Contains("biomes.json", Assert.Throws<DefinitionException>(() => WorldDefinitions.Parse(files)).Message);
    }

    private static bool Matches(JsonProperty world)
    {
        WorldMap map = WorldGenerator.Generate(Reference.SettingsOf(world.Name), GodotDefinitions);
        string grid = Convert.ToHexStringLower(SHA256.HashData(MemoryMarshal.AsBytes<GridCell>(map.ToCells())))[..16];
        return map.Attempt == world.Value.GetProperty("attempt").GetInt32()
            && grid == world.Value.GetProperty("grid").GetString()
            && ContentHash.OfTable("region", WorldRows.Regions(map)) == world.Value.GetProperty("region").GetString()
            && ContentHash.OfTable("cell_resource", WorldRows.Deposits(map)) == world.Value.GetProperty("cell_resource").GetString();
    }
}
