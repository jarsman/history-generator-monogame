using HistoryGen.Core.History;
using HistoryGen.Core.Legends;
using HistoryGen.Core.Random;
using HistoryGen.Core.World;

namespace HistoryGen.Core.Cities;

/// <summary>
/// Draws up the plan of a city from its history. The city grows ward by ward as its people did, a wall stands
/// where the city ended in the year it was built, and every landmark comes from an event or from the work of its people.
/// </summary>
public sealed class CityPlanner
{
    private const int PeopleInWard = 250;
    private const int StreetSide = 30;
    private const int RoadSide = 55;
    private const int WallSide = 75;

    /// <summary>How much larger a city must be than when it built its wall to get a new one, in percent.</summary>
    private const int Outgrown = 160;

    private const int MostEras = 5;

    /// <summary>The least number of years between two eras.</summary>
    private const int EraGap = 25;

    private readonly CityStory _story;
    private readonly CityLand _land;
    private readonly long _seed;
    private readonly WardMap _map;
    private readonly int[] _city;
    private readonly int[] _order;
    private readonly List<Ring> _rings = [];
    private readonly HashSet<(int, int)> _wallSides = [];
    private readonly HashSet<(int, int)> _roadSides = [];
    private readonly List<(int Site, int[] Corners)> _roads = [];
    private readonly List<Landmark> _landmarks = [];

    /// <summary>What each ward is taken for, by its number on the map.</summary>
    private readonly Dictionary<int, LandmarkKind> _taken = [];

    /// <summary>Places that houses keep clear of.</summary>
    private readonly List<(int Ward, Spot At, int Room)> _clearings = [];

    private readonly HashSet<int> _outside = [];

    private CityPlanner(CityStory story, CityLand land)
    {
        _story = story;
        _land = land;
        _seed = story.Site.LongNumber("layout_seed");
        int wards = WardsIn(story.People.Count > 0 ? story.People[^1].Year : 0);
        int radius = WardMap.Pitch * Geometry.Root(wards * 2757L) / 100;
        _map = new WardMap(land, radius, Math.Max(radius * 155 / 100, radius + WardMap.Pitch * 2), Dice("ground"));
        _city = Grow(wards);
        _order = new int[_map.Count];
        Array.Fill(_order, -1);
        for (int i = 0; i < _city.Length; i++)
        {
            _order[_city[i]] = i;
        }
    }

    /// <param name="Built">How many wards the city had by then.</param>
    /// <param name="Within">All wards inside the wall, and with them some fields.</param>
    private sealed record Ring(Fact Event, int Built, HashSet<int> Within)
    {
        public (int From, int To)[] Sides { get; set; } = [];
    }

    /// <param name="cells">The cells of the world, row by row.</param>
    /// <param name="size">How many cells a row has.</param>
    /// <param name="biomes">The keys of the biomes, by their ids.</param>
    public static CityPlan Draw(Facts facts, int siteId, IReadOnlyList<GridCell> cells, int size, IReadOnlyList<string> biomes)
    {
        var story = new CityStory(facts, siteId);
        if (!CityStory.HasPlan(story.Site))
        {
            throw new ArgumentException($"There is no plan for a place like site {siteId}.", nameof(siteId));
        }
        var land = new CityLand(cells, size, story.Site.Number("cell_x"), story.Site.Number("cell_y"), biomes);
        return story.Site.Text("type") switch
        {
            "site.mine_hall" => new HallPlanner(story, land).Draw(),
            "site.forest_retreat" => new GrovePlanner(story, land).Draw(),
            "site.camp" => new CampPlanner(story, land).Draw(),
            _ => new CityPlanner(story, land).Draw(),
        };
    }

    private Pcg32 Dice(string stage, long part = 0) => SeedStreams.Stream(_seed, "city." + stage, part);

    private CityPlan Draw()
    {
        FindWalls();
        FindRoads();
        Straighten();
        int[] eras = FindEras();
        PlaceLandmarks();
        List<Quarter> quarters = PlaceQuarters();
        List<Spot[]> piers = PlaceHarbour();
        PlaceOutside();
        List<Spot> trees = [];
        List<Field> fields = PlaceFields(trees);
        return new CityPlan
        {
            Story = _story,
            Half = _map.Half,
            Eras = eras,
            BiomeKey = _land.BiomeKey,
            Wards = [.. _city.Select(w => _map.ShapeOf(w).Select(c => c.At).ToArray())],
            Houses = BuildHouses(eras),
            Landmarks = _landmarks,
            Quarters = quarters,
            Walls = [.. _rings.Select(DrawWall)],
            Roads = [.. _roads.Select(DrawRoad)],
            Fields = fields,
            Trees = trees,
            Water = [.. Enumerable.Range(0, _map.Count).Where(w => _map.IsWater[w]).Select(w => _map.ShapeOf(w).Select(c => c.At).ToArray())],
            Shore = [.. _map.Sides(_map.IsShore).Select(Ends)],
            River = [.. _map.Sides(_map.IsRiver).Select(Ends)],
            RiverWidth = _land.RiverWidth,
            Piers = piers,
        };
    }

