namespace HistoryGen.Core.Legends;

/// <summary>
/// The story of an old oath between two peoples, over centuries: who swore it, who held to it, who broke it, and what
/// the two realms did to each other after that. Like a tale, it holds only events that did happen.
/// </summary>
/// <param name="Oath">The event it was sworn in, or sworn again.</param>
/// <param name="Origin">How it came about, up to the oath itself.</param>
/// <param name="Kept">Each time someone held to it, in the order of time.</param>
/// <param name="Broken">Null if it still holds.</param>
/// <param name="Realms">Of the last time it was kept or broken: the one that did so, and the other.</param>
/// <param name="Wars">Those the two realms declared on each other after the oath was broken.</param>
public sealed record OathStory(
    Fact Oath, IReadOnlyList<Fact> Origin, IReadOnlyList<Fact> Kept, Fact? Broken, (int Keeper, int Other) Realms, IReadOnlyList<Fact> Wars)
{
    /// <summary>The first year of the chronicle in which it mattered, and the last.</summary>
    public (int From, int To) Years => (Of(Kept.Count > 0 ? Kept[0] : Broken!), Of(Wars.Count > 0 ? Wars[^1] : Broken ?? Kept[^1]));

    private static int Of(Fact e) => e.Number("year");
}
