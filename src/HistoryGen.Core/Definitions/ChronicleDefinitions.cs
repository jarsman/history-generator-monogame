using HistoryGen.Core.History;
using HistoryGen.Core.Random;

namespace HistoryGen.Core.Definitions;

/// <summary>The rules of the chronicle: trade, technology, gods, disasters, monsters and the path of ascension.</summary>
public sealed class ChronicleDefinitions
{
    private readonly Dictionary<string, Technology> _technologies = [];
    private readonly Dictionary<string, Domain> _domains;

    private ChronicleDefinitions(
        EconomyRules economy, TechRules tech, FaithRules faith, DisasterRules disasters, WildRules wild, AscensionRules ascension,
        LivelihoodRules livelihoods, MythRules myths, OccupationRules occupations)
    {
        Economy = economy;
        Tech = tech;
        Faith = faith;
        Disasters = disasters;
        Wild = wild;
        Ascension = ascension;
        Livelihoods = livelihoods;
        Myths = myths;
        Occupations = occupations;

        foreach (Technology technology in tech.Techs)
        {
            if (Array.Find(technology.Requires, r => !_technologies.ContainsKey(r)) is { } missing)
            {
                throw new DefinitionException($"{technology.Key} requires {missing}, which is not listed before it.");
            }
            _technologies.Add(technology.Key, technology);
        }
        foreach (string key in tech.Start.Values.SelectMany(keys => keys))
        {
            Technology(key);
        }
        _domains = faith.Domains.ToDictionary(d => d.Key);
        foreach (string key in faith.RaceDomains.Values.SelectMany(weights => weights.Keys))
        {
            Domain(key);
        }
        if (disasters.Severity.Length != 3 || disasters.SeverityWeights.Length != 3)
        {
            throw new DefinitionException("disasters.json needs three severities, with a weight for each.");
        }
        if (ascension.Stages.Length != 5)
        {
            throw new DefinitionException("ascension.json needs five stages.");
        }
        if (Array.Find(livelihoods.Livelihoods, l => l.Feasts.Length == 0 || l.Burials.Length == 0 || l.Laws.Length == 0) is { } bare)
        {
            throw new DefinitionException($"{bare.Key} needs a feast, a burial and a law.");
        }
        if (livelihoods.Livelihoods.SelectMany(l => l.Laws).Any(l => !Punishment.All.Contains(l.Punishment))
            || livelihoods.Livelihoods.SelectMany(l => l.Feasts).Any(f => !FeastEffect.All.Contains(f.Effect)))
        {
            throw new DefinitionException("livelihoods.json has an unknown punishment or effect of a feast.");
        }
        if (livelihoods.Quarrels.SelectMany(q => (string[])[q.Doer, q.Victim]).FirstOrDefault(
            k => !Array.Exists(livelihoods.Livelihoods, l => l.Key == k)) is { } unknown)
        {
            throw new DefinitionException($"There is no livelihood {unknown}.");
        }
        occupations.Check(tech, livelihoods);
        if (myths.Oaths.Length == 0 || myths.Curses.Length == 0 || myths.Curses.Except(Curse.All).Any())
        {
            throw new DefinitionException("myths.json needs an oath and a curse, and knows no others than those of the chronicle.");
        }
    }

    public EconomyRules Economy { get; }

    public TechRules Tech { get; }

    public FaithRules Faith { get; }

    public DisasterRules Disasters { get; }

    public WildRules Wild { get; }

    public AscensionRules Ascension { get; }

    public LivelihoodRules Livelihoods { get; }

    public MythRules Myths { get; }

    public OccupationRules Occupations { get; }

    public Technology Technology(string key) =>
        _technologies.GetValueOrDefault(key) ?? throw new DefinitionException($"There is no technology {key}.");

    public Domain Domain(string key) =>
        _domains.GetValueOrDefault(key) ?? throw new DefinitionException($"There is no domain {key}.");

