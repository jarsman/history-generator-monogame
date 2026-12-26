using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using HistoryGen.Core.History;
using HistoryGen.Core.Schema;
using HistoryGen.Core.World;
using HistoryGen.Package;

namespace HistoryGen.Tests;

/// <summary>
/// What known worlds are like, copied next to the tests. The land is that of the Godot
/// version (generator 0.10.0). The history was too, until this version corrected its
/// contradictions; now this version writes it.
/// </summary>
/// <remarks>
/// Any difference fails the tests. Run them once with UPDATE_REFERENCE=1 when the texts are meant to change, and commit
/// the changed file. The histories of 1.0 are frozen: their files are only written anew for a generator with another major version.
/// </remarks>
internal static class Reference
{
    private static readonly bool IsUpdating = Environment.GetEnvironmentVariable("UPDATE_REFERENCE") == "1";

    public static string GoldenFile { get; } = Path.Combine(AppContext.BaseDirectory, "reference", "golden.json");

    /// <summary>Hashes of the land of about a hundred worlds, with other seeds, sizes, land shares and climates.</summary>
    public static string WorldsFile { get; } = Path.Combine(AppContext.BaseDirectory, "reference", "worlds.json");

    /// <summary>Hashes of 162 worlds that have a backstory and no chronicle.</summary>
    public static string BackstoriesFile { get; } = Path.Combine(AppContext.BaseDirectory, "reference", "backstories.json");

    /// <summary>Hashes of 164 worlds with a chronicle. The names have the number of years as a fifth part.</summary>
    public static string ChroniclesFile { get; } = Path.Combine(AppContext.BaseDirectory, "reference", "chronicles.json");

    /// <summary>Hashes of the texts of 61 worlds in three languages.</summary>
    public static string LegendsFile { get; } = Path.Combine(AppContext.BaseDirectory, "reference", "legends.json");

    /// <summary>A whole world package: seed 12345, 129 x 129 cells.</summary>
    public static string World { get; } = Path.Combine(AppContext.BaseDirectory, "reference", "world_12345_129");

    public static string Definitions { get; } = Path.Combine(AppContext.BaseDirectory, "data", "defs");

    /// <summary>The definition files by name, as in a world package.</summary>
    public static IReadOnlyDictionary<string, string> ReadDefinitions() =>
        Directory.GetFiles(Definitions, "*.json").ToDictionary(f => Path.GetFileNameWithoutExtension(f), File.ReadAllText);

    public static string ReadLocale(string language) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "locale", language + ".po"));

    /// <summary>Compares each world of a reference file with what is made now, or writes the file anew.</summary>
    /// <param name="describe">Makes the hashes of a world. It gets what is in the file, to know which ones.</param>
    /// <param name="isFrozen">Whether every 1.x has to give the same.</param>
    public static void AssertUnchanged(string file, int leastWorlds, Func<string, JsonObject, JsonObject> describe, bool isFrozen = true)
    {
        var reference = JsonNode.Parse(File.ReadAllText(file))!.AsObject();
        KeyValuePair<string, JsonNode?>[] worlds = [.. reference["worlds"]!.AsObject()];
        Assert.True(worlds.Length >= leastWorlds);
        (string Name, JsonObject Now)[] made =
            [.. worlds.AsParallel().AsOrdered().Select(w => (w.Key, describe(w.Key, w.Value!.AsObject())))];
        if (IsUpdating && !(isFrozen && IsOfThisHistory(reference["generator_version"]!.GetValue<string>())))
        {
            IEnumerable<string> lines = made.Select(w => $"    {JsonSerializer.Serialize(w.Name)}: {w.Now.ToJsonString()}");
            File.WriteAllText(Path.Combine(SourceFolder(), Path.GetFileName(file)),
                $"{{\n  \"comment\": {reference["comment"]!.ToJsonString()},\n  \"generator_version\": \"{WorldBuilder.GeneratorVersion}\",\n"
                + $"  \"worlds\": {{\n{string.Join(",\n", lines)}\n  }}\n}}\n");
            return;
        }
        Assert.Empty(made.Zip(worlds).SelectMany(w => DifferencesIn(w.First.Name, w.Second.Value!, w.First.Now)));
    }

    /// <param name="withTables">Also the hash of each table that has rows, to find what differs.</param>
    public static JsonObject HashesOf(
        HistoryState state, IReadOnlyDictionary<string, IReadOnlyList<DbValue[]>> tables, bool withTables)
    {
        var hashes = new JsonObject { ["content_hash"] = ContentHash.Compute(state.Map.ToCells(), tables)[ContentHash.Prefix.Length..] };
        if (withTables)
        {
            hashes["tables"] = new JsonObject(tables.Where(t => t.Value.Count > 0 && WorldSchema.Tables.Single(s => s.Name == t.Key).Since is null).OrderBy(t => t.Key, StringComparer.Ordinal)
                .Select(t => KeyValuePair.Create(t.Key, (JsonNode?)ContentHash.OfTable(t.Key, t.Value))));
        }
        return hashes;
    }

    /// <summary>Writes the reference world anew, if asked to.</summary>
    public static void UpdateWorld(Func<WorldPackage> make)
    {
        if (IsUpdating && !IsOfThisHistory(JsonNode.Parse(File.ReadAllText(Path.Combine(World, "manifest.json")))!["generator_version"]!.GetValue<string>()))
        {
            WorldPackageFolder.Write(Path.Combine(SourceFolder(), Path.GetFileName(World)), make());
            WorldPackageFolder.Write(World, make());
        }
    }

    private static bool IsOfThisHistory(string generator) => WorldVersions.HistoryOf(generator) == WorldVersions.HistoryOf(WorldBuilder.GeneratorVersion);

    private static IEnumerable<string> DifferencesIn(string path, JsonNode? expected, JsonNode? actual) =>
        expected is JsonObject before && actual is JsonObject after
            ? before.Select(p => p.Key).Union(after.Select(p => p.Key)).SelectMany(k => DifferencesIn($"{path} {k}", before[k], after[k]))
            : JsonNode.DeepEquals(expected, actual) ? [] : [path];

    private static string SourceFolder([CallerFilePath] string thisFile = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(thisFile)!, "..", "reference"));

    /// <summary>The settings in the name of a reference world: seed_size_landpercent_tempoffset.</summary>
    public static WorldSettings SettingsOf(string name)
    {
        string[] parts = name.Split('_');
        return new WorldSettings(long.Parse(parts[0]), int.Parse(parts[1]), int.Parse(parts[2]), int.Parse(parts[3]));
    }

    /// <summary>The definitions as they were before people had names like Edmund.</summary>
    public static Dictionary<string, string> WithoutNaturalNames()
    {
        var files = new Dictionary<string, string>(ReadDefinitions());
        JsonNode names = JsonNode.Parse(files["names"])!;
        Assert.True(names.AsObject().Remove("natural"));
        files["names"] = names.ToJsonString();
        return files;
    }
}
