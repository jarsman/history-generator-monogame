using System.Diagnostics;
using System.Globalization;
using System.Text;
using Game.Fate;
using HistoryGen.Core.Chronicles;
using HistoryGen.Core.Cities;
using HistoryGen.Core.Definitions;
using HistoryGen.Core.History;
using HistoryGen.Core.Legends;
using HistoryGen.Core.Random;
using HistoryGen.Core.Schema;
using HistoryGen.Core.World;
using HistoryGen.Package;
using HistoryGen.Package.Format;

const string Usage = """
    historygen generate <seed> <world folder> [size] [years]
        Makes a whole world with its history, and writes it to a folder.
        The folder must be new, empty or hold only a world, which is then replaced.
    historygen continue <world folder> <new world folder> <years>
        Makes the same world some years later. What happened before stays as it was.
    historygen legends <world folder> [language]
        Prints the history of a world as Markdown, in en, zh_Hans or id (en unless given).
    historygen tales <world folder> [language]
        Prints only the best stories that lie in that history, as Markdown.
    historygen city <world folder> <image.svg> [site] [language]
        Draws the plan of a city as its history made it. The site is its number in the table "site",
        and the largest capital unless given.
    historygen verify <world folder>
        Reads a world package and checks its data against its content hash.
    historygen check [worlds] [years]
        Makes worlds with the seeds 1, 2, 3, ... and looks for contradictions in their history,
        such as the dead who act. 100 worlds with 50 years, unless given.
    historygen terrain <seed> [size]
        Makes the land of a world and prints a summary and the hash of every layer.
    historygen backstory <seed> [size]
        Makes the land and its past, and prints a summary and the hash of every table.
    historygen chronicle <seed> [size] [years]
        Makes the land and its past, plays the history after it, and prints the same.
    historygen fate [worlds] [crossroads per visit]
        Plays the idle game in many worlds with simulated players, and prints how often each
        ending comes true. 100 worlds, and an answer to every crossroads at once, unless given.
    historygen format <docs folder> [worlds] [years]
        Writes the reference of the world format: world-format.md for people and world-format.json
        for tools. It adds the keys and events it finds in some worlds, 20 with 50 years unless given.

    The seed is a number or any text. The size is 129 (Small), 257 (Medium) or 513 (Large)
    or anything from 65 to 1025, and 129 unless given. A history has 50 to 1000 years, and 50
    unless given. A long one has the outline of a novel for about every 200 years.
    """;

switch (args)
{
    case ["generate", string seed, string folder, .. string[] rest] when ReadSizeAndYears(rest) is var (size, years):
        return Generate(seed, folder, size, years);
    case ["continue", string folder, string newFolder, string text] when int.TryParse(text, CultureInfo.InvariantCulture, out int more) && more is >= 1 and <= Chronicle.MostYears:
        return Continue(folder, newFolder, more);
    case ["format", string folder, .. string[] rest] when ReadCounts(rest.Length == 0 ? ["20"] : rest, Chronicle.DefaultYears, Chronicle.MostYears) is var (worlds, years):
        return WriteFormat(folder, worlds, years);
    case ["legends", string folder]:
        return Print(folder, Phrasebook.Languages[0], LegendDocument.Write);
    case ["legends", string folder, string language] when Phrasebook.Languages.Contains(language):
        return Print(folder, language, LegendDocument.Write);
    case ["tales", string folder]:
        return Print(folder, Phrasebook.Languages[0], LegendDocument.WriteTales);
    case ["tales", string folder, string language] when Phrasebook.Languages.Contains(language):
        return Print(folder, language, LegendDocument.WriteTales);
    case ["city", string folder, string file]:
        return DrawCity(folder, file, null, Phrasebook.Languages[0]);
    case ["city", string folder, string file, string number] when int.TryParse(number, CultureInfo.InvariantCulture, out int site):
        return DrawCity(folder, file, site, Phrasebook.Languages[0]);
    case ["city", string folder, string file, string number, string language]
        when int.TryParse(number, CultureInfo.InvariantCulture, out int site) && Phrasebook.Languages.Contains(language):
        return DrawCity(folder, file, site, language);
    case ["verify", string folder]:
        return Verify(folder);
    case ["check", .. string[] rest] when ReadCounts(rest, Chronicle.DefaultYears, Chronicle.MostYears) is var (worlds, years):
        return Check(worlds, years);
    case ["terrain", string seed, .. string[] rest] when ReadSize(rest) is { } size:
        return Terrain(seed, size);
    case ["backstory", string seed, .. string[] rest] when ReadSize(rest) is { } size:
        return Past(seed, size, null);
    case ["chronicle", string seed, .. string[] rest] when ReadSizeAndYears(rest) is var (size, years):
        return Past(seed, size, years);
    case ["fate", .. string[] rest] when ReadCounts(rest, 1, FateGame.MostWaiting) is var (worlds, visitEvery):
        return PlayFate(worlds, visitEvery);
    default:
        Console.Error.WriteLine(Usage);
        return 2;
}

