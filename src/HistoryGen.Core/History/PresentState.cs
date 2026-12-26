using HistoryGen.Core.Definitions;
using HistoryGen.Core.Random;

namespace HistoryGen.Core.History;

// What only the chronicle keeps about realms, sites and figures: how things stand
// this month. The backstory leaves all of it empty.

public sealed partial class Realm
{
    /// <summary>A year so long ago that no waiting time counts from it.</summary>
    internal const int Never = -100;

    /// <summary>The dice of this realm.</summary>
    internal Pcg32 Dice { get; set; } = null!;

    /// <summary>Months since its last major event.</summary>
    internal int Calm { get; set; }

    // War and diplomacy.

    /// <summary>Months until it is ready for another war.</summary>
    internal int Weariness { get; set; }

    internal HashSet<Realm> SwornAllies { get; } = [];

    /// <summary>The realms it has a score to settle with, and why.</summary>
    internal Dictionary<Realm, Grudge> Grudges { get; } = [];

    /// <summary>How many percent stronger fate makes its armies.</summary>
    internal int HostBlessing { get; set; }

    /// <summary>Sites of others that it says are its own.</summary>
    internal List<Site> Claims { get; } = [];

    // The court.

    /// <summary>Who holds each office.</summary>
    internal Dictionary<string, Figure> Offices { get; } = [];

    /// <summary>The marshal, for as long as the army follows them.</summary>
    internal Figure? General { get; set; }

    /// <summary>Who takes the throne when the ruler falls to their hand.</summary>
    internal Figure? Usurper { get; set; }

    /// <summary>Who rules for a child on the throne, or still does although the child is grown.</summary>
    internal Figure? Regent { get; set; }

    /// <summary>How the regent came to rule, or why they still do.</summary>
    internal HistoryEvent? RegencyEvent { get; set; }

    internal bool RegentClings { get; set; }

    // The economy.

    internal int Treasury { get; set; }

    internal int Income { get; set; }

    internal int Expenses { get; set; }

    internal int Taxes { get; set; }

    /// <summary>What thieves at court took since the last books.</summary>
    internal int Skimmed { get; set; }

    internal int People { get; set; }

    /// <summary>One for each good, in the order of the definitions.</summary>
    internal GoodMarket[] Market { get; set; } = [];

    /// <summary>Years in a row with an empty treasury.</summary>
    internal int YearsBroke { get; set; }

    /// <summary>The last famine.</summary>
    internal HistoryEvent? Famine { get; set; }

    internal HistoryEvent? BrokeEvent { get; set; }

    internal int LastEmptyYear { get; set; } = Never;

    internal int LastTaxRise { get; set; } = Never;

    internal int LastWorks { get; set; } = Never;

    /// <summary>
    /// The last year of a drought. The first version began with 0 here, so
    /// every realm has a poor harvest in year 0, before the first month.
    /// </summary>
    internal int DroughtUntil { get; set; }

    /// <summary>The newest drought.</summary>
    internal HistoryEvent? DroughtEvent { get; set; }

    /// <summary>The last year of famine.</summary>
    internal int HungryYear { get; set; } = Never;

    // The way of life.

    /// <summary>How most of its people find their food.</summary>
    public Livelihood? Livelihood { get; internal set; }

    public Customs? Customs { get; internal set; }

    /// <summary>What its way of life and its law add to what its race is like.</summary>
    internal Dictionary<string, int> Shifts { get; } = [];

    internal int Aggression => Shifted("aggression", Race.Aggression);

    internal int Expansion => Shifted("expansion", Race.Expansion);

    internal int Cohesion => Shifted("cohesion", Race.Cohesion);

    /// <summary>How dear something is to its people, such as craft or war, 0 to 100.</summary>
    internal int ValueOf(string key) => Shifted(key, Race.Values.GetValueOrDefault(key));

    private int Shifted(string key, int value) => Math.Clamp(value + Shifts.GetValueOrDefault(key), 0, 100);

    /// <summary>Null until someone asks, and again as soon as a site is won, lost, ruined or settled. See <see cref="Chronicles.Chronicle.SitesOf"/>.</summary>
    internal Site[]? StandingSites { get; set; }

    internal void ForgetSites() => StandingSites = null;

    // Work.

