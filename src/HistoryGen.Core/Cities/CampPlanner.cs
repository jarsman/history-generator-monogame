using HistoryGen.Core.Random;

namespace HistoryGen.Core.Cities;

/// <summary>Plans a camp of orcs: the tents of each clan stand around its own fire, and all clans around the council fire.</summary>
internal sealed class CampPlanner(CityStory story, CityLand land) : RingPlanner(story, land, PeopleInClan, pitch: 440, room: 190)
{
    private const int PeopleInClan = 70;
    private const int Middle = 300;

    public override CityPlan Draw()
    {
        var works = FindWorks();
        List<Spot> sites = LayOut(Middle, works.Count);
        var marks = new List<Mark> { new(MarkKind.Fire, default, 46) };
        List<Spot[]> grounds = [Geometry.Round(default, Middle - 30, 20)];

        Landmarks.Add(new Landmark(LandmarkKind.Market, default,
            [.. Enumerable.Range(0, 9).Select(k => Geometry.Direction(k * 40)).Select(d => Geometry.Rectangle(d.WithLength(125), d.Turn(), 58, 24))], FoundedBy));
        foreach (((LandmarkKind kind, int cause, int entity), Spot at) in works.Zip(sites))
        {
            Landmarks.Add(new Landmark(kind, at, ShapesOf(kind, at), cause, entity));
            grounds.Add(Geometry.Round(at, 170, 12));
        }
        for (int unit = 0; unit < Places.Count; unit++)
        {
            Pcg32 dice = Dice("tents", unit);
            Spot fire = Places[unit];
            grounds.Add(Geometry.Round(fire, 178, 14));
            if (EmptinessOf(unit) < 1000)
            {
                marks.Add(new Mark(MarkKind.Fire, fire, 20));
            }
            int tents = dice.Range(8, 10);
            int turn = dice.Index(360);
            for (int k = 0; k < tents; k++)
            {
                Spot way = Geometry.Direction(turn + k * 360L / tents);
                Houses.Add(new House(Geometry.Round(fire + way.WithLength(128), dice.Range(29, 38), 8), EraOf(unit), dice.ChancePermille(EmptinessOf(unit))));
            }
        }
        PlaceDead();
        List<Field> pens = PlacePens();
        bool isWooded = Land.BiomeKey is "biome.taiga" or "biome.temperate_forest" or "biome.temperate_rainforest" or "biome.jungle" or "biome.swamp";
        bool isBare = Land.BiomeKey is "biome.desert" or "biome.glacier" or "biome.tundra" or "biome.mountain";
        int edge = Places.Concat(sites).Max(p => p.Length) + 250;
        List<Spot> trees = PlantTrees(isWooded ? 420 : isBare ? 15 : 70,
            at => at.Length > edge && pens.TrueForAll(p => (p.Shape[0] + (p.Shape[2] - p.Shape[0]) / 2 - at).Length > 330));
        return Finish(PlanStyle.Camp, grounds, PlaceQuarters(Places, Half), pens, trees, marks, []);
    }

    private static Spot[][] ShapesOf(LandmarkKind kind, Spot at) => kind switch
    {
        // The largest tent, with the tents of the guards before it.
        LandmarkKind.Castle =>
        [
            Geometry.Round(at, 105, 12), .. new[] { -50, 0, 50 }.Select(turn => Geometry.Round(at + Geometry.Rotate(new Spot(-at.X, -at.Y), turn).WithLength(150), 26, 8)),
        ],
        LandmarkKind.Temple or LandmarkKind.Shrine =>
            [Geometry.Round(at, 42, 8), .. Enumerable.Range(0, 7).Select(k => Geometry.Rectangle(at + Geometry.Direction(k * 51 + 10).WithLength(110), at, 26, 26))],
        LandmarkKind.Hall or LandmarkKind.University => [Geometry.Rectangle(at, at.Turn(), 260, 110)],
        _ => [Geometry.Rectangle(at, at.Turn(), 170, 80), Geometry.Round(at + at.WithLength(85), 40, 8)],
    };

    /// <summary>The beasts are kept outside.</summary>
    private List<Field> PlacePens()
    {
        Pcg32 dice = Dice("pens");
        int count = Story.Site.TextOrNull("livelihood_key") == "livelihood.herding" ? 3 + Units / 3 : 2;
        var pens = new List<Field>();
        for (int k = 0; k < count * 3 && pens.Count < count; k++)
        {
            Spot way = Geometry.Direction(k * 137L + dice.Index(30));
            if (FindOutside(way, 260) is { } at && pens.TrueForAll(p => (p.Shape[0] + (p.Shape[2] - p.Shape[0]) / 2 - at).Length > 480))
            {
                pens.Add(new Field(Geometry.Rectangle(at, at.Turn(), dice.Range(300, 400), dice.Range(200, 290)), dice.Index(4)));
            }
        }
        return pens;
    }
}
