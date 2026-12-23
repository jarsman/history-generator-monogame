using System.Diagnostics;
using System.Globalization;
using HistoryGen.Core.Definitions;
using HistoryGen.Core.Random;
using HistoryGen.Core.World;
using HistoryGen.Package;

const string Usage = """
    historygen verify <world folder>
        Reads a world package and checks its data against its content hash.
    historygen terrain <seed> [size]
        Makes the land of a world and prints a summary and the hash of every layer.
        The seed is a number or any text. The size is 129 unless given.
    """;

switch (args)
{
    case ["verify", string folder]:
        return Verify(folder);
    case ["terrain", string seed]:
        return Terrain(seed, 129);
    case ["terrain", string seed, string sizeText]
        when int.TryParse(sizeText, CultureInfo.InvariantCulture, out int size) && size is >= 17 and <= 1025:
        return Terrain(seed, size);
    default:
        Console.Error.WriteLine(Usage);
        return 2;
}

static int Verify(string folder)
{
    try
    {
        WorldPackage world = WorldPackageFolder.Read(folder);
        string actual = world.ComputeContentHash();
        bool matches = actual == world.Manifest.ContentHash;
        Console.WriteLine($"Seed {world.Manifest.Seed}, {world.Manifest.WorldSize[0]} x {world.Manifest.WorldSize[1]} cells, "
            + $"{world.Tables.Values.Sum(rows => rows.Count)} rows in {world.Tables.Count} tables");
        Console.WriteLine(matches ? $"OK  {actual}" : $"DIFFERENT\n  manifest {world.Manifest.ContentHash}\n  data     {actual}");
        return matches ? 0 : 1;
    }
    catch (WorldPackageException e)
    {
        Console.Error.WriteLine(e.Message);
        return 1;
    }
}

static int Terrain(string seedText, int size)
{
    string folder = Path.Combine(AppContext.BaseDirectory, "data", "defs");
    WorldDefinitions definitions = WorldDefinitions.Parse(
        Directory.GetFiles(folder, "*.json").ToDictionary(f => Path.GetFileNameWithoutExtension(f), File.ReadAllText));
    var settings = new WorldSettings(SeedStreams.SeedFromText(seedText), size);

    var clock = Stopwatch.StartNew();
    WorldMap map = WorldGenerator.Generate(settings, definitions);
    clock.Stop();

    Console.WriteLine($"Seed {settings.Seed}, {size} x {size} cells, made in {clock.ElapsedMilliseconds} ms, {map.Attempt} attempts rejected");
    Console.WriteLine($"{map.Regions.Count} regions, {map.Rivers.Lakes} lakes, {map.Rivers.RiverCells} river cells, "
        + $"{map.Rivers.RiverMouths} river mouths, {map.Deposits.Count} deposits");
    foreach ((string name, int[] layer) in map.Layers)
    {
        Console.WriteLine($"  {name,-14} {ContentHash.OfLayer(layer)}");
    }
    return 0;
}
