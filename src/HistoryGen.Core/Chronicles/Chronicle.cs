using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using HistoryGen.Core.Definitions;
using HistoryGen.Core.History;
using HistoryGen.Core.Random;
using HistoryGen.Core.Schema;
using HistoryGen.Core.World;

namespace HistoryGen.Core.Chronicles;

/// <summary>
/// The years after the backstory, played out month by month. Every change is an
/// event, and every event links to its causes. Each realm, each figure and the
/// world have their own dice, so a change in one part of the story does not
/// reshuffle the others.
/// </summary>
/// <remarks>
/// A generated world has 50 to 1,000 years. A game can go on instead: call
/// <see cref="Advance"/> for as long as it runs, and never <see cref="Finish"/>.
/// </remarks>
public sealed class Chronicle
{
    public const int DefaultYears = 50;

    /// <summary>What the programs offer. Up to here, histories are checked for contradictions.</summary>
    public const int LeastYears = 50;
    public const int MostYears = 1000;

    /// <summary>An event at least this important ends the calm of the realms in it.</summary>
    private const int MajorImportance = 60;

    /// <summary>By <see cref="PairOf"/>.</summary>
    private readonly Dictionary<long, Relation> _relations = [];
    private readonly Dictionary<Figure, Pcg32> _figureDice = [];
    private Dictionary<long, int>? _borders;
    private List<(Figure Figure, int Due, Action Resolve)> _journeys = [];
    private Realm[] _livingRealms = [];
    private int _monthsTold;

    /// <summary>Sets the stage. No time passes yet.</summary>
    public Chronicle(HistoryState state)
    {
        State = state;
        State.Era = Era.Chronicle;
        State.Records = Records = new ChronicleRecords();
        Land = new LandFacts(state.Map);
        Placement = new SitePlacement(state, Land);
        WorldDice = state.Stream("chronicle_world");
        Court = new Court(this);
        War = new Warfare(this);
        Downfall = new Downfall(this);
        NewRealms = new NewRealms(this);
        Uprisings = new Uprisings(this);
        Quests = new Quests(this);
        Relics = new RelicKeeper(this);
        Towns = new Towns(this);
        Livelihoods = new Livelihoods(this);
        Hunger = new Hunger(this);
        Traditions = new Traditions(this);
        Oaths = new OldOaths(this);
        Offices = new Offices(this);
        Regents = new Regents(this);
        Ambitions = new Ambitions(this);
        Bonds = new Bonds(this);
        Vows = new Vows(this);
        Secrets = new Secrets(this);
        Economy = new Economy(this);
        Occupations = new Occupations(this);
        Tech = new Scholars(this);
        Faith = new Religion(this);
        Ascension = new Ascension(this);
        Disasters = new Disasters(this);
        Wild = new Wild(this);
        Fate = new HandOfFate(this);
        SetUp();
        Fate.CountThePeople();
    }

    public HistoryState State { get; }

    /// <summary>Months since the start, from 0.</summary>
    public int Tick { get; private set; }

    /// <summary>1 is the first year, 0 is before it.</summary>
    public int Year { get; private set; }

    public int Month { get; private set; }

    /// <summary>What a player can change. Until it is used, the history is that of the generator.</summary>
    public HandOfFate Fate { get; }

    internal ChronicleRecords Records { get; }

    internal LandFacts Land { get; }

    internal SitePlacement Placement { get; }

    internal Pcg32 WorldDice { get; }

    internal Court Court { get; }

    internal Warfare War { get; }

    internal Downfall Downfall { get; }

    internal NewRealms NewRealms { get; }

    internal Uprisings Uprisings { get; }

    internal Quests Quests { get; }

    internal RelicKeeper Relics { get; }

    internal Towns Towns { get; }

    internal Livelihoods Livelihoods { get; }

    internal Hunger Hunger { get; }

    internal Traditions Traditions { get; }

    internal OldOaths Oaths { get; }

    internal Offices Offices { get; }

    internal Regents Regents { get; }

    internal Ambitions Ambitions { get; }

    internal Bonds Bonds { get; }

    internal Vows Vows { get; }

    internal Secrets Secrets { get; }

    internal Economy Economy { get; }

    internal Occupations Occupations { get; }

    internal Scholars Tech { get; }

    internal Religion Faith { get; }

    internal Ascension Ascension { get; }

    internal Disasters Disasters { get; }

    internal Wild Wild { get; }

    /// <summary>Everyone alive, and those who died since the last new year.</summary>
    internal List<Figure> Living { get; private set; } = [];

    /// <summary>Wars and rebellions going on.</summary>
    internal int Conflicts { get; set; }

