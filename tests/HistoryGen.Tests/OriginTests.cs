using HistoryGen.Core.Chronicles;
using HistoryGen.Core.Definitions;
using HistoryGen.Core.History;
using HistoryGen.Core.World;

namespace HistoryGen.Tests;

/// <summary>How the peoples came from one pair of creatures.</summary>
public class OriginTests
{
    private static readonly WorldDefinitions World = WorldDefinitions.Parse(Reference.ReadDefinitions());
    private static readonly HistoryDefinitions History = HistoryDefinitions.Parse(Reference.ReadDefinitions());

    // Lazy, because the threads that make the worlds wait for the fields above until the class is ready.
    private static readonly Lazy<HistoryState[]> AllWorlds =
        new(() => [.. Enumerable.Range(1, 60).AsParallel().AsOrdered().Select(seed => Write(new WorldSettings(seed)))]);

    private static HistoryState[] Worlds => AllWorlds.Value;

    [Fact]
    public void Every_people_descends_from_the_first_pair()
    {
        Assert.All(Worlds, world =>
        {
            Species first = world.Species[0];
            Assert.Equal(["sex.female", "sex.male"], world.Forebears.Take(2).Select(f => f.Sex));
            Assert.All(world.Forebears.Take(2), f => Assert.Same(first, f.Species));
            string[] peoples = [.. world.Species.Select(s => s.RaceKey).OfType<string>().Order()];
            Assert.Equal(world.AllRealms.Select(r => r.RaceKey).Distinct().Order(), peoples);
            Assert.All(world.Species, s =>
            {
                Species oldest = s;
                while (oldest.Parent is { } parent)
                {
                    oldest = parent;
                }
                Assert.Same(first, oldest);
            });
        });
    }

    /// <summary>The god who shaped a people is one that its first faith prays to.</summary>
    [Fact]
    public void Peoples_pray_to_the_god_who_shaped_them() => Assert.All(Worlds, world =>
        Assert.All(world.Species.Where(s => s.RaceKey is not null), s =>
            Assert.Contains(s.Shaper, world.Faiths.First(f => f.RaceKey == s.RaceKey && f.Parent is null).Gods)));

    /// <summary>A seed gives the peoples other kin in each world, and sends some of them over the sea or to a dead end.</summary>
    [Fact]
    public void Worlds_have_different_trees()
    {
        string KinOf(HistoryState world, string race) => string.Join(' ',
            world.Species.First(s => s.RaceKey == race).Parent!.Children.Select(c => c.RaceKey).OfType<string>().Order());
        Assert.True(Worlds.Select(w => KinOf(w, "race.orc")).Distinct().Count() >= 4);

        string?[] ways = [.. Worlds.SelectMany(w => w.Events).Where(e => e.Type == "event.species_shaped")
            .Select(e => e.Details.First(d => d.Key == "variant").Value.Text).Distinct().Order()];
        Assert.Equal(["home", "land", "sea"], ways);
        Assert.All(Worlds, w => Assert.Contains(w.Species, s => s.RaceKey is null && s.Children.Count == 0));
    }

    /// <summary>The first cause of every faith, and so of the realms that follow it, lies with the first pair.</summary>
    [Fact]
    public void History_leads_back_to_the_first_pair() => Assert.All(Worlds, world =>
        Assert.All(world.Faiths.Where(f => f.Parent is null), faith =>
        {
            HistoryEvent e = faith.FoundedEvent!;
            while (e.Causes.Count > 0)
            {
                e = e.Causes[0];
            }
            Assert.Equal("event.first_pair", e.Type);
        }));

    private static HistoryState Write(WorldSettings settings)
    {
        HistoryState state = Backstory.Write(WorldGenerator.Generate(settings, World), History);
        Chronicle.Run(state, 0);
        return state;
    }
}
