using HistoryGen.Core.Definitions;
using HistoryGen.Core.Schema;

namespace HistoryGen.Core.History;

/// <summary>Something an event can be about. Ids count from 1 within each kind.</summary>
public abstract class Subject(int id)
{
    public int Id { get; } = id;

    /// <summary>The word for it in the database: entity, site, figure, dynasty, artifact, collection, species or forebear.</summary>
    public abstract string Kind { get; }
}

/// <summary>A realm, a faith, a god, or another group that acts in history.</summary>
public class Entity(int id, string type, string raceKey, Name name) : Subject(id)
{
    public override string Kind => "entity";

    public string Type { get; } = type;

    public string RaceKey { get; } = raceKey;

    public Name Name { get; } = name;

    /// <summary>
    /// For a sect the faith it broke away from, for a god the faith that prays to it, and
    /// for a realm founded in the chronicle the one its people come from.
    /// </summary>
    public Entity? Parent { get; init; }

    /// <summary>What it holds dear, 0 to 100 each.</summary>
    public Dictionary<string, int> Values { get; init; } = [];

    public HistoryEvent? FoundedEvent { get; set; }

    public HistoryEvent? EndedEvent { get; set; }
}

/// <summary>What the people of a realm believe.</summary>
public sealed class Faith(int id, string raceKey, Name name) : Entity(id, "entity.religion", raceKey, name)
{
    /// <summary>Who they pray to. Only the chronicle names the gods.</summary>
    public List<Deity> Gods { get; set; } = [];

    /// <summary>0 to 100.</summary>
    public int Piety => Values["piety"];
}

/// <summary>A god. A mortal who took a god's place is one too.</summary>
public sealed class Deity(int id, string raceKey, Name name, Domain domain) : Entity(id, "entity.deity", raceKey, name)
{
    /// <summary>What the god rules, such as domain.war.</summary>
    public string Domain => DomainRules.Key;

    /// <summary>What the god can do.</summary>
    public Domain DomainRules { get; } = domain;

    /// <summary>How the god came to the throne, if it was not born a god.</summary>
    public Ascent? Ascent { get; init; }
}

public sealed record Ascent(Figure Mortal, Deity Replaced, int Year);

/// <summary>A band of lesser monsters.</summary>
public sealed class Band(int id, BandKind kind, Name name, int x, int y, Site? nest, int strength)
    : Entity(id, "entity.band", kind.Key, name)
{
    public BandKind BandKind { get; } = kind;

    public int X { get; internal set; } = x;

    public int Y { get; internal set; } = y;

    /// <summary>The ruin it lives in, if any.</summary>
    public Site? Nest { get; } = nest;

    public int Strength { get; internal set; } = strength;

    /// <summary>The strength it was last seen with, which is what gets written down.</summary>
    public int KnownStrength { get; internal set; }

    public int Raids { get; internal set; }

    /// <summary>When fate last made it stronger.</summary>
    internal HistoryEvent? RousedEvent { get; set; }
}

/// <summary>A book that teaches a way to ascend. The parent is the book its author learned from.</summary>
/// <param name="second">Another way that it joins with the first.</param>
/// <param name="gift">What it does better, and at what cost.</param>
/// <param name="author">Nobody knows who wrote a book from before the chronicle.</param>
public sealed class Canon(int id, Way way, Way? second, CanonGift gift, Name name, Figure? author) : Entity(id, "entity.canon", way.Key, name)
{
    public Way Way { get; } = way;

    public Way? Second { get; } = second;

    public CanonGift Gift { get; } = gift;

    public Figure? Author { get; } = author;

    /// <summary>Where it lies, if nobody reads it any more.</summary>
    public Site? LostAt { get; internal set; }

    internal int LostYear { get; set; }

    internal HistoryEvent? LossEvent { get; set; }

    internal Cultivator? LastReader { get; set; }
}

/// <summary>A school of one way to ascend. For a branch, the parent is the school it broke away from.</summary>
public sealed class School(int id, Way way, Name name, Cultivator founder) : Entity(id, "entity.school", way.Key, name)
{
    public Way Way { get; } = way;

    public Figure Founder { get; } = founder.Figure;

    /// <summary>Who leads it, or led it last.</summary>
    public Cultivator Head { get; internal set; } = founder;

