using System.Diagnostics;
using System.Globalization;
using System.Text;
using HistoryGen.Core.Chronicles;
using HistoryGen.Core.Definitions;
using HistoryGen.Core.History;
using HistoryGen.Core.Legends;
using HistoryGen.Core.Random;
using HistoryGen.Core.Schema;
using HistoryGen.Core.World;
using HistoryGen.Package;

const string Usage = """
    historygen generate <seed> <world folder> [size]
        Makes a whole world with 50 years of history, and writes it to a folder.
    historygen legends <world folder> [language]
        Prints the history of a world as Markdown, in en, zh_Hans or id (en unless given).
    historygen verify <world folder>
        Reads a world package and checks its data against its content hash.
    historygen terrain <seed> [size]
        Makes the land of a world and prints a summary and the hash of every layer.
    historygen backstory <seed> [size]
        Makes the land and its past, and prints a summary and the hash of every table.
    historygen chronicle <seed> [size]
        Makes the land and its past, plays 50 years of history, and prints the same.

    The seed is a number or any text. The size is 129 (Small), 257 (Medium) or 513 (Large)
    or anything from 65 to 1025, and 129 unless given.
    """;

switch (args)
{
    case ["generate", string seed, string folder, .. string[] rest] when ReadSize(rest) is { } size:
        return Generate(seed, folder, size);
    case ["legends", string folder]:
        return PrintLegends(folder, Phrasebook.Languages[0]);
    case ["legends", string folder, string language] when Phrasebook.Languages.Contains(language):
        return PrintLegends(folder, language);
    case ["verify", string folder]:
        return Verify(folder);
    case ["terrain", string seed, .. string[] rest] when ReadSize(rest) is { } size:
        return Terrain(seed, size);
    case ["backstory" or "chronicle", string seed, .. string[] rest] when ReadSize(rest) is { } size:
        return Past(seed, size, withChronicle: args[0] == "chronicle");
    default:
        Console.Error.WriteLine(Usage);
        return 2;
}

static int Generate(string seed, string folder, int size)
{
    var clock = Stopwatch.StartNew();
    WorldPackage world = WorldBuilder.Build(new WorldSettings(SeedStreams.SeedFromText(seed), size), ReadDefinitions());
    WorldPackageFolder.Write(folder, world);
    Console.WriteLine($"Seed {world.Manifest.Seed} written to {folder} in {clock.ElapsedMilliseconds} ms");
    Console.WriteLine($"Content hash {world.Manifest.ContentHash}");
    return 0;
}

static int PrintLegends(string folder, string language)
{
    try
    {
        // The world brings its own definitions, so an old world is told by the rules it was made with.
        WorldPackage world = WorldPackageFolder.Read(folder);
        Phrasebook phrases = Phrasebook.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "locale", language + ".po")));
        var book = new LegendBook(new Facts(world.Tables), HistoryDefinitions.Parse(world.Definitions), phrases);
        Console.OutputEncoding = Encoding.UTF8;
        Console.Write(LegendDocument.Write(book, long.Parse(world.Manifest.Seed, CultureInfo.InvariantCulture)));
        return 0;
    }
    catch (WorldPackageException e)
    {
        Console.Error.WriteLine(e.Message);
        return 1;
    }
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

static int Past(string seed, int size, bool withChronicle)
{
    Dictionary<string, string> files = ReadDefinitions();
    WorldDefinitions world = WorldDefinitions.Parse(files);
    HistoryDefinitions history = HistoryDefinitions.Parse(files);
    var clock = Stopwatch.StartNew();
    WorldMap map = MakeLand(seed, size, world);
    long landTime = clock.ElapsedMilliseconds;
    HistoryState state = Backstory.Write(map, history);
    long pastTime = clock.ElapsedMilliseconds - landTime;
    if (withChronicle)
    {
        Chronicle.Run(state);
    }
    clock.Stop();

    Console.WriteLine($"Seed {map.Settings.Seed}, {size} x {size} cells: land in {landTime} ms, "
        + $"{state.Scale.Depth} years of backstory in {pastTime} ms"
        + (withChronicle ? $", {Chronicle.DefaultYears} years of chronicle in {clock.ElapsedMilliseconds - landTime - pastTime} ms" : ""));
    Console.WriteLine($"{state.LivingRealms.Count} living and {state.FallenRealms.Count} fallen realms, "
        + $"{state.Sites.Count} sites, {state.Sites.Count(s => s.IsRuined)} of them ruined, {state.Figures.Count} figures, "
        + $"{state.Events.Count} events, {state.Collections.Count} wars, {state.Artifacts.Count} artifacts, {state.StorySeeds.Count} story seeds");
    IReadOnlyDictionary<string, IReadOnlyList<DbValue[]>> tables = HistoryRows.Build(state);
    foreach ((string name, IReadOnlyList<DbValue[]> rows) in tables.Where(t => t.Value.Count > 0))
    {
        Console.WriteLine($"  {name,-18} {rows.Count,6} rows  {ContentHash.OfTable(rows)}");
    }
    Console.WriteLine($"Content hash {ContentHash.Compute(map.ToCells(), tables)}");
    return 0;
}