    /// <summary>The realms that stand now. A copy, because a realm may fall while a loop runs. It is made anew only when one fell or rose.</summary>
    internal Realm[] LivingRealms
    {
        get
        {
            if (!_livingRealms.AsSpan().SequenceEqual(CollectionsMarshal.AsSpan(State.LivingRealms)))
            {
                _livingRealms = [.. State.LivingRealms];
            }
            return _livingRealms;
        }
    }

    /// <summary>Adds a chronicle to a backstory.</summary>
    /// <param name="years">0 only sets the stage and closes the books.</param>
    /// <param name="atlas">An empty one, to get the map of each year.</param>
    public static Chronicle Run(HistoryState state, int years = DefaultYears, Atlas? atlas = null)
    {
        var chronicle = new Chronicle(state);
        atlas?.Draw(state, 0);
        for (int month = 0; month < years * 12; month++)
        {
            chronicle.Advance();
            if (chronicle.Month == 12)
            {
                atlas?.Draw(state, chronicle.Year);
            }
        }
        chronicle.Finish();
        atlas?.Draw(state, years);
        return chronicle;
    }

    /// <summary>One more month.</summary>
    public void Advance()
    {
        Tick = _monthsTold++;
        Year = 1 + Tick / 12;
        Month = 1 + Tick % 12;
        foreach (Realm realm in State.LivingRealms)
        {
            realm.Calm++;
            realm.Weariness = Math.Max(0, realm.Weariness - 1);
        }
        Court.AgeEveryone();
        Court.PursueGoals();
        Offices.FillVacancies();
        War.TemptMarshals();
        if (Tick % 3 == 0)
        {
            War.PlayPolitics();
        }
        War.Campaign();
        EndJourneys();
        Quests.LetBeastsRaid();
        Towns.BreedPlague();
        Ascension.PlayMonth();
        if (Month == 12)
        {
            EndYear();
        }
        Fate.EndMonth();
    }

    /// <summary>Closes the books: what is still open becomes story seeds, and the last markets are written down.</summary>
    public void Finish()
    {
        StorySeeds.Review(this);
        War.LeaveWarsOpen();
        if (_monthsTold > 0)
        {
            StorySeeds.PlantNew(this);
        }
        foreach (Figure figure in State.Figures.Where(f => f.IsAlive && !IsLive(f.Realm)))
        {
            figure.Realm = null;
        }
        Economy.Finish();
        Occupations.Finish();
        Ascension.Finish();
        foreach (Band band in Wild.Bands)
        {
            band.KnownStrength = band.Strength;
        }
        State.Era = Era.Backstory;
    }

    internal static bool IsLive([NotNullWhen(true)] Realm? realm) => realm is { IsFallen: false };

    // Events.

    /// <summary>Adds an event that happens now.</summary>
    /// <param name="causes">Null entries are skipped.</param>
    /// <param name="cell">The place on the map, if it is not that of the site.</param>
    internal HistoryEvent Tell(
        string type,
        int importance,
        (string Role, Subject Subject)[] who,
        (string Key, DbValue Value)[]? details = null,
        HistoryEvent?[]? causes = null,
        Site? site = null,
        (int X, int Y)? cell = null,
        EventCollection? collection = null)
    {
        if (importance >= MajorImportance)
        {
            foreach (Realm realm in who.Select(w => w.Subject).OfType<Realm>())
            {
                realm.Calm = 0;
            }
        }
        return State.AddEvent(type, Year, importance, who, details, causes, site, cell, collection, Month);
    }

    /// <summary>
    /// A chance in permille that something stirs around a realm. It grows in a long
    /// calm, and shrinks while many conflicts go on at once.
    /// </summary>
    internal bool Stirs(Realm realm, Pcg32 dice, int permille)
    {
        int pace = (600 + Math.Min(realm.Calm, 120) * 10) * 1000 / (1000 + 350 * Conflicts);
        return dice.ChancePermille(permille * pace / 1000);
    }

    // Realms.

    /// <summary>The percent bonus a realm has from what it knows, from its guilds, from its gods and from fate.</summary>
    internal static int BonusOf(Realm realm, string effect) =>
        realm.TechEffects.GetValueOrDefault(effect) + realm.GuildEffects.GetValueOrDefault(effect) + Religion.BonusOf(realm, effect) + (effect == "war" ? realm.HostBlessing : 0);

    /// <summary>Null unless both are realms that lived at the same time in the chronicle.</summary>
    internal Relation? RelationOf(Realm? a, Realm? b) =>
        a is null || b is null ? null : _relations.GetValueOrDefault(PairOf(a.Id, b.Id));

