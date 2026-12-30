using System.Globalization;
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
            if (!long.TryParse(manifest.Seed, CultureInfo.InvariantCulture, out _))
            {
                throw new WorldPackageException($"The seed in the manifest, \"{manifest.Seed}\", is no whole number.");
            }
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
    /// <exception cref="WorldPackageException">The folder holds something else than a world, which would be lost.</exception>
    public static void Write(string folder, WorldPackage world)
    {
        RequireReplaceable(folder);
        // "world/" is the folder "world". With the slash its name would be empty, and the new package would be built inside it.
        string full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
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

    /// <summary>
    /// Throws WorldPackageException if writing a world to a folder would delete anything but another world.
    /// A folder that is missing or empty is fine. Write asks this itself; ask it earlier to save the work of making the world.
    /// </summary>
    public static void RequireReplaceable(string folder)
    {
        if (!Directory.Exists(folder) || !Directory.EnumerateFileSystemEntries(folder).Any())
        {
            return;
        }
        // A manifest.json alone proves little, as other programs have files of that name.
        if (!File.Exists(Path.Combine(folder, ManifestFile)) || !File.Exists(Path.Combine(folder, GridFileName)))
        {
            throw new WorldPackageException($"The folder {folder} is not empty and holds no world, so nothing was written. Pick a new or empty folder.");
        }
        if (Directory.EnumerateFileSystemEntries(folder).FirstOrDefault(e => !IsPartOfPackage(e)) is { } other)
        {
            throw new WorldPackageException($"{other} is not part of the world in that folder and would be lost, so nothing was written. Move it, or pick another folder.");
        }
    }

    private static bool IsPartOfPackage(string entry) => Path.GetFileName(entry) switch
    {
        ManifestFile or GridFileName or DatabaseFile => File.Exists(entry),
        DefinitionsFolder => Directory.Exists(entry)
            && Directory.EnumerateFileSystemEntries(entry).All(d => File.Exists(d) && Path.GetExtension(d) == ".json"),
        _ => false,
    };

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
