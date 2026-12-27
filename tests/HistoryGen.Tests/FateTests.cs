using System.Collections.Concurrent;
using Game.Fate;
using HistoryGen.Core.Chronicles;
using HistoryGen.Core.Definitions;
using HistoryGen.Core.History;
using HistoryGen.Core.Legends;
using HistoryGen.Core.Random;
using HistoryGen.Core.World;
using HistoryGen.Package;

namespace HistoryGen.Tests;

/// <summary>The rules of the idle game.</summary>
public class FateTests
{
    private static readonly WorldDefinitions World = WorldDefinitions.Parse(Reference.ReadDefinitions());
    private static readonly HistoryDefinitions History = HistoryDefinitions.Parse(Reference.ReadDefinitions());

    /// <summary>The crossroads and their cards leave no trace: only a push changes the history.</summary>
    [Fact]
    public void A_world_nobody_pushes_is_the_one_the_generator_tells()
    {
        var told = new Chronicle(MakePast(12345));
        FateGame game = NewGame(12345);
        for (int month = 0; month < 50 * 12; month++)
        {
            told.Advance();
            Assert.True(game.Advance());
            if (game.Waiting > 0)
            {
                Assert.NotEmpty(game.Cards());
                game.Redraw();
                game.LetItBe();
            }
        }
        Assert.Equal(HashOf(told), HashOf(game.World));
    }

    [Fact]
    public void The_world_waits_at_the_fourth_crossroads()
    {
        FateGame game = NewGame(LongWorld);
        while (game.Advance())
        {
        }
        Assert.Equal((20 * 12, 4), (game.Months, game.Waiting));
        Assert.True(game.IsHeld);
        game.LetItBe();
        Assert.True(game.Advance());
    }

    [Fact]
    public void A_player_can_leave_the_whole_history_to_the_world()
    {
        FateGame game = NewGame(1);
        game.LetsWorldDecide = true;
        while (game.Advance())
        {
        }
        Assert.NotNull(game.Ending);
        Assert.Empty(game.Cards());
        Assert.False(game.Advance());
    }