    /// <summary>One number for two realms, in either order. A browser finds it several times faster than a pair.</summary>
    private static long PairOf(int a, int b) => ((long)Math.Min(a, b) << 32) | (uint)Math.Max(a, b);

    internal int StandingOf(Realm a, Realm b) => RelationOf(a, b)?.Standing ?? 0;

    /// <param name="why">Remembered if the standing falls: it may be what a later war is about.</param>
    internal void ShiftStanding(Realm? a, Realm? b, int change, HistoryEvent? why = null)
    {
        if (RelationOf(a, b) is { } relation)
        {
            if (change < 0 && why is not null)
            {
                relation.SouredBy = why;
            }
            SetStanding(a!, b!, relation.Standing + change);
        }
    }

    internal void SetStanding(Realm a, Realm b, int standing)
    {
        if (RelationOf(a, b) is { } relation)
        {
            relation.Standing = Math.Clamp(standing, -100, 100);
            relation.SinceYear = Year;
        }
    }

    /// <summary>What a realm founded in the chronicle and every other think of each other.</summary>
    internal void MeetOthers(Realm realm)
    {
        foreach (Realm other in LivingRealms.Where(o => o != realm))
        {
            Relation relation = Tensions.RelationBetween(State, other, realm, AreNeighbours(other, realm));
            State.Relations.Add(relation);
            _relations[PairOf(other.Id, realm.Id)] = relation;
        }
    }

    internal bool AreNeighbours(Realm a, Realm b)
    {
        _borders ??= RealmPlacement.SharedBorders(State).ToDictionary(b => PairOf(b.Key.A, b.Key.B), b => b.Value);
        return _borders.GetValueOrDefault(PairOf(a.Id, b.Id)) >= Wars.MinSharedBorder;
    }

    /// <summary>The standing sites of a realm, in order of id. The array is shared, so nobody may change it.</summary>
    internal Site[] SitesOf(Realm realm) => realm.StandingSites ??= FindSitesOf(realm);

    private Site[] FindSitesOf(Realm realm)
    {
        var own = new List<Site>();
        foreach (Site site in State.Sites)
        {
            if (site.Owner == realm && !site.IsRuined && !site.IsLair)
            {
                own.Add(site);
            }
        }
        return [.. own];
    }

    internal int PeopleOf(Realm realm)
    {
        int people = 0;
        foreach (Site site in SitesOf(realm))
        {
            people += site.TotalPopulation;
        }
        return people;
    }

    /// <summary>The strength of an army grows with the square root of the people behind it.</summary>
    internal int ArmyOf(Realm realm) => ArmyOf(realm.ValueOf("war"), PeopleOf(realm));

    internal static int ArmyOf(int war, int people) =>
        RealmPlacement.SquareRoot(people) * (60 + war) / 100;

    /// <summary>The nearest of some sites. If two are as near, the first.</summary>
    internal static Site? Nearest(IEnumerable<Site> sites, Site to) => sites.MinBy(s => s.SquaredDistanceTo(to));

    internal static Site? Largest(IEnumerable<Site> sites) => sites.MaxBy(s => s.TotalPopulation);

    /// <summary>
    /// Adds people, or takes them away, in proportion to the races that live there.
    /// The rest of the division goes to the largest race. Never below zero.
    /// </summary>
    internal static void AddPeople(Site site, int change)
    {
        int total = site.TotalPopulation;
        if (total <= 0)
        {
            if (change > 0)
            {
                site.Empty();
                site.SetPeople(site.RaceKey, change);
            }
            return;
        }
        if (site.Population.Count == 1)
        {
            site.SetPeople(site.Population.Keys.First(), Math.Max(0, total + change));
            return;
        }
        string[] races = [.. site.Population.Keys.Order(StringComparer.Ordinal)];
        int left = change;
        foreach (string race in races)
        {
            int share = change * site.Population[race] / total;
            site.SetPeople(race, Math.Max(0, site.Population[race] + share));
            left -= share;
        }
        string largest = races.MaxBy(r => site.Population[r])!;
        site.SetPeople(largest, Math.Max(0, site.Population[largest] + left));
    }

    internal static void AddWealth(Site site, int change) => site.Wealth = Math.Clamp(site.Wealth + change, 0, 100);

    // Land.

