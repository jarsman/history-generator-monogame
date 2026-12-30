using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using HistoryGen.Core.Schema;
using HistoryGen.Core.World;
using HistoryGen.Package;

namespace HistoryGen.Tests;

public sealed class PackageTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("historygen-test-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    static PackageTests() =>
        Reference.UpdateWorld(() => WorldBuilder.Build(new WorldSettings(12345), Reference.ReadDefinitions()));

    [Fact]
    public void A_saved_world_has_the_content_hash_of_its_manifest()
    {
        WorldPackage world = WorldPackageFolder.Read(Reference.World);
        Assert.Equal(world.Manifest.ContentHash, world.ComputeContentHash());
    }

    [Fact]
    public void Every_table_matches_its_known_hash()
    {
        WorldPackage world = WorldPackageFolder.Read(Reference.World);
        using var reference = JsonDocument.Parse(File.ReadAllText(Reference.ChroniclesFile));
        var expected = reference.RootElement.GetProperty("worlds").GetProperty("12345_129_40_0_50").GetProperty("tables")
            .EnumerateObject().ToDictionary(t => t.Name, t => t.Value.GetString());
        Assert.Equal(expected, world.Tables.Where(t => t.Value.Count > 0).ToDictionary(t => t.Key, t => (string?)ContentHash.OfTable(t.Key, t.Value)));
    }

    [Fact]
    public void The_terrain_in_a_saved_world_is_the_terrain_we_make()
    {
        WorldPackage world = WorldPackageFolder.Read(Reference.World);
        int[] elevation = Heightmap.Generate(12345, 129, landPercent: 40);
        Assert.Equal(elevation, world.Cells.Select(c => (int)c.Elevation));
    }

    [Fact]
    public void A_world_written_by_us_reads_back_the_same()
    {
        WorldPackage original = WorldPackageFolder.Read(Reference.World);
        WorldPackageFolder.Write(_folder, original);
        WorldPackageFolder.Write(_folder, original); // replacing a package works too
        WorldPackage copy = WorldPackageFolder.Read(_folder);

        Assert.Equal(original.Manifest.ContentHash, copy.ComputeContentHash());
        Assert.Equal(original.Definitions, copy.Definitions);
        Assert.True(JsonNode.DeepEquals(ManifestOf(Reference.World), ManifestOf(_folder)), "the manifests differ");
    }

    /// <summary>The whole package is the same as the saved one: data, definitions and manifest. Only the versions go up.</summary>
    [Fact]
    public void A_world_made_by_us_is_the_same_package()
    {
        WorldPackageFolder.Write(_folder, WorldBuilder.Build(new WorldSettings(12345), Reference.ReadDefinitions()));
        WorldPackage copy = WorldPackageFolder.Read(_folder);
        Assert.Equal(copy.Manifest.ContentHash, copy.ComputeContentHash());
        JsonNode? theirs = ManifestOf(Reference.World);
        JsonNode? ours = ManifestOf(_folder);
        foreach (string version in new[] { "format_version", "generator_version" })
        {
            theirs![version] = ours![version]!.DeepClone();
        }
        Assert.True(JsonNode.DeepEquals(theirs, ours), "the manifests differ");
    }

    [Fact]
    public void The_world_uses_the_definition_files_of_this_repository()
    {
        WorldPackage world = WorldPackageFolder.Read(Reference.World);
        var ours = Directory.EnumerateFiles(Reference.Definitions, "*.json")
            .ToDictionary(f => Path.GetFileNameWithoutExtension(f), File.ReadAllText);
        Assert.Equal(ours, world.Definitions);
    }

    [Fact]
    public void Changed_data_changes_the_hash()
    {
        WorldPackage world = WorldPackageFolder.Read(Reference.World);
        world.Cells[500] = world.Cells[500] with { Fertility = (byte)(world.Cells[500].Fertility ^ 1) };
        Assert.NotEqual(world.Manifest.ContentHash, world.ComputeContentHash());
    }

    [Fact]
    public void An_unfinished_package_is_refused() =>
        Assert.Throws<WorldPackageException>(() => WorldPackageFolder.Read(_folder));

    [Fact]
    public void Another_format_is_refused()
    {
        WorldPackage world = WorldPackageFolder.Read(Reference.World);
        WorldPackageFolder.Write(_folder, world);
        string manifest = Path.Combine(_folder, "manifest.json");
        File.WriteAllText(manifest, File.ReadAllText(manifest).Replace($"\"format_version\": \"{WorldSchema.FormatVersion}\"", "\"format_version\": \"0.99.0\""));
        var e = Assert.Throws<WorldPackageException>(() => WorldPackageFolder.Read(_folder));
        Assert.Contains("0.99.0", e.Message);
    }

    [Fact]
    public void A_seed_that_is_no_number_is_refused()
    {
        WorldPackageFolder.Write(_folder, WorldPackageFolder.Read(Reference.World));
        string manifest = Path.Combine(_folder, "manifest.json");
        File.WriteAllText(manifest, File.ReadAllText(manifest).Replace("\"seed\": \"12345\"", "\"seed\": \"12e45\""));
        var e = Assert.Throws<WorldPackageException>(() => WorldPackageFolder.Read(_folder));
        Assert.Contains("12e45", e.Message);
    }

    [Fact]
    public void A_damaged_grid_is_refused()
    {
        byte[] file = File.ReadAllBytes(Path.Combine(Reference.World, "grid.bin"));
        Assert.Throws<WorldPackageException>(() => GridFile.Read(file.AsSpan(0, 10), out _, out _));
        Assert.Throws<WorldPackageException>(() => GridFile.Read(file.AsSpan(0, file.Length / 2), out _, out _));
        byte[] huge = [.. file];
        huge[10] = 255; // a width of millions
        Assert.Throws<WorldPackageException>(() => GridFile.Read(huge, out _, out _));
    }

    [Fact]
    public void A_grid_whose_frame_disagrees_with_its_header_is_refused()
    {
        byte[] file = File.ReadAllBytes(Path.Combine(Reference.World, "grid.bin"));
        byte[] lying = [.. file];
        const uint side = 200; // 200 x 200 x 24 = 960000 bytes, but the frame declares 399384
        BinaryPrimitives.WriteUInt32LittleEndian(lying.AsSpan(8), side);
        BinaryPrimitives.WriteUInt32LittleEndian(lying.AsSpan(12), side);
        BinaryPrimitives.WriteUInt32LittleEndian(lying.AsSpan(20), side * side * 24u);
        var e = Assert.Throws<WorldPackageException>(() => GridFile.Read(lying, out _, out _));
        Assert.Contains("declares", e.Message);
    }

    [Fact]
    public void A_damaged_database_is_refused()
    {
        WorldPackageFolder.Write(_folder, WorldPackageFolder.Read(Reference.World));
        File.WriteAllText(Path.Combine(_folder, "world.histdb"), "not a database, whatever its name says");
        Assert.Throws<WorldPackageException>(() => WorldPackageFolder.Read(_folder));
    }

    [Fact]
    public void Rows_are_written_the_way_Godot_writes_them()
    {
        var text = new StringBuilder();
        CanonicalJson.AppendRow(text, [1, "a\"b\\c\n<é石>", DbValue.Null, -5]);
        Assert.Equal("[1,\"a\\\"b\\\\c\\n<é石>\",null,-5]", text.ToString());
    }

    [Fact]
    public void A_rewrite_drops_definitions_the_world_no_longer_has()
    {
        WorldPackage world = WorldPackageFolder.Read(Reference.World);
        WorldPackageFolder.Write(_folder, world);
        File.WriteAllText(Path.Combine(_folder, "defs", "stale.json"), "{\"version\":1}");
        WorldPackageFolder.Write(_folder, world);
        Assert.False(File.Exists(Path.Combine(_folder, "defs", "stale.json")));
        Assert.Equal(world.Definitions, WorldPackageFolder.Read(_folder).Definitions);
    }

    [Fact]
    public void A_failed_write_leaves_the_old_package_readable()
    {
        WorldPackage world = WorldPackageFolder.Read(Reference.World);
        WorldPackageFolder.Write(_folder, world);
        var broken = new WorldPackage
        {
            Manifest = world.Manifest with { WorldSize = [world.Manifest.WorldSize[0] + 1, world.Manifest.WorldSize[1]] },
            Cells = world.Cells,
            Tables = world.Tables,
            Definitions = world.Definitions,
        };
        Assert.ThrowsAny<Exception>(() => WorldPackageFolder.Write(_folder, broken));
        WorldPackage still = WorldPackageFolder.Read(_folder);
        Assert.Equal(world.Manifest.ContentHash, still.Manifest.ContentHash);
    }

    [Fact]
    public void A_folder_may_end_with_a_slash()
    {
        WorldPackage world = WorldPackageFolder.Read(Reference.World);
        string folder = Path.Combine(_folder, "world");
        WorldPackageFolder.Write(folder + Path.DirectorySeparatorChar, world);
        WorldPackageFolder.Write(folder + Path.DirectorySeparatorChar, world); // replacing it too
        Assert.Equal(world.Manifest.ContentHash, WorldPackageFolder.Read(folder).ComputeContentHash());
        Assert.Equal([folder], Directory.GetFileSystemEntries(_folder));
    }

    /// <summary>A world replaces only a world. Whatever else is in the folder belongs to someone.</summary>
    [Theory]
    [InlineData("thesis.txt", false)]
    [InlineData("manifest.json", false)] // of another program
    [InlineData("defs/races.json", false)] // like the folder data/ of this repository
    [InlineData("notes.txt", true)]
    [InlineData("defs/notes.txt", true)]
    [InlineData("defs/old/races.json", true)]
    public void Files_that_are_no_world_are_not_deleted(string file, bool isBesideWorld)
    {
        WorldPackage world = WorldPackageFolder.Read(Reference.World);
        if (isBesideWorld)
        {
            WorldPackageFolder.Write(_folder, world);
        }
        string path = Path.Combine(_folder, file);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "mine");
        Assert.Throws<WorldPackageException>(() => WorldPackageFolder.Write(_folder, world));
        Assert.Equal("mine", File.ReadAllText(path));
    }

    private static JsonNode? ManifestOf(string folder) =>
        JsonNode.Parse(File.ReadAllText(Path.Combine(folder, "manifest.json")));
}