    // The city and its growth.

    /// <summary>How many wards the city had filled by a year. Wards that empty out stay where they are.</summary>
    private int WardsIn(int year)
    {
        int most = _story.People.Where(p => p.Year <= year).Select(p => p.People).DefaultIfEmpty(0).Max();
        return Math.Max(3, (most + PeopleInWard - 1) / PeopleInWard);
    }

    /// <summary>The year in which a ward was first built, by its place in the order of growth. 0 for those from before the chronicle.</summary>
    private int YearOf(int order)
    {
        foreach ((int year, int people) in _story.People)
        {
            if (Math.Max(3, (people + PeopleInWard - 1) / PeopleInWard) > order)
            {
                return year;
            }
        }
        return 0;
    }

    /// <summary>The wards of the city in the order they were built: from the middle outwards, and later across the river.</summary>
    private int[] Grow(int count)
    {
        int home = _map.Banks[Enumerable.Range(0, _map.Count).Where(w => !_map.IsWater[w]).MinBy(w => (_map.Seeds[w].SquaredLength, w))];
        int CostOf(int ward) => _map.Seeds[ward].Length * (_map.Banks[ward] == home ? 10 : 14) / 10;
        int start = Enumerable.Range(0, _map.Count).Where(w => !_map.IsWater[w]).MinBy(w => (CostOf(w), w));
        var grown = new List<int>();
        var seen = new HashSet<int> { start };
        var next = new PriorityQueue<int, (int, int)>();
        next.Enqueue(start, (0, start));
        while (grown.Count < count && next.TryDequeue(out int ward, out _))
        {
            grown.Add(ward);
            foreach (int near in _map.NeighboursOf(ward).Where(n => !_map.IsWater[n] && _map.Seeds[n].Length < _map.Half).Where(seen.Add))
            {
                next.Enqueue(near, (CostOf(near), near));
            }
        }
        return [.. grown];
    }

    private int[] FindEras()
    {
        var found = new List<int> { 0 };
        IEnumerable<int> turns = _story.Events("event.site_grew").Select(e => e.Number("year")).Concat(_rings.Select(r => r.Event.Number("year")));
        foreach (int year in turns.Where(y => y > 0).Order())
        {
            if (year - found[^1] >= EraGap && WardsIn(year) > WardsIn(found[^1]) && WardsIn(year) < _city.Length && found.Count < MostEras)
            {
                found.Add(year);
            }
        }
        // A city that never got a new wall or rank has grown too, if by less.
        int first = WardsIn(0);
        if (found.Count == 1 && (_city.Length - first) * 4 >= first)
        {
            found.AddRange(Enumerable.Range(1, 2).Select(k => YearOf(first + (_city.Length - first) * k / 3)).Where(y => y >= EraGap).Distinct());
        }
        return [.. found];
    }

    // Walls and roads.

    private void FindWalls()
    {
        foreach (Fact work in _story.Works("work.walls"))
        {
            int wards = WardsIn(work.Number("year"));
            if (_rings.Count > 0 && wards * 100 < _rings[^1].Built * Outgrown)
            {
                continue; // The old wall was mended.
            }
            HashSet<int> within = [.. _city.Take(wards)];
            // A short wall is a cheap one: it takes in the fields that the city has around it on most sides,
            // and then no gap is left inside.
            foreach (int share in (ReadOnlySpan<int>)[55, 100])
            {
                within.UnionWith(Enumerable.Range(0, _map.Count).Where(w => !_map.IsWater[w] && _map.NeighboursOf(w).ToArray() is var near
                    && near.Any(within.Contains) && near.Count(n => within.Contains(n) || _map.IsWater[n]) * 100 >= near.Length * share).ToArray());
            }
            _rings.Add(new Ring(work, wards, within));
        }
        IndexWalls();
    }

    private void IndexWalls()
    {
        _wallSides.Clear();
        foreach (Ring ring in _rings)
        {
            ring.Sides = _map.Sides((side, ward) => _map.Across(side) is >= 0 and var other
                && ring.Within.Contains(ward) != ring.Within.Contains(other) && !_map.IsShore(side, ward) && !_map.IsRiver(side, ward));
            foreach ((int from, int to) in ring.Sides)
            {
                _wallSides.Add((from, to));
                _wallSides.Add((to, from));
            }
        }
    }

