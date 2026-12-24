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
                HistoryEvent? change = world.Events.LastOrDefault(e => e.Type is "event.oath_renewed" or "event.curse_ended" or "event.curse_returned" && e.Order < death.Order);
                if (change is null or { Type: "event.curse_returned" })
                {
                    cursed++;
                    Assert.NotEqual("event.figure_died", death.Type);
                }
            }
        }
        Assert.True(cursed > 0);
    }

    /// <summary>The oath binds those who come after: they keep it or break it, and never both in one breath.</summary>
    [Fact]
    public void Heirs_keep_or_break_an_oath()
    {
        HashSet<string> types = [.. Worlds.SelectMany(w => w.Events).Select(e => e.Type)];
        Assert.All(["event.oath_kept", "event.oath_broken", "event.curse_returned"], type => Assert.Contains(type, types));
        Assert.All(Worlds, world =>
        {
            Assert.All(world.Events.Where(e => e.Type == "event.curse_returned"), e =>
            {
                HistoryEvent broken = Assert.Single(e.Causes, c => c.Type == "event.oath_broken");
                Assert.Contains(broken.Causes, c => c.Type == "event.oath_renewed");
            });
            // An oath is broken once.
            HistoryEvent[] oaths = [.. world.Events.Where(e => e.Type == "event.oath_broken").Select(e => e.Causes.First(c => c.Type is "event.old_oath" or "event.oath_renewed"))];
            Assert.Equal(oaths.Distinct(), oaths);
        });
    }

    /// <summary>The first war between two peoples who had kept their oath since the age of heroes breaks it.</summary>
    [Fact]
    public void No_war_goes_on_beside_an_oath() => Assert.All(Worlds, world =>
    {
        foreach (HistoryEvent oath in world.Events.Where(o => o.Type == "event.old_oath" && !world.Events.Any(e => e.Type == "event.oath_betrayed" && e.Causes.Contains(o))))
        {
            HashSet<string?> peoples = [RaceIn<Forebear>(oath, "first", h => h.Species.RaceKey), RaceIn<Forebear>(oath, "second", h => h.Species.RaceKey)];
            if (world.Events.Any(e => e.Type == "event.war_declared" && e.Era == Era.Chronicle
                && peoples.SetEquals([RaceIn<Realm>(e, "attacker", r => r.RaceKey), RaceIn<Realm>(e, "defender", r => r.RaceKey)])))
            {
                Assert.Contains(world.Events, e => e.Type == "event.oath_broken" && e.Causes.Contains(oath));
            }
        }
    });

    private static string? RaceIn<T>(HistoryEvent e, string role, Func<T, string?> raceOf) where T : Subject =>
        raceOf((T)e.Participants.First(p => p.Role == role).Subject);

    // The definitions are arguments, because the threads would wait for static fields until the class is ready.
    internal static HistoryState[] WriteAll(WorldDefinitions world, HistoryDefinitions history) =>
        [.. Enumerable.Range(1, 40).AsParallel().AsOrdered().Select(seed =>
        {
            HistoryState state = Backstory.Write(WorldGenerator.Generate(new WorldSettings(seed), world), history);
            Chronicle.Run(state);
            return state;
        })];
}
