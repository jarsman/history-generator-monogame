using HistoryGen.Core.Random;

namespace HistoryGen.Core.Definitions;

/// <summary>The definitions history uses: races, creatures, kinds of sites, the parts of names, and the rules of the chronicle.</summary>
public sealed class HistoryDefinitions
{
    private readonly Dictionary<string, SiteType> _siteTypes;

    private readonly Dictionary<string, Race> _races;

    private HistoryDefinitions(RaceFile races, NameFile names, SiteFile sites, ChronicleDefinitions chronicle)
    {
        Chronicle = chronicle;
        Races = [.. races.Races.Where(r => r.Civilized)];
        _races = Races.ToDictionary(r => r.Key);
        CreatureLanguage = races.CreatureLanguage;
        Creatures = races.Creatures;
        ArtifactMaterials = races.ArtifactMaterials;
        NameSlots = names.Slots;
        NamePools = names.Pools;
        NaturalNames = names.Natural ?? [];
        _siteTypes = sites.Sites.ToDictionary(s => s.Key);

        var slots = new HashSet<string>(NameSlots);
        CheckPools("names.json", NamePools, slots);
        foreach (Race race in Races)
        {
            CheckPools(race.Key, race.NamePools ?? [], slots);
            if (race.NamePools?.Keys.FirstOrDefault(p => !NamePools.ContainsKey(p)) is { } unknown)
            {
                throw new DefinitionException($"{race.Key} has the name pool {unknown}, which names.json does not have.");
            }
            foreach (string type in race.SiteTypes.Keys.Append(race.CapitalType))
            {
                SiteType(type);
            }
        }
    }

    /// <summary>The races that found realms, in the order of the file.</summary>
    public IReadOnlyList<Race> Races { get; }

    public IReadOnlyList<Creature> Creatures { get; }

    public Language CreatureLanguage { get; }

    /// <summary>For each type of artifact, what it can be made of.</summary>
    public IReadOnlyDictionary<string, string[]> ArtifactMaterials { get; }

    public ChronicleDefinitions Chronicle { get; }

    /// <summary>Every meaning a name can have. Each language has a word for each.</summary>
    public IReadOnlyList<string> NameSlots { get; }

    public IReadOnlyDictionary<string, NamePool> NamePools { get; }

    /// <summary>For each language, the natural names of each style: male, female, house, realm, place, faith, god or beast.</summary>
    /// <remarks>Empty for a world of before there were any.</remarks>
    public IReadOnlyDictionary<string, Dictionary<string, NaturalNames>> NaturalNames { get; }

    /// <param name="files">File name without ".json" to text, as in a world package's defs/ folder.</param>
    public static HistoryDefinitions Parse(IReadOnlyDictionary<string, string> files)
    {
        DefinitionJson json = DefinitionJson.Default;
        return new HistoryDefinitions(
            DefinitionFile.Parse(files, "races", json.RaceFile),
            DefinitionFile.Parse(files, "names", json.NameFile),
            DefinitionFile.Parse(files, "sites", json.SiteFile),
            ChronicleDefinitions.Parse(files));
    }

    /// <summary>The race with this key, or null for a creature.</summary>
    public Race? FindRace(string key) => _races.GetValueOrDefault(key);

    public SiteType SiteType(string key) =>
        _siteTypes.GetValueOrDefault(key) ?? throw new DefinitionException($"There is no site type {key}.");

    private static void CheckPools(string owner, IReadOnlyDictionary<string, NamePool> pools, HashSet<string> slots)
    {
        foreach ((string name, NamePool pool) in pools)
        {
            if (pool.First.Length == 0 || pool.Second.Length == 0)
            {
                throw new DefinitionException($"The name pool {name} of {owner} has an empty list.");
            }
            if (pool.First.Concat(pool.Second).FirstOrDefault(s => !slots.Contains(s)) is { } unknown)
            {
                throw new DefinitionException($"The name pool {name} of {owner} uses the unknown slot {unknown}.");
            }
        }
    }
}

