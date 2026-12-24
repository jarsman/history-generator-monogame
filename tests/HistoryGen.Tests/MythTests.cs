using HistoryGen.Core.Chronicles;
using HistoryGen.Core.Definitions;
using HistoryGen.Core.History;
using HistoryGen.Core.World;

namespace HistoryGen.Tests;

/// <summary>What the first heroes did, and how it still matters in the chronicle.</summary>
public class MythTests
{
    private static readonly WorldDefinitions World = WorldDefinitions.Parse(Reference.ReadDefinitions());
    private static readonly HistoryDefinitions History = HistoryDefinitions.Parse(Reference.ReadDefinitions());

    private static readonly HistoryState[] Worlds = WriteAll(World, History);

    [Fact]
    public void Every_people_has_a_first_hero_from_before_the_realms() => Assert.All(Worlds, world =>
    {
        Forebear[] heroes = [.. world.Forebears.Skip(2)];
        Assert.Equal(world.Species.Where(s => s.RaceKey is not null), heroes.Select(h => h.Species));
        int firstRealms = world.Events.Where(e => e.Era == Era.Backstory).Min(e => e.Year);
        Assert.All(world.Events.Where(e => e.Type is "event.hero_deed" or "event.old_oath" or "event.oath_betrayed" or "event.cursed"),
            e => Assert.InRange(e.Year, firstRealms - 3000, firstRealms - 1));
    });

    /// <summary>The house has the blood of the one who broke the oath, and ruled when the chronicle began.</summary>
    [Fact]
    public void The_curse_follows_a_house_of_the_traitor() => Assert.All(Worlds, world =>
    {
        Curse curse = world.Curse!;
        Assert.Equal(curse.Traitor.Species.RaceKey, curse.House.Realm.RaceKey);
        Assert.NotEqual(curse.Traitor.Species, curse.Wronged.Species);
        Assert.Contains(curse.BorneEvent.Causes, c => c.Type == "event.cursed" && c.Causes[0].Type == "event.oath_betrayed");
    });

    [Fact]
    public void Curses_strike_in_every_way_and_can_be_lifted()
    {
        HashSet<string> types = [.. Worlds.SelectMany(w => w.Events).Select(e => e.Type)];
        Assert.All(["event.curse_death", "event.curse_whisper", "event.curse_hunger", "event.curse_defied", "event.oath_renewed", "event.oath_spurned"],
            type => Assert.Contains(type, types));
        Assert.All(Worlds.Where(w => w.Curse!.EndedEvent is not null), world =>
            Assert.DoesNotContain(world.Events, e => e.Type is "event.curse_death" or "event.curse_whisper" or "event.curse_hunger" && e.Order > world.Curse!.EndedEvent!.Order));
    }

    /// <summary>While the curse of the bed is on a house, its rulers die in every way but one.</summary>
    [Fact]
    public void No_ruler_under_the_curse_dies_in_bed()
    {
        int cursed = 0;
        foreach (HistoryState world in Worlds.Where(w => w.Curse!.Key == Curse.NoBed))
        {
            Curse curse = world.Curse!;
            foreach (PositionHeld reign in world.Positions.Where(p => p.Key == p.Realm.Race.Position && p.Figure.House == curse.House && p.Figure.DeathYear > 0 && p.EndYear == p.Figure.DeathYear))
            {
                HistoryEvent death = reign.Figure.DeathEvent!;
                if (curse.EndedEvent is null || death.Order < curse.EndedEvent.Order)
                {
                    cursed++;
                    Assert.NotEqual("event.figure_died", death.Type);
                }
            }
        }
        Assert.True(cursed > 0);
    }

    // The definitions are arguments, because the threads would wait for static fields until the class is ready.
    private static HistoryState[] WriteAll(WorldDefinitions world, HistoryDefinitions history) =>
        [.. Enumerable.Range(1, 40).AsParallel().AsOrdered().Select(seed =>
        {
            HistoryState state = Backstory.Write(WorldGenerator.Generate(new WorldSettings(seed), world), history);
            Chronicle.Run(state);
            return state;
        })];
}