    /// <summary>All work that was ever done in it, in the order it came.</summary>
    internal Dictionary<Occupation, WorkInRealm> Works { get; } = new(ReferenceEqualityComparer.Instance);

    /// <summary>How many have each occupation, in the order of the definitions.</summary>
    internal int[] Workers { get; set; } = [];

    /// <summary>Those who do not have to win food.</summary>
    internal int FreeHands { get; set; }

    /// <summary>The sum of the bonuses of its guilds, in percent.</summary>
    internal Dictionary<string, int> GuildEffects { get; } = [];

    // Technology.

    internal HashSet<string> Technologies { get; } = [];

    /// <summary>The sum of the bonuses of all it knows, in percent.</summary>
    internal Dictionary<string, int> TechEffects { get; } = [];

    internal int Research { get; set; }

    /// <summary>What its scholars work on.</summary>
    internal Technology? Project { get; set; }

    /// <summary>1 bronze, 2 iron, 3 steel, 4 invention.</summary>
    internal int Age { get; set; } = 1;

    // Faith.

    /// <summary>How well its people keep the faith, 0 to 100.</summary>
    internal int Devotion { get; set; }

    /// <summary>How its gods regard it, 0 to 100.</summary>
    internal int Favour { get; set; }

    internal int Temples { get; set; }

    /// <summary>The faiths whose gods it angered, oldest offence first.</summary>
    internal List<Wrath> Wraths { get; } = [];

    /// <summary>A split of the faith left by the backstory.</summary>
    internal StorySeed? Split { get; set; }

    /// <summary>The newest split of its faith in the chronicle.</summary>
    internal NewSect? NewSect { get; set; }

    internal int LastFervour { get; set; } = Never;

    internal int LastBattleAid { get; set; } = Never;

    internal bool HasOpenSplit => Split is { IsOpen: true };
}

/// <summary>What a people keeps from its first way of life, even if it finds its food in another way today.</summary>
public sealed record Customs(Feast Feast, string Burial, Law Law);

/// <summary>Supply, demand and price of one good in one realm.</summary>
internal sealed class GoodMarket
{
    public int Made { get; init; }

    /// <summary>What it makes, and what trade brings or takes.</summary>
    public int Supply { get; set; }

    public int Demand { get; init; }

    public int Price { get; set; }
}

/// <summary>The anger of the gods of a faith.</summary>
internal sealed class Wrath(Faith faith, HistoryEvent cause)
{
    public Faith Faith { get; } = faith;

    public HistoryEvent Cause { get; } = cause;

    /// <summary>After this many years they forget it.</summary>
    public int YearsLeft { get; set; } = 10;
}

internal sealed record NewSect(HistoryEvent Event, Faith OldFaith, Faith Faith, int Year);

public sealed partial class Site
{
    /// <summary>The event of the chronicle that founded it, ruined it or gave it to another realm.</summary>
    internal HistoryEvent? ChangeEvent { get; set; }

    /// <summary>The realm its people feel they belong to, if another took it in the chronicle.</summary>
    internal Realm? Kin { get; set; }

    /// <summary>How its people find their food.</summary>
    public Livelihood? Livelihood { get; internal set; }

    /// <summary>The newest event about the rites its conquerors forbade.</summary>
    internal HistoryEvent? RiteBan { get; set; }

    internal bool HasDefied { get; set; }

    /// <summary>A band of monsters lives in it.</summary>
    internal bool IsNest { get; set; }
}

public sealed partial class Figure
{
    /// <summary>The realm they belong to today, or belonged to when they died.</summary>
    public Realm? Realm { get; internal set; }

    /// <summary>How the people they grew up with find their food. It stays when they move away.</summary>
    public Livelihood? Upbringing { get; internal set; }

    /// <summary>The work they learned. Those of a great house learn to rule instead.</summary>
    public Occupation? Occupation { get; internal set; }

    /// <summary>The customs they grew up with.</summary>
    internal Customs? Customs { get; set; }

    /// <summary>What they want.</summary>
    public Goal? Goal { get; internal set; }

    /// <summary>What they swore to do with their life, also when it is over.</summary>
    internal Vow? Vow { get; set; }

    /// <summary>The vow has taken so much of them that they serve nobody.</summary>
    internal bool IsConsumed => Vow is { IsOpen: true, Price: not null };

