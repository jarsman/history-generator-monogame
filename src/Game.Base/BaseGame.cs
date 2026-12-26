using System.Text.Json;
using HistoryGen.Core.Legends;
using HistoryGen.Core.World;
using HistoryGen.Package;

namespace Game.Base;

/// <summary>
/// The first slice of a base-building game: pick a place in a world, learn who lives around it, and let the
/// history go on. It is there to prove that a game can live on a world package alone: all it knows comes from one.
/// </summary>
/// <remarks>The rules only: nothing here draws or writes texts. The history does not know of the base yet.</remarks>
public sealed class BaseGame
{
    public const int YearsAtOnce = 5;

    public const int MostNeighbours = 4;

    /// <summary>A base needs so many cells between it and any other site.</summary>
    public const int Elbow = 3;

    /// <summary>How far people walk to dig, in cells.</summary>
    public const int DiggingReach = 4;

    /// <summary>What happens at a site this near is news, whoever it belongs to.</summary>
    private const int EarshotCells = 12;
    private const int LeastImportance = 40;
    private const int MostNews = 10;
    private const int MostRumours = 3;

    /// <summary>A realm feels something for another from here on.</summary>
    private const int LeastGrudge = -15;

    /// <summary>What one realm can hold against another.</summary>
    private static readonly HashSet<string> Offences =
    [
        "event.alliance_broken", "event.artifact_stolen", "event.civ_seceded", "event.food_raid", "event.grain_refused", "event.guest_slain",
        "event.livelihood_quarrel", "event.oath_broken", "event.oath_spurned", "event.raid", "event.rite_banned", "event.site_captured",
        "event.site_ceded", "event.war_declared",
    ];

    private static readonly HashSet<string> Thrones = ["position.monarch", "position.hold_lord", "position.warden", "position.warchief"];

    private readonly HashSet<int> _water;
    private int[] _owners = [];

    public BaseGame(WorldPackage world)
    {
        using JsonDocument biomes = JsonDocument.Parse(world.Definitions["biomes"]);
        _water =
        [
            .. biomes.RootElement.GetProperty("biomes").EnumerateArray()
                .Where(b => b.GetProperty("key").GetString() is "biome.ocean" or "biome.lake").Select(b => b.GetProperty("id").GetInt32()),
        ];
        Open(world);
    }

    public WorldPackage World { get; private set; } = null!;

    public Facts Facts { get; private set; } = null!;

    public int Year => World.Manifest.Calendar.NowYear;

    /// <summary>Where the base is, once it is founded.</summary>
    public Spot? Home { get; private set; }

    private int Size => World.Manifest.WorldSize[0];

    public GridCell CellAt(int x, int y) => World.Cells[y * Size + x];

    /// <summary>Whether a base can be here: on land, with room around it.</summary>
    public bool CanSettle(int x, int y) =>
        x >= 0 && y >= 0 && x < Size && y < Size && !_water.Contains(CellAt(x, y).BiomeId)
        && !Facts["site"].Any(s => Math.Max(Math.Abs(s.Number("cell_x") - x), Math.Abs(s.Number("cell_y") - y)) < Elbow);