static int Generate(string seed, string folder, int size, int years)
{
    try
    {
        WorldPackageFolder.RequireReplaceable(folder);
        var clock = Stopwatch.StartNew();
        WorldPackage world = WorldBuilder.Build(new WorldSettings(SeedStreams.SeedFromText(seed), size), ReadDefinitions(), years);
        WorldPackageFolder.Write(folder, world);
        Console.WriteLine($"Seed {world.Manifest.Seed} written to {folder} in {clock.ElapsedMilliseconds} ms");
        Console.WriteLine($"Content hash {world.Manifest.ContentHash}");
        return 0;
    }
    catch (WorldPackageException e)
    {
        Console.Error.WriteLine(e.Message);
        return 1;
    }
}

static int Continue(string folder, string newFolder, int years)
{
    try
    {
        WorldPackageFolder.RequireReplaceable(newFolder);
        WorldPackage world = WorldBuilder.Continue(WorldPackageFolder.Read(folder), years);
        WorldPackageFolder.Write(newFolder, world);
        Console.WriteLine($"Seed {world.Manifest.Seed} written to {newFolder}, now in year {world.Manifest.Calendar.NowYear}");
        return 0;
    }
    catch (WorldPackageException e)
    {
        Console.Error.WriteLine(e.Message);
        return 1;
    }
}

static int WriteFormat(string folder, int worlds, int years)
{
    Dictionary<string, string> definitions = ReadDefinitions();
    WorldDefinitions land = WorldDefinitions.Parse(definitions);
    HistoryDefinitions history = HistoryDefinitions.Parse(definitions);
    string file = Path.Combine(folder, "world-format.json");
    Vocabulary vocabulary = File.Exists(file) ? Vocabulary.Parse(File.ReadAllText(file)) : new Vocabulary();
    // A few worlds at a time, as long histories take much memory.
    foreach (int[] seeds in Enumerable.Range(1, worlds).Chunk(Environment.ProcessorCount))
    {
        foreach (IReadOnlyDictionary<string, IReadOnlyList<DbValue[]>>[] made in seeds.AsParallel().AsOrdered().Select(seed =>
        {
            // The hand of fate has events of its own.
            var game = new FateGame(Backstory.Write(WorldGenerator.Generate(new WorldSettings(seed), land), history), Destiny.OneCrown);
            SimulatedPlayer.Play(game, PlayStyle.Random);
            return new[] { WorldBuilder.Build(new WorldSettings(seed), definitions, years).Tables, HistoryRows.Build(game.World.State) };
        }))
        {
            Array.ForEach(made, vocabulary.Learn);
        }
    }
    File.WriteAllText(file, vocabulary.ToJson());
    Dictionary<string, Phrasebook> phrases = Phrasebook.Languages.ToDictionary(
        l => l, l => Phrasebook.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "locale", l + ".po"))));
    File.WriteAllText(Path.Combine(folder, "world-format.md"),
        FormatDocument.Write(vocabulary, WorldBuilder.Build(new WorldSettings(12345), definitions), phrases));
    Console.WriteLine($"{vocabulary.Events.Count} types of events and {vocabulary.StorySeeds.Count} of story seeds written to {folder}");
    return 0;
}

