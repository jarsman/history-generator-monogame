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

    /// <summary>Realms and faiths. The id is the index + 1, as in every list of subjects.</summary>
    public List<Entity> Entities { get; } = [];

    public List<Site> Sites { get; } = [];

    public List<Figure> Figures { get; } = [];

    public List<Dynasty> Dynasties { get; } = [];

    public List<Artifact> Artifacts { get; } = [];

    /// <summary>In the order they were made, not by date.</summary>
    public List<HistoryEvent> Events { get; } = [];

    public List<EventCollection> Collections { get; } = [];

    public List<StorySeed> StorySeeds { get; } = [];

    public List<FigureLink> Links { get; } = [];

    public List<PositionHeld> Positions { get; } = [];

    public List<Relation> Relations { get; } = [];

    public List<Realm> LivingRealms { get; } = [];

    public List<Realm> FallenRealms { get; } = [];

    public IEnumerable<Realm> AllRealms => LivingRealms.Concat(FallenRealms);

    public List<Entity> Faiths { get; } = [];

    public List<Lair> Lairs { get; } = [];

    public List<War> Wars { get; } = [];

    public List<Plague> Plagues { get; } = [];

    /// <summary>For each cell the id of the realm that owns it, or 0 for the wild.</summary>
    public int[] Territory { get; }

    /// <summary>A new random stream for one stage.</summary>
    internal Pcg32 Stream(string stage, long subId = 0) => SeedStreams.Stream(Map.Settings.Seed, stage, subId);

    internal static int Month(Pcg32 rng) => rng.Range(1, 12);

    internal Realm? RealmAt(Site site) =>
        Territory[site.Y * Map.Size + site.X] is var id and > 0 ? (Realm)Entities[id - 1] : null;

    /// <summary>The sites a realm built, in order of id.</summary>
    internal List<Site> SitesFoundedBy(Realm realm) => [.. Sites.Where(s => s.Founder == realm)];

    /// <param name="site">Where it happened.</param>
    /// <param name="near">For an event without a site: whose place on the map to use.</param>
    /// <param name="causes">Null entries are skipped.</param>
    internal HistoryEvent AddEvent(
        string type,
        int year,
        int importance,
        (string Role, Subject Subject)[] who,
        (string Key, DbValue Value)[]? details = null,
        HistoryEvent?[]? causes = null,
        Site? site = null,
        Site? near = null,
        EventCollection? collection = null,
        int month = 0)
    {
        Site? place = site ?? near;
        var added = new HistoryEvent
        {
            Order = Events.Count,
            Type = type,
            Year = year,
            Month = HistoryEvent.PrecisionOf(year) == DatePrecision.Exact ? month : 0,
            Participants = who,
            Details = details ?? [],
            Importance = Math.Clamp(importance, 0, 100),
            Site = site,
            Cell = place is null ? null : (place.X, place.Y),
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
        site.Population = [];
        if (minorityRace is not null && total > 0)
        {
            int share = total * rng.Range(5, 20) / 100;
            site.Population[minorityRace] = share;
            total -= share;
        }
        if (total > 0)
        {
            site.Population[site.RaceKey] = total;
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
        Name name = Names.Pick("figure", rng, namePool, language);
        var figure = new Figure(id, raceKey, sex, birthYear, name) { Traits = traits, Home = home, House = house };
        Figures.Add(figure);
        return figure;
    }
}