    /// <summary>The best place of each kind, as far as the world has one.</summary>
    public IReadOnlyList<Spot> FindSpots()
    {
        (int X, int Y)[] free = [.. Enumerable.Range(0, World.Cells.Length).Select(i => (i % Size, i / Size)).Where(c => CanSettle(c.Item1, c.Item2))];
        Fact[] towns = [.. Facts["site"].Where(s => s.Has("owner_entity_id"))];
        Fact[] ruins = [.. Facts["site"].Where(IsRuin)];
        if (free.Length == 0 || towns.Length == 0)
        {
            return [];
        }
        // Nobody wants to live where no caravan ever comes.
        int Loneliness((int X, int Y) c) => Math.Max(0, towns.Min(t => Distance(c, t)) - 8);
        var digs = new Dictionary<(int, int), int>();
        foreach (Fact deposit in Facts["cell_resource"])
        {
            for (int y = -DiggingReach; y <= DiggingReach; y++)
            {
                for (int x = -DiggingReach; x <= DiggingReach; x++)
                {
                    (int, int) cell = (deposit.Number("cell_x") + x, deposit.Number("cell_y") + y);
                    digs[cell] = digs.GetValueOrDefault(cell) + 1;
                }
            }
        }
        ILookup<int, Fact> townsOf = towns.ToLookup(t => t.Number("owner_entity_id"));
        (Fact[] A, Fact[] B)[] enemies =
        [
            .. Facts["entity_relation"].Where(r => r.Number("standing") <= LeastGrudge).OrderBy(r => r.Number("standing"))
                .Select(r => (townsOf[r.Number("a_entity_id")].ToArray(), townsOf[r.Number("b_entity_id")].ToArray()))
                .Where(p => p.Item1.Length > 0 && p.Item2.Length > 0).Take(1),
        ];

        var spots = new List<Spot>();
        Add(SpotKind.Fertile, c => CellAt(c.X, c.Y) is var cell ? cell.Fertility + (cell.RiverFlow > 0 ? 25 : 0) - 4 * Loneliness(c) : 0);
        Add(SpotKind.Rich, c => 20 * digs.GetValueOrDefault(c) + CellAt(c.X, c.Y).Fertility / 4 - 4 * Loneliness(c), c => digs.ContainsKey(c));
        if (enemies is [var (a, b)])
        {
            // As near to the one as to the other.
            Add(SpotKind.Border, c => CellAt(c.X, c.Y).Fertility / 4 - 5 * Math.Max(a.Min(t => Distance(c, t)), b.Min(t => Distance(c, t))));
        }
        Add(SpotKind.Ruin, c => CellAt(c.X, c.Y).Fertility / 2 - 4 * Loneliness(c), c => ruins.Any(r => Distance(c, r) <= Elbow + 1));
        return spots;

        void Add(SpotKind kind, Func<(int X, int Y), int> score, Func<(int X, int Y), bool>? fits = null)
        {
            // Apart from the others, or it would be no choice.
            IEnumerable<(int X, int Y)> left = free.Where(c => spots.TrueForAll(s => Distance(c, s.X, s.Y) >= 8) && (fits is null || fits(c)));
            if (left.Select(c => ((int X, int Y)?)c).MaxBy(c => score(c!.Value)) is { } best)
            {
                spots.Add(new Spot(best.X, best.Y, kind));
            }
        }
    }

    /// <summary>Founds the base. There is only one, and it stays.</summary>
    public void Settle(Spot spot)
    {
        if (Home is not null || !CanSettle(spot.X, spot.Y))
        {
            throw new InvalidOperationException("No base can be founded here.");
        }
        Home = spot;
    }

    /// <summary>Who and what is around a place, as things stand now.</summary>
    public Neighbourhood Explore(Spot spot)
    {
        (int, int) here = (spot.X, spot.Y);
        Neighbour[] neighbours = [.. NeighboursOf(here)];
        HashSet<int> realms = [.. neighbours.Select(n => n.Realm)];
        Fact? ruin = Facts["site"].Where(IsRuin).MinBy(s => Distance(here, s));
        (Fact Beast, Fact Lair)? beast = Facts["figure"].Where(f => Facts.IsBeast(f) && !f.Has("death_year") && f.Has("home_site_id"))
            .Select(f => ((Fact, Fact)?)(f, Facts.Get("site", f.Number("home_site_id")))).MinBy(b => Distance(here, b!.Value.Item2));
        return new Neighbourhood(
            (int)CellAt(spot.X, spot.Y).RegionId,
            OwnerOf(spot),
            [
                .. Facts["cell_resource"]
                    .Where(r => Math.Abs(r.Number("cell_x") - spot.X) <= DiggingReach && Math.Abs(r.Number("cell_y") - spot.Y) <= DiggingReach)
                    .GroupBy(r => r.Text("resource_key")).Select(g => (g.Key, g.Sum(r => r.Number("abundance")))).OrderByDescending(g => g.Item2),
            ],
            neighbours,
            ruin is null ? null : new RuinNearby(ruin.Number("site_id"), WayTo(here, ruin), Facts.Get("event", ruin.Number("ruined_event_id")),
                [.. Facts["artifact"].Where(a => a.TextOrNull("holder_kind") == "site" && a.Number("holder_id") == ruin.Number("site_id")).Select(a => a.Number("artifact_id"))]),
            beast is var (figure, lair) ? new BeastNearby(figure.Number("figure_id"), lair.Number("site_id"), WayTo(here, lair)) : null,
            [
                .. Facts["story_seed"].Where(s => s.Text("status") == "seed_status.open" && Facts.PartiesOf(s).Any(p => IsNear(p, realms, here)))
                    .OrderByDescending(s => s.Number("importance")).Take(MostRumours),
            ]);
    }