static int DrawCity(string folder, string file, int? site, string language)
{
    try
    {
        WorldPackage world = WorldPackageFolder.Read(folder);
        Phrasebook phrases = Phrasebook.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "locale", language + ".po")));
        var facts = new Facts(world.Tables);
        var book = new LegendBook(facts, HistoryDefinitions.Parse(world.Definitions), phrases);
        if ((site ?? CityStory.MostNotable(facts)) is not { } id || facts.Find("site", id) is not { } place)
        {
            Console.Error.WriteLine("This world has no such place.");
            return 1;
        }
        if (!CityStory.HasPlan(place))
        {
            Console.Error.WriteLine(phrases.Fill("city.no_plan", ("name", book.Display("site", id))));
            return 1;
        }
        string[] biomes = [.. WorldDefinitions.Parse(world.Definitions).Biomes.Select(b => b.Key)];
        CityPlan plan = CityPlanner.Draw(facts, id, world.Cells, world.Manifest.WorldSize[0], biomes);
        File.WriteAllText(file, CityDrawing.Draw(plan, book));
        Console.WriteLine($"{book.Display("site", id)}: {plan.Wards.Count} wards, {plan.Houses.Count} houses, written to {file}");
        return 0;
    }
    catch (WorldPackageException e)
    {
        Console.Error.WriteLine(e.Message);
        return 1;
    }
}

static int Print(string folder, string language, Func<LegendBook, long, string> write)
{
    try
    {
        // The world brings its own definitions, so an old world is told by the rules it was made with.
        WorldPackage world = WorldPackageFolder.Read(folder);
        Phrasebook phrases = Phrasebook.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "locale", language + ".po")));
        var book = new LegendBook(new Facts(world.Tables), HistoryDefinitions.Parse(world.Definitions), phrases);
        Console.OutputEncoding = Encoding.UTF8;
        Console.Write(write(book, long.Parse(world.Manifest.Seed, CultureInfo.InvariantCulture)));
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

static (int Size, int Years)? ReadSizeAndYears(string[] rest)
{
    int years = Chronicle.DefaultYears;
    bool isRead = rest.Length < 2 || int.TryParse(rest[1], CultureInfo.InvariantCulture, out years);
    return isRead && rest.Length <= 2 && years is >= Chronicle.LeastYears and <= Chronicle.MostYears && ReadSize(rest[..Math.Min(1, rest.Length)]) is { } size
        ? (size, years) : null;
}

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

/// <param name="years">How long the chronicle is, or null for the past before it alone.</param>
static int Past(string seed, int size, int? years)
{
    Dictionary<string, string> files = ReadDefinitions();
    WorldDefinitions world = WorldDefinitions.Parse(files);
    HistoryDefinitions history = HistoryDefinitions.Parse(files);
    var clock = Stopwatch.StartNew();
    WorldMap map = MakeLand(seed, size, world);
    long landTime = clock.ElapsedMilliseconds;
    HistoryState state = Backstory.Write(map, history);
    long pastTime = clock.ElapsedMilliseconds - landTime;
    if (years is { } length)
    {
        Chronicle.Run(state, length);
    }
    clock.Stop();

    Console.WriteLine($"Seed {map.Settings.Seed}, {size} x {size} cells: land in {landTime} ms, "
        + $"{state.Scale.Depth} years of backstory in {pastTime} ms"
        + (years is not null ? $", {years} years of chronicle in {clock.ElapsedMilliseconds - landTime - pastTime} ms" : ""));
    Console.WriteLine($"{state.LivingRealms.Count} living and {state.FallenRealms.Count} fallen realms, "
        + $"{state.Sites.Count} sites, {state.Sites.Count(s => s.IsRuined)} of them ruined, {state.Figures.Count} figures, "
        + $"{state.Events.Count} events, {state.Collections.Count} wars, {state.Artifacts.Count} artifacts, {state.StorySeeds.Count} story seeds");
    IReadOnlyDictionary<string, IReadOnlyList<DbValue[]>> tables = HistoryRows.Build(state);
    foreach ((string name, IReadOnlyList<DbValue[]> rows) in tables.Where(t => t.Value.Count > 0))
    {
        Console.WriteLine($"  {name,-18} {rows.Count,6} rows  {ContentHash.OfTable(name, rows)}");
    }
    Console.WriteLine($"Content hash {ContentHash.Compute(map.ToCells(), tables)}");
    return 0;
}

