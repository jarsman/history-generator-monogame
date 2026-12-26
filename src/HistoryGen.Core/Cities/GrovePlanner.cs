using HistoryGen.Core.Random;

namespace HistoryGen.Core.Cities;

/// <summary>Plans a grove of elves: homes stand on platforms in great trees, bridges lead from tree to tree, and the heart tree grows in the glade.</summary>
internal sealed class GrovePlanner(CityStory story, CityLand land) : RingPlanner(story, land, PeopleInTree, pitch: 390, room: 170)
{
    private const int PeopleInTree = 30;
    private const int Middle = 330;

    public override CityPlan Draw()
    {
        var works = FindWorks();
        List<Spot> sites = LayOut(Middle, works.Count);
        var marks = new List<Mark> { new(MarkKind.Canopy, default, 165), new(MarkKind.Trunk, default, 38) };
        List<Spot[]> glade = [Geometry.Round(default, Middle - 40, 24)];
        Landmarks.Add(new Landmark(LandmarkKind.Market, default,
            [.. Enumerable.Range(0, 12).Select(k => Geometry.Direction(k * 30)).Select(d => Geometry.Rectangle(d.WithLength(215), d.Turn(), 44, 24))], FoundedBy));

        // Every tree is tied to the nearest one that was there before it, and here and there to another.
        var paths = new List<(Spot, Spot)>();
        List<Spot> trees = [];
        Pcg32 ties = Dice("bridges");
        foreach (Spot at in sites.Concat(Places).OrderBy(p => p.SquaredLength).ThenBy(p => p.X).ThenBy(p => p.Y))
        {
            Spot[] near = [.. trees.OrderBy(t => (t - at).SquaredLength).ThenBy(t => t.X).Take(2)];
            paths.AddRange(near.Where((t, i) => i == 0 || ((t - at).Length < 620 && ties.ChancePermille(450))).Select(t => (at, t)));
            trees.Add(at);
        }
        foreach (((LandmarkKind kind, int cause, int entity), Spot at) in works.Zip(sites))
        {
            marks.Add(new Mark(MarkKind.Canopy, at, kind == LandmarkKind.Castle ? 185 : 160));
            Landmarks.Add(new Landmark(kind, at, ShapesOf(kind, at), cause, entity));
        }
        for (int unit = 0; unit < Places.Count; unit++)
        {
            Pcg32 dice = Dice("homes", unit);
            Spot tree = Places[unit];
            marks.Add(new Mark(MarkKind.Canopy, tree, dice.Range(135, 165)));
            marks.Add(new Mark(MarkKind.Trunk, tree, 24));
            int homes = dice.Range(4, 6);
            int turn = dice.Index(360);
            for (int k = 0; k < homes; k++)
            {
                Spot at = tree + Geometry.Direction(turn + k * 360L / homes).WithLength(dice.Range(82, 100));
                Houses.Add(new House(Geometry.Round(at, dice.Range(30, 37), 8), EraOf(unit), dice.ChancePermille(EmptinessOf(unit))));
            }
        }
        PlaceDead();
        List<Spot> forest = PlantTrees(780, at => at.Length > Middle && trees.TrueForAll(t => (t - at).Length > 195));
        return Finish(PlanStyle.Grove, glade, PlaceQuarters(Places, Half), [], forest, marks, paths);
    }

    private static Spot[][] ShapesOf(LandmarkKind kind, Spot at) => kind switch
    {
        LandmarkKind.Castle => [Geometry.Round(at, 78, 12), .. Enumerable.Range(0, 5).Select(k => Geometry.Round(at + Geometry.Direction(k * 72 + 18).WithLength(112), 34, 8))],
        LandmarkKind.Temple => [Geometry.Round(at, 60, 6), .. Enumerable.Range(0, 6).Select(k => Geometry.Round(at + Geometry.Direction(k * 60).WithLength(102), 18, 6))],
        LandmarkKind.Hall or LandmarkKind.University => [Geometry.Round(at, 92, 10)],
        LandmarkKind.Shrine => [Geometry.Round(at, 44, 4)],
        _ => [Geometry.Round(at + at.WithLength(48), 56, 8), Geometry.Round(at - at.WithLength(48), 40, 8)],
    };
}
