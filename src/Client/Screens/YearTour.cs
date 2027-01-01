using HistoryGen.Core.Legends;

namespace Client.Screens;

/// <summary>
/// Plays the years of a history. The years wait for each great event until the one before it was read, so that what
/// is told happened in the year that the map shows.
/// </summary>
/// <param name="last">The year in which it ends.</param>
/// <param name="greatestEvent">The greatest event after one year and up to the end of another.</param>
public sealed class YearTour(int from, int last, Func<int, int, LegendNews?> greatestEvent)
{
    /// <summary>The pace while there is something to read, and at all times in a history that is not long.</summary>
    private const float YearsPerSecond = 4f;

    /// <summary>A history of up to so many years is played at one pace. A longer one hurries where there is nothing to read.</summary>
    private const int LongYears = 300;
    private const float YearsPerSecondInHurry = 40f;

    /// <summary>How long a great event stays below the map at least, so that it can be read.</summary>
    private const float SecondsToRead = 3.5f;

    /// <summary>An event is old after so many years, and no longer told.</summary>
    private const int YearsOfNews = 15;

    /// <summary>The next event is the greatest of so many years, or of this share of a long history.</summary>
    private const int YearsAhead = 28;
    private const int SharesAhead = 11;

    private readonly int _ahead = Math.Max(YearsAhead, last / SharesAhead);
    private float _playhead = from;
    private float _readFor = SecondsToRead;
    private LegendNews? _next;
    private int _stop = from;

    public int Year => (int)_playhead;

    /// <summary>What to tell now. Null if nothing great happened lately.</summary>
    public LegendNews? News { get; private set; }

    /// <summary>Whether the last year was shown and its news was read.</summary>
    public bool IsOver => Year >= last && _next is null && HasRead;

    private bool HasRead => _readFor >= SecondsToRead;

    public void Advance(float seconds)
    {
        _readFor += seconds;
        float pace = HasRead && last > LongYears ? YearsPerSecondInHurry : YearsPerSecond;
        _playhead = Math.Min(Math.Min(_stop, last), _playhead + (seconds * pace));
        if (Year >= _stop && (_next is null || HasRead))
        {
            if (_next is not null)
            {
                News = _next;
                _readFor = 0f;
            }
            _next = greatestEvent(Year, Math.Min(last, Year + _ahead));
            _stop = _next?.Year ?? Year + _ahead;
        }
        if (News is { } told && HasRead && Year - told.Year >= YearsOfNews)
        {
            News = null;
        }
    }
}