    internal static ChronicleDefinitions Parse(IReadOnlyDictionary<string, string> files)
    {
        DefinitionJson json = DefinitionJson.Default;
        return new ChronicleDefinitions(
            DefinitionFile.Parse(files, "economy", json.EconomyRules),
            DefinitionFile.Parse(files, "tech", json.TechRules),
            DefinitionFile.Parse(files, "faith", json.FaithRules),
            DefinitionFile.Parse(files, "disasters", json.DisasterRules),
            DefinitionFile.Parse(files, "wild", json.WildRules),
            DefinitionFile.Parse(files, "ascension", json.AscensionRules),
            DefinitionFile.Parse(files, "livelihoods", json.LivelihoodRules),
            DefinitionFile.Parse(files, "myths", json.MythRules),
            DefinitionFile.Parse(files, "occupations", json.OccupationRules));
    }
}

/// <param name="Reach">How many cells away a site works the land.</param>
/// <param name="MineHallFactor">How much harder a mine hall digs than another site.</param>
public sealed record EconomyRules(int Reach, int MineHallFactor, Good[] Goods);

/// <param name="Value">Base price in coins.</param>
/// <param name="Demand">Units a year for 1,000 people.</param>
/// <param name="Taste">The race value that raises the demand, or none.</param>
/// <param name="Yield">Abundance needed for one unit. Food comes from the soil and does not use it.</param>
public sealed record Good(string Key, int Value, int Demand, string Taste, int Yield)
{
    public const string FoodKey = "good.food";

    public bool IsFood => Key == FoodKey;
}

/// <param name="Cost">Research points for each era.</param>
/// <param name="FieldValue">For each field of study, the race value that favours it.</param>
/// <param name="Start">What each race knows at the start.</param>
public sealed record TechRules(
    Age[] Ages, Dictionary<string, int> Cost, Dictionary<string, string> FieldValue, Technology[] Techs,
    Dictionary<string, string[]> Start)
{
    public int CostOf(Technology technology) => Cost[$"{technology.Era}"];

    /// <summary>The age of someone who knows these: the highest one of which they know two.</summary>
    public int AgeOf(IEnumerable<Technology> known)
    {
        var counts = new List<int>();
        foreach (Technology technology in known)
        {
            while (counts.Count <= technology.Era)
            {
                counts.Add(0);
            }
            counts[technology.Era]++;
        }
        int age = counts.FindLastIndex(c => c >= 2);
        return age < 0 ? 1 : age;
    }
}

public sealed record Age(string Key, int Era);

/// <param name="Needs">Goods that must all be in the market of the realm.</param>
/// <param name="NeedsAny">Goods of which one must be in the market.</param>
/// <param name="Effects">Percent bonuses: food, mine, tax, trade, war, attack, defense, research, and growth in permille.</param>
/// <param name="PractisedBy">The occupations whose skill leads to it. Where nobody has one of them, it can only be learned from others.</param>
public sealed record Technology(
    string Key, int Era, string Field, string[] Requires, string[] PractisedBy, Dictionary<string, int> Effects,
    string[]? Needs = null, string[]? NeedsAny = null);

/// <param name="RaceDomains">For each race the weights of the domains its gods can have.</param>
public sealed record FaithRules(Domain[] Domains, Dictionary<string, Dictionary<string, int>> RaceDomains);

/// <param name="Effects">Percent bonuses for a realm with a devotion of 50.</param>
/// <param name="Wrath">How quick to anger its gods are.</param>
public sealed record Domain(string Key, Dictionary<string, int> Effects, string[] Miracles, int Wrath = 1);

public sealed record DisasterRules(DisasterKind[] Kinds, string[] Severity, int[] SeverityWeights);

/// <param name="Chance">Permille each year, for the whole world.</param>
/// <param name="Radius">How far around the struck site others suffer too.</param>
/// <param name="Gods">The domains whose gods may spare the faithful.</param>
/// <param name="Deaths">Permille of the people, for each severity.</param>
/// <param name="Wealth">What each severity costs.</param>
/// <param name="Years">For a drought, how long each severity lasts.</param>
public sealed record DisasterKind(
    string Key, int Chance, int Radius, string[] Gods, IntRange[] Deaths, int[] Wealth, bool CanRuin, int[]? Years = null);

