using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using HistoryGen.Core.Chronicles;
using HistoryGen.Core.Definitions;
using HistoryGen.Core.History;
using HistoryGen.Core.Schema;
using HistoryGen.Core.World;

namespace HistoryGen.Package;

/// <summary>Makes a whole world: the land, its past and its chronicle, ready to be written to a folder.</summary>
public static class WorldBuilder
{
    /// <summary>
    /// The version of the rules. Every 1.x gives the same worlds, so a change that gives a seed another one is for 2.0
    /// (see the README). 0.10.0 gave the worlds of the Godot version; those since have the same land.
    /// </summary>
    public const string GeneratorVersion = "1.0.0";

    private const string CalendarNote =
        "Years before the chronicle are 0 or negative (-250 = 250 years before it starts). The backstory (event.era 0) ends at "
        + "year 0; the chronicle (event.era 1) runs from year 1 to now_year, month by month. "
        + "The origins of the peoples (event.era 2) lie hundreds of thousands of years before both. Every table holds the "
        + "world as it stands at the end.";

    /// <param name="definitions">File name without ".json" to text. A copy goes into the package.</param>
    /// <param name="years">How long the chronicle is. 0 stops at the end of the backstory.</param>
    /// <param name="atlas">An empty one, to get the map of each year. It is not a part of the package.</param>
    public static WorldPackage Build(
        WorldSettings settings, IReadOnlyDictionary<string, string> definitions, int years = Chronicle.DefaultYears, Atlas? atlas = null)
    {
        WorldMap map = WorldGenerator.Generate(settings, WorldDefinitions.Parse(definitions));
        HistoryState state = Backstory.Write(map, HistoryDefinitions.Parse(definitions));
        JsonObject statistics = StatisticsOfLand(map);
        statistics["history"] = StatisticsOfBackstory(state);
        Chronicle.Run(state, years, atlas);
        statistics["chronicle"] = StatisticsOfChronicle(state, years);

        GridCell[] cells = map.ToCells();
        IReadOnlyDictionary<string, IReadOnlyList<DbValue[]>> tables = HistoryRows.Build(state);
        return new WorldPackage
        {
            Cells = cells,
            Tables = tables,
            Definitions = definitions,
            Manifest = new Manifest
            {
                FormatVersion = WorldSchema.FormatVersion,
                GeneratorVersion = GeneratorVersion,
                Seed = $"{settings.Seed}",
                WorldSize = [settings.Size, settings.Size],
                ContentHash = ContentHash.Compute(cells, tables),
                Parameters = new WorldParameters
                {
                    WorldSize = settings.Size,
                    LandPercent = settings.LandPercent,
                    TempOffset = settings.TempOffset,
                },
                Calendar = new CalendarInfo
                {
                    BackstoryYears = state.Scale.Depth,
                    ChronicleStartYear = 1,
                    ChronicleYears = years,
                    NowYear = years,
                    Note = CalendarNote,
                },
                Grid = GridFile.Describe(),
                DefsVersions = VersionsOf(definitions),
                WorldStats = statistics,
            },
        };
    }

