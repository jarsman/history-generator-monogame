namespace HistoryGen.Tests;

/// <summary>Files made by the Godot version (generator 0.10.0), copied next to the tests.</summary>
internal static class Reference
{
    public static string GoldenFile { get; } = Path.Combine(AppContext.BaseDirectory, "reference", "golden.json");

    /// <summary>Hashes of the land of about a hundred worlds, with other seeds, sizes, land shares and climates.</summary>
    public static string WorldsFile { get; } = Path.Combine(AppContext.BaseDirectory, "reference", "worlds.json");

    /// <summary>A whole world package: seed 12345, 129 x 129 cells.</summary>
    public static string World { get; } = Path.Combine(AppContext.BaseDirectory, "reference", "world_12345_129");

    public static string Definitions { get; } = Path.Combine(AppContext.BaseDirectory, "data", "defs");

    /// <summary>The definition files by name, as in a world package.</summary>
    public static IReadOnlyDictionary<string, string> ReadDefinitions() =>
        Directory.GetFiles(Definitions, "*.json").ToDictionary(f => Path.GetFileNameWithoutExtension(f), File.ReadAllText);
}