public sealed record WildRules(BandKind[] Bands, int SpawnPermille, int MaxBands, int RaidReach, int AwakenPermille);

/// <param name="Weight">0: only gathers for a special reason.</param>
/// <param name="Biomes">Empty: it gathers anywhere.</param>
/// <param name="Growth">Strength gained each year.</param>
/// <param name="Loot">It empties the treasury of the realms it raids.</param>
public sealed record BandKind(string Key, int Weight, string[] Biomes, IntRange Strength, IntRange Growth, bool Loot = false);

/// <param name="Ways">The ways to ascend.</param>
/// <param name="HeavenRest">Years heaven stays shut after a mortal took a throne.</param>
/// <param name="Patience">Years someone at the last stage waits for a god to weaken.</param>
public sealed record AscensionRules(
    Stage[] Stages, int MaxWalkers, int PathPermille, int CommonerPermille, int HermitPermille, int DisciplePermille,
    int BandPermille, int BandReach, int RampagePermille, int RampageReach, int HeavenRest, int GodStrength, int Patience,
    int BeastPermille, int RelicPermille, int RefusePermille, Way[] Ways, SchoolRules Schools, CanonRules Canons);

/// <summary>What a book does better than the bare way, and at what cost.</summary>
/// <param name="Pace">Extra progress a year.</param>
/// <param name="Power">Extra strength in a fight.</param>
/// <param name="Death">How often a failure kills, in percent of the usual.</param>
/// <param name="Madness">How often a failure drives mad, in percent of the usual.</param>
public sealed record CanonGift(string Key, int Pace, int Power, int Death, int Madness);

/// <param name="LeastGift">The least sum of talent and learning of an author.</param>
/// <param name="WritePermille">That such a master writes a book in a year.</param>
/// <param name="JoinPermille">That a book joins two ways.</param>
/// <param name="HeresyPermille">That the head of the school calls the book of another member a heresy.</param>
/// <param name="FindPermille">That someone finds a lost book in a year, for each one that is lost.</param>
/// <param name="MostSought">More lost books than this do not raise the odds that one is found.</param>
/// <param name="MostAncient">How many books may be lost from the start.</param>
/// <param name="AncientPermille">The odds of each of them.</param>
public sealed record CanonRules(
    int LeastGift, int WritePermille, int JoinPermille, int HeresyPermille, int FindPermille, int MostSought, int MostAncient, int AncientPermille, CanonGift[] Gifts);

/// <summary>One way to ascend.</summary>
/// <param name="Pace">Extra progress a year.</param>
/// <param name="Power">Extra strength in a fight.</param>
/// <param name="Death">How often a failure kills, in percent of the usual.</param>
/// <param name="Madness">How often a failure drives mad, in percent of the usual.</param>
/// <param name="Traits">Whom it draws: the weight of each trait in percent.</param>
/// <param name="Price">What it takes first, such as price.mercy.</param>
/// <param name="DeedPermille">The odds in a year of what only this way does.</param>
public sealed record Way(
    string Key, int Pace, int Power, int Death, int Madness, Dictionary<string, int> Traits, string Price, int DeedPermille);

/// <param name="JoinPermille">That someone who sets out asks a school to take them.</param>
/// <param name="SplitPermille">That who is passed over founds a branch, before their ambition counts.</param>
/// <param name="FeudPermille">That a school looks for a quarrel in a year.</param>
/// <param name="ClashPermille">That two schools at feud meet in a year.</param>
/// <param name="PurgePermille">That a realm comes for a school it outlawed in a year.</param>
public sealed record SchoolRules(int JoinPermille, int SplitPermille, int FeudPermille, int ClashPermille, int PurgePermille);

/// <param name="Need">Progress to gather before the next stage can be tried.</param>
/// <param name="Life">Lifespan in percent of that of the race.</param>
/// <param name="Odds">Permille chance to break through, before talent.</param>
/// <param name="Death">Of those who fail, how many permille die.</param>
/// <param name="Madness">Of those who fail, how many permille lose their mind.</param>
public sealed record Stage(string Key, int Need, int Life, int Power, int Odds = 0, int Death = 0, int Madness = 0);

