using HistoryGen.Core.Legends;
using HistoryGen.Core.Random;

namespace HistoryGen.Core.Cities;

/// <summary>
/// Plans a hall of dwarves inside a mountain. Four ways lead from the great hall, one of them to the gate, and galleries with
/// homes on both sides branch off them. Rulers, gods and guilds have chambers in the corners between the ways, and the mine lies deepest.
/// </summary>
internal sealed class HallPlanner(CityStory story, CityLand land) : FolkPlanner(story, land, PeopleInGallery, 3)
{
    private const int PeopleInGallery = 110;
    private const int GreatHall = 280;
    private const int FirstGallery = 1030;
    private const int GalleryPitch = 270;
    private const int HomesOnSide = 10;

    private readonly List<Spot[]> _floors = [];
    private readonly List<(Spot, Spot)> _tunnels = [];
    private readonly List<Mark> _marks = [];
    private int _quarterTurns;

    public override CityPlan Draw()
    {
        List<(Fact Work, int Units)> walls = FindWalls();
        FindEras(walls);
        List<(int Site, Spot Way)> ways = FindNeighbours(3, way => way);
        // The plan is laid out with the gate in the south, and then turned to where the nearest place is.
        Spot toGate = ways.Count > 0 ? ways[0].Way : new Spot(0, 1);
        _quarterTurns = Enumerable.Range(0, 4).MaxBy(k => (Geometry.Dot(Turn(new Spot(0, 1000), k), toGate), -k));

        List<Spot> galleries = CarveGalleries(out int end);
        int face = end + 260;
        Carve(0, 0, GreatHall * 2, GreatHall * 2);
        Carve(0, face / 2, 120, face);
        Carve(0, -end / 2, 120, end);
        Carve(-end / 2, 0, end, 120);
        Carve(end / 2, 0, end, 120);
        Landmarks.Add(new Landmark(LandmarkKind.Market, default,
            [.. from x in new[] { -195, -65, 65, 195 } from y in new[] { -195, -65, 65, 195 } where Math.Abs(x) + Math.Abs(y) > 130 select Box(x, y, 40, 40)], FoundedBy));
        CarveChambers();
        DigMine(end);
        if (LastPlague is { } plague)
        {
            Carve(-end - 170, 0, 340, 300);
            Landmarks.Add(GravesAt(plague, At(-end - 170, 0), Turn(new Spot(1, 0), _quarterTurns)));
        }

        var outside = new List<Spot[]>();
        int bulwark = face + 100;
        List<Wall> bulwarks = [.. walls.Select((w, i) => DrawBulwark(w.Work, face, bulwark = face + 330 + 230 * i, i < walls.Count - 1))];
        int half = Math.Max(bulwark + 800, end + 900);
        LayGround(face, half, outside);
        if (GreatestBattle is { } battle)
        {
            Landmarks.Add(BattleAt(battle, At(-half / 2 - 200, Math.Max(face + 420, bulwark + 200))));
        }
        List<Road> roads = [.. LayRoads(ways, face, bulwark, half)];
        List<Spot> trees = PlantTrees(face, half, bulwark, roads);
        return new CityPlan
        {
            Style = PlanStyle.Hall,
            Story = Story,
            Half = half,
            Eras = Eras,
            BiomeKey = Land.BiomeKey,
            Open = outside,
            Wards = _floors,
            Houses = Houses,
            Landmarks = Landmarks,
            Quarters = PlaceQuarters(galleries, half),
            Walls = bulwarks,
            Roads = roads,
            Fields = [],
            Trees = trees,
            Water = [],
            Shore = [],
            River = [],
            RiverWidth = 0,
            Piers = [],
            Marks = _marks,
            Paths = _tunnels,
        };
    }

    // Everything below is told with the gate in the south.

    private static Spot Turn(Spot spot, int quarters)
    {
        for (; quarters > 0; quarters--)
        {
            spot = spot.Turn();
        }
        return spot;
    }

    private Spot At(int x, int y) => Turn(new Spot(x, y), _quarterTurns);

    private Spot[] Box(int x, int y, int width, int height) => Geometry.Rectangle(At(x, y), Turn(new Spot(1, 0), _quarterTurns), width, height);

    private void Carve(int x, int y, int width, int height) => _floors.Add(Box(x, y, width, height));

