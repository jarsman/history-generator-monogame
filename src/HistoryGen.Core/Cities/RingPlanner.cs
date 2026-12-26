using HistoryGen.Core.Legends;
using HistoryGen.Core.Random;

namespace HistoryGen.Core.Cities;

/// <summary>
/// Plans a place that grew around its middle in the open: a camp with rings of tents, or a grove with homes in great trees.
/// It keeps clear of the water and of its paths, and its palisades or hedges are rings too.
/// </summary>
internal abstract class RingPlanner : FolkPlanner
{
    private const int WallCorners = 22;

    private readonly int _pitch;
    private readonly int _room;
    private Spot[] _river = [];
    private Spot[] _shore = [];
    private readonly List<Spot[]> _water = [];

    /// <param name="pitch">How far apart units are, about.</param>
    /// <param name="room">From the middle of a unit to its edge.</param>
    protected RingPlanner(CityStory story, CityLand land, int peopleInUnit, int pitch, int room)
        : base(story, land, peopleInUnit, 3) => (_pitch, _room) = (pitch, room);

    protected int Half { get; private set; }

    /// <summary>The middles of the units, in the order of growth.</summary>
    protected List<Spot> Places { get; } = [];

    protected List<Road> Roads { get; } = [];

    protected List<Wall> Walls { get; } = [];

    /// <summary>Lays out the middle, the water, the paths, the units and the walls.</summary>
    /// <param name="middle">How far units stay away from the middle.</param>
    /// <param name="works">What gets a place among the units.</param>
    /// <returns>A place for each work.</returns>
    protected List<Spot> LayOut(int middle, int works)
    {
        List<(Fact Work, int Units)> walls = FindWalls();
        FindEras(walls);
        int radius = middle + _pitch * Geometry.Root(Units + works);
        Half = radius * 15 / 10 + 900 + walls.Count * 500;
        LayWater(middle);
        List<(int Site, Spot Way)> ways = FindNeighbours(4, AlongShore);

        // A spiral that turns by the golden angle fills the ground evenly.
        var found = new List<Spot>();
        var rings = new List<int>();
        int inner = 0;
        for (int i = 0; found.Count < Units + works && i < 4000; i++)
        {
            Spot at = Geometry.Direction(i * 137508L / 1000 + 40).WithLength(middle + _room + _pitch * Geometry.Root(i * 100L) / 10 * 53 / 100);
            // Whoever comes after a wall lives outside of it.
            if (rings.Count < walls.Count && found.Count >= walls[rings.Count].Units + works)
            {
                rings.Add(Math.Max(found.Max(p => p.Length) + _room + 120, inner));
                inner = rings[^1] + _room + 100;
            }
            if (at.Length >= inner && IsDry(at, _room) && at.Length < Half - _room && !ways.Exists(w => IsOnWay(at, w.Way)) && found.TrueForAll(f => (f - at).Length >= _pitch))
            {
                found.Add(at);
            }
        }
        while (rings.Count < walls.Count)
        {
            rings.Add(Math.Max(found.Max(p => p.Length) + _room + 120, inner));
            inner = rings[^1] + 170;
        }
        List<Spot> sites = [.. found.Where((_, i) => i % 2 == 1).Take(works)];
        // Where there is little dry ground, the last works stand among the first units.
        sites.AddRange(found.Except(sites).Take(works - sites.Count).ToArray());
        Places.AddRange(found.Except(sites));

        // Little open ground is left around the outermost.
        radius = found.Max(p => p.Length) + _room;
        Half = radius + 650;
        LayWalls(walls, rings, ways);
        foreach ((int site, Spot way) in ways)
        {
            Pcg32 dice = Dice("road", site);
            int outer = Math.Max(radius, Walls.SelectMany(w => w.Gates).Select(g => g.Place.Length).DefaultIfEmpty(0).Max()) + 150;
            // Straight out at first, and then to one side.
            Spot aside = way.Turn().WithLength(dice.Range(150, 600)) * (dice.Range(0, 1) * 2 - 1);
            Spot[] line = [.. Geometry.Smooth([way.WithLength(Half * 3 / 2) + aside, way.WithLength((outer + Half * 5 / 4) / 2), way.WithLength(outer)], 3), way.WithLength(middle * 6 / 10)];
            Roads.Add(new Road(site, line, [.. Geometry.Crossings(line, _river)]));
        }
        return sites;
    }

    /// <summary>A way that would lead into the sea follows the shore instead, unless it leads straight out.</summary>
    private Spot? AlongShore(Spot way)
    {
        if (Land.Shore is not { } sea)
        {
            return way;
        }
        Spot outward = sea.WithLength(1000);
        long lean = Geometry.Dot(outward, way);
        if (lean <= -150_000)
        {
            return way;
        }
        Spot along = outward.Turn() * (Geometry.Dot(outward.Turn(), way) >= 0 ? 1 : -1);
        return lean > 700_000 ? null : (along * 6 - outward).WithLength(1000);
    }

