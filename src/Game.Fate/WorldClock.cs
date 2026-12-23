namespace Game.Fate;

/// <summary>
/// Turns real time into months of the world. The same clock runs while the game is open
/// and while it is closed, so nothing depends on how often it is asked.
/// </summary>
/// <param name="playedUntil">The moment, in milliseconds, up to which the world has been played.</param>
/// <param name="timePerMonth">In milliseconds. 150 000 makes a year last 30 minutes. A smaller number is for testing.</param>
public sealed class WorldClock(FateGame game, long playedUntil, int timePerMonth = WorldClock.NormalTimePerMonth)
{
    public const int NormalTimePerMonth = 150_000;

    /// <summary>The moment, in milliseconds, up to which the world has been played.</summary>
    public long PlayedUntil { get; private set; } = playedUntil;

    public int TimePerMonth => timePerMonth;

    /// <summary>How many months the world is behind. It may stop to wait for the player before it has caught up.</summary>
    /// <param name="now">In milliseconds.</param>
    public long MonthsBehind(long now) => game.IsHeld || game.HasEnded ? 0 : Math.Max(0, (now - PlayedUntil) / timePerMonth);

    /// <summary>Plays the months that have passed. Time in which the world waited does not count.</summary>
    /// <param name="now">In milliseconds. A clock that was set back changes nothing.</param>
    /// <param name="most">Play no more months than this now, to show them one by one.</param>
    /// <returns>How many months passed in the world.</returns>
    public int CatchUp(long now, int most = int.MaxValue)
    {
        int months = 0;
        while (months < most && now - PlayedUntil >= timePerMonth && game.Advance())
        {
            PlayedUntil += timePerMonth;
            months++;
        }
        if (game.IsHeld || game.HasEnded || now < PlayedUntil)
        {
            PlayedUntil = now;
        }
        return months;
    }
}