/// <summary>What the age of heroes leaves behind. The numbers are in permille.</summary>
/// <param name="Oaths">What two heroes can promise each other.</param>
/// <param name="Death">That a ruler whose house may not die in bed dies in a year.</param>
/// <param name="Whisper">That the curse sets one of the house against the ruler in a year.</param>
/// <param name="Hunger">Added to the odds of a lean year.</param>
/// <param name="Answer">That a ruler does something about the curse in a year.</param>
/// <param name="Grain">Added to the odds that a people feeds another it has an oath with.</param>
/// <param name="Keep">That a ruler who wants a war with such a people keeps the oath, before character counts.</param>
/// <param name="Call">That a new ruler is called to the stone in a year, to swear what lifted the curse.</param>
public sealed record MythRules(string[] Oaths, string[] Curses, int Death, int Whisper, int Hunger, int Answer, int Grain, int Keep, int Call);

public sealed record LivelihoodRules(Livelihood[] Livelihoods, LivelihoodQuarrel[] Quarrels, TraditionOdds Traditions);

/// <summary>A way to find food.</summary>
/// <param name="Land">Points for a cell of each biome.</param>
/// <param name="River">Points if a river is near.</param>
/// <param name="Races">How well a race takes to it, in percent. 100 if it is not listed.</param>
/// <param name="Shifts">Added to the values and the temper of a realm that lives this way.</param>
/// <param name="Traits">Added to the traits of those who grow up with it.</param>
/// <param name="Hunger">Permille of a lean year.</param>
/// <param name="Drought">That chance in percent during a drought.</param>
public sealed record Livelihood(
    string Key, Dictionary<string, int> Land, int River, Dictionary<string, int> Races, Dictionary<string, int> Shifts,
    Dictionary<string, int> Traits, int Hunger, int Drought, Feast[] Feasts, string[] Burials, Law[] Laws);

/// <summary>What everyone of a people holds to, such as sharing the kill.</summary>
/// <param name="Punishment">One of <see cref="Definitions.Punishment"/>.</param>
public sealed record Law(string Key, string Punishment, Dictionary<string, int> Shifts)
{
    /// <summary>Only a stranger can be wronged by breaking it.</summary>
    public bool IsAboutGuests => Key == "custom.law_guest";
}

public static class Punishment
{
    public const string Death = "death";
    public const string Exile = "exile";
    public const string Hand = "hand";
    public const string Labour = "labour";

    internal static readonly string[] All = [Death, Exile, Hand, Labour];
}

/// <param name="Effect">One of <see cref="FeastEffect"/>.</param>
public sealed record Feast(string Key, string Effect);

public static class FeastEffect
{
    public const string Quarrel = "quarrel";
    public const string Friendship = "friendship";

    /// <summary>Two enemies make up.</summary>
    public const string Peace = "peace";

    internal static readonly string[] All = [Quarrel, Friendship, Peace];
}

/// <summary>How often customs lead to something, in permille.</summary>
/// <param name="FavourPermille">That the ruler lets off someone dear.</param>
/// <param name="MercyPermille">That the ruler lets off anyone else.</param>
/// <param name="GravePermille">That mourners of two peoples quarrel over a burial.</param>
/// <param name="BanPermille">That a hard ruler forbids the rites of a conquered town in a year.</param>
/// <param name="DefyPermille">That someone keeps them all the same.</param>
public sealed record TraditionOdds(
    int FeastPermille, int CrimePermille, int FavourPermille, int MercyPermille, int GravePermille, int BanPermille, int DefyPermille);

/// <summary>Neighbours whose ways of life clash.</summary>
/// <param name="Doer">Who does the harm.</param>
/// <param name="Permille">The odds in a year for each pair of realms.</param>
public sealed record LivelihoodQuarrel(string Doer, string Victim, int Permille, string Variant);