    /// <summary>A save is only the seed and the answers. The player comes at odd months, redraws, and lets some crossroads be.</summary>
    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(12345)]
    public void A_saved_game_plays_again_exactly_the_same(int seed)
    {
        FateGame game = NewGame(seed);
        var dice = new Pcg32((ulong)seed, 1);
        while (game.Months < 90 * 12 && !game.HasEnded)
        {
            if (game.IsHeld || (game.Waiting > 0 && dice.ChancePermille(40)))
            {
                int cards = game.Cards().Count;
                if (dice.ChancePermille(300))
                {
                    cards = game.Redraw().Count;
                }
                // The world may go on while the cards lie on the table.
                for (int month = dice.Index(8); month > 0; month--)
                {
                    game.Advance();
                }
                cards = game.Cards().Count;
                if (cards == 0 || dice.ChancePermille(200))
                {
                    if (game.HasEnded)
                    {
                        break;
                    }
                    game.LetItBe();
                }
                else
                {
                    game.Choose(dice.Index(cards));
                }
            }
            game.Advance();
        }
        Assert.NotEmpty(game.Answers);
        FateGame again = FateGame.Replay(MakePast(seed), game.Aim, game.Answers, game.Months);
        Assert.Equal(HashOf(game.World), HashOf(again.World));
        Assert.Equal((game.Waiting, game.Ending), (again.Waiting, again.Ending));
        Assert.Equal(game.Cards().Select(Describe), again.Cards().Select(Describe));
    }

    /// <summary>Every push happens in some world, is told in every language, and comes before what it caused.</summary>
    [Fact]
    public void Every_push_can_be_played_and_told()
    {
        var seen = new ConcurrentDictionary<NudgeKind, int>();
        Dictionary<string, Phrasebook> languages =
            Phrasebook.Languages.ToDictionary(l => l, l => Phrasebook.Parse(Reference.ReadLocale(l)));
        Parallel.For(1, 13, seed =>
        {
            FateGame game = NewGame(seed);
            game.LetsWorldDecide = true;
            var dice = new Pcg32((ulong)seed, 2);
            while (game.Months < 60 * 12 && game.Advance())
            {
                var kind = (NudgeKind)dice.Index(10);
                if (game.Months % 12 == 0 && game.World.Fate.Find(kind, dice) is { } push)
                {
                    game.World.Fate.Push(push);
                    seen.AddOrUpdate(kind, 1, (_, n) => n + 1);
                }
            }
            HistoryState state = game.World.State;
            Assert.All(state.Events.SelectMany(e => e.Causes, (e, c) => (Effect: e, Cause: c)), l =>
                Assert.True((l.Cause.Year, l.Cause.Month).CompareTo((l.Effect.Year, l.Effect.Month)) <= 0));
            var facts = new Facts(HistoryRows.Build(state));
            foreach (Phrasebook phrases in languages.Values)
            {
                var book = new LegendBook(facts, History, phrases);
                Assert.All(facts["event"].Select(book.Tell), t => Assert.DoesNotMatch(@"\{\w+\}|\b(event|cause)\.\w|\?", t));
            }
        });
        Assert.Equal(Enum.GetValues<NudgeKind>(), seen.Keys.Order());
    }

    [Fact]
    public void A_war_that_fate_began_is_remembered_as_its_work()
    {
        for (int seed = 1; seed < 20; seed++)
        {
            FateGame game = NewGame(seed);
            game.LetsWorldDecide = true;
            for (int month = 0; month < 5 * 12; month++)
            {
                game.Advance();
            }
            if (game.World.Fate.Find(NudgeKind.FanWar, new Pcg32(1, 1)) is not { } push)
            {
                continue;
            }
            HistoryEvent why = game.World.Fate.Push(push);
            Assert.False(game.World.Fate.IsPossible(push));
            Assert.Contains(game.World.State.Events, e => e.Type == "event.war_declared" && e.Causes.Contains(why));
            return;
        }
        Assert.Fail("No world had a war to begin.");
    }

    /// <summary>Not a test of the exact balance, only that aiming works. "historygen fate" prints the balance.</summary>
    [Theory]
    [InlineData(Destiny.OneCrown)]
    [InlineData(Destiny.MortalHeaven)]
    [InlineData(Destiny.LongSilence)]
    public void Aiming_for_a_destiny_makes_it_more_likely(Destiny aim)
    {
        // Enough worlds that another history of the same balance does not fail by chance.
        const int Worlds = 60;
        int Count(PlayStyle style) => Enumerable.Range(1, Worlds).AsParallel()
            .Count(seed => SimulatedPlayer.Play(NewGame(seed, aim), style).Destiny == aim);
        int watched = Count(PlayStyle.Watch);
        int aimed = Count(PlayStyle.Aim);
        Assert.True(aimed >= watched + (Worlds / 5), $"{aimed} of {Worlds} with a player, {watched} without");
    }

    [Fact]
    public void Time_passes_the_same_whether_the_game_is_open_or_closed()
    {
        FateGame open = NewGame(LongWorld);
        FateGame closed = NewGame(LongWorld);
        var openClock = new WorldClock(open, 1_000_000);
        var closedClock = new WorldClock(closed, 1_000_000);
        for (long now = 1_000_000; now <= 8_300_000; now += 7_000)
        {
            openClock.CatchUp(now);
        }
        Assert.Equal(48, closedClock.CatchUp(8_300_000));
        Assert.Equal(48, open.Months);
        // Setting the clock back does not give time twice.
        closedClock.CatchUp(500_000);
        Assert.Equal(48, closed.Months);
        // After ten hours the world waits, and the waiting is not made up for later.
        closedClock.CatchUp(1_000_000_000);
        Assert.Equal(20 * 12, closed.Months);
        closed.LetItBe();
        Assert.Equal(1, closedClock.CatchUp(1_000_150_000));
    }

    [Fact]
    public void A_crossroads_cannot_be_redrawn_past_the_cap()
    {
        FateGame game = NewGame(LongWorld);
        while (game.Advance())
        {
        }
        Assert.True(game.Waiting > 0);
        for (int i = 0; i < FateGame.MostRedraws; i++)
        {
            game.Redraw();
        }
        Assert.Throws<InvalidOperationException>(() => game.Redraw());
    }

    /// <summary>A world that does not reach an ending of its own in the first 20 years.</summary>
    private const long LongWorld = 2;

    private static HistoryState MakePast(long seed) =>
        Backstory.Write(WorldGenerator.Generate(new WorldSettings(seed), World), History);

    private static FateGame NewGame(long seed, Destiny aim = Destiny.OneCrown) => new(MakePast(seed), aim);

    private static string HashOf(Chronicle world) =>
        ContentHash.Compute(world.State.Map.ToCells(), HistoryRows.Build(world.State));

    private static string Describe(Nudge n) => $"{n.Kind} {n.Realm?.Id} {n.Other?.Id} {n.Subject?.Kind} {n.Subject?.Id}";
}
