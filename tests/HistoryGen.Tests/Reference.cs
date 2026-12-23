namespace HistoryGen.Tests;

/// <summary>Files made by the Godot version (generator 0.10.0), copied next to the tests.</summary>
internal static class Reference
{
    public static string GoldenFile { get; } = Path.Combine(AppContext.BaseDirectory, "reference", "golden.json");

    /// <summary>A whole world package: seed 12345, 129 x 129 cells.</summary>
    public static string World { get; } = Path.Combine(AppContext.BaseDirectory, "reference", "world_12345_129");

    public static string Definitions { get; } = Path.Combine(AppContext.BaseDirectory, "data", "defs");
}