    /// <summary>
    /// A site changes hands. The land that is nearer to it than to any other site
    /// of its old owner goes with it.
    /// </summary>
    internal void Transfer(Site site, Realm to, HistoryEvent why)
    {
        int size = State.Map.Size;
        if (site.Owner is { } from)
        {
            site.Kin ??= from;
            Site[] others = [.. SitesOf(from).Where(s => s != site)];
            foreach (int cell in CellsAround(site, size / 8))
            {
                if (State.Territory[cell] != from.Id)
                {
                    continue;
                }
                int x = cell % size;
                int y = cell / size;
                int distance = site.SquaredDistanceTo(x, y);
                if (!Array.Exists(others, o => o.SquaredDistanceTo(x, y) < distance))
                {
                    State.Territory[cell] = to.Id;
                }
            }
        }
        State.Territory[CellOf(site)] = to.Id;
        site.Owner = to;
        site.RiteBan = null;
        site.HasDefied = false;
        site.ChangedYear = Year;
        site.ChangeEvent = why;
        _borders = null;
    }

    /// <summary>The wild land around a new site becomes the realm's.</summary>
    internal void ClaimLandAround(Site site, Realm realm)
    {
        const int Radius = 3;
        int size = State.Map.Size;
        foreach (int cell in CellsAround(site, Radius))
        {
            if (site.SquaredDistanceTo(cell % size, cell / size) <= Radius * Radius
                && State.Territory[cell] == 0 && State.Map.Water[cell] == Water.Land)
            {
                State.Territory[cell] = realm.Id;
            }
        }
        State.Territory[CellOf(site)] = realm.Id;
        _borders = null;
    }

    internal void GiveAllLand(Realm from, Realm to)
    {
        State.Territory.AsSpan().Replace(from.Id, to.Id);
        _borders = null;
    }

    /// <summary>The land of a realm belongs to nobody any more.</summary>
    internal void AbandonAllLand(Realm realm)
    {
        State.Territory.AsSpan().Replace(realm.Id, 0);
        _borders = null;
    }

    internal int CellOf(Site site) => site.Y * State.Map.Size + site.X;

    /// <summary>The cells of a square around a site, row by row.</summary>
    internal IEnumerable<int> CellsAround(Site site, int radius)
    {
        int size = State.Map.Size;
        for (int y = Math.Max(0, site.Y - radius); y <= Math.Min(size - 1, site.Y + radius); y++)
        {
            for (int x = Math.Max(0, site.X - radius); x <= Math.Min(size - 1, site.X + radius); x++)
            {
                yield return y * size + x;
            }
        }
    }

    // Figures.

    /// <summary>The dice of a figure.</summary>
    internal Pcg32 DiceOf(Figure figure)
    {
        if (!_figureDice.TryGetValue(figure, out Pcg32? dice))
        {
            _figureDice[figure] = dice = State.Stream("chronicle_figure", figure.Id);
        }
        return dice;
    }

    /// <summary>Null for a beast.</summary>
    internal Race? RaceOf(Figure figure) => State.Definitions.FindRace(figure.RaceKey);

    internal int AgeOf(Figure figure) => Year - figure.BirthYear;

    internal bool IsAdult(Figure figure) => RaceOf(figure) is { } race && AgeOf(figure) >= race.MaturityAge;

    /// <summary>Someone steps into the story: a general, a hero, a spouse.</summary>
    /// <param name="race">That of the realm unless given.</param>
    internal Figure AddPerson(
        Realm realm, int age, Site home, Dynasty? house = null, string? sex = null, Race? race = null)
    {
        Figure figure = State.AddPerson(race ?? realm.Race, Year - age, home, house, sex);
        figure.Realm = realm;
        Livelihoods.Raise(figure);
        if (IsAdult(figure))
        {
            Occupations.Train(figure);
        }
        Living.Add(figure);
        return figure;
    }

    internal Figure AddBeast(Creature creature, int age, Site home)
    {
        Figure beast = State.AddBeast(creature, Year - age, home);
        Living.Add(beast);
        return beast;
    }

    /// <summary>Ends a life with an event, in which the figure has the role "figure".</summary>
    /// <param name="site">Where they died; at home unless given.</param>
    internal HistoryEvent Kill(
        Figure figure,
        string type,
        int importance,
        (string Role, Subject Subject)[]? others = null,
        (string Key, DbValue Value)[]? details = null,
        HistoryEvent?[]? causes = null,
        Site? site = null)
    {
        if (!figure.IsAlive)
        {
            return figure.DeathEvent!;
        }
        figure.DeathYear = Year;
        HistoryEvent death = Tell(type, importance, [("figure", figure), .. others ?? []], details, causes, site ?? figure.Home);
        figure.DeathEvent = death;
        Traditions.OnDeath(figure, death);
        Offices.OnDeath(figure);
        Regents.OnDeath(figure);
        // While the dead still have a spouse and friends.
        Vows.OnDeath(figure, death);
        Secrets.OnDeath(figure, death);
        Bonds.OnDeath(figure, death);
        Court.OnDeath(figure, death);
        Faith.OnDeath(figure, death);
        return death;
    }