    /// <summary>Lets the history go on, and says what it brought to the base.</summary>
    public News Advance() => Advance(WorldBuilder.Continue(World, YearsAtOnce));

    /// <param name="later">The same world some years later. Making it takes a while, so a screen does that beside its own work.</param>
    public News Advance(WorldPackage later)
    {
        Spot home = Home ?? throw new InvalidOperationException("There is no base yet.");
        Neighbourhood before = Explore(home);
        int from = Year;
        int lastEvent = Facts["event"].Count;
        Open(later);
        HashSet<int> realms = [.. before.Neighbours.Concat(NeighboursOf((home.X, home.Y))).Select(n => n.Realm)];
        Fact[] news =
        [
            .. Facts["event"].Skip(lastEvent)
                .Where(e => e.Number("importance") >= LeastImportance && Facts.ParticipantsOf(e).Any(p => IsNear(p, realms, (home.X, home.Y))))
                .OrderByDescending(e => e.Number("importance")).Take(MostNews).OrderBy(e => e.Number("event_id")),
        ];
        return new News(from, Year, [.. ChangesSince(before, home)], news);
    }

    private IEnumerable<Change> ChangesSince(Neighbourhood before, Spot home)
    {
        if (OwnerOf(home) is var owner && owner != before.Owner)
        {
            yield return new Change(ChangeKind.Land, null, before.Owner, owner);
        }
        // Two neighbours may have a grudge against each other: that is one change, not two.
        HashSet<(int, int)> told = [];
        foreach (Neighbour old in before.Neighbours)
        {
            if (Facts.Get("entity", old.Realm).Has("ended_event_id"))
            {
                yield return new Change(ChangeKind.Fall, old.Realm, null, null);
                continue;
            }
            if (RulerOf(old.Realm) is var ruler && ruler != old.Ruler)
            {
                yield return new Change(ChangeKind.Ruler, old.Realm, old.Ruler, ruler);
            }
            if (PeopleOf(old.Realm) is var people && Math.Abs(people - old.People) * 20 >= old.People)
            {
                yield return new Change(ChangeKind.People, old.Realm, old.People, people);
            }
            if (old.Grudge is { } grudge && RelationsOf(old.Realm).FirstOrDefault(r => r.Other == grudge.Realm) is { Other: > 0 } now
                && Math.Abs(now.Standing - grudge.Standing) >= 10
                && told.Add((Math.Min(old.Realm, grudge.Realm), Math.Max(old.Realm, grudge.Realm))))
            {
                yield return new Change(ChangeKind.Standing, old.Realm, grudge.Standing, now.Standing, grudge.Realm);
            }
        }
    }

    private void Open(WorldPackage world)
    {
        World = world;
        Facts = new Facts(world.Tables);
        _owners = new int[world.Cells.Length];
        foreach (Fact run in Facts["territory_run"])
        {
            _owners.AsSpan(run.Number("cell_y") * Size + run.Number("x0"), run.Number("x1") - run.Number("x0") + 1).Fill(run.Number("entity_id"));
        }
    }

    private int? OwnerOf(Spot spot) => _owners[spot.Y * Size + spot.X] is > 0 and var realm ? realm : null;

