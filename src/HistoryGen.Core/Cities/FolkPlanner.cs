using HistoryGen.Core.History;
using HistoryGen.Core.Legends;
using HistoryGen.Core.Random;

namespace HistoryGen.Core.Cities;

/// <summary>
/// What the plans of dwarven halls, elven groves and orc camps have in common. Such a place grows by units, be it a gallery,
/// a great tree or a ring of tents, and each of them is as old as the people for whom there was no room before.
/// </summary>
internal abstract class FolkPlanner(CityStory story, CityLand land, int peopleInUnit, int leastUnits)
{
    /// <summary>How much larger a place must be than at its last wall to get a new one, in percent.</summary>
    private const int Outgrown = 160;

    private const int MostEras = 5;
    private const int EraGap = 25;

    private readonly long _seed = story.Site.LongNumber("layout_seed");

    protected CityStory Story => story;

    protected CityLand Land => land;

    protected List<Landmark> Landmarks { get; } = [];

    protected List<House> Houses { get; } = [];

    /// <summary>The first year of each era.</summary>
    protected int[] Eras { get; private set; } = [0];

    /// <summary>How many units there are in the end. Those that empty out stay.</summary>
    protected int Units => UnitsIn(int.MaxValue);

    public abstract CityPlan Draw();

    protected Pcg32 Dice(string stage, long part = 0) => SeedStreams.Stream(_seed, "city." + stage, part);

    protected int UnitsIn(int year) => UnitsFor(story.People.Where(p => p.Year <= year).Select(p => p.People).DefaultIfEmpty(0).Max());

    private int UnitsFor(int people) => Math.Max(leastUnits, (people + peopleInUnit - 1) / peopleInUnit);

    /// <summary>The year in which a unit was made, by its place in the order of growth. 0 for those from before the chronicle.</summary>
    private int YearOf(int unit) => story.People.FirstOrDefault(p => UnitsFor(p.People) > unit).Year;

    protected int EraOf(int unit)
    {
        int year = YearOf(unit);
        return Array.FindLastIndex(Eras, e => e <= year);
    }

    /// <summary>In how many of a thousand homes of a unit nobody lives any more. The last to come are the first to leave.</summary>
    protected int EmptinessOf(int unit)
    {
        int peak = Math.Max(1, story.People.Select(p => p.People).DefaultIfEmpty(1).Max());
        int gone = (int)(1000L * (peak - story.PeopleNow) / peak);
        int place = (2 * unit + 1) * 500 / Units;
        // Somebody is always left at the oldest hearth.
        return gone < 50 ? 0 : Math.Clamp(500 + (place - (1000 - gone)) * 2, 0, unit == 0 ? 400 : 1000);
    }

    /// <summary>The walls that rulers paid for, without those that only mended an old one, and how many units each was made for.</summary>
    protected List<(Fact Work, int Units)> FindWalls()
    {
        var walls = new List<(Fact Work, int Units)>();
        foreach (Fact work in story.Works("work.walls"))
        {
            int units = UnitsIn(work.Number("year"));
            if (walls.Count == 0 || units * 100 >= walls[^1].Units * Outgrown)
            {
                walls.Add((work, units));
            }
        }
        return walls;
    }

    protected void FindEras(IEnumerable<(Fact Work, int Units)> walls)
    {
        var found = new List<int> { 0 };
        int first = UnitsIn(0);
        IEnumerable<int> turns = story.Events("event.site_grew").Select(e => e.Number("year")).Concat(walls.Select(w => w.Work.Number("year")))
            .Concat((Units - first) * 4 >= first ? Enumerable.Range(1, 2).Select(k => YearOf(first + (Units - first) * k / 3)) : []);
        foreach (int year in turns.Where(y => y > 0).Order())
        {
            if (year - found[^1] >= EraGap && UnitsIn(year) > UnitsIn(found[^1]) && UnitsIn(year) < Units && found.Count < MostEras)
            {
                found.Add(year);
            }
        }
        Eras = [.. found];
    }