    /// <summary>Galleries on both sides of the four ways, those nearest to the great hall first.</summary>
    /// <param name="end">Where the ways end.</param>
    /// <returns>Their middles, in the order in which they were cut.</returns>
    private List<Spot> CarveGalleries(out int end)
    {
        var middles = new List<Spot>();
        end = FirstGallery;
        for (int unit = 0; unit < Units; unit++)
        {
            int depth = FirstGallery + GalleryPitch * (unit / 8);
            end = Math.Max(end, depth + 150);
            int side = unit % 8 < 4 ? 1 : -1;
            int way = (unit % 4) switch { 0 => 0, 1 => 2, 2 => 1, _ => 3 }; // south, north, west, east
            Spot Place(int along, int off) => Turn(At(side * along, depth + off), way);
            Spot[] Room(int along, int off, int length, int width) => Geometry.Rectangle(Place(along, off), Turn(At(1, 0), way), length, width);

            Pcg32 dice = Dice("homes", unit);
            int length = 60 + HomesOnSide * 66;
            _floors.Add(Room(length / 2, 0, length, 56));
            middles.Add(Place(length / 2 + 30, 0));
            for (int home = 0; home < HomesOnSide * 2; home++)
            {
                int along = 105 + home / 2 * 66;
                int high = dice.Range(62, 84);
                int off = (28 + high / 2) * (home % 2 == 0 ? 1 : -1);
                if (dice.ChancePermille(930))
                {
                    Houses.Add(new House(Room(along, off, 56, high), EraOf(unit), dice.ChancePermille(EmptinessOf(unit))));
                }
            }
        }
        return middles;
    }

    /// <summary>In the corners between the ways: one great chamber or four small ones in each.</summary>
    private void CarveChambers()
    {
        var works = FindWorks();
        LandmarkKind[] great = [LandmarkKind.Castle, LandmarkKind.Temple, LandmarkKind.Hall, LandmarkKind.University];
        (int X, int Y)[] corners = [(1, -1), (-1, -1), (1, 1), (-1, 1)];
        int corner = 0;
        foreach ((LandmarkKind kind, int cause, int entity) in works.Where(w => great.Contains(w.Kind)).Take(3))
        {
            (int x, int y) = (corners[corner].X * 600, corners[corner].Y * 600);
            corner++;
            Carve(x / 2, y, 600, 70);
            Carve(x, y, 500, 500);
            Spot[][] shapes = kind switch
            {
                LandmarkKind.Castle =>
                    [Box(x, y, 130, 130), Box(x, y - 170, 330, 60), .. from px in new[] { -170, 170 } from py in new[] { -60, 50, 160 } select Box(x + px, y + py, 46, 46)],
                LandmarkKind.Temple => [Box(x, y, 110, 360), Box(x, y - 60, 300, 100)],
                LandmarkKind.Hall => [Box(x, y, 340, 90), Box(x, y - 140, 340, 50), Box(x, y + 140, 340, 50)],
                _ => [Box(x, y - 160, 360, 60), Box(x, y + 160, 360, 60), Box(x - 150, y, 60, 260), Box(x + 150, y, 60, 260)],
            };
            Landmarks.Add(new Landmark(kind, At(x, y), shapes, cause, entity));
        }
        (LandmarkKind Kind, int Event, int Entity)[] small = [.. works.Where(w => w.Kind is LandmarkKind.Guild or LandmarkKind.Shrine)];
        foreach (((LandmarkKind kind, int cause, int entity), int i) in small.Select((w, i) => (w, i)))
        {
            // One in each corner first, and then the second of each.
            int free = corners.Length - corner;
            if (i >= free * 4)
            {
                break;
            }
            (int cx, int cy) = corners[corner + i % free];
            int slot = i / free;
            (int x, int y) = (cx * (slot % 2 == 0 ? 450 : 750), cy * (slot / 2 == 0 ? 450 : 750));
            Carve(x / 2, y, Math.Abs(x), 56);
            Carve(x, y, 230, 230);
            Landmarks.Add(new Landmark(kind, At(x, y), kind == LandmarkKind.Guild ? [Box(x, y, 150, 60), Box(x + 45, y + 45, 60, 60)]
                : [Geometry.Round(At(x, y), 52, 8)], cause, entity));
        }
    }