    /// <summary>
    /// The same world some years later. A package does not hold the dice, so its history is played again from the seed.
    /// What happened before stays as it was, and so do the ids of events, figures, sites, entities, artifacts and dynasties.
    /// </summary>
    /// <remarks>The rules are the definitions in the world, so whatever 1.x adds to those must be optional.</remarks>
    /// <exception cref="WorldPackageException">Other rules made the world, or someone changed it, so it cannot go on.</exception>
    public static WorldPackage Continue(WorldPackage world, int years)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(years);
        Manifest manifest = world.Manifest;
        if (!WorldVersions.CanContinue(GeneratorVersion, manifest.GeneratorVersion))
        {
            throw new WorldPackageException(
                $"The world was made by generator {manifest.GeneratorVersion}, whose histories this version, {GeneratorVersion}, cannot go on with.");
        }
        var settings = new WorldSettings(
            long.Parse(manifest.Seed, CultureInfo.InvariantCulture), manifest.Parameters.WorldSize, manifest.Parameters.LandPercent, manifest.Parameters.TempOffset);
        WorldPackage later = Build(settings, world.Definitions, manifest.Calendar.ChronicleYears + years);
        IReadOnlyList<DbValue[]> events = world.Tables["event"];
        int columns = WorldSchema.Tables.Single(t => t.Name == "event").OriginalColumns; // an older world has no others
        if (later.Tables["event"].Count < events.Count
            || !events.Zip(later.Tables["event"]).All(e => e.First.AsSpan(0, columns).SequenceEqual(e.Second.AsSpan(0, columns))))
        {
            throw new WorldPackageException("The history of the world is not the one that its seed gives, so it cannot go on.");
        }
        return later;
    }

    private static SortedDictionary<string, int> VersionsOf(IReadOnlyDictionary<string, string> definitions) =>
        new(definitions.ToDictionary(d => d.Key, d => VersionOf(d.Value)), StringComparer.Ordinal);

    /// <summary>It stands at the top of the file, so the rest is not read.</summary>
    private static int VersionOf(string definition)
    {
        var reader = new Utf8JsonReader(Encoding.UTF8.GetBytes(definition), new JsonReaderOptions { CommentHandling = JsonCommentHandling.Skip });
        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.PropertyName && reader.CurrentDepth == 1 && reader.ValueTextEquals("version"u8) && reader.Read())
            {
                return reader.GetInt32();
            }
        }
        throw new JsonException("A definition file has no version.");
    }

    private static JsonObject StatisticsOfLand(WorldMap map)
    {
        int land = map.Water.Count(w => w == Water.Land);
        var statistics = new JsonObject
        {
            ["attempt"] = map.Attempt,
            ["biomes"] = Counts(map.Biome.Select(b => map.Definitions.Biomes[b].Key)),
            ["deposits"] = Counts(map.Deposits.Select(d => d.ResourceKey)),
            ["lakes"] = map.Rivers.Lakes,
            ["land_cells"] = land,
            ["land_permille"] = land * 1000 / map.CellCount,
            ["max_river_flow"] = map.Rivers.MaxFlow,
            ["regions"] = map.Regions.Count,
            ["river_cells"] = map.Rivers.RiverCells,
            ["river_mouths"] = map.Rivers.RiverMouths,
        };
        // Only if no attempt gave good land, which happens to tiny worlds and to those with little land.
        if (WorldGenerator.Problems(map) is { Count: > 0 } problems)
        {
            statistics["last_problems"] = new JsonArray([.. problems.Select(p => (JsonNode)p)]);
        }
        return statistics;
    }

    private static JsonObject StatisticsOfBackstory(HistoryState state) => new()
    {
        ["artifacts"] = state.Artifacts.Count,
        ["backstory_years"] = state.Scale.Depth,
        ["civilizations"] = state.LivingRealms.Count,
        ["dynasties"] = state.Dynasties.Count,
        ["events"] = state.Events.Count,
        ["fallen_civilizations"] = state.FallenRealms.Count,
        ["figures"] = state.Figures.Count,
        ["lairs"] = state.Lairs.Count,
        ["living_figures"] = state.Figures.Count(f => f.IsAlive),
        ["ruins"] = state.Sites.Count(s => s.IsRuined),
        ["sites"] = state.Sites.Count,
        ["story_seeds"] = state.StorySeeds.Count,
        ["territory_cells"] = state.Territory.Count(owner => owner > 0),
        ["wars"] = state.Wars.Count,
    };

    private static JsonObject StatisticsOfChronicle(HistoryState state, int years)
    {
        HistoryEvent[] events = [.. state.Events.Where(e => e.Era == Era.Chronicle)];
        StorySeed[] planted = [.. state.StorySeeds.Where(s => s.Era == Era.Backstory)];
        return new JsonObject
        {
            ["event_counts"] = Counts(events.Select(e => e.Type)),
            ["events"] = events.Length,
            ["figures"] = state.Figures.Count,
            ["living_figures"] = state.Figures.Count(f => f.IsAlive),
            ["living_realms"] = state.LivingRealms.Count,
            ["seeds_new"] = state.StorySeeds.Count - planted.Length,
            ["seeds_planted"] = planted.Length,
            ["seeds_resolved"] = planted.Count(s => !s.IsOpen),
            ["sites"] = state.Sites.Count,
            ["years"] = years,
        };
    }

    /// <summary>How often each key is there, sorted by key.</summary>
    private static JsonObject Counts(IEnumerable<string> keys) =>
        new(keys.CountBy(k => k).OrderBy(k => k.Key, StringComparer.Ordinal).Select(k => KeyValuePair.Create(k.Key, (JsonNode?)k.Value)));
}