    /// <summary>The book it teaches from, if it has one.</summary>
    public Canon? Canon { get; internal set; }

    internal bool SpillsBlood => Way.Key == Chronicles.Ways.Blood || Canon?.Second?.Key == Chronicles.Ways.Blood;

    /// <summary>The realms that outlawed it.</summary>
    internal HashSet<Realm> Bans { get; } = [];

    internal HistoryEvent? LastBan { get; set; }

    /// <summary>Its enemies, and what last happened between them.</summary>
    internal Dictionary<School, HistoryEvent> Feuds { get; } = [];
}

/// <summary>Those of one occupation in a town, who stand together. It has the name of the town.</summary>
public sealed class Guild(int id, Occupation work, Site seat, Figure founder) : Entity(id, "entity.guild", work.Key, seat.Name)
{
    public Occupation Work { get; } = work;

    public Site Seat { get; } = seat;

    public Figure Founder { get; } = founder;

    /// <summary>Its master, or the last one.</summary>
    public Figure Head { get; internal set; } = founder;
}

/// <summary>A living realm, or one that fell.</summary>
public sealed partial class Realm(int id, Race race, Name name, int seat) : Entity(id, "entity.civilization", race.Key, name)
{
    public Race Race { get; } = race;

    /// <summary>The cell picked for its capital.</summary>
    public int Seat { get; } = seat;

    public required bool IsFallen { get; set; }

    public Site Capital { get; set; } = null!;

    public Faith Faith { get; set; } = null!;

    public int Founded { get; set; }

    /// <summary>The year it fell. Only for a fallen realm.</summary>
    public int Fell { get; set; }

    /// <summary>The realm that conquered it, if any.</summary>
    public Realm? Conqueror { get; set; }

    /// <summary>The war it fell in, if any.</summary>
    public War? LastWar { get; set; }

    /// <summary>Why it collapsed, if nobody conquered it.</summary>
    public string? CollapseCause { get; set; }

    /// <summary>The beast that ended it, if one did.</summary>
    public Lair? DestroyedBy { get; set; }

    /// <summary>The house that rules, or that ruled last.</summary>
    public Dynasty House { get; set; } = null!;

    /// <summary>The rulers of the present house, oldest first.</summary>
    public List<Figure> Rulers { get; } = [];

    /// <summary>The present ruler; for a fallen realm, the last one.</summary>
    public Figure Ruler { get; set; } = null!;

    public List<Figure> Siblings { get; } = [];

    public List<Figure> Children { get; } = [];

    public Claim? Claimant { get; set; }

    public Schism? Schism { get; set; }

    public List<(Realm Realm, int Year)> Allies { get; } = [];
}

/// <summary>Someone of the ruling house who also wants the throne.</summary>
public sealed record Claim(Figure Figure, HistoryEvent Event);

public sealed record Schism(HistoryEvent Event, Faith OldFaith, Faith NewFaith, int Year, Figure Prophet);

public sealed partial class Site(int id, int x, int y, string type, Name name) : Subject(id)
{
    private readonly Dictionary<string, int> _population = [];

    public override string Kind => "site";

    public int X { get; } = x;

    public int Y { get; } = y;

    public (int X, int Y) Cell => (X, Y);

    public string Type
    {
        get;
        set
        {
            field = value;
            Owner?.ForgetSites();
        }
    } = type;

    public Name Name { get; set; } = name;

    /// <summary>The race that lives or lived here; for a lair, the creature.</summary>
    public required string RaceKey { get; set; }

    /// <summary>Who built it. Nobody built a lair.</summary>
    public required Realm? Founder { get; set; }

    /// <summary>Who holds it today.</summary>
    public required Realm? Owner
    {
        get;
        set
        {
            field?.ForgetSites();
            field = value;
            field?.ForgetSites();
        }
    }

    public string State
    {
        get;
        set
        {
            field = value;
            Owner?.ForgetSites();
        }
    } = "state.thriving";

    public string ThemeKey { get; set; } = ThemeOf(type);

    /// <summary>The seat of a realm, living or fallen.</summary>
    public bool IsCapital { get; set; }

    /// <summary>People by race.</summary>
    public IReadOnlyDictionary<string, int> Population => _population;

    public int Wealth { get; set; }

    public int FoundedYear { get; set; }