    /// <summary>Tunnels that follow the ore, away from the gate.</summary>
    private void DigMine(int end)
    {
        int miners = WorkersOf("occupation.miner");
        if (miners == 0)
        {
            return;
        }
        Pcg32 dice = Dice("mine");
        int tunnels = Math.Clamp(2 + miners / 25, 3, 7);
        for (int k = 0; k < tunnels; k++)
        {
            (int x, int y) = (0, -end);
            int lean = (2 * k - tunnels + 1) * 130 / tunnels;
            int steps = dice.Range(3, 5);
            for (int step = 0; step < steps; step++)
            {
                (int nextX, int nextY) = (x + lean + dice.Range(-45, 45), y - dice.Range(90, 140));
                _tunnels.Add((At(x, y), At(nextX, nextY)));
                (x, y) = (nextX, nextY);
                for (int ore = dice.Range(0, 2); ore > 0; ore--)
                {
                    _marks.Add(new Mark(MarkKind.Ore, At(x + dice.Range(-70, 70), y + dice.Range(-60, 40)), dice.Range(9, 17)));
                }
            }
        }
        Landmarks.Add(new Landmark(LandmarkKind.Mine, At(0, -end - 60), []));
    }

    /// <summary>A half ring before the gate.</summary>
    private Wall DrawBulwark(Fact work, int face, int front, bool isOutgrown)
    {
        int deep = front - face;
        Spot[] line = [At(-deep - 90, face - 20), At(-deep, face + deep / 2), At(-deep / 2, front - 30), At(0, front), At(deep / 2, front - 30), At(deep, face + deep / 2), At(deep + 90, face - 20)];
        return new Wall(work.Number("year"), work.Number("event_id"), isOutgrown, [.. line.Zip(line.Skip(1))], [.. line.Where((_, i) => i != 3)], [(line[3], At(0, 1))]);
    }

    /// <summary>The open land before the mountain, with a ragged edge.</summary>
    private void LayGround(int face, int half, List<Spot[]> outside)
    {
        Pcg32 dice = Dice("face");
        const int Steps = 11;
        int width = half * 2 / Steps + 1;
        // Even at the gate, and higher or lower elsewhere.
        int[] heights = [.. Enumerable.Range(0, Steps + 1).Select(k => k is Steps / 2 or (Steps / 2 + 1) ? face : face + dice.Range(-90, 190))];
        for (int k = 0; k < Steps; k++)
        {
            (int left, int right) = (-half + width * k, -half + width * (k + 1));
            outside.Add([At(left, heights[k]), At(right, heights[k + 1]), At(right, half + 50), At(left, half + 50)]);
        }
    }

    private IEnumerable<Road> LayRoads(List<(int Site, Spot Way)> ways, int face, int front, int half)
    {
        // Those that go to the left leave on the left, whatever lies between.
        (int Site, Spot Way)[] sorted = [.. ways.Select(w => (w.Site, Turn(w.Way, 4 - _quarterTurns))).OrderBy(w => w.Item2.X)];
        for (int i = 0; i < sorted.Length; i++)
        {
            int x = (2 * i - sorted.Length + 1) * half * 2 / 5;
            Spot[] line = Geometry.Smooth([At(x * 13 / 10, half * 12 / 10), At(x / 2, (front + half) / 2), At(0, front + 60)], 2);
            yield return new Road(sorted[i].Site, [.. line, At(0, front), At(0, face - 20)], []);
        }
    }

    private List<Spot> PlantTrees(int face, int half, int front, List<Road> roads)
    {
        Pcg32 dice = Dice("trees");
        bool isBare = Land.BiomeKey is "biome.desert" or "biome.glacier" or "biome.tundra";
        var trees = new List<Spot>();
        for (int k = 0; k < half / (isBare ? 60 : 9); k++)
        {
            (int x, int y) = (dice.Range(-half, half), dice.Range(face + 260, half));
            Spot at = At(x, y);
            if ((Math.Abs(x) > front - face + 200 || y > front + 120) && roads.TrueForAll(r => Geometry.FromLine(r.Line, at).Distance > 110)
                && Landmarks.TrueForAll(l => (l.Place - at).Length > 260))
            {
                trees.Add(at);
            }
        }
        return trees;
    }
}