    private bool IsOnWay(Spot at, Spot way) => Geometry.Dot(at, way) > 0 && Math.Abs(Geometry.Cross(way, at)) / 1000 < _room + 70;

    /// <summary>Whether a spot is so far from all water.</summary>
    protected bool IsDry(Spot at, int room) =>
        (_river.Length == 0 || Geometry.FromLine(_river, at).Distance > room + Land.RiverWidth / 2 + 40)
        && (_shore.Length == 0 || (Geometry.FromLine(_shore, at).Distance > room + 60 && !_water.Exists(w => Geometry.IsWithin(w, at))));

    protected bool IsOffRoad(Spot at, int room) => Roads.TrueForAll(r => Geometry.FromLine(r.Line, at).Distance > room + 60);

    /// <summary>The river passes beside the middle, and the shore lies further out.</summary>
    private void LayWater(int middle)
    {
        Pcg32 dice = Dice("water");
        if (Land.Shore is { } sea)
        {
            Spot out_ = sea.WithLength(1000);
            const int Steps = 14;
            _shore = Geometry.Smooth([.. Enumerable.Range(-Steps, Steps * 2 + 1).Select(k =>
                out_.WithLength(middle + _room * 3 + dice.Range(0, 260) + 26 * Math.Abs(k)) + out_.Turn().WithLength(Half * 2 / Steps) * k)], 1);
            for (int i = 0; i + 1 < _shore.Length; i++)
            {
                _water.Add([_shore[i], _shore[i + 1], _shore[i + 1] + out_.WithLength(Half * 3), _shore[i] + out_.WithLength(Half * 3)]);
                if (Geometry.Cross(_shore[i + 1] - _shore[i], out_) < 0)
                {
                    Array.Reverse(_water[^1]);
                }
            }
        }
        if (Land.GoesTo is not { } goes || Land.ComesFrom is not { } comes)
        {
            return;
        }
        if (Land.Shore is { } shore && Geometry.Dot(shore, comes) > 0)
        {
            comes = new Spot(-shore.X, -shore.Y);
        }
        Spot start = comes.WithLength(Half * 2);
        Spot end = goes.WithLength(Half * 2);
        if (_shore.Length > 0)
        {
            // To the shore, and not right in front of the middle.
            Spot along = Land.Shore!.Value.Turn();
            int side = Geometry.Dot(goes, along) >= 0 ? 1 : -1;
            Spot mouth = along.WithLength(middle + _pitch) * side + Land.Shore.Value.WithLength(middle + _room * 4);
            end = _shore.MinBy(p => (p - mouth).SquaredLength);
        }
        Spot chord = end - start;
        Spot beside = chord.Turn().WithLength(middle + Land.RiverWidth / 2 + 120);
        beside = beside * (Geometry.Dot(beside, start + end) >= 0 ? 1 : -1);
        // The curve passes halfway between its bend and the chord.
        Spot bend = beside * 2 - new Spot((start.X + end.X) / 2, (start.Y + end.Y) / 2);
        _river = Geometry.Smooth([start, bend, end], 4);
        if (_shore.Length > 0)
        {
            int into = Array.FindIndex(_river, p => _water.Exists(w => Geometry.IsWithin(w, p)));
            if (into > 0)
            {
                Spot last = _river[into];
                _river = [.. _river[..into], _shore.MinBy(p => (p - last).SquaredLength)];
            }
        }
    }