    public HistoryEvent? FoundedEvent { get; set; }

    public int? RuinedYear { get; set; }

    public HistoryEvent? RuinedEvent { get; set; }

    /// <summary>In the backstory it lay in ruins from this year until <see cref="ChangedYear"/>.</summary>
    internal int? EmptySince { get; set; }

    /// <summary>The year <see cref="Owner"/> took it from its founder.</summary>
    public int? ChangedYear { get; set; }

    /// <summary>The living realm that lost it in a war.</summary>
    public Realm? CapturedFrom { get; set; }

    public HistoryEvent? CapturedEvent { get; set; }

    public bool IsLair => Type == "site.lair";

    public bool IsRuined => State == "state.ruined";

    /// <summary>Kept along with <see cref="Population"/>, because a chronicle asks for it all the time.</summary>
    public int TotalPopulation { get; private set; }

    public static string ThemeOf(string type) => "theme." + WithoutPrefix(type);

    /// <summary>"race.elf" to "elf".</summary>
    public static string WithoutPrefix(string key) => key[(key.IndexOf('.') + 1)..];

    public bool ExistsIn(int year) => FoundedYear <= year && (RuinedYear is not { } ruined || ruined > year)
        && !(year >= EmptySince && year < ChangedYear);

    public Realm? OwnerIn(int year) => ChangedYear is { } changed && year >= changed ? Owner : Founder;

    /// <summary>The distance in cells, squared.</summary>
    public int SquaredDistanceTo(Site other) => SquaredDistanceTo(other.X, other.Y);

    public int SquaredDistanceTo(int x, int y)
    {
        int dx = X - x;
        int dy = Y - y;
        return dx * dx + dy * dy;
    }

    internal void SetPeople(string race, int count)
    {
        TotalPopulation += count - _population.GetValueOrDefault(race);
        _population[race] = count;
    }

    /// <summary>Nobody lives here any more.</summary>
    internal void Empty()
    {
        _population.Clear();
        TotalPopulation = 0;
    }

    public void Ruin(int year, HistoryEvent why)
    {
        State = "state.ruined";
        RuinedYear = year;
        RuinedEvent = why;
        Owner = null;
        Kin = null;
        Empty();
        Livelihood = null;
        ThemeKey = "theme.ruin_" + WithoutPrefix(RaceKey);
    }
}

/// <summary>A person, or a great beast.</summary>
public sealed partial class Figure(int id, string raceKey, string sex, int birthYear, Name name) : Subject(id)
{
    public override string Kind => "figure";

    public string RaceKey { get; } = raceKey;

    public string Sex { get; } = sex;

    public int BirthYear { get; internal set; } = birthYear;

    public Name Name { get; internal set; } = name;

    /// <summary>0 to 100 each.</summary>
    public required Dictionary<string, int> Traits { get; init; }

    public Site? Home { get; set; }

    public Dynasty? House { get; set; }

    public int? DeathYear { get; set; }

    public HistoryEvent? DeathEvent { get; set; }

    /// <summary>The realm whose army killed this figure.</summary>
    public Realm? SlainBy { get; set; }

    /// <summary>What others are to this figure. Only <see cref="HistoryState.AddLink"/> adds to it.</summary>
    internal List<FigureLink> Links { get; } = [];

    /// <summary>The thrones and offices held. Only <see cref="HistoryState.AddPosition"/> adds to it.</summary>
    internal List<PositionHeld> Positions { get; } = [];
}

/// <summary>A ruling house.</summary>
public sealed class Dynasty(int id, Realm realm, Name name) : Subject(id)
{
    public override string Kind => "dynasty";

    public Realm Realm { get; } = realm;

    public Name Name { get; } = name;

    public Figure Founder { get; set; } = null!;

    public int FoundedYear { get; set; }

    public int? EndedYear { get; set; }

    public HistoryEvent? FoundedEvent { get; set; }
}

public sealed class Artifact(int id, string type, string material, int quality, Figure? creator, Name name) : Subject(id)
{
    public override string Kind => "artifact";

    public string Type { get; } = type;

    public string Material { get; } = material;

    public int Quality { get; } = quality;

    /// <summary>Nobody made what fell from heaven.</summary>
    public Figure? Creator { get; } = creator;

    public Name Name { get; } = name;