    public bool IsAlive => DeathYear is null;

    /// <summary>The month in which they grow a year older.</summary>
    internal int LifeMonth => 1 + Id % 12;

    internal Figure? Spouse { get; set; }

    internal int Children { get; set; }

    internal bool IsExiled { get; set; }

    /// <summary>The realms that cast them out and have not taken them back.</summary>
    internal HashSet<Realm> BanishedBy { get; } = [];

    /// <summary>Left the world behind for the path of ascension.</summary>
    internal bool IsRecluse { get; set; }

    /// <summary>On a journey or in a duel that is not decided yet.</summary>
    internal bool IsBusy { get; set; }

    internal bool HasFled { get; set; }

    /// <summary>Friends and rivals.</summary>
    internal Dictionary<Figure, Bond> Bonds { get; } = [];

    internal int Renown { get; set; }

    /// <summary>The office they hold at court, such as position.marshal.</summary>
    internal string? Office { get; set; }

    internal HistoryEvent? CrownedEvent { get; set; }

    internal HistoryEvent? RenouncedEvent { get; set; }

    internal HistoryEvent? AvengedEvent { get; set; }

    internal HistoryEvent? FavourEvent { get; set; }

    internal HistoryEvent? AmbitionEvent { get; set; }

    internal int DisgracedYear { get; set; } = Realm.Never;

    /// <summary>Hands lost to the law.</summary>
    internal int LostHands { get; set; }

    /// <summary>With no hand left nobody fights, forges or kills any more.</summary>
    internal bool IsHandless => LostHands >= 2;

    /// <summary>How often they took from the treasury, and how much.</summary>
    internal (int Times, int Amount) Theft { get; set; }

    /// <summary>Neither exiled, gone abroad nor withdrawn from the world, so they can still inherit.</summary>
    internal bool IsAtHome => !IsExiled && !HasFled && !IsRecluse;
}

/// <param name="CauseKey">The text key of the reason, such as cause.relic.</param>
/// <param name="Why">What the other realm did.</param>
internal sealed record Grudge(string CauseKey, HistoryEvent? Why);

/// <param name="Strength">1 to 100.</param>
internal sealed record Bond(string Kind, int Strength);

internal enum Wish
{
    Avenge,
    Return,
    Peace,
}

/// <summary>What someone swore to do with their life.</summary>
/// <param name="target">The enemy, the lost home, or the realm to make peace with.</param>
internal sealed class Vow(Wish wish, Subject target, HistoryEvent oath)
{
    public Wish Wish { get; } = wish;

    public Subject Target { get; } = target;

    public HistoryEvent Oath { get; } = oath;

    /// <summary>Where they belonged when they swore.</summary>
    public Realm? Realm { get; init; }

    /// <summary>Who ruled when they were cast out.</summary>
    public Figure? Judge { get; init; }

    /// <summary>What it cost them.</summary>
    public HistoryEvent? Price { get; set; }

    /// <summary>They mean to come home on their own terms.</summary>
    public bool IsProud { get; init; }

    /// <summary>The war in which they swore to end it is over.</summary>
    public bool HasSeenPeace { get; set; }

    /// <summary>How it ended.</summary>
    public HistoryEvent? End { get; set; }

    public bool IsOpen => End is null;
}

/// <summary>What a figure wants. It decides what they try to do.</summary>
/// <param name="key">Such as goal.rule or goal.avenge.</param>
/// <param name="target">The realm, enemy, beast, relic or god it is about.</param>
public sealed class Goal(string key, Subject? target = null)
{
    public string Key { get; } = key;

    public Subject? Target { get; internal set; } = target;

    /// <summary>The month it began.</summary>
    internal int Since { get; set; }

    internal HistoryEvent? Cause { get; set; }

    /// <summary>For goal.rule: how far the plot is, 100 when it is ready.</summary>
    internal int Plot { get; set; }

    internal HistoryEvent? PlotEvent { get; set; }

    /// <summary>For goal.avenge: who died.</summary>
    internal Figure? Slain { get; init; }

    /// <summary>For goal.office: which one.</summary>
    internal string? Office { get; init; }

    /// <summary>For goal.faith: the pilgrimage is done.</summary>
    internal bool IsPilgrim { get; set; }
}