    /// <summary>Roads to the nearest places, each in another direction, from the edge of the plan to the market.</summary>
    private void FindRoads()
    {
        var ways = new List<Spot>();
        foreach (Fact place in _story.Neighbours)
        {
            Spot way = _story.WayTo(place).WithLength(1000);
            // Not two roads that part by less than about 50 degrees, and none into the sea.
            if (way.SquaredLength == 0 || ways.Any(w => Geometry.Dot(w, way) > 640_000) || (_land.Shore is { } sea && Geometry.Dot(sea.WithLength(1000), way) > 600_000))
            {
                continue;
            }
            if (FindWay(way) is { } corners)
            {
                ways.Add(way);
                _roads.Add((place.Number("site_id"), corners));
                OpenGates();
            }
            if (ways.Count == 5)
            {
                break;
            }
        }
    }

    /// <summary>Lets the newest road through the walls and over the river.</summary>
    private void OpenGates()
    {
        while (true)
        {
            int[] line = _roads[^1].Corners;
            int at = Enumerable.Range(0, line.Length - 1).FirstOrDefault(i => IsBarrier((line[i], line[i + 1])), -1);
            if (at < 0)
            {
                break;
            }
            (int stays, int goes) = (line[at], line[at + 1]);
            _map.Close((stays, goes));
            for (int r = 0; r < _roads.Count; r++)
            {
                int[] corners = [.. _roads[r].Corners.Select(c => c == goes ? stays : c)];
                _roads[r] = (_roads[r].Site, [.. corners.Where((c, i) => i == 0 || corners[i - 1] != c)]);
            }
            IndexWalls();
        }
        _roadSides.Clear();
        foreach ((int _, int[] corners) in _roads)
        {
            for (int i = 0; i + 1 < corners.Length; i++)
            {
                _roadSides.Add((corners[i], corners[i + 1]));
                _roadSides.Add((corners[i + 1], corners[i]));
            }
        }
    }

    private bool IsBarrier((int From, int To) side) => _wallSides.Contains(side) || _map.IsRiver(side, _map.WardOf(side));

    /// <summary>The best way along the sides of the wards, from the market to the edge of the plan in some direction.</summary>
    private int[]? FindWay(Spot way)
    {
        int market = _map.Wards[_city[0]].MinBy(c => (_map.Corners[c].SquaredLength, c));
        var near = new Dictionary<int, List<(int To, int Cost)>>();
        foreach ((int From, int To) side in _map.Sides((side, ward) => _map.Across(side) >= 0))
        {
            int ward = _map.WardOf(side);
            if (_map.IsWater[ward] || _map.IsWater[_map.Across(side)])
            {
                continue;
            }
            int cost = (_map.Corners[side.From] - _map.Corners[side.To]).Length;
            if (IsBarrier(side))
            {
                if (!_map.CanClose(side))
                {
                    continue;
                }
                cost = cost * 4 + WardMap.Pitch;
            }
            cost = _roadSides.Contains(side) ? cost * 6 / 10 : cost;
            (near.TryGetValue(side.From, out List<(int, int)>? a) ? a : near[side.From] = []).Add((side.To, cost));
            (near.TryGetValue(side.To, out List<(int, int)>? b) ? b : near[side.To] = []).Add((side.From, cost));
        }
        Spot goal = way.WithLength(_map.Half * 13 / 10);
        var from = new Dictionary<int, int>();
        var best = new Dictionary<int, int> { [market] = 0 };
        var next = new PriorityQueue<int, (int, int)>();
        next.Enqueue(market, (0, market));
        var done = new HashSet<int>();
        while (next.TryDequeue(out int corner, out _))
        {
            if (!done.Add(corner))
            {
                continue;
            }
            foreach ((int to, int cost) in near.GetValueOrDefault(corner, []))
            {
                int sum = best[corner] + cost;
                if (!best.TryGetValue(to, out int known) || sum < known)
                {
                    best[to] = sum;
                    from[to] = corner;
                    next.Enqueue(to, (sum, to));
                }
            }
        }
        int[] ends = [.. done.Where(c => Math.Max(Math.Abs(_map.Corners[c].X), Math.Abs(_map.Corners[c].Y)) > _map.Half)];
        if (ends.Length == 0)
        {
            return null;
        }
        int end = ends.MinBy(c => ((_map.Corners[c] - goal).Length + best[c] / 4, c));
        if (Geometry.Dot(_map.Corners[end].WithLength(1000), way) < 500_000)
        {
            return null;
        }
        var line = new List<int> { end };
        while (line[^1] != market)
        {
            line.Add(from[line[^1]]);
        }
        return [.. line];
    }