/// <summary>The number of worlds, 100 unless given, and one more number.</summary>
static (int Worlds, int Second)? ReadCounts(string[] rest, int usual, int most)
{
    int worlds = 100;
    int second = usual;
    bool isRead = rest.Length <= 2
        && (rest.Length < 1 || int.TryParse(rest[0], CultureInfo.InvariantCulture, out worlds))
        && (rest.Length < 2 || int.TryParse(rest[1], CultureInfo.InvariantCulture, out second));
    return isRead && worlds is >= 1 and <= 10_000 && second >= 1 && second <= most ? (worlds, second) : null;
}

static int Check(int worlds, int years)
{
    Dictionary<string, string> definitions = ReadDefinitions();
    var clock = Stopwatch.StartNew();
    (int Seed, IReadOnlyList<Contradiction> Found)[] broken =
    [
        .. Enumerable.Range(1, worlds).AsParallel().AsOrdered()
            .Select(seed => (seed, WorldCheck.Find(WorldBuilder.Build(new WorldSettings(seed), definitions, years).Tables)))
            .Where(w => w.Item2.Count > 0),
    ];
    foreach ((int seed, IReadOnlyList<Contradiction> found) in broken)
    {
        Console.WriteLine($"Seed {seed}\n  {string.Join("\n  ", found)}");
    }
    Console.WriteLine($"{broken.Length} of {worlds} worlds with {years} years have contradictions ({clock.ElapsedMilliseconds} ms)");
    return broken.Length == 0 ? 0 : 1;
}

static int PlayFate(int worlds, int visitEvery)
{
    Dictionary<string, string> files = ReadDefinitions();
    WorldDefinitions land = WorldDefinitions.Parse(files);
    HistoryDefinitions history = HistoryDefinitions.Parse(files);
    (string Name, PlayStyle Style, Destiny Aim)[] players =
    [
        ("Only watches", PlayStyle.Watch, Destiny.OneCrown),
        ("Any card", PlayStyle.Random, Destiny.OneCrown),
        .. Enum.GetValues<Destiny>().Select(d => ($"Aims for {d}", PlayStyle.Aim, d)),
    ];
    var clock = Stopwatch.StartNew();
    Console.WriteLine($"{worlds} worlds, in percent; in brackets the median year");
    Console.WriteLine($"{"",-24}{string.Join("", Enum.GetNames<Destiny>().Append("Unwritten").Select(n => $"{n,16}"))}");
    foreach ((string name, PlayStyle style, Destiny aim) in players)
    {
        Ending[] endings = [.. Enumerable.Range(1, worlds).AsParallel().Select(seed =>
        {
            HistoryState past = Backstory.Write(WorldGenerator.Generate(new WorldSettings(seed), land), history);
            return SimulatedPlayer.Play(new FateGame(past, aim), style, visitEvery);
        })];
        IEnumerable<string> shares = Enum.GetValues<Destiny>().Cast<Destiny?>().Append(null).Select(d =>
        {
            int[] years = [.. endings.Where(e => e.Destiny == d).Select(e => e.Year).Order()];
            return years.Length == 0 ? "0" : $"{years.Length * 100 / worlds} ({years[years.Length / 2]})";
        });
        Console.WriteLine($"{name,-24}{string.Join("", shares.Select(s => $"{s,16}"))}");
    }
    Console.WriteLine($"{clock.ElapsedMilliseconds} ms");
    return 0;
}
