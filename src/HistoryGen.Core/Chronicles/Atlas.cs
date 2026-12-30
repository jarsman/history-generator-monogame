using HistoryGen.Core.History;

namespace HistoryGen.Core.Chronicles;

/// <summary>How a site stood in some year.</summary>
/// <param name="IsSeat">Whether a living realm was ruled from there.</param>
public readonly record struct SiteMark(int SiteId, string Type, string State, bool IsSeat);

/// <summary>
/// The map of every year of a chronicle: who owned the land, and which sites stood. A world package holds only the last one.
/// It is written while the history is played, and changes nothing in it.
/// </summary>
public sealed class Atlas
{
    private readonly List<(int Cell, int Owner)> _land = [];
    private readonly List<SiteMark> _sites = [];

    /// <summary>For each year, how many of the changes were made by its end.</summary>
    private readonly List<(int Land, int Sites)> _years = [];
    private readonly Dictionary<int, SiteMark> _lastSites = [];
    private int[] _lastLand = [];

    /// <summary>The last year there is a map of. 0 is how the chronicle began.</summary>
    public int EndYear => _years.Count - 1;

    /// <summary>What changed after one year and up to the end of another, in the order it happened. The later ones count.</summary>
    /// <param name="after">-1 to begin with a land that nobody owns.</param>
    public (IEnumerable<(int Cell, int Owner)> Land, IEnumerable<SiteMark> Sites) Changes(int after, int upTo)
    {
        (int Land, int Sites) from = after < 0 ? default : _years[after];
        (int Land, int Sites) to = _years[upTo];
        return (_land.Take(from.Land..to.Land), _sites.Take(from.Sites..to.Sites));
    }

    /// <summary>Notes how the map differs from the last one. The same year again adds to it.</summary>
    internal void Draw(HistoryState state, int year)
    {
        if (_lastLand.Length == 0)
        {
            _lastLand = new int[state.Territory.Length];
        }
        ReadOnlySpan<int> land = state.Territory;
        for (int cell = 0; (cell += land[cell..].CommonPrefixLength(_lastLand.AsSpan(cell))) < land.Length; cell++)
        {
            _land.Add((cell, land[cell]));
            _lastLand[cell] = land[cell];
        }
        HashSet<Site> seats = [.. state.LivingRealms.Select(r => r.Capital)];
        foreach (Site site in state.Sites)
        {
            var mark = new SiteMark(site.Id, site.Type, site.State, seats.Contains(site));
            if (!_lastSites.TryGetValue(site.Id, out SiteMark last) || last != mark)
            {
                _sites.Add(mark);
                _lastSites[site.Id] = mark;
            }
        }
        if (_years.Count == year)
        {
            _years.Add(default);
        }
        _years[year] = (_land.Count, _sites.Count);
    }
}