    private void Straighten()
    {
        (int, int)[] river = _map.Sides(_map.IsRiver);
        (int, int)[] shore = _map.Sides(_map.IsShore);
        for (int i = 0; i < 2; i++)
        {
            _map.Straighten(river, [.. shore.SelectMany(s => new[] { s.Item1, s.Item2 })]);
            _map.Straighten(shore, []);
        }
        HashSet<int> stay = [.. river.Concat(shore).SelectMany(s => new[] { s.Item1, s.Item2 })];
        // A corner that two walls share moves with the older one only.
        foreach (Ring ring in _rings)
        {
            for (int i = 0; i < 3; i++)
            {
                _map.Straighten(ring.Sides, stay);
            }
            stay.UnionWith(ring.Sides.SelectMany(s => new[] { s.From, s.To }));
        }
        _map.Straighten([.. _roadSides.Where(s => s.Item1 < s.Item2)], stay);
    }

    private (Spot, Spot) Ends((int From, int To) side) => (_map.Corners[side.From], _map.Corners[side.To]);

    private Wall DrawWall(Ring ring)
    {
        var towers = new HashSet<Spot>();
        HashSet<int> corners = [.. ring.Sides.SelectMany(s => new[] { s.From, s.To })];
        var gates = new Dictionary<int, Spot>();
        foreach ((int _, int[] line) in _roads)
        {
            for (int i = 1; i + 1 < line.Length; i++)
            {
                if (corners.Contains(line[i]))
                {
                    gates.TryAdd(line[i], _map.Corners[line[i - 1]] - _map.Corners[line[i + 1]]);
                }
            }
        }
        foreach ((int from, int to) in ring.Sides)
        {
            (Spot a, Spot b) = Ends((from, to));
            if (!gates.ContainsKey(from))
            {
                towers.Add(a);
            }
            if (!gates.ContainsKey(to))
            {
                towers.Add(b);
            }
            int more = (b - a).Length / 550;
            for (int k = 1; k <= more; k++)
            {
                towers.Add(a + new Spot((b.X - a.X) * k / (more + 1), (b.Y - a.Y) * k / (more + 1)));
            }
        }
        return new Wall(ring.Event.Number("year"), ring.Event.Number("event_id"), ring != _rings[^1], [.. ring.Sides.Select(Ends)], [.. towers],
            [.. gates.Select(g => (_map.Corners[g.Key], g.Value))]);
    }

    private Road DrawRoad((int Site, int[] Corners) road)
    {
        HashSet<int> river = [.. _map.Sides(_map.IsRiver).SelectMany(s => new[] { s.From, s.To })];
        Spot[] line = [.. road.Corners.Select(c => _map.Corners[c])];
        return new Road(road.Site, line,
            [.. Enumerable.Range(1, Math.Max(0, line.Length - 2)).Where(i => river.Contains(road.Corners[i])).Select(i => (line[i], line[i + 1] - line[i - 1]))]);
    }

    // Landmarks.

    private void PlaceLandmarks()
    {
        _taken[_city[0]] = LandmarkKind.Market;
        Spot square = Geometry.MiddleOf(_map.ShapeOf(_city[0]));
        _landmarks.Add(new Landmark(LandmarkKind.Market, square, Stalls(_city[0]), _story.Site.NumberOrNull("founded_event_id") ?? 0));
        PlaceCastle();
        Fact[] temples = [.. _story.Works("work.temple")];
        foreach ((Fact work, int i) in temples.Take(Math.Min(1 + _city.Length / 12, 5)).Select((e, i) => (e, i)))
        {
            Build(LandmarkKind.Temple, work, i == 0 ? 0 : 1, 220, (at, way) => i == 0
                ? [Geometry.Rectangle(at, way, 460, 170), Geometry.Rectangle(at + way.WithLength(60), way.Turn(), 330, 130), Geometry.Rectangle(at - way.WithLength(230), way, 150, 210)]
                : [Geometry.Rectangle(at, way, 280, 110), Geometry.Rectangle(at - way.WithLength(150), way, 90, 90)]);
        }
        if (_story.Works("work.hall").FirstOrDefault() is { } hall)
        {
            Build(LandmarkKind.Hall, hall, 0, 230, (at, way) =>
                [Geometry.Rectangle(at, way, 420, 180), Geometry.Rectangle(at + way.Turn().WithLength(110), way, 130, 130)]);
        }
        foreach (Fact guild in _story.Guilds)
        {
            int entity = guild.Number("entity_id");
            Fact? founded = _story.Events("event.guild_founded").FirstOrDefault(e => _story.PartyOf(e, "guild") == entity);
            Build(LandmarkKind.Guild, founded, 0, 170, (at, way) =>
                [Geometry.Rectangle(at, way, 280, 130), Geometry.Rectangle(at + way.WithLength(90) + way.Turn().WithLength(90), way.Turn(), 130, 100)], entity);
        }
        if (_story.Trades.FirstOrDefault(t => t.Key == "occupation.professor").Workers >= 10)
        {
            Build(LandmarkKind.University, null, 1, 330, (at, way) =>
            [
                Geometry.Rectangle(at - way.WithLength(200), way.Turn(), 460, 100), Geometry.Rectangle(at + way.WithLength(200), way.Turn(), 460, 100),
                Geometry.Rectangle(at - way.Turn().WithLength(180), way, 460, 100), Geometry.Rectangle(at + way.Turn().WithLength(180), way, 460, 100),
            ]);
        }
        foreach (Fact saint in _story.Events("event.saint_venerated").Where(e => e.Number("year") > 0).OrderByDescending(e => e.Number("importance"))
            .ThenBy(e => e.Number("event_id")).Take(_city.Length < 20 ? 1 : 2).OrderBy(e => e.Number("event_id")))
        {
            Build(LandmarkKind.Shrine, saint, 1, 130, (at, way) => [Geometry.Rectangle(at, way, 150, 150), Geometry.Rectangle(at, way + way.Turn(), 150, 150)]);
        }
    }

