using HistoryGen.Core.Chronicles;
using HistoryGen.Core.Definitions;
using HistoryGen.Core.History;
using HistoryGen.Core.World;

namespace HistoryGen.Tests;

/// <summary>How people find their food decides who they are, and hunger makes their rulers choose.</summary>
public class LivelihoodTests
{
    private static readonly WorldDefinitions World = WorldDefinitions.Parse(Reference.ReadDefinitions());
    private static readonly HistoryDefinitions History = HistoryDefinitions.Parse(Reference.ReadDefinitions());

    private static readonly HistoryState[] Worlds = WriteAll(World, History);

    [Fact]
    public void Every_living_place_and_realm_has_a_way_of_life()
    {
        Assert.All(Worlds.SelectMany(w => w.Sites).Where(s => !s.IsLair), s => Assert.Equal(s.IsRuined, s.Livelihood is null));
        Realm[] realms = [.. Worlds.SelectMany(w => w.LivingRealms)];
        Assert.All(realms, r => Assert.True(r is { Livelihood: not null, Customs: not null }));
        // The whole variety is there, and it is not the race alone that decides.
        Assert.Equal(6, realms.Select(r => r.Livelihood!.Key).Distinct().Count());
        Assert.True(realms.Where(r => r.RaceKey == "race.human").Select(r => r.Livelihood!.Key).Distinct().Count() >= 3);
    }

    [Fact]
    public void Everyone_with_a_home_grew_up_with_a_way_of_life()
    {
        // Those who lived when the chronicle began, and those who were born in it.
        Assert.All(Worlds.SelectMany(w => w.LivingRealms).Select(r => r.Ruler), r => Assert.NotNull(r.Upbringing));
    }

    [Fact]
    public void Fishers_live_by_the_water()
    {
        foreach (HistoryState world in Worlds)
        {
            WorldMap map = world.Map;
            foreach (Site site in world.Sites.Where(s => s.Livelihood?.Key == "livelihood.fishing"))
            {
                int reach = History.Chronicle.Economy.Reach;
                bool hasWater = Enumerable.Range(0, map.CellCount).Any(c => site.SquaredDistanceTo(c % map.Size, c / map.Size) <= reach * reach
                    && (map.Water[c] != Water.Land || map.RiverFlow[c] > 0 || map.Definitions.Biomes[map.Biome[c]].Key == "biome.swamp"));
                Assert.True(hasWater, $"{site.Id} in world {map.Settings.Seed}");
            }
        }
    }

    [Fact]
    public void A_people_keeps_the_customs_of_the_one_it_came_from()
    {
        Realm[] daughters = [.. Worlds.SelectMany(w => w.LivingRealms).Where(r => r.Parent is Realm { Customs: not null })];
        Assert.NotEmpty(daughters);
        Assert.All(daughters, r => Assert.Equal(((Realm)r.Parent!).Customs, r.Customs));
    }

    [Fact]
    public void Rulers_answer_hunger_in_every_way()
    {
        string[] answers = ["event.granary_opened", "event.granary_shut", "event.grain_given", "event.grain_refused", "event.food_raid"];
        HistoryEvent[] told = [.. Worlds.SelectMany(w => w.Events).Where(e => answers.Contains(e.Type))];
        Assert.Equal(answers.Order(), told.Select(e => e.Type).Distinct().Order());
        Assert.All(told, e => Assert.Contains(e.Causes, c => c.Type == "event.famine"));
        // Each famine has one answer at most: that of the ruler, or that of a god.
        Assert.All(Worlds.SelectMany(w => w.Events).Where(e => e.Type is "event.granary_shut" or "event.grain_refused" or "event.food_raid"),
            e => Assert.Single(told, t => t.Causes.Intersect(e.Causes).Any()));
    }

    [Fact]
    public void Hunger_brings_wars_and_rebels()
    {
        HistoryEvent[] all = [.. Worlds.SelectMany(w => w.Events)];
        Assert.Contains(all, e => e.Type == "event.war_declared" && e.Causes.Any(c => c.Type is "event.food_raid" or "event.grain_refused" or "event.livelihood_quarrel"));
        Assert.Contains(all, e => e.Type == "event.plot_formed" && e.Causes.Any(c => c.Type == "event.hunger_oath"));
    }

    /// <summary>The threads get the definitions as arguments: a static field would make them wait for this class for ever.</summary>
    private static HistoryState[] WriteAll(WorldDefinitions world, HistoryDefinitions history) =>
    [
        .. Enumerable.Range(1, 32).AsParallel().AsOrdered().Select(seed =>
        {
            HistoryState state = Backstory.Write(WorldGenerator.Generate(new WorldSettings(seed), world), history);
            Chronicle.Run(state, 100);
            return state;
        }),
    ];
}
