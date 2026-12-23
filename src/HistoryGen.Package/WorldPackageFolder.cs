using System.Text.Json;
using HistoryGen.Core.Schema;
using HistoryGen.Core.World;

namespace HistoryGen.Package;

/// <summary>
/// Reads and writes a world package folder: manifest.json, grid.bin,
/// world.histdb and defs/. Worlds made by the Godot version open here too.
/// </summary>
public static class WorldPackageFolder
{
    private const string ManifestFile = "manifest.json";
    private const string GridFileName = "grid.bin";
    private const string DatabaseFile = "world.histdb";
    private const string DefinitionsFolder = "defs";

    /// <summary>Throws WorldPackageException if the package is missing, damaged or of another format.</summary>
    public static WorldPackage Read(string folder)
    {
        try
        {
            Manifest manifest = Manifest.Parse(File.ReadAllText(Path.Combine(folder, ManifestFile)));
            RequireKnownFormat(manifest.FormatVersion);
            GridCell[] cells = GridFile.Read(File.ReadAllBytes(Path.Combine(folder, GridFileName)), out int width, out int height);
            if (!manifest.WorldSize.AsSpan().SequenceEqual([width, height]))
            {
                throw new WorldPackageException($"The manifest and grid.bin disagree about the size of the world ({width} x {height}).");
            }
            return new WorldPackage
            {
                Manifest = manifest,
                Cells = cells,
                Tables = WorldDatabase.Read(Path.Combine(folder, DatabaseFile)),
                Definitions = Directory.EnumerateFiles(Path.Combine(folder, DefinitionsFolder), "*.json")
                    .ToDictionary(f => Path.GetFileNameWithoutExtension(f), File.ReadAllText),
            };
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            throw new WorldPackageException($"The world in {folder} cannot be read: {e.Message}", e);
        }
    }

    /// <summary>
    /// Writes a package, replacing one that is there. The manifest is written
    /// last, so a folder without one is a package that was never finished.
    /// </summary>
    public static void Write(string folder, WorldPackage world)
    {
        string definitions = Path.Combine(folder, DefinitionsFolder);
        string manifest = Path.Combine(folder, ManifestFile);
        Directory.CreateDirectory(definitions);
        File.Delete(manifest);

        int[] size = world.Manifest.WorldSize;
        File.WriteAllBytes(Path.Combine(folder, GridFileName), GridFile.Write(world.Cells, size[0], size[1]));
        WorldDatabase.Write(Path.Combine(folder, DatabaseFile), world.Tables);
        foreach ((string name, string text) in world.Definitions)
        {
            File.WriteAllText(Path.Combine(definitions, name + ".json"), text);
        }
        File.WriteAllText(manifest, world.Manifest.ToJson());
    }

    /// <summary>
    /// Before 1.0 every minor version may change the tables, so only the same
    /// major and minor version can be read.
    /// </summary>
    private static void RequireKnownFormat(string format)
    {
        if (!Version.TryParse(format, out Version? found) || Version.Parse(WorldSchema.FormatVersion) is var known
            && (found.Major != known.Major || found.Minor != known.Minor))
        {
            throw new WorldPackageException($"The world has format {format}; this version reads format {WorldSchema.FormatVersion}.");
        }
    }
}
