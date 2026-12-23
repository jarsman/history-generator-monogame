namespace Game.Fate;

/// <summary>
/// Turns real time into months of the world. The same clock runs while the game is open
/// and while it is closed, so nothing depends on how often it is asked.
/// </summary>
/// <param name="timePerMonth">In milliseconds. 150 000 makes a year last 30 minutes. A smaller number is for testing.</param>
public sealed class WorldClock(FateGame game, long now, int timePerMonth = WorldClock.NormalTimePerMonth)
{
    public const int NormalTimePerMonth = 150_000;

    /// <summary>The moment, in milliseconds, up to which the world has been played.</summary>
    public long PlayedUntil { get; private set; } = now;

    /// <summary>Plays the months that have passed. Time in which the world waited does not count.</summary>
    /// <param name="now">In milliseconds. A clock that was set back changes nothing.</param>
    /// <returns>How many months passed in the world.</returns>
    public int CatchUp(long now)
    {
        int months = 0;
        while (now - PlayedUntil >= timePerMonth && game.Advance())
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