    /// <summary>What history built here, the most important first. The place of the market is not among it.</summary>
    protected List<(LandmarkKind Kind, int Event, int Entity)> FindWorks()
    {
        var works = new List<(LandmarkKind, int, int)>();
        if (story.IsCapital)
        {
            works.Add((LandmarkKind.Castle, 0, 0));
        }
        works.AddRange(story.Works("work.temple").Take(Math.Min(1 + Units / 12, 3)).Select(e => (LandmarkKind.Temple, e.Number("event_id"), 0)));
        works.AddRange(story.Works("work.hall").Take(1).Select(e => (LandmarkKind.Hall, e.Number("event_id"), 0)));
        if (WorkersOf("occupation.professor") >= 10)
        {
            works.Add((LandmarkKind.University, 0, 0));
        }
        works.AddRange(story.Guilds.Take(5).Select(g => g.Number("entity_id")).Select(g => (LandmarkKind.Guild,
            story.Events("event.guild_founded").FirstOrDefault(e => story.PartyOf(e, "guild") == g)?.Number("event_id") ?? 0, g)));
        works.AddRange(story.Events("event.saint_venerated").Where(e => e.Number("year") > 0).OrderByDescending(e => e.Number("importance"))
            .ThenBy(e => e.Number("event_id")).Take(2).Select(e => (LandmarkKind.Shrine, e.Number("event_id"), 0)));
        return works;
    }

    protected int WorkersOf(string trade) => story.Trades.FirstOrDefault(t => t.Key == trade).Workers;

    protected int FoundedBy => story.Site.NumberOrNull("founded_event_id") ?? 0;

    protected Fact? LastPlague => story.Events("event.plague").LastOrDefault(e => e.Number("year") > 0);

    protected Fact? GreatestBattle => story.Events("event.battle").Where(e => e.Number("year") > 0)
        .OrderByDescending(e => e.Json("params_json").GetProperty("casualties").GetInt32()).ThenBy(e => e.Number("event_id")).FirstOrDefault();

    /// <summary>The nearest places in different directions, with the way to each as a length of 1000.</summary>
    /// <param name="turn">Leads a way around what cannot be crossed. Null if it cannot be led around.</param>
    protected List<(int Site, Spot Way)> FindNeighbours(int most, Func<Spot, Spot?> turn)
    {
        var found = new List<(int Site, Spot Way)>();
        foreach (Fact place in story.Neighbours)
        {
            if (turn(story.WayTo(place).WithLength(1000)) is not { } way)
            {
                continue;
            }
            // Not two roads that part by less than about 50 degrees.
            if (way.SquaredLength > 0 && !found.Exists(f => Geometry.Dot(f.Way, way) > 640_000))
            {
                found.Add((place.Number("site_id"), way));
            }
            if (found.Count == most)
            {
                break;
            }
        }
        return found;
    }

    /// <summary>Peoples from elsewhere and trades with enough hands, each beside a unit of its own.</summary>
    /// <param name="places">Where the units are, in the order of growth.</param>
    /// <param name="half">Half the side of the plan, which decides how much room a name takes.</param>
    protected List<Quarter> PlaceQuarters(IReadOnlyList<Spot> places, int half)
    {
        int workers = Math.Max(1, story.Trades.Sum(t => t.Workers));
        int all = Math.Max(1, story.Races.Sum(r => r.People));
        string[] fields = ["farmer", "herder", "gatherer", "hunter", "mushroom_grower"];
        (string Key, int People, int Share)[] claims =
        [
            .. story.Races.Skip(1).Select(r => (r.Key, r.People, (int)((long)places.Count * r.People / all))),
            .. story.Trades.Where(t => !fields.Contains(Site.WithoutPrefix(t.Key)))
                .Select(t => (t.Key, t.Workers, (int)(((long)places.Count * t.Workers + workers / 2) / workers))),
        ];
        Pcg32 dice = Dice("quarters");
        // Not where hardly anybody is left.
        List<Spot> free = [.. places.Where((_, unit) => EmptinessOf(unit) < 700)];
        var quarters = new List<Quarter>();
        foreach ((string key, int people, int share) in claims.Where(c => c.Share > 0).OrderByDescending(c => c.Share).Take(Math.Clamp(places.Count / 4, 1, 10)))
        {
            Spot at = dice.Pick(free);
            free.RemoveAll(f => Math.Abs(f.X - at.X) < half / 4 && Math.Abs(f.Y - at.Y) < half / 16);
            quarters.Add(new Quarter(key, people, at, share));
            if (free.Count == 0)
            {
                break;
            }
        }
        return quarters;
    }

    protected static Landmark BattleAt(Fact battle, Spot at) => new(LandmarkKind.Battlefield, at,
        [Geometry.Rectangle(at, new Spot(1, 1), 380, 34), Geometry.Rectangle(at, new Spot(1, -1), 380, 34)], battle.Number("event_id"));

    protected static Landmark GravesAt(Fact plague, Spot at, Spot way) => new(LandmarkKind.PlagueField, at,
        [.. Enumerable.Range(-2, 5).Select(k => Geometry.Rectangle(at + way.WithLength(56) * k, way.Turn(), 200, 30))], plague.Number("event_id"));
}
