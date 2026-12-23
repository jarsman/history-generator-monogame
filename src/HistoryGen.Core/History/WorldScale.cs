using HistoryGen.Core.Random;

namespace HistoryGen.Core.History;

/// <summary>How much history fits in a world of a certain size.</summary>
/// <param name="Sites">About how many sites there are, ruins and lairs included.</param>
/// <param name="Depth">Years of backstory.</param>
public sealed record WorldScale(
    IntRange LivingRealms, IntRange FallenRealms, int Sites, IntRange Lairs, int Depth, IntRange Artifacts, IntRange StorySeeds)
{
    private static readonly WorldScale Small = new(new(4, 6), new(2, 3), 60, new(3, 5), 300, new(5, 7), new(3, 5));
    private static readonly WorldScale Medium = new(new(6, 10), new(3, 4), 150, new(6, 9), 500, new(8, 12), new(4, 7));
    private static readonly WorldScale Large = new(new(10, 16), new(4, 6), 400, new(12, 18), 1000, new(16, 24), new(5, 8));

    public static WorldScale For(int worldSize) => worldSize <= 129 ? Small : worldSize <= 257 ? Medium : Large;
}