    public HistoryEvent CreatedEvent { get; set; } = null!;

    /// <summary>Who has it, or the site where it is kept. Nobody, if it is lost.</summary>
    public Subject? Holder { get; private set; }

    /// <summary>Where it was last seen.</summary>
    public (int X, int Y) LastSeen { get; private set; }

    /// <summary>Lost, and waiting to be found.</summary>
    public bool IsLost { get; private set; }

    /// <summary>The realm that wants it back from the thief. Not set for what a beast took from a fallen realm.</summary>
    public Realm? TakenFrom { get; set; }

    /// <summary>The realm of the holder at the time it got there. Kept by the chronicle.</summary>
    public Realm? HolderRealm { get; internal set; }

    /// <summary>The event that moved it, if it moved in the chronicle.</summary>
    public HistoryEvent? CustodyEvent { get; internal set; }

    /// <summary>Someone is on the way to find it or to take it back.</summary>
    public bool IsSought { get; internal set; }

    /// <summary>In the hands of nobody, or lying in a ruin or an empty lair.</summary>
    public bool IsUnclaimed => Holder is null or Site { Owner: null };

    public void GiveTo(Subject holder, Site place) => GiveTo(holder, place.Cell);

    public void GiveTo(Subject holder, (int X, int Y) place) => (Holder, LastSeen, IsLost) = (holder, place, false);

    public void LoseAt(Site place) => LoseAt(place.Cell);

    public void LoseAt((int X, int Y) place) => (Holder, LastSeen, IsLost) = (null, place, true);
}

/// <summary>The home of a great beast.</summary>
public sealed class Lair(Site site, Creature creature)
{
    public Site Site { get; } = site;

    public Creature Creature { get; } = creature;

    public Figure Beast { get; set; } = null!;

    public int Arrived { get; set; }

    public HistoryEvent ArrivedEvent { get; set; } = null!;

    public List<BeastAttack> Attacks { get; } = [];

    /// <summary>The newest attack of the chronicle.</summary>
    public HistoryEvent? LastAttack { get; internal set; }

    /// <summary>The year a hero slew the beast.</summary>
    public int? SlainYear { get; set; }
}

public sealed record BeastAttack(int Year, Site Site, HistoryEvent Event, Realm? Owner);

/// <summary>Events told as one story, such as a war.</summary>
public sealed class EventCollection(int id, string type, Name name, int startYear, int endYear) : Subject(id)
{
    public override string Kind => "collection";

    public string Type { get; } = type;

    public Name Name { get; } = name;

    public int StartYear { get; } = startYear;

    /// <summary>Null while it goes on.</summary>
    public int? EndYear { get; set; } = endYear;

    public string OutcomeKey { get; set; } = "";
}

public sealed class War(Realm attacker, Realm defender, EventCollection collection)
{
    public Realm Attacker { get; } = attacker;

    public Realm Defender { get; } = defender;

    public EventCollection Collection { get; } = collection;

    public int Start => Collection.StartYear;

    public int End => Collection.EndYear!.Value;

    public List<Battle> Battles { get; } = [];

    public required string CauseKey { get; init; }

    public required HistoryEvent Declaration { get; init; }

    public bool AttackerWon { get; set; }

    /// <summary>The newest battle, or the declaration if there was none.</summary>
    public HistoryEvent LastEvent { get; set; } = null!;

    public HistoryEvent? PeaceEvent { get; set; }

    public bool Involves(Realm realm) => Attacker == realm || Defender == realm;

    public Realm EnemyOf(Realm realm) => Attacker == realm ? Defender : Attacker;
}

public sealed record Battle(int Year, Site Site, HistoryEvent Event);

public sealed record Plague(Realm Realm, int Year, HistoryEvent Event);

