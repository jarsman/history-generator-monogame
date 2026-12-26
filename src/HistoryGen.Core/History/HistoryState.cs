using HistoryGen.Core.Definitions;
using HistoryGen.Core.Random;
using HistoryGen.Core.Schema;
using HistoryGen.Core.World;

namespace HistoryGen.Core.History;

/// <summary>Everything that is known about the past of a world, while it is being made.</summary>
public sealed class HistoryState
{
    private static readonly string[] TraitKeys =
        ["ambition", "bravery", "cruelty", "greed", "piety", "skill_craft", "skill_lore", "skill_rule", "skill_war"];

    private readonly List<FigureLink> _links = [];
    private readonly List<PositionHeld> _positions = [];

    /// <summary>The places that a war is named after.</summary>
    private readonly HashSet<string> _usedWords = [];

    internal HistoryState(WorldMap map, HistoryDefinitions definitions)
    {
        Map = map;
        Definitions = definitions;
        Scale = WorldScale.For(map.Size);
        Names = new Names(map.Settings.Seed, definitions);
        Territory = new int[map.CellCount];
    }

    public WorldMap Map { get; }

    public HistoryDefinitions Definitions { get; }

    public WorldScale Scale { get; }

    public Names Names { get; }

    /// <summary>Which part of history is being written now.</summary>
    internal Era Era { get; set; }

    /// <summary>Realms, faiths, gods and bands. The id is the index + 1, as in every list of subjects.</summary>
    public List<Entity> Entities { get; } = [];

    public List<Site> Sites { get; } = [];

    public List<Figure> Figures { get; } = [];

    public List<Dynasty> Dynasties { get; } = [];

    public List<Artifact> Artifacts { get; } = [];

    /// <summary>The peoples and all they come from, each after its parent. Empty until the chronicle begins.</summary>
    public List<Species> Species { get; } = [];

    /// <summary>The first two creatures, and after them the first hero of each people.</summary>
    public List<Forebear> Forebears { get; } = [];

    /// <summary>When anyone first did a kind of work, by the key of the occupation. Only for those older than the chronicle.</summary>
    internal Dictionary<string, HistoryEvent> FirstWorks { get; } = [];

    /// <summary>Those that nobody has broken.</summary>
    internal List<OldOath> OldOaths { get; } = [];

    /// <summary>What follows the house of an oath breaker.</summary>
    public Curse? Curse { get; internal set; }

    /// <summary>In the order they were made, not by date.</summary>
    public List<HistoryEvent> Events { get; } = [];

    public List<EventCollection> Collections { get; } = [];

    public List<StorySeed> StorySeeds { get; } = [];

    /// <summary>Those of one figure are in <see cref="Figure.Links"/> too, as nobody wants to search a thousand years for them.</summary>
    public IReadOnlyList<FigureLink> Links => _links;

    /// <summary>Those of one figure are in <see cref="Figure.Positions"/> too.</summary>
    public IReadOnlyList<PositionHeld> Positions => _positions;

    public List<Relation> Relations { get; } = [];

    public List<Realm> LivingRealms { get; } = [];

    public List<Realm> FallenRealms { get; } = [];

    public IEnumerable<Realm> AllRealms => LivingRealms.Concat(FallenRealms);

    public List<Faith> Faiths { get; } = [];

    public List<Lair> Lairs { get; } = [];

    public List<War> Wars { get; } = [];

    public List<Plague> Plagues { get; } = [];

    /// <summary>What the chronicle wrote down, or null if there is none yet.</summary>
    public ChronicleRecords? Records { get; internal set; }

    /// <summary>For each cell the id of the realm that owns it, or 0 for the wild.</summary>
    public int[] Territory { get; }

    /// <summary>A new random stream for one stage.</summary>
    internal Pcg32 Stream(string stage, long subId = 0) => SeedStreams.Stream(Map.Settings.Seed, stage, subId);

    internal static int Month(Pcg32 rng) => rng.Range(1, 12);

    internal Realm? RealmAt(Site site) =>
        Territory[site.Y * Map.Size + site.X] is var id and > 0 ? (Realm)Entities[id - 1] : null;

    /// <summary>The oldest site in a cell.</summary>
    internal Site? SiteAt((int X, int Y) cell) => Sites.Find(s => s.Cell == cell);

    /// <summary>The sites a realm built, in order of id.</summary>
    internal List<Site> SitesFoundedBy(Realm realm) => [.. Sites.Where(s => s.Founder == realm)];

    /// <param name="site">Where it happened.</param>
    /// <param name="cell">The place on the map, if it is not that of the site.</param>
    /// <param name="causes">Null entries are skipped.</param>
    internal HistoryEvent AddEvent(
        string type,
        int year,
        int importance,
        (string Role, Subject Subject)[] who,
        (string Key, DbValue Value)[]? details = null,
        HistoryEvent?[]? causes = null,
        Site? site = null,
        (int X, int Y)? cell = null,
        EventCollection? collection = null,
        int month = 0)
    {
        var added = new HistoryEvent
        {
            Order = Events.Count,
            Type = type,
            Era = Era,
            Year = year,
            Month = HistoryEvent.PrecisionOf(year) == DatePrecision.Exact ? month : 0,
            Participants = who,
            Details = details ?? [],
            Importance = Math.Clamp(importance, 0, 100),
            Site = site,
            // A band may roam one step off the western edge.
            Cell = cell is { X: >= 0 } ? cell : site?.Cell,
            Collection = collection,
        };
        foreach (HistoryEvent? cause in causes ?? [])
        {
            if (cause is null || added.Causes.Contains(cause))
            {
                continue;
            }
            added.Causes.Add(cause);
            // An effect in the same year never comes before its cause.
            if (cause.Year == year && cause.Month > added.Month)
            {
                added.Month = cause.Month;
            }
        }
        Events.Add(added);
        return added;
    }

