using HistoryGen.Core.Chronicles;
using HistoryGen.Core.Random;

namespace Game.Fate;

/// <summary>How a simulated player answers the crossroads.</summary>
public enum PlayStyle
{
    /// <summary>Never touches the world.</summary>
    Watch,

    /// <summary>Plays any card.</summary>
    Random,

    /// <summary>Plays the card that helps the aim most, or none.</summary>
    Aim,
}

/// <summary>Plays whole worlds without a screen, to see how often each ending comes true.</summary>
public static class SimulatedPlayer
{
    /// <param name="visitEvery">How many crossroads the player lets gather before answering them all.</param>
    public static Ending Play(FateGame game, PlayStyle style, int visitEvery = 1)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(visitEvery, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(visitEvery, FateGame.MostWaiting);
        Pcg32 dice = SeedStreams.Stream(game.World.State.Map.Settings.Seed, "fate_player");
        while (game.Advance())
        {
            if (game.Waiting < visitEvery)
            {
                continue;
            }
            while (game.Waiting > 0)
            {
                Answer(game, style, dice);
            }
        }
        return game.Ending!;
    }

    private static void Answer(FateGame game, PlayStyle style, Pcg32 dice)
    {
        IReadOnlyList<Nudge> cards = game.Cards();
        int[] useful = style switch
        {
            PlayStyle.Watch => [],
            PlayStyle.Random => cards.Count == 0 ? [] : [dice.Index(cards.Count)],
            // The kinds are listed with the strongest first.
            _ => [.. Enumerable.Range(0, cards.Count)
                .Where(i => Destinies.EffectOf(cards[i].Kind, game.Aim) > 0).OrderBy(i => cards[i].Kind)],
        };
        if (useful.Length == 0)
        {
            game.LetItBe();
        }
        else
        {
            game.Choose(useful[0]);
        }
    }
}
