using System.Xml.Linq;
using HistoryGen.Core.Cities;
using HistoryGen.Core.Definitions;
using HistoryGen.Core.Legends;
using HistoryGen.Core.World;
using HistoryGen.Package;

namespace HistoryGen.Tests;

/// <summary>The plans of cities: the same for every reader, true to the history, and possible as a city.</summary>
public sealed class CityTests
{
    private static readonly Dictionary<string, Phrasebook> Phrases =
        Phrasebook.Languages.ToDictionary(l => l, l => Phrasebook.Parse(Reference.ReadLocale(l)));

    public static TheoryData<int, int> Worlds => new() { { 1, 50 }, { 2, 50 }, { 3, 50 }, { 7, 300 }, { 12345, 50 }, { 20261221, 250 }, { 42, 1000 }, { 108, 50 }, { 120, 50 }, { 123, 50 } };

    [Theory]
    [MemberData(nameof(Worlds))]
    public void Every_place_with_streets_has_a_plan(int seed, int years)
    {
        WorldPackage world = WorldBuilder.Build(new WorldSettings(seed), Reference.ReadDefinitions(), years);
        string before = world.ComputeContentHash();
        var facts = new Facts(world.Tables);
        int[] sites = [.. facts["site"].Where(CityStory.HasPlan).Select(s => s.Number("site_id"))];
        Assert.NotEmpty(sites);
        Parallel.ForEach(sites, site => AssertPossible(Draw(world, facts, site)));
        Assert.Equal(before, world.ComputeContentHash());

        int largest = Assert.NotNull(CityStory.MostNotable(facts));
        CityPlan plan = Draw(world, facts, largest);
        foreach (string language in Phrasebook.Languages)
        {
            string svg = CityDrawing.Draw(plan, BookOf(world, facts, language));
            Assert.Equal(svg, CityDrawing.Draw(Draw(world, facts, largest), BookOf(world, facts, language)));
            // The viewer shows the same words, and its names lead to pages.
            LegendBook book = BookOf(world, facts, language);
            IReadOnlyList<CityEntry> marked = new CityLegend(plan, book, marksNames: true).Entries;
            Assert.Equal(new CityLegend(plan, book).Entries.SelectMany(e => e.Lines), marked.SelectMany(e => e.Lines).Select(l => LinkedText.Parse(l).Text));
            string text = string.Join('\n', XDocument.Parse(svg).Descendants().Where(e => e.Name.LocalName == "text").Select(e => e.Value));
            Assert.DoesNotContain("{", text);
            Assert.DoesNotContain("?", text);
            Assert.DoesNotMatch(@"\b(city|occupation|race|biome)\.[a-z_]+", text);
        }
    }

    /// <summary>Stockham was a village, was sacked, broke away from its realm and outgrew two walls.</summary>
    [Fact]
    public void A_plan_shows_what_happened_in_the_city()
    {
        WorldPackage world = WorldBuilder.Build(new WorldSettings(42), Reference.ReadDefinitions(), 1000);
        var facts = new Facts(world.Tables);
        CityPlan plan = Draw(world, facts, 54);
        Assert.Equal(607, plan.Story.CapitalSince);
        Assert.Equal([694, 854, 922], plan.Walls.Select(w => w.Year));
        Assert.Equal([true, true, false], plan.Walls.Select(w => w.IsOutgrown));
        Assert.Equal([0, 76, 422, 694, 854], plan.Eras);
        Assert.Equal([688, 744], plan.Landmarks.Where(l => l.Kind == LandmarkKind.Guild).Select(l => facts.Get("event", l.Event).Number("year")));
        Assert.All(new[] { LandmarkKind.Castle, LandmarkKind.University, LandmarkKind.Harbour, LandmarkKind.PlagueField, LandmarkKind.Battlefield },
            kind => Assert.Single(plan.Landmarks, l => l.Kind == kind));
    }

    [Fact]
    public void Places_of_another_kind_have_none_yet()
    {
        WorldPackage world = WorldBuilder.Build(new WorldSettings(12345), Reference.ReadDefinitions());
        var facts = new Facts(world.Tables);
        int camp = facts["site"].First(s => s.Text("type") == "site.camp").Number("site_id");
        Assert.Throws<ArgumentException>(() => Draw(world, facts, camp));
    }

    private static void AssertPossible(CityPlan plan)
    {
        string name = $"site {plan.Story.Id}";
        int people = plan.Story.PeopleNow;
        int homes = plan.Houses.Count(h => !h.IsEmpty);
        Assert.True(homes > 0, $"{name} has no houses.");
        if (people >= 500)
        {
            Assert.True(people / homes is >= 2 and <= 9, $"{name} has {homes} houses for {people} people.");
        }
        Assert.All(plan.Houses, h => Assert.InRange(h.Era, 0, plan.Eras.Count - 1));
        Assert.All(plan.Houses, h => Assert.InRange(h.Shape.Length, 3, 12));
        Assert.Contains(plan.Landmarks, l => l.Kind == LandmarkKind.Market);
        Assert.Equal(plan.Story.IsCapital, plan.Landmarks.Any(l => l.Kind == LandmarkKind.Castle));
        Assert.All(plan.Landmarks, l => Assert.InRange(Math.Max(Math.Abs(l.Place.X), Math.Abs(l.Place.Y)), 0, plan.Half));
        // Nobody lives in the water, and a road that meets a wall has a gate.
        Assert.All(plan.Houses, h => Assert.DoesNotContain(plan.Water, w => IsWithin(w, h.Shape[0])));
        Assert.All(plan.Walls, w => Assert.NotEmpty(w.Sides));
        Assert.All(plan.Walls.SelectMany(w => w.Sides), s => Assert.InRange(Math.Max(Math.Abs(s.From.X), Math.Abs(s.From.Y)), 0, plan.Half));
        // The river ends only at the shore or outside the plan.
        HashSet<Spot> shore = [.. plan.Shore.SelectMany(s => new[] { s.From, s.To })];
        Assert.All(plan.River.SelectMany(s => new[] { s.From, s.To }).GroupBy(p => p).Where(g => g.Count() == 1 && !shore.Contains(g.Key)),
            g => Assert.True(Math.Max(Math.Abs(g.Key.X), Math.Abs(g.Key.Y)) > plan.Half, $"The river ends at {g.Key} in {name}."));
        if (plan.Roads.Count > 0)
        {
            Assert.All(plan.Walls, w => Assert.NotEmpty(w.Gates));
        }
    }

    private static bool IsWithin(Spot[] shape, Spot spot) => Enumerable.Range(0, shape.Length).All(i =>
    {
        Spot side = shape[(i + 1) % shape.Length] - shape[i];
        Spot to = spot - shape[i];
        return (long)side.X * to.Y - (long)side.Y * to.X > 0;
    });

    private static CityPlan Draw(WorldPackage world, Facts facts, int site) => CityPlanner.Draw(facts, site, world.Cells, world.Manifest.WorldSize[0],
        [.. WorldDefinitions.Parse(world.Definitions).Biomes.Select(b => b.Key)]);

    private static LegendBook BookOf(WorldPackage world, Facts facts, string language) =>
        new(facts, HistoryDefinitions.Parse(world.Definitions), Phrases[language]);
}
