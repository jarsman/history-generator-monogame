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
                Tables = WorldDatabase.Read(Path.Combine(folder, DatabaseFile), manifest.FormatVersion),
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
    /// Writes a package, replacing one that is there. The new package is built whole in a sibling
    /// folder, manifest last, and only then swapped in: a crash leaves either the old package or the
    /// new one, never a half-written one. Building in a fresh folder also drops definitions the
    /// world no longer has, so none linger to be read back as its rules.
    /// </summary>
    public static void Write(string folder, WorldPackage world)
    {
        string full = Path.GetFullPath(folder);
        string parent = Path.GetDirectoryName(full)!;
        string name = Path.GetFileName(full);
        string staging = Path.Combine(parent, $".{name}.new-{Guid.NewGuid():N}");
        string backup = Path.Combine(parent, $".{name}.old-{Guid.NewGuid():N}");
        try
        {
            WritePackage(staging, world);
            bool hadOld = Directory.Exists(full);
            if (hadOld)
            {
                Directory.Move(full, backup);
            }
            try
            {
                Directory.Move(staging, full);
            }
            catch
            {
                if (hadOld)
                {
                    Directory.Move(backup, full);
                }
                throw;
            }
            if (hadOld)
            {
                Directory.Delete(backup, recursive: true);
            }
        }
        finally
        {
            if (Directory.Exists(staging))
            {
                Directory.Delete(staging, recursive: true);
            }
        }
    }

    /// <summary>Builds a whole package in an empty folder. The manifest is written last, so a folder without one was never finished.</summary>
    private static void WritePackage(string folder, WorldPackage world)
    {
        string definitions = Path.Combine(folder, DefinitionsFolder);
        Directory.CreateDirectory(definitions);

        int[] size = world.Manifest.WorldSize;
        File.WriteAllBytes(Path.Combine(folder, GridFileName), GridFile.Write(world.Cells, size[0], size[1]));
        WorldDatabase.Write(Path.Combine(folder, DatabaseFile), world.Tables);
        foreach ((string name, string text) in world.Definitions)
        {
            File.WriteAllText(Path.Combine(definitions, name + ".json"), text);
        }
        File.WriteAllText(Path.Combine(folder, ManifestFile), world.Manifest.ToJson());
    }

    private static void RequireKnownFormat(string format)
    {
        if (!WorldVersions.CanRead(WorldSchema.FormatVersion, format))
        {
            throw new WorldPackageException($"The world has format {format}; this version reads format {WorldSchema.FormatVersion}.");
        }
    }
}