    /// <summary>The living realms with a town nearest to a place, the nearest first.</summary>
    private IEnumerable<Neighbour> NeighboursOf((int X, int Y) here)
    {
        ILookup<int, Fact> customs = Facts["realm_custom"].Where(c => c.Text("facet") == "facet.livelihood").ToLookup(c => c.Number("entity_id"));
        ILookup<int, Fact> faiths = Facts["realm_faith"].ToLookup(f => f.Number("entity_id"));
        return Facts["site"].Where(s => s.Has("owner_entity_id")).GroupBy(s => s.Number("owner_entity_id"))
            .Select(g => (Realm: g.Key, Site: g.MinBy(s => Distance(here, s))!)).OrderBy(n => Distance(here, n.Site)).Take(MostNeighbours)
            .Select(n =>
            {
                int? faith = faiths[n.Realm].MaxBy(f => f.Number("year"))?.Number("faith_entity_id");
                return new Neighbour(
                    n.Realm, n.Site.Number("site_id"), WayTo(here, n.Site), PeopleOf(n.Realm), RulerOf(n.Realm),
                    customs[n.Realm].FirstOrDefault()?.Text("custom_key"), faith, faith is { } id ? GodsOf(id) : [], GrudgeOf(n.Realm));
            });
    }

    private int? RulerOf(int realm) => Facts["position_held"]
        .FirstOrDefault(p => p.Number("entity_id") == realm && !p.Has("end_year") && Thrones.Contains(p.Text("position_key")))?.Number("figure_id");

    private int PeopleOf(int realm) => Facts["site"].Where(s => s.NumberOrNull("owner_entity_id") == realm)
        .Sum(s => s.Json("population_json").EnumerateObject().Sum(p => p.Value.GetInt32()));

    private int[] GodsOf(int faith) => Facts.Get("entity", faith).Json("values_json").TryGetProperty("gods", out JsonElement gods)
        ? [.. gods.EnumerateArray().Select(g => g.GetInt32())] : [];

    private IEnumerable<(int Other, int Standing)> RelationsOf(int realm) => Facts["entity_relation"]
        .Where(r => r.Number("a_entity_id") == realm || r.Number("b_entity_id") == realm)
        .Select(r => (r.Number(r.Number("a_entity_id") == realm ? "b_entity_id" : "a_entity_id"), r.Number("standing")))
        .Where(r => !Facts.Get("entity", r.Item1).Has("ended_event_id"));

    private Grudge? GrudgeOf(int realm)
    {
        if (RelationsOf(realm).Where(r => r.Standing <= LeastGrudge).OrderBy(r => r.Standing).FirstOrDefault() is not { Other: > 0 } worst)
        {
            return null;
        }
        return new Grudge(worst.Other, worst.Standing, Facts.EventsOf("entity", realm).LastOrDefault(e => Offences.Contains(e.Text("type"))
            && Facts.ParticipantsOf(e).Any(p => p.Text("kind") == "entity" && p.Number("ref_id") == worst.Other)));
    }

    /// <summary>Whether someone or something belongs to these realms or is a site near a place.</summary>
    private bool IsNear(Fact party, HashSet<int> realms, (int X, int Y) here) => party.Text("kind") switch
    {
        "entity" => realms.Contains(party.Number("ref_id")),
        "site" => Distance(here, Facts.Get("site", party.Number("ref_id"))) <= EarshotCells,
        _ => false,
    };

    private static bool IsRuin(Fact site) => site.Text("state") == "state.ruined" && site.Text("type") != "site.lair" && site.Has("ruined_event_id");

    private static int Distance((int X, int Y) here, Fact site) => Distance(here, site.Number("cell_x"), site.Number("cell_y"));

    /// <summary>In cells, rounded down.</summary>
    private static int Distance((int X, int Y) here, int x, int y) => (int)Math.Sqrt((x - here.X) * (x - here.X) + (y - here.Y) * (y - here.Y));

    private static Way WayTo((int X, int Y) here, Fact site)
    {
        int east = site.Number("cell_x") - here.X;
        int south = site.Number("cell_y") - here.Y;
        // An eighth of a turn for each direction, north in the middle of the first.
        int direction = ((int)Math.Round(Math.Atan2(east, -south) / (Math.PI / 4)) + 8) % 8;
        return new Way(Distance(here, site), direction);
    }
}