    /// <summary>Rulers build at the edge of the city of their time, inside its wall if there was one.</summary>
    private void PlaceCastle()
    {
        if (_story.CapitalSince is not { } since)
        {
            return;
        }
        HashSet<int> then = _rings.FirstOrDefault()?.Within ?? [.. _city.Take(Math.Max(5, WardsIn(Math.Max(since, 0))))];
        int[] fit = [.. then.Where(w => IsFree(w) && !_map.SidesOf(w).Any(s => _map.IsShore(s, w)))];
        if (fit.Length == 0)
        {
            return;
        }
        int ward = fit.MaxBy(w => ((_map.Seeds[w].Length + (_map.SidesOf(w).Any(s => _wallSides.Contains(s)) ? WardMap.Pitch : 0)), -w));
        _taken[ward] = LandmarkKind.Castle;
        Corner[] yard = InsetOf(ward, 40);
        if (yard.Length == 0)
        {
            return;
        }
        Spot middle = Geometry.MiddleOf(yard);
        (Spot a, Spot b) = Geometry.LongestSide(yard);
        Spot way = b - a;
        var shapes = new List<Spot[]>();
        for (int i = 0; i < yard.Length; i++)
        {
            Spot from = yard[i].At;
            Spot to = yard[(i + 1) % yard.Length].At;
            shapes.Add(Geometry.Rectangle(new Spot((from.X + to.X) / 2, (from.Y + to.Y) / 2), to - from, (to - from).Length, 34));
            shapes.Add(Geometry.Rectangle(from, way, 110, 110));
        }
        // The keep, two wings around a court, and barracks along the longest wall.
        shapes.Add(Geometry.Rectangle(middle, way, 230, 230));
        shapes.Add(Geometry.Rectangle(middle + way.WithLength(210), way, 240, 120));
        shapes.Add(Geometry.Rectangle(middle + way.WithLength(280) + way.Turn().WithLength(170), way.Turn(), 260, 100));
        shapes.Add(Geometry.Rectangle(new Spot((a.X + b.X) / 2, (a.Y + b.Y) / 2) + way.Turn().WithLength(130), way, way.Length / 2, 90));
        _landmarks.Add(new Landmark(LandmarkKind.Castle, middle, shapes));
    }

    /// <summary>A building in a ward of its own.</summary>
    /// <param name="work">What it comes from. It can only stand where there was a city by then.</param>
    /// <param name="spread">0 to be near the market, and 1 to be far from all other landmarks.</param>
    /// <param name="room">How far houses stay away from its middle.</param>
    private void Build(LandmarkKind kind, Fact? work, int spread, int room, Func<Spot, Spot, Spot[][]> shapesAt, int entity = 0)
    {
        int year = work?.Number("year") ?? int.MaxValue;
        int[] fit = [.. _city.Where((w, i) => IsFree(w) && (i < 6 || (YearOf(i) <= year && (work is not null || i < _city.Length / 2))))];
        if (fit.Length == 0)
        {
            return;
        }
        int FarFromOthers(int ward) => _landmarks.Min(l => (l.Place - _map.Seeds[ward]).Length);
        int ward = spread == 0 ? fit.MinBy(w => (_order[w], w)) : fit.MaxBy(w => (FarFromOthers(w) - _map.Seeds[w].Length / 3, -w));
        _taken[ward] = kind;
        Corner[] shape = InsetOf(ward, 0);
        if (shape.Length == 0)
        {
            return;
        }
        Spot at = Geometry.MiddleOf(shape);
        (Spot a, Spot b) = Geometry.LongestSide(shape);
        _clearings.Add((ward, at, room));
        _landmarks.Add(new Landmark(kind, at, shapesAt(at, b - a), work?.Number("event_id") ?? 0, entity));
    }

    private bool IsFree(int ward) => !_taken.ContainsKey(ward);

