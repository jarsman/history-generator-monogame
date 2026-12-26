using HistoryGen.Core.Chronicles;
using HistoryGen.Core.Definitions;
using HistoryGen.Core.History;
using HistoryGen.Core.World;

namespace HistoryGen.Tests;

/// <summary>Work began with the first gatherers, and the realms learn what they know by doing it.</summary>
public class OccupationTests
{
    private static readonly WorldDefinitions World = WorldDefinitions.Parse(Reference.ReadDefinitions());
    private static readonly HistoryDefinitions History = HistoryDefinitions.Parse(Reference.ReadDefinitions());

    private static readonly HistoryState[] Worlds = Write(World, History, 16, 200);

    private static readonly Occupation[] All = History.Chronicle.Occupations.Occupations;

    [Fact]
    public void Every_age_has_work_of_its_own()
    {
        Assert.All(Enumerable.Range(0, History.Chronicle.Occupations.Ages.Length), era => Assert.Contains(All, o => o.Era == era));
        Assert.Equal("occupation.gatherer", Assert.Single(All, o => o.From is null).Key);
    }

    [Fact]
    public void The_first_work_was_to_gather() => Assert.All(Worlds, world =>
    {
        HistoryEvent[] begun = [.. world.Events.Where(e => e.Type == "event.work_began")];
        Assert.Equal("occupation.gatherer", WorkIn(begun.MinBy(e => e.Year)!));
        Assert.All(begun, e => Assert.Equal(Era.Origins, e.Era));
    });

    /// <summary>Whoever asks why often enough comes from any new work to the first gatherers.</summary>
    [Fact]
    public void All_work_goes_back_to_the_gatherers() => Assert.All(Worlds, world =>
        Assert.All(world.Events.Where(e => e.Type is "event.first_worker" or "event.work_taken_up"), e => Assert.True(ComesFromGatherers(e), $"{WorkIn(e)} of year {e.Year} in world {world.Map.Settings.Seed}")));

    [Fact]
    public void A_discovery_is_made_where_people_do_the_work()
    {
        HistoryEvent[] discoveries = [.. Worlds.SelectMany(w => w.Events).Where(e => e.Type == "event.tech_discovered")];
        Assert.NotEmpty(discoveries);
        Assert.All(discoveries, e =>
        {
            string tech = e.Details.First(d => d.Key == "tech_key").Value.Text!;
            Assert.Contains(WorkIn(e), History.Chronicle.Tech.Techs.First(t => t.Key == tech).PractisedBy);
        });
    }

    /// <summary>The heart of it: a world in which all hands must win food learns far less than the same world with free hands.</summary>
    [Fact]
    public void Without_free_hands_no_realm_gets_far()
    {
        var files = new Dictionary<string, string>(Reference.ReadDefinitions());
        files["occupations"] = files["occupations"].Replace("\"food_share\": 90", "\"food_share\": 200").Replace("\"least_food_share\": 45", "\"least_food_share\": 100");
        HistoryState[] hungry = Write(World, HistoryDefinitions.Parse(files), 4, 200);
        int found = hungry.Sum(CountDiscoveries);
        int usual = Worlds.Take(4).Sum(CountDiscoveries);
        Assert.True(found * 2 < usual, $"{found} discoveries without free hands and {usual} with them");
    }

    [Fact]
    public void Rulers_answer_strikes_in_both_ways()
    {
        HistoryEvent[] strikes = [.. Worlds.SelectMany(w => w.Events).Where(e => e.Type == "event.guild_strike")];
        Assert.Equal(["crushed", "yielded"], strikes.Select(VariantOf).Distinct().Order());
        Assert.All(strikes, e => Assert.Contains(e.Causes, c => c.Type == "event.taxes_raised"));
        HistoryEvent[] deaths = [.. Worlds.SelectMany(w => w.Events).Where(e => e.Type == "event.executed" && e.Causes.Any(c => c.Type == "event.guild_strike"))];
        Assert.Equal(strikes.Count(e => VariantOf(e) == "crushed"), deaths.Length);
    }

    [Fact]
    public void Grown_people_have_learned_something() => Assert.All(Worlds, world =>
    {
        Figure[] grown = [.. world.LivingRealms.Select(r => r.Ruler).Where(r => r.House is null)];
        Assert.All(grown, f => Assert.NotNull(f.Occupation));
        Assert.Contains(world.Figures, f => f.Occupation is not null);
    });

    [Theory]
    [InlineData("\"from\": \"occupation.gatherer\"", "\"from\": \"occupation.nobody\"", "occupation.nobody")]
    [InlineData("\"tech\": \"tech.printing\"", "\"tech\": \"tech.steel\"", "tech.steel")]
    public void Work_that_cannot_be_is_refused(string text, string wrong, string named)
    {
        var files = new Dictionary<string, string>(Reference.ReadDefinitions());
        Assert.Contains(text, files["occupations"]);
        files["occupations"] = files["occupations"].Replace(text, wrong);
        Assert.Contains(named, Assert.Throws<DefinitionException>(() => HistoryDefinitions.Parse(files)).Message);
    }

    private static bool ComesFromGatherers(HistoryEvent e)
    {
        var seen = new HashSet<HistoryEvent>();
        var open = new Stack<HistoryEvent>([e]);
        while (open.TryPop(out HistoryEvent? next))
        {
            if (next.Type == "event.work_began" && WorkIn(next) == "occupation.gatherer")
            {
                return true;
            }
            foreach (HistoryEvent cause in next.Causes.Where(seen.Add))
            {
                open.Push(cause);
            }
        }
        return false;
    }

    private static int CountDiscoveries(HistoryState world) => world.Events.Count(e => e.Type == "event.tech_discovered");

    private static string WorkIn(HistoryEvent e) => e.Details.First(d => d.Key == "work_key").Value.Text!;

    private static string VariantOf(HistoryEvent e) => e.Details.First(d => d.Key == "variant").Value.Text!;

    private static HistoryState[] Write(WorldDefinitions world, HistoryDefinitions history, int worlds, int years) =>
        [.. Enumerable.Range(1, worlds).AsParallel().AsOrdered().Select(seed =>
        {
            HistoryState state = Backstory.Write(WorldGenerator.Generate(new WorldSettings(seed), world), history);
            Chronicle.Run(state, years);
            return state;
        })];
}