/// <summary>A tension that history leaves open, for the chronicle or a game to play out.</summary>
public sealed class StorySeed(
    int id, string type, int importance, HistoryEvent? cause, (string Role, Subject Subject)[] parties,
    (string Key, DbValue Value)[] details, Era era)
{
    public int Id { get; } = id;

    public string Type { get; } = type;

    public int Importance { get; } = importance;

    public HistoryEvent? Cause { get; } = cause;

    public (string Role, Subject Subject)[] Parties { get; } = parties;

    public (string Key, DbValue Value)[] Details { get; } = details;

    /// <summary>Whether the backstory or the chronicle left it.</summary>
    public Era Era { get; } = era;

    /// <summary>What settled it. Null while it is open.</summary>
    public HistoryEvent? ResolvedEvent { get; private set; }

    public string? OutcomeKey { get; private set; }

    public bool IsOpen => ResolvedEvent is null;

    /// <summary>Does nothing if it is settled already, or if there is no event to settle it.</summary>
    public void Resolve(HistoryEvent? why, string outcome)
    {
        if (IsOpen && why is not null)
        {
            (ResolvedEvent, OutcomeKey) = (why, outcome);
        }
    }

    /// <summary>The one who plays a part, such as "claimant".</summary>
    public T Party<T>(string role)
        where T : Subject => (T)Parties.First(p => p.Role == role).Subject;

    /// <summary>Someone else plays the part now, such as a new ruler whose throne is still disputed.</summary>
    internal void SetParty(string role, Subject subject) =>
        Parties[Array.FindIndex(Parties, p => p.Role == role)].Subject = subject;
}

/// <summary>What one figure is to another: a parent, a spouse, a rival.</summary>
public sealed class FigureLink(Figure figure, Figure other, string type, int startYear)
{
    public Figure Figure { get; } = figure;

    public Figure Other { get; } = other;

    public string Type { get; } = type;

    public int StartYear { get; } = startYear;

    public int? EndYear { get; set; }

    /// <summary>1 to 100, for friends and rivals in the chronicle.</summary>
    public int? Strength { get; set; }

    public HistoryEvent? Cause { get; set; }
}

/// <summary>A throne or an office, and how long someone held it.</summary>
public sealed class PositionHeld(Figure figure, Realm realm, string key, int startYear)
{
    public Figure Figure { get; } = figure;

    public Realm Realm { get; } = realm;

    public string Key { get; } = key;

    public int StartYear { get; } = startYear;

    public int? EndYear { get; set; }
}

/// <summary>How two living realms feel about each other.</summary>
/// <param name="standing">-100 (war) to 100 (alliance).</param>
public sealed class Relation(Realm a, Realm b, int standing, int sinceYear)
{
    public Realm A { get; } = a;

    public Realm B { get; } = b;

    public int Standing { get; set; } = standing;

    public int SinceYear { get; set; } = sinceYear;

    /// <summary>What the standing drifts back to in the chronicle.</summary>
    public int Usual { get; set; } = standing;

    /// <summary>The last thing that turned them against each other.</summary>
    internal HistoryEvent? SouredBy { get; set; }
}

/// <summary>A kind of creature that the peoples of today come from, or one of those peoples.</summary>
/// <param name="raceKey">Only for a people of today.</param>
/// <param name="name">Null for a people of today, which has the name of its race.</param>
/// <param name="shaper">The god who made it what it is.</param>
/// <param name="cell">Where it arose.</param>
/// <param name="changeKey">The text key for how it came to differ from its parent. The first species has none.</param>
public sealed class Species(
    int id, Species? parent, string? raceKey, Name? name, Deity shaper, int cell, int regionId, string biomeKey,
    int emergedYear, string? changeKey) : Subject(id)
{
    public override string Kind => "species";

    public Species? Parent { get; } = parent;

    public List<Species> Children { get; } = [];

    public string? RaceKey { get; } = raceKey;

    public Name? Name { get; } = name;

    public Deity Shaper { get; } = shaper;

    public int Cell { get; } = cell;

    public int RegionId { get; } = regionId;

    public string BiomeKey { get; } = biomeKey;

    public int EmergedYear { get; } = emergedYear;

    public string? ChangeKey { get; } = changeKey;

    public HistoryEvent EmergedEvent { get; set; } = null!;

    public int? EndedYear { get; set; }

    public HistoryEvent? EndedEvent { get; set; }
}

/// <summary>One of the two creatures that everyone descends from, or the first hero of a people.</summary>
public sealed class Forebear(int id, Species species, string sex, Name name) : Subject(id)
{
    public override string Kind => "forebear";

    public Species Species { get; } = species;

    public string Sex { get; } = sex;

    public Name Name { get; } = name;

    /// <summary>What they are first remembered for.</summary>
    public HistoryEvent FirstEvent { get; set; } = null!;
}