    internal void SetGoal(Figure figure, Goal goal)
    {
        goal.Since = Tick;
        figure.Goal = goal;
    }

    /// <summary>Sends a figure on a journey or into a duel, which ends some months from now if they are still alive.</summary>
    internal void Send(Figure figure, int months, Action resolve)
    {
        figure.IsBusy = true;
        _journeys.Add((figure, Tick + Math.Max(1, months), resolve));
    }

    private void SetUp()
    {
        foreach (Relation relation in State.Relations)
        {
            _relations[PairOf(relation.A.Id, relation.B.Id)] = relation;
            relation.SouredBy = State.Wars.Where(w => w.Involves(relation.A) && w.Involves(relation.B)).MaxBy(w => w.End)?.PeaceEvent;
        }
        foreach (Realm realm in State.LivingRealms)
        {
            realm.Dice = State.Stream("chronicle_realm", realm.Id);
        }
        // The marriages of the last 80 years still hold if the two realms are on good terms.
        foreach (Realm realm in State.LivingRealms)
        {
            foreach ((Realm ally, int year) in realm.Allies)
            {
                if (year > -80 && StandingOf(realm, ally) >= 20)
                {
                    realm.SwornAllies.Add(ally);
                    ally.SwornAllies.Add(realm);
                }
            }
        }
        Livelihoods.SetUp();
        Court.SetUp();
        Relics.SetUp();
        TakeUpStorySeeds();
        Bonds.SetUp();
        Faith.SetUp();
        Origins.Write(State);
        Myths.Write(State);
        FirstWorks.Write(State);
        Oaths.SetUp();
        Disasters.SetUp();
        Tech.SetUp();
        Economy.SetUp();
        Occupations.SetUp();
        NewRealms.SetUp();
        TakeSnapshots();
    }

    /// <summary>What the story seeds of the backstory make the realms want.</summary>
    private void TakeUpStorySeeds()
    {
        foreach (StorySeed seed in State.StorySeeds)
        {
            switch (seed.Type)
            {
                case "seed.border_dispute":
                    seed.Party<Realm>("claimant").Claims.Add(seed.Party<Site>("site"));
                    break;
                case "seed.religious_split":
                    seed.Party<Realm>("civ").Split = seed;
                    break;
                case "seed.stolen_relic":
                    Realm victim = seed.Party<Realm>("claimant");
                    Realm? thief = seed.Party<Subject>("holder") as Realm ?? seed.Party<Artifact>("artifact").HolderRealm;
                    if (IsLive(victim) && thief is not null && thief != victim)
                    {
                        victim.Grudges[thief] = new Grudge("cause.relic", seed.Cause);
                    }
                    break;
            }
        }
    }

    private void EndYear()
    {
        Towns.GrowOrShrink();
        foreach (Realm realm in LivingRealms)
        {
            Towns.SendSettlers(realm);
            Relics.CraftMasterwork(realm);
            Faith.Convert(realm);
            Hunger.EndYear(realm);
        }
        Quests.SendSeekers();
        Quests.SendHunters();
        Livelihoods.EndYear();
        Traditions.EndYear();
        Oaths.EndYear();
        Regents.EndYear();
        Faith.BreakAway();
        Court.EndYear();
        Bonds.Fade();
        Ambitions.EndYear();
        Vows.EndYear();
        Secrets.EndYear();
        // Before the books are written, so that a new realm has its own.
        Uprisings.EndYear();
        NewRealms.EndYear();
        Economy.EndYear();
        Occupations.EndYear();
        Tech.EndYear();
        Disasters.EndYear();
        Wild.EndYear();
        Faith.EndYear();
        Ascension.EndYear();
        Economy.CloseLostRoutes();
        Occupations.ReviewGuilds();
        StorySeeds.Review(this);
        TakeSnapshots();
        Living = [.. Living.Where(f => f.IsAlive)];
    }

    private void TakeSnapshots() =>
        Records.Snapshots.AddRange(State.Sites.Select(s => new SiteSnapshot(s, Year, s.TotalPopulation, s.Wealth, s.Owner)));

    private void EndJourneys()
    {
        if (!_journeys.Exists(j => j.Due <= Tick))
        {
            return;
        }
        var due = _journeys.Where(j => j.Due <= Tick).ToList();
        _journeys = [.. _journeys.Where(j => j.Due > Tick)];
        foreach ((Figure figure, _, Action resolve) in due)
        {
            figure.IsBusy = false;
            if (figure.IsAlive)
            {
                resolve();
            }
        }
    }
}
