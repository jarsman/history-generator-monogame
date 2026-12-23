using HistoryGen.Core.World;

namespace HistoryGen.Tests;

/// <summary>Files made by the Godot version (generator 0.10.0), copied next to the tests.</summary>
internal static class Reference
{
    public static string GoldenFile { get; } = Path.Combine(AppContext.BaseDirectory, "reference", "golden.json");

    /// <summary>Hashes of the land of about a hundred worlds, with other seeds, sizes, land shares and climates.</summary>
    public static string WorldsFile { get; } = Path.Combine(AppContext.BaseDirectory, "reference", "worlds.json");

    /// <summary>Hashes of about 160 worlds that have a backstory and no chronicle.</summary>
    public static string BackstoriesFile { get; } = Path.Combine(AppContext.BaseDirectory, "reference", "backstories.json");

    /// <summary>Hashes of 158 worlds with a chronicle. The names have the number of years as a fifth part.</summary>
    public static string ChroniclesFile { get; } = Path.Combine(AppContext.BaseDirectory, "reference", "chronicles.json");

    /// <summary>Hashes of the texts of 59 worlds in three languages.</summary>
    public static string LegendsFile { get; } = Path.Combine(AppContext.BaseDirectory, "reference", "legends.json");

    /// <summary>A whole world package: seed 12345, 129 x 129 cells.</summary>
    public static string World { get; } = Path.Combine(AppContext.BaseDirectory, "reference", "world_12345_129");

    public static string Definitions { get; } = Path.Combine(AppContext.BaseDirectory, "data", "defs");

    /// <summary>The definition files by name, as in a world package.</summary>
    public static IReadOnlyDictionary<string, string> ReadDefinitions() =>
        Directory.GetFiles(Definitions, "*.json").ToDictionary(f => Path.GetFileNameWithoutExtension(f), File.ReadAllText);

    public static string ReadLocale(string language) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "locale", language + ".po"));

    /// <summary>The settings in the name of a reference world: seed_size_landpercent_tempoffset.</summary>
    public static WorldSettings SettingsOf(string name)
    {
        string[] parts = name.Split('_');
        return new WorldSettings(long.Parse(parts[0]), int.Parse(parts[1]), int.Parse(parts[2]), int.Parse(parts[3]));
    }
}