    private List<Spot[]> Stalls(int ward)
    {
        Corner[] square = InsetOf(ward, 130);
        if (square.Length == 0)
        {
            return [];
        }
        Pcg32 dice = Dice("market");
        Spot middle = Geometry.MiddleOf(square);
        (Spot a, Spot b) = Geometry.LongestSide(square);
        Spot way = b - a;
        var stalls = new List<Spot[]>();
        for (int row = -3; row <= 3; row++)
        {
            for (int column = -5; column <= 5; column++)
            {
                Spot at = middle + new Spot(way.WithLength(110).X * column, way.WithLength(110).Y * column)
                    + new Spot(way.Turn().WithLength(120).X * row, way.Turn().WithLength(120).Y * row);
                if (Geometry.Contains(square, at) && dice.ChancePermille(620))
                {
                    stalls.Add(Geometry.Rectangle(at, way, 60, 36));
                }
            }
        }
        return stalls;
    }

    // Quarters.

    /// <summary>Gives every trade with enough hands its wards, each where that work is done best.</summary>
    private List<Quarter> PlaceQuarters()
    {
        var home = new Dictionary<int, string>();
        var quarters = new List<Quarter>();
        int workers = Math.Max(1, _story.Trades.Sum(t => t.Workers));
        int all = Math.Max(1, _story.Races.Sum(r => r.People));
        var claims = _story.Races.Skip(1).Select(r => (r.Key, r.People, Share: (int)((long)_city.Length * r.People / all)))
            .Concat(_story.Trades.Where(t => TasteOf(t.Key) != Taste.Fields).Select(t => (t.Key, People: t.Workers, Share: (int)(((long)_city.Length * t.Workers + workers / 2) / workers))));
        foreach ((string key, int people, int share) in claims)
        {
            var mine = new List<int>();
            for (int k = 0; k < share; k++)
            {
                int[] free = [.. _city.Where(w => !home.ContainsKey(w) && _taken.GetValueOrDefault(w, LandmarkKind.Shrine) is not (LandmarkKind.Market or LandmarkKind.Castle or LandmarkKind.University))];
                if (free.Length == 0)
                {
                    break;
                }
                int ward = free.MinBy(w => (CostOf(w, TasteOf(key), mine), w));
                home[ward] = key;
                mine.Add(ward);
            }
            if (mine.Count > 0)
            {
                quarters.Add(new Quarter(key, people, Geometry.MiddleOf(_map.ShapeOf(mine[0])), mine.Count));
            }
        }
        return quarters;
    }

    private enum Taste
    {
        Market,
        Water,
        Fire,
        Books,
        Arms,
        Edge,
        Fields,
    }

    private static Taste TasteOf(string key) => Site.WithoutPrefix(key) switch
    {
        _ when !key.StartsWith("occupation.", StringComparison.Ordinal) => Taste.Edge,
        "farmer" or "herder" or "gatherer" or "hunter" or "mushroom_grower" => Taste.Fields,
        "fisher" or "boatwright" or "navigator" or "lock_keeper" or "tanner" or "miller" or "salter" or "weaver" => Taste.Water,
        "blacksmith" or "bronze_smith" or "steelmaker" or "founder" or "potter" or "miner" or "brewer" or "mason" or "carpenter" => Taste.Fire,
        "scribe" or "printer" or "professor" or "stargazer" or "apothecary" or "surgeon" or "healer" or "singer" or "lens_grinder" => Taste.Books,
        "soldier" or "armourer" or "bowyer" or "crossbow_maker" or "siege_engineer" or "castle_builder" => Taste.Arms,
        _ => Taste.Market,
    };

    private int CostOf(int ward, Taste taste, List<int> mine)
    {
        Spot at = _map.Seeds[ward];
        int From(params LandmarkKind[] kinds) => _landmarks.Where(l => kinds.Contains(l.Kind)).Select(l => (l.Place - at).Length).DefaultIfEmpty(at.Length).Min();
        bool isWet = _map.SidesOf(ward).Any(s => _map.IsShore(s, ward) || _map.IsRiver(s, ward));
        int cost = taste switch
        {
            Taste.Water => (isWet ? 0 : 3 * WardMap.Pitch) + at.Length / 2,
            Taste.Fire => Math.Abs(at.Length - _map.Radius * 7 / 10) + (isWet ? WardMap.Pitch : 0),
            Taste.Books => From(LandmarkKind.University, LandmarkKind.Temple),
            Taste.Arms => From(LandmarkKind.Castle),
            Taste.Edge => Math.Abs(at.Length - _map.Radius * 6 / 10),
            _ => at.Length,
        };
        // A trade keeps together.
        return mine.Count == 0 ? cost : cost / 4 + mine.Min(m => (_map.Seeds[m] - at).Length) * 2;
    }

    // Houses.

    /// <summary>A ward without its half of the streets around it.</summary>
    private Corner[] InsetOf(int ward, int more)
    {
        (int, int)[] sides = [.. _map.SidesOf(ward)];
        return Geometry.Inset(_map.ShapeOf(ward), i => more + sides[i] switch
        {
            var s when _map.IsRiver(s, ward) => _land.RiverWidth / 2 + 60,
            var s when _map.IsShore(s, ward) => 110,
            var s when _wallSides.Contains(s) => WallSide,
            var s when _roadSides.Contains(s) => RoadSide,
            _ => StreetSide,
        });
    }

