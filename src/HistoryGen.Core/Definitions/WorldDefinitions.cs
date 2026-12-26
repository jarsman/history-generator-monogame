using System.Text.Json;
using System.Text.Json.Serialization;
using HistoryGen.Core.World;

namespace HistoryGen.Core.Definitions;

/// <summary>
/// The definitions the world passes use: biomes, rocks and resources. They are
/// data, not code: a new ore is a new line in data/defs/resources.json.
/// Numbers must be whole; a decimal in a file is an error.
/// </summary>
public sealed class WorldDefinitions
{
    private readonly BiomeRule[] _rules;
    private readonly Dictionary<string, int> _biomeIds;

    private WorldDefinitions(BiomeFile biomes, GeologyFile geology, ResourceFile resources, NameFile names)
    {
        RegionNames = names.Natural?.GetValueOrDefault("lang.wild")?.GetValueOrDefault("region");
        Biomes = InOrder(biomes.Biomes, b => b.Id, b => b.Key);
        Geology = InOrder(geology.Geology, g => g.Id, g => g.Key);
        Resources = InOrder(resources.Resources, r => r.Bit, r => r.Key);
        if (Resources.Count > 32)
        {
            throw new DefinitionException("A world has room for 32 resources, one per bit of the resource mask.");
        }

        _biomeIds = Biomes.ToDictionary(b => b.Key, b => b.Id);
        _rules = biomes.Rules;
        foreach (BiomeRule rule in _rules)
        {
            BiomeId(rule.Biome);
        }
        ResourcesByGeology = [.. Geology.Select(g => Resources.Where(r => r.Geology.Contains(g.Key)).ToArray())];
        foreach (ResourceDefinition r in Resources)
        {
            if (r.Abundance is not [var low, var high] || low > high || r.Geology.Any(k => Geology.All(g => g.Key != k)))
            {
                throw new DefinitionException($"{r.Key} needs a lowest and highest abundance, and known rocks.");
            }
        }
    }

    /// <summary>In order of id, which is the number stored in the grid.</summary>
    public IReadOnlyList<BiomeDefinition> Biomes { get; }

    /// <summary>In order of id, which is the number stored in the grid.</summary>
    public IReadOnlyList<GeologyDefinition> Geology { get; }

    /// <summary>In order of bit in the resource mask.</summary>
    public IReadOnlyList<ResourceDefinition> Resources { get; }

    /// <summary>For each geology id, the resources found in that rock, in order of bit.</summary>
    public IReadOnlyList<ResourceDefinition[]> ResourcesByGeology { get; }

    /// <summary>The natural names of regions. Null for a world of before there were any.</summary>
    public NaturalNames? RegionNames { get; }

    /// <param name="files">File name without ".json" to text, as in a world package's defs/ folder.</param>
    public static WorldDefinitions Parse(IReadOnlyDictionary<string, string> files)
    {
        DefinitionJson json = DefinitionJson.Default;
        return new WorldDefinitions(
            DefinitionFile.Parse(files, "biomes", json.BiomeFile),
            DefinitionFile.Parse(files, "geology", json.GeologyFile),
            DefinitionFile.Parse(files, "resources", json.ResourceFile),
            DefinitionFile.Parse(files, "names", json.NameFile));
    }

    public int BiomeId(string key) =>
        _biomeIds.TryGetValue(key, out int id) ? id : throw new DefinitionException($"There is no biome {key}.");

    /// <summary>The biome of the first rule that fits, tried from top to bottom.</summary>
    public int BiomeFor(Water water, int temperature, int rainfall, int elevation, int drainage)
    {
        foreach (BiomeRule rule in _rules)
        {
            if (rule.Water == water
                && temperature >= rule.TempMin && temperature <= rule.TempMax
                && rainfall >= rule.RainMin && rainfall <= rule.RainMax
                && elevation >= rule.ElevMin && elevation <= rule.ElevMax
                && drainage <= rule.DrainageMax)
            {
                return _biomeIds[rule.Biome];
            }
        }
        return 0;
    }

    /// <summary>Checks that the numbers run 0, 1, 2, ... without a gap, because they are used as an index.</summary>
    private static T[] InOrder<T>(T[] items, Func<T, int> number, Func<T, string> key)
    {
        T[] sorted = [.. items.OrderBy(number)];
        for (int i = 0; i < sorted.Length; i++)
        {
            if (number(sorted[i]) != i)
            {
                throw new DefinitionException($"{key(sorted[i])} has number {number(sorted[i])}, expected {i}.");
            }
        }
        return sorted;
    }
}

public sealed record BiomeDefinition(int Id, string Key, string Color, int Fertility);

public sealed record GeologyDefinition(int Id, string Key, string[] Layers);

/// <param name="Kind">ore, gem, fuel or mineral.</param>
/// <param name="Permille">Chance per land cell with a matching rock, before the local richness.</param>
/// <param name="Abundance">Lowest and highest units in a deposit.</param>
public sealed record ResourceDefinition(int Bit, string Key, string Kind, string[] Geology, int Permille, int[] Abundance);

/// <summary>Limits a cell must keep to. A limit that is not in the file is no limit.</summary>
internal sealed record BiomeRule(
    string Biome,
    Water Water = Water.Land,
    int TempMin = int.MinValue, int TempMax = int.MaxValue,
    int RainMin = int.MinValue, int RainMax = int.MaxValue,
    int ElevMin = int.MinValue, int ElevMax = int.MaxValue,
    int DrainageMax = int.MaxValue);

internal sealed record BiomeFile(BiomeDefinition[] Biomes, BiomeRule[] Rules);

internal sealed record GeologyFile(GeologyDefinition[] Geology);

internal sealed record ResourceFile(ResourceDefinition[] Resources);

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower,
    UseStringEnumConverter = true,
    RespectNullableAnnotations = true,
    RespectRequiredConstructorParameters = true)]
[JsonSerializable(typeof(BiomeFile))]
[JsonSerializable(typeof(GeologyFile))]
[JsonSerializable(typeof(ResourceFile))]
[JsonSerializable(typeof(RaceFile))]
[JsonSerializable(typeof(NameFile))]
[JsonSerializable(typeof(SiteFile))]
[JsonSerializable(typeof(EconomyRules))]
[JsonSerializable(typeof(TechRules))]
[JsonSerializable(typeof(FaithRules))]
[JsonSerializable(typeof(DisasterRules))]
[JsonSerializable(typeof(WildRules))]
[JsonSerializable(typeof(AscensionRules))]
[JsonSerializable(typeof(LivelihoodRules))]
[JsonSerializable(typeof(MythRules))]
[JsonSerializable(typeof(OccupationRules))]
internal sealed partial class DefinitionJson : JsonSerializerContext;
