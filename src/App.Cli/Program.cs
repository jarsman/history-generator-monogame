using System.Diagnostics;
using System.Globalization;
using HistoryGen.Core.Definitions;
using HistoryGen.Core.History;
using HistoryGen.Core.Random;
using HistoryGen.Core.Schema;
using HistoryGen.Core.World;
using HistoryGen.Package;

const string Usage = """
    historygen verify <world folder>
        Reads a world package and checks its data against its content hash.
    historygen terrain <seed> [size]
        Makes the land of a world and prints a summary and the hash of every layer.
    historygen backstory <seed> [size]
        Makes the land and its past, and prints a summary and the hash of every table.
        The seed is a number or any text. The size is 129 unless given.
    """;

switch (args)
{
    case ["verify", string folder]:
        return Verify(folder);
    case ["terrain" or "backstory", string seed, .. string[] rest] when ReadSize(rest) is { } size:
        return args[0] == "terrain" ? Terrain(seed, size) : Past(seed, size);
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

static int? ReadSize(string[] rest) => rest switch
{
    [] => 129,
    [string text] when int.TryParse(text, CultureInfo.InvariantCulture, out int size) && size is >= 65 and <= 1025 => size,
    _ => null,
};

static Dictionary<string, string> ReadDefinitions() =>
    Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "data", "defs"), "*.json")
        .ToDictionary(f => Path.GetFileNameWithoutExtension(f), File.ReadAllText);

static WorldMap MakeLand(string seed, int size, WorldDefinitions definitions) =>
    WorldGenerator.Generate(new WorldSettings(SeedStreams.SeedFromText(seed), size), definitions);

static int Terrain(string seed, int size)
{
    WorldDefinitions definitions = WorldDefinitions.Parse(ReadDefinitions());
    var clock = Stopwatch.StartNew();
    WorldMap map = MakeLand(seed, size, definitions);
    clock.Stop();

    Console.WriteLine($"Seed {map.Settings.Seed}, {size} x {size} cells, made in {clock.ElapsedMilliseconds} ms, {map.Attempt} attempts rejected");
    Console.WriteLine($"{map.Regions.Count} regions, {map.Rivers.Lakes} lakes, {map.Rivers.RiverCells} river cells, "
        + $"{map.Rivers.RiverMouths} river mouths, {map.Deposits.Count} deposits");
    foreach ((string name, int[] layer) in map.Layers)
    {
        Console.WriteLine($"  {name,-14} {ContentHash.OfLayer(layer)}");
    }
    return 0;
}

static int Past(string seed, int size)
{
    Dictionary<string, string> files = ReadDefinitions();
    WorldDefinitions world = WorldDefinitions.Parse(files);
    HistoryDefinitions history = HistoryDefinitions.Parse(files);
    var clock = Stopwatch.StartNew();
    WorldMap map = MakeLand(seed, size, world);
    long landTime = clock.ElapsedMilliseconds;
    HistoryState state = Backstory.Write(map, history);
    clock.Stop();

    Console.WriteLine($"Seed {map.Settings.Seed}, {size} x {size} cells: land in {landTime} ms, "
        + $"{state.Scale.Depth} years of backstory in {clock.ElapsedMilliseconds - landTime} ms");
    Console.WriteLine($"{state.LivingRealms.Count} living and {state.FallenRealms.Count} fallen realms, "
        + $"{state.Sites.Count} sites, {state.Sites.Count(s => s.IsRuined)} of them ruined, {state.Figures.Count} figures, "
        + $"{state.Events.Count} events, {state.Wars.Count} wars, {state.Artifacts.Count} artifacts, {state.StorySeeds.Count} story seeds");
    foreach ((string name, IReadOnlyList<DbValue[]> rows) in HistoryRows.Build(state).Where(t => t.Value.Count > 0))
    {
        Console.WriteLine($"  {name,-18} {rows.Count,6} rows  {ContentHash.OfTable(rows)}");
    }
    return 0;
}