    private List<House> BuildHouses(int[] eras)
    {
        var houses = new List<House>();
        int peak = Math.Max(1, _story.People.Select(p => p.People).DefaultIfEmpty(1).Max());
        for (int i = 0; i < _city.Length; i++)
        {
            int ward = _city[i];
            if (_taken.TryGetValue(ward, out LandmarkKind kind) && kind is LandmarkKind.Market or LandmarkKind.Castle)
            {
                continue;
            }
            int year = YearOf(i);
            int era = Array.FindLastIndex(eras, e => e <= year);
            Pcg32 dice = Dice("houses", i);
            Corner[] ground = [.. InsetOf(ward, 0).Select(c => c with { Beyond = 1 })];
            // The outer wards have gardens.
            int lot = 13000 + 9000 * i / _city.Length;
            // The last ones to come are the first to leave.
            int emptiness = Math.Clamp((int)(1000L * (peak - _story.PeopleNow) / peak) * 2 * i / _city.Length, 0, 900);
            emptiness = peak - _story.PeopleNow < peak / 20 ? 0 : emptiness;
            var lots = new List<Corner[]>();
            Split(ground, lot, lot * 11, dice, lots);
            foreach (Corner[] shape in lots)
            {
                Spot middle = Geometry.MiddleOf(shape);
                bool isEmpty = dice.ChancePermille(emptiness);
                bool isGarden = dice.ChancePermille(40 + 160 * i / _city.Length);
                if (isGarden || Geometry.AreaOf(shape) < 2500 || shape.All(c => c.Beyond != 1)
                    || _clearings.Any(c => c.Ward == ward && (c.At - middle).Length < c.Room))
                {
                    continue;
                }
                houses.Add(new House([.. shape.Select(c => c.At)], era, isEmpty));
            }
        }
        return houses;
    }

    /// <summary>Cuts ground in two until it is small enough. Larger pieces have a lane between them.</summary>
    private static void Split(Corner[] ground, int least, int block, Pcg32 dice, List<Corner[]> pieces)
    {
        long area = Geometry.AreaOf(ground);
        if (ground.Length == 0 || area < least * (long)dice.Range(110, 210) / 100)
        {
            if (ground.Length > 0)
            {
                pieces.Add(ground);
            }
            return;
        }
        (Spot a, Spot b) = Geometry.LongestSide(ground);
        Spot way = b - a;
        int part = dice.Range(380, 620);
        var at = new Spot(a.X + (int)((long)way.X * part / 1000), a.Y + (int)((long)way.Y * part / 1000));
        int lean = dice.Range(-120, 120);
        Spot across = way.Turn() + new Spot((int)((long)way.X * lean / 1000), (int)((long)way.Y * lean / 1000));
        bool isLane = area > block;
        int half = isLane ? 14 : 0;
        // A side on a lane has a door like one on a street.
        Split(Geometry.CutAlong(ground, at, at + across, half, isLane ? 1 : 0), least, block, dice, pieces);
        Split(Geometry.CutAlong(ground, at + across, at, half, isLane ? 1 : 0), least, block, dice, pieces);
    }

    // Outside.

    private List<Spot[]> PlaceHarbour()
    {
        string[] trades = ["occupation.fisher", "occupation.boatwright", "occupation.navigator"];
        if (_land.Shore is null || !_story.Trades.Any(t => trades.Contains(t.Key)))
        {
            return [];
        }
        var quays = _city.SelectMany(w => _map.SidesOf(w).Where(s => _map.IsShore(s, w)).Select(s => Ends(s)))
            .Where(s => (s.Item2 - s.Item1).Length > 400).OrderBy(s => (s.Item1 + s.Item2).Length).Take(_city.Length < 20 ? 1 : 3).ToArray();
        if (quays.Length == 0)
        {
            return [];
        }
        var piers = new List<Spot[]>();
        Pcg32 dice = Dice("harbour");
        foreach ((Spot from, Spot to) in quays)
        {
            Spot way = to - from;
            Spot out_ = new Spot(0, 0) - way.Turn();
            for (int k = 1; k <= 2; k++)
            {
                int length = dice.Range(330, 620);
                Spot foot = from + new Spot(way.X * k / 3, way.Y * k / 3);
                piers.Add(Geometry.Rectangle(foot + out_.WithLength(length / 2), out_, length, 44));
            }
        }
        (Spot a, Spot b) = quays[0];
        Spot middle = new((a.X + b.X) / 2, (a.Y + b.Y) / 2);
        _landmarks.Add(new Landmark(LandmarkKind.Harbour, middle - (b - a).Turn().WithLength(420), []));
        return piers;
    }