/// <param name="Weight">How often this race is picked, next to the others.</param>
/// <param name="Generation">Age at which rulers have their heir.</param>
/// <param name="PreferredBiomes">0 to 100. The race never settles in a biome that is not listed.</param>
/// <param name="Likes">What makes land better for this race: river, coast, fertility, ore, height.</param>
/// <param name="SiteTypes">The kinds of sites it builds, with weights.</param>
/// <param name="Values">0 to 100 each: craft, honor, trade, tradition, nature, war.</param>
/// <param name="CivForm">The text key for what its realms are called, such as civform.kingdom.</param>
/// <param name="Cohesion">0 to 100. How hard it is to plot against the ruler.</param>
/// <param name="NamePools">Its own pools, used in place of the shared ones with the same name.</param>
public sealed record Race(
    string Key,
    int Weight,
    IntRange Lifespan,
    int MaturityAge,
    IntRange Generation,
    IntRange Children,
    Dictionary<string, int> PreferredBiomes,
    Dictionary<string, int> Likes,
    string CapitalType,
    Dictionary<string, int> SiteTypes,
    Dictionary<string, int> Values,
    int Aggression,
    int Expansion,
    int Cohesion,
    string CivForm,
    string Position,
    string Succession,
    string[] ArtifactTypes,
    Language Language,
    Dictionary<string, NamePool>? NamePools = null,
    bool Civilized = false);

/// <param name="LairBiomes">Empty: it lairs anywhere.</param>
/// <param name="Form">The text key for its name with its kind, such as creatureform.wyrm.</param>
public sealed record Creature(string Key, int Weight, string[] LairBiomes, string Form, int MinStrangeness = 0);

/// <summary>The rules from which a world makes its own words for a language.</summary>
/// <param name="Joiner">What stands between the two words of a name. Nothing: they grow together.</param>
public sealed record Language(
    string Key, string[] Onsets, string[] Nuclei, string[] Codas, IntRange Syllables, string Joiner = "");

/// <summary>A name is one meaning from each list.</summary>
public sealed record NamePool(string[] First, string[] Second);

/// <summary>Names as people have them, made of a first and a last part, such as Ed and mund.</summary>
/// <param name="Whole">Names that are not made of parts, such as Hugh.</param>
public sealed record NaturalNames(string[] First, string[] Last, string[]? Whole = null)
{
    private const int WholePermille = 300;

    /// <summary>One name. It can be one that was made before.</summary>
    internal string Make(Pcg32 rng)
    {
        if (Whole is { Length: > 0 } && rng.ChancePermille(WholePermille))
        {
            return rng.Pick(Whole);
        }
        string first = rng.Pick(First);
        string last = rng.Pick(Last);
        for (int retry = 0; retry < 8 && last.Equals(first, StringComparison.OrdinalIgnoreCase); retry++)
        {
            last = rng.Pick(Last);
        }
        // Al and lind make Alind.
        return first + (char.ToLowerInvariant(first[^1]) == last[0] ? last[1..] : last);
    }
}

/// <param name="Rank">0 to 6. Bigger places have a higher rank and get the better land.</param>
/// <param name="Form">The text key for its name with its kind, such as siteform.village.</param>
/// <param name="Needs">ore, forest, border, remote or nothing.</param>
public sealed record SiteType(string Key, IntRange Population, string Form, int Rank, string Needs = "");

internal sealed record RaceFile(
    Race[] Races, Language CreatureLanguage, Creature[] Creatures, Dictionary<string, string[]> ArtifactMaterials);

internal sealed record NameFile(
    string[] Slots, Dictionary<string, NamePool> Pools, Dictionary<string, Dictionary<string, NaturalNames>>? Natural = null);

internal sealed record SiteFile(SiteType[] Sites);
