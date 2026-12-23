namespace Game.Fate;

/// <summary>
/// Turns real time into months of the world. The same clock runs while the game is open
/// and while it is closed, so nothing depends on how often it is asked.
/// </summary>
/// <param name="secondsPerMonth">150 makes a year last 30 minutes. A smaller number is for testing.</param>
public sealed class WorldClock(FateGame game, long now, int secondsPerMonth = WorldClock.NormalSecondsPerMonth)
{
    public const int NormalSecondsPerMonth = 150;

    /// <summary>The moment, in seconds, up to which the world has been played.</summary>
    public long PlayedUntil { get; private set; } = now;

    /// <summary>Plays the months that have passed. Time in which the world waited does not count.</summary>
    /// <param name="now">In seconds. A clock that was set back changes nothing.</param>
    /// <returns>How many months passed in the world.</returns>
    public int CatchUp(long now)
    {
        int months = 0;
        while (now - PlayedUntil >= secondsPerMonth && game.Advance())
        {
            PlayedUntil += secondsPerMonth;
            months++;
        }
        if (game.IsHeld || game.HasEnded || now < PlayedUntil)
        {
            PlayedUntil = now;
        }
        return months;
    }
}