    private void LayWalls(List<(Fact Work, int Units)> walls, List<int> rings, List<(int Site, Spot Way)> ways)
    {
        foreach (((Fact work, int _), int index) in walls.Select((w, i) => (w, i)))
        {
            int radius = rings[index];
            Pcg32 dice = Dice("wall", index);
            Spot[] ring = [.. Enumerable.Range(0, WallCorners).Select(k => Geometry.Direction(k * 360L / WallCorners).WithLength(radius + dice.Range(-35, 35)))];
            var gates = new Dictionary<int, Spot>();
            foreach ((int _, Spot way) in ways)
            {
                int near = Enumerable.Range(0, ring.Length).Where(k => !gates.ContainsKey(k)).MinBy(k => ((ring[k] - way.WithLength(radius)).SquaredLength, k));
                ring[near] = way.WithLength(radius);
                gates[near] = way;
            }
            bool IsOpen(int k) => IsDry(ring[k], -20);
            (int From, int To)[] sides = [.. Enumerable.Range(0, ring.Length).Select(k => (k, (k + 1) % ring.Length)).Where(s => IsOpen(s.Item1) && IsOpen(s.Item2)
                && !Geometry.Crossings([ring[s.Item1], ring[s.Item2]], _river).Any())];
            if (sides.Length == 0)
            {
                continue;
            }
            // Where the ring meets the sea, it goes on to the water.
            (Spot, Spot)[] ends = [.. Enumerable.Range(0, ring.Length).SelectMany(k => new[] { (k, (k + 1) % ring.Length), ((k + 1) % ring.Length, k) })
                .Where(s => IsOpen(s.Item1) && !IsOpen(s.Item2))
                .SelectMany(s => Geometry.Crossings([ring[s.Item1], ring[s.Item2]], _shore).Take(1).Select(c => (ring[s.Item1], c.Place)))];
            HashSet<int> standing = [.. sides.SelectMany(s => new[] { s.From, s.To })];
            Walls.Add(new Wall(work.Number("year"), work.Number("event_id"), index < walls.Count - 1, [.. sides.Select(s => (ring[s.From], ring[s.To])), .. ends],
                [.. standing.Where(k => !gates.ContainsKey(k)).Select(k => ring[k])], [.. gates.Where(g => standing.Contains(g.Key)).Select(g => (ring[g.Key], g.Value))]));
        }
        Half = Math.Max(Half, rings.DefaultIfEmpty(0).Max() + 700);
    }

    /// <summary>A dry place outside of everything, in about a direction.</summary>
    protected Spot? FindOutside(Spot way, int room)
    {
        int radius = Places.Max(p => p.Length) + _room + room + 150;
        radius = Math.Max(radius, Walls.SelectMany(w => w.Sides).Select(s => s.From.Length + room + 120).DefaultIfEmpty(0).Max());
        for (int turn = 0; turn < 24; turn++)
        {
            int angle = (turn + 1) / 2 * 15 * (turn % 2 == 0 ? 1 : -1);
            Spot at = Geometry.Rotate(way, angle).WithLength(radius);
            if (Math.Max(Math.Abs(at.X), Math.Abs(at.Y)) < Half - room && IsDry(at, room) && IsOffRoad(at, room)
                && Landmarks.TrueForAll(l => (l.Place - at).Length > room * 2))
            {
                return at;
            }
        }
        return null;
    }

    protected void PlaceDead()
    {
        if (LastPlague is { } plague && FindOutside(Dice("graves") is var dice ? Geometry.Direction(dice.Index(360)) : default, 190) is { } graves)
        {
            Landmarks.Add(GravesAt(plague, graves, graves));
        }
        if (GreatestBattle is { } battle && FindOutside(Story.SeatOfEnemy(battle) is { } seat ? Story.WayTo(seat) : new Spot(1, 0), 200) is { } field)
        {
            Landmarks.Add(BattleAt(battle, field));
        }
    }

    /// <summary>Trees all over the open ground.</summary>
    /// <param name="permille">How much of a dense forest there is.</param>
    protected List<Spot> PlantTrees(int permille, Func<Spot, bool> isFree)
    {
        Pcg32 dice = Dice("trees");
        var trees = new List<Spot>();
        const int Step = 135;
        for (int y = -Half; y <= Half; y += Step)
        {
            for (int x = -Half; x <= Half; x += Step)
            {
                var at = new Spot(x + dice.Range(-50, 50), y + dice.Range(-50, 50));
                if (dice.ChancePermille(permille) && isFree(at) && IsDry(at, 40) && IsOffRoad(at, 40)
                    && Landmarks.TrueForAll(l => (l.Place - at).Length > 230) && Walls.TrueForAll(w => w.Sides.All(s => Geometry.FromLine([s.From, s.To], at).Distance > 80)))
                {
                    trees.Add(at);
                }
            }
        }
        return trees;
    }

    protected CityPlan Finish(PlanStyle style, List<Spot[]> grounds, List<Quarter> quarters, List<Field> fields, List<Spot> trees, List<Mark> marks, List<(Spot, Spot)> paths) => new()
    {
        Style = style,
        Story = Story,
        Half = Half,
        Eras = Eras,
        BiomeKey = Land.BiomeKey,
        Wards = grounds,
        Houses = Houses,
        Landmarks = Landmarks,
        Quarters = quarters,
        Walls = Walls,
        Roads = Roads,
        Fields = fields,
        Trees = trees,
        Water = _water,
        Shore = [.. Pairs(_shore)],
        River = [.. Pairs(_river)],
        RiverWidth = Land.RiverWidth,
        Piers = [],
        Marks = marks,
        Paths = paths,
    };

    private static IEnumerable<(Spot, Spot)> Pairs(Spot[] line) => line.Zip(line.Skip(1));
}