    /// <summary>The dead of the plagues and of the battles lie outside.</summary>
    private void PlaceOutside()
    {
        bool IsOpen(int w) => !_map.IsWater[w] && _order[w] < 0 && !_outside.Contains(w)
            && Math.Max(Math.Abs(_map.Seeds[w].X), Math.Abs(_map.Seeds[w].Y)) < _map.Half - WardMap.Pitch * 7 / 10;
        if (_story.Events("event.plague").LastOrDefault(e => e.Number("year") > 0) is { } plague
            && Enumerable.Range(0, _map.Count).Where(w => IsOpen(w) && _map.NeighboursOf(w).Any(n => _order[n] >= 0)).ToArray() is { Length: > 0 } near)
        {
            int ward = near.MaxBy(w => (_landmarks.Min(l => (l.Place - _map.Seeds[w]).Length), -w));
            _outside.Add(ward);
            Spot at = Geometry.MiddleOf(_map.ShapeOf(ward));
            (Spot a, Spot b) = Geometry.LongestSide(_map.ShapeOf(ward));
            Spot way = b - a;
            _landmarks.Add(new Landmark(LandmarkKind.PlagueField, at,
                [.. Enumerable.Range(-2, 5).Select(k => Geometry.Rectangle(at + new Spot(way.WithLength(130).X * k, way.WithLength(130).Y * k), way.Turn(), 420, 60))], plague.Number("event_id")));
        }
        if (_story.Events("event.battle").Where(e => e.Number("year") > 0).OrderByDescending(e => e.Json("params_json").GetProperty("casualties").GetInt32())
            .ThenBy(e => e.Number("event_id")).FirstOrDefault() is { } battle)
        {
            Spot way = _story.SeatOfEnemy(battle) is { } seat ? _story.WayTo(seat).WithLength(_map.Half) : new Spot(_map.Half, 0);
            int[] open = [.. Enumerable.Range(0, _map.Count).Where(IsOpen)];
            if (open.Length > 0)
            {
                int ward = open.MinBy(w => ((_map.Seeds[w] - way).Length, w));
                _outside.Add(ward);
                Spot at = Geometry.MiddleOf(_map.ShapeOf(ward));
                _landmarks.Add(new Landmark(LandmarkKind.Battlefield, at,
                    [Geometry.Rectangle(at, new Spot(1, 1), 380, 34), Geometry.Rectangle(at, new Spot(1, -1), 380, 34)], battle.Number("event_id")));
            }
        }
    }

    private List<Field> PlaceFields(List<Spot> trees)
    {
        var fields = new List<Field>();
        bool isWooded = _land.BiomeKey is "biome.taiga" or "biome.temperate_forest" or "biome.temperate_rainforest" or "biome.jungle" or "biome.swamp";
        bool isBare = _land.BiomeKey is "biome.desert" or "biome.glacier" or "biome.tundra" or "biome.mountain";
        int farms = _story.Site.TextOrNull("livelihood_key") switch
        {
            "livelihood.farming" => 900,
            "livelihood.herding" => 450,
            _ => 350,
        } / (isBare ? 3 : 1);
        for (int ward = 0; ward < _map.Count; ward++)
        {
            if (_map.IsWater[ward] || _order[ward] >= 0 || _outside.Contains(ward))
            {
                continue;
            }
            Pcg32 dice = Dice("fields", ward);
            Corner[] ground = InsetOf(ward, 20);
            int distance = _map.Seeds[ward].Length;
            bool isNear = _map.NeighboursOf(ward).Any(n => _order[n] >= 0);
            int chance = isNear ? 950 : farms - Math.Max(0, distance - _map.Radius * 13 / 10) * 200 / _map.Radius;
            if (ground.Length > 0 && dice.ChancePermille(Math.Clamp(chance, 0, 1000)))
            {
                var pieces = new List<Corner[]>();
                Split(ground, 90000, int.MaxValue, dice, pieces);
                fields.AddRange(pieces.Select(p => (Shape: Geometry.Inset(p, _ => 9), Tint: dice.Index(4))).Where(p => p.Shape.Length > 0)
                    .Select(p => new Field([.. p.Shape.Select(c => c.At)], p.Tint)));
                continue;
            }
            int count = ground.Length == 0 ? 0 : (int)(Geometry.AreaOf(ground) / (isWooded ? 15000 : 70000)) / (isBare ? 4 : 1);
            for (int k = 0; k < count; k++)
            {
                var at = new Spot(dice.Range(ground.Min(c => c.At.X), ground.Max(c => c.At.X)), dice.Range(ground.Min(c => c.At.Y), ground.Max(c => c.At.Y)));
                if (Geometry.Contains(ground, at))
                {
                    trees.Add(at);
                }
            }
        }
        return fields;
    }
}
