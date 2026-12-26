using HistoryGen.Core.Chronicles;
using HistoryGen.Core.Definitions;
using HistoryGen.Core.Random;

namespace HistoryGen.Core.History;

/// <summary>What the chronicle writes down besides events: the yearly books, trade, knowledge and holy places.</summary>
public sealed class ChronicleRecords
{
    public List<SiteSnapshot> Snapshots { get; } = [];

    public List<RealmBooks> Books { get; } = [];

    public List<TradeRoute> TradeRoutes { get; } = [];

    public List<MarketPrice> Markets { get; } = [];

    public List<SiteOutput> SiteOutputs { get; } = [];

    public List<TechLearned> Technologies { get; } = [];

    public List<WorkInRealm> Works { get; } = [];

    public List<SiteWorkers> SiteWorkers { get; } = [];

    public List<FaithYear> Faiths { get; } = [];

    public List<HolySite> HolySites { get; } = [];

    /// <summary>Everyone who walked the path of ascension, in the order they set out.</summary>
    public List<Cultivator> Cultivators { get; } = [];
}

public sealed record SiteSnapshot(Site Site, int Year, int Population, int Wealth, Realm? Owner);

public sealed record RealmBooks(Realm Realm, int Year, int Treasury, int Income, int Expenses, int Population);

/// <summary>One good that goes from one realm to another.</summary>
public sealed class TradeRoute(
    int id, Realm from, Realm to, Site source, Site market, int good, string goodKey, int volume, int startYear, HistoryEvent opened)
{
    public int Id { get; } = id;

    public Realm From { get; } = from;

    public Realm To { get; } = to;

    public Site Source { get; } = source;

    public Site Market { get; } = market;

    /// <summary>The index of the good in the definitions.</summary>
    internal int Good { get; } = good;

    public string GoodKey { get; } = goodKey;

    public int Volume { get; internal set; } = volume;

    public int StartYear { get; } = startYear;

    public int? EndYear { get; internal set; }

    public HistoryEvent OpenedEvent { get; } = opened;

    public HistoryEvent? ClosedEvent { get; internal set; }

    /// <summary>Years in a row in which nothing was carried.</summary>
    internal int IdleYears { get; set; }

    internal bool IsOpen => EndYear is null;

    internal bool Involves(Realm realm) => From == realm || To == realm;
}

public sealed record MarketPrice(Realm Realm, string GoodKey, int Supply, int Demand, int Price);

public sealed record SiteOutput(Site Site, string GoodKey, int Amount);

/// <param name="Means">means.start, means.discovered, means.learned or means.captured.</param>
/// <param name="Source">The realm it came from, if any.</param>
public sealed record TechLearned(Realm Realm, string Key, int Year, string Means, HistoryEvent? Event, Realm? Source);

/// <summary>An occupation in a realm.</summary>
/// <param name="why">How it began there. If the realm had it from the start, how it began in the world, if anyone knows.</param>
public sealed class WorkInRealm(Realm realm, Occupation occupation, int since, HistoryEvent? why)
{
    public Realm Realm { get; } = realm;

    public Occupation Occupation { get; } = occupation;

    public int Since { get; } = since;

    public HistoryEvent? Event { get; } = why;

    /// <summary>The year the last ones gave it up.</summary>
    public int? EndYear { get; internal set; }

    /// <summary>How many do it at the end.</summary>
    public int Workers { get; internal set; }
}

public sealed record SiteWorkers(Site Site, string OccupationKey, int Workers);

public sealed record FaithYear(Realm Realm, int Year, Faith Faith, int Devotion, int Favour);

public sealed record HolySite(Faith Faith, Site Site, string Reason, int Year, HistoryEvent? Event);

public enum CultivatorState { Walking, Mad, Dead, Ascended }

/// <summary>Someone on the path of ascension.</summary>
/// <param name="way">How they want to ascend.</param>
/// <param name="hermitage">The cell in the wild where they live.</param>
public sealed class Cultivator(
    Figure figure, Pcg32 dice, int talent, int setOut, Way way, Cultivator? master, (int X, int Y) hermitage)
{
    public Figure Figure { get; } = figure;

    internal Pcg32 Dice { get; } = dice;

    /// <summary>0 to 100.</summary>
    public int Talent { get; } = talent;

    /// <summary>The year they began.</summary>
    public int SetOut { get; } = setOut;

    public Way Way { get; } = way;

    public Cultivator? Master { get; } = master;

    /// <summary>The school they belong to, or belonged to when they left the path.</summary>
    public School? School { get; internal set; }

    /// <summary>The book they learn from, if any.</summary>
    public Canon? Canon { get; internal set; }

    /// <summary>How many pray to them, 0 to 100, on the way of incense.</summary>
    internal int Flock { get; set; }

    internal bool HasPreached { get; set; }

    public (int X, int Y) Hermitage { get; } = hermitage;

    public CultivatorState State { get; internal set; }

    public string StateKey => State switch
    {
        CultivatorState.Walking => "cultivation.walking",
        CultivatorState.Mad => "cultivation.mad",
        CultivatorState.Dead => "cultivation.dead",
        _ => "cultivation.ascended",
    };

    /// <summary>The index of the stage in the definitions.</summary>
    public int Stage { get; internal set; }

    /// <summary>What they became.</summary>
    public Deity? God { get; internal set; }

    /// <summary>Towards the next stage.</summary>
    internal int Progress { get; set; }

    internal int YearsWaited { get; set; }

    internal HistoryEvent? LastEvent { get; set; }

    /// <summary>Why they went. Nobody knows it of a hermit found in the wild.</summary>
    internal Motive? Motive { get; init; }

    /// <summary>Whom the path made them forget.</summary>
    internal Figure? Forgotten { get; set; }

    /// <summary>Who stayed at home when they left, if they had no one else.</summary>
    internal Figure? LeftBehind { get; set; }

    /// <summary>What the path has taken from them, such as price.mercy.</summary>
    internal HashSet<string> Paid { get; } = [];

    /// <summary>Whom they will turn to as a god, and what each was to them.</summary>
    internal List<(Figure Figure, string Tie)> Remembered { get; } = [];

    /// <summary>How often they have turned to someone as a god.</summary>
    internal int Deeds { get; set; }
}