    /// <summary>A named war, whose events belong together.</summary>
    /// <param name="ground">Where it is about to be fought. The war is named after a place there that has no war yet.</param>
    internal EventCollection AddCollection(string type, Pcg32 rng, Realm nameGiver, Site? ground, int start, int end)
    {
        Name name = Names.Pick("collection", rng, "war", nameGiver.Race.Language);
        IEnumerable<Site> near = ground is null ? [] : [ground, .. Sites.Where(s => s != ground && s.Owner == ground.Owner).OrderBy(s => s.Id),
            .. Sites.Where(s => s.Owner == nameGiver).OrderBy(s => s.Id),
            // After many wars the names at hand are used up.
            .. Sites.OrderBy(s => ground?.SquaredDistanceTo(s) ?? 0).ThenBy(s => s.Id)];
        name = name with { Word = near.Select(s => s.Name.Word).FirstOrDefault(w => w is not null && !_usedWords.Contains(w)) };
        var collection = new EventCollection(Collections.Count + 1, type, name, start, end);
        Collections.Add(collection);
        if (name.Word is { } word)
        {
            _usedWords.Add(word);
        }
        return collection;
    }

    internal void AddLink(FigureLink link)
    {
        _links.Add(link);
        link.Figure.Links.Add(link);
    }

    internal void AddPosition(PositionHeld position)
    {
        _positions.Add(position);
        position.Figure.Positions.Add(position);
    }

    /// <param name="name">Null for a new name.</param>
    internal Dynasty AddHouse(Pcg32 rng, Realm realm, int founded, Name? name = null)
    {
        name ??= Names.Pick("dynasty", rng, "house", realm.Race.Language, "house");
        var house = new Dynasty(Dynasties.Count + 1, realm, name) { FoundedYear = founded };
        Dynasties.Add(house);
        return house;
    }

    internal Artifact AddArtifact(Pcg32 rng, string type, string material, int quality, Figure? creator, Race race)
    {
        Name name = Names.Pick("artifact", rng, "artifact", race.Language);
        var artifact = new Artifact(Artifacts.Count + 1, type, material, quality, creator, name);
        Artifacts.Add(artifact);
        return artifact;
    }

    internal Figure AddPerson(Race race, int birthYear, Site? home = null, Dynasty? house = null, string? sex = null) =>
        AddFigure(race.Key, race.Language, "person", birthYear, home, house, sex);

    internal Figure AddBeast(Creature creature, int birthYear, Site home) =>
        AddFigure(creature.Key, Definitions.CreatureLanguage, "beast", birthYear, home, null, "sex.none");

    /// <summary>Ends a figure's life with an event, in which it has the role "figure".</summary>
    internal HistoryEvent Kill(
        Figure figure,
        int year,
        string type,
        int importance,
        Pcg32 rng,
        (string Role, Subject Subject)[]? others = null,
        string? cause = null,
        HistoryEvent?[]? causes = null,
        Site? site = null)
    {
        figure.DeathYear = year;
        figure.DeathEvent = AddEvent(type, year, importance, [("figure", figure), .. others ?? []],
            cause is null ? null : [("cause_key", cause)], causes, site, month: Month(rng));
        return figure.DeathEvent;
    }

    /// <summary>Settles new people, with the race of the site in the majority.</summary>
    internal void Populate(Site site, Pcg32 rng, string? minorityRace = null)
    {
        SiteType type = Definitions.SiteType(site.Type);
        int total = rng.Range(type.Population);
        site.Empty();
        if (minorityRace is not null && total > 0)
        {
            int share = total * rng.Range(5, 20) / 100;
            site.SetPeople(minorityRace, share);
            total -= share;
        }
        if (total > 0)
        {
            site.SetPeople(site.RaceKey, total);
        }
        site.Wealth = rng.Range(5, 40) + type.Rank * 10;
    }

    /// <summary>Every figure has its own random stream, so one more trait never changes who comes after.</summary>
    private Figure AddFigure(
        string raceKey, Language language, string namePool, int birthYear, Site? home, Dynasty? house, string? sex)
    {
        int id = Figures.Count + 1;
        Pcg32 rng = Stream("figure", id);
        sex ??= rng.ChancePermille(500) ? "sex.female" : "sex.male";
        var traits = new Dictionary<string, int>();
        foreach (string key in TraitKeys)
        {
            traits[key] = rng.Range(0, 100);
        }
        Name name = Names.Pick("figure", rng, namePool, language, sex == "sex.none" ? namePool : Site.WithoutPrefix(sex));
        var figure = new Figure(id, raceKey, sex, birthYear, name) { Traits = traits, Home = home, House = house };
        Figures.Add(figure);
        return figure;
    }
}
