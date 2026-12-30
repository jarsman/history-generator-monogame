using Client.Maps;
using HistoryGen.Core.Chronicles;
using HistoryGen.Core.Cities;
using HistoryGen.Core.Definitions;
using HistoryGen.Core.Legends;
using HistoryGen.Core.World;
using HistoryGen.Package;

namespace Client.Screens;

/// <summary>A world with everything that showing it needs. It has no texts, so it serves every language.</summary>
public sealed class WorldView
{
    private CityPlan? _plan;

    /// <param name="atlas">The map of each year, if it was kept.</param>
    public WorldView(WorldPackage package, Atlas? atlas = null)
    {
        Atlas = atlas;
        Package = package;
        Land = WorldDefinitions.Parse(package.Definitions);
        History = HistoryDefinitions.Parse(package.Definitions);
        Facts = new Facts(package.Tables);
        Map = new MapData(package.Cells, package.Manifest.WorldSize[0], Land, History, Facts);
    }

    public WorldPackage Package { get; }

    public Atlas? Atlas { get; }

    public WorldDefinitions Land { get; }

    public HistoryDefinitions History { get; }

    public Facts Facts { get; }

    public MapData Map { get; }

    /// <summary>The plan of a place, or null if places of its kind have none. The last one is kept.</summary>
    public CityPlan? PlanOf(int site)
    {
        if (!CityStory.HasPlan(Facts.Get("site", site)))
        {
            return null;
        }
        if (_plan?.Story.Id != site)
        {
            _plan = CityPlanner.Draw(Facts, site, Package.Cells, Map.Size, [.. Land.Biomes.Select(b => b.Key)]);
        }
        return _plan;
    }

    /// <summary>Makes a world away from the thread that draws, so the window stays alive.</summary>
    /// <param name="years">How long the chronicle is.</param>
    public static Task<WorldView> MakeAsync(
        WorldSettings settings, IReadOnlyDictionary<string, string> definitions, int years = Chronicle.DefaultYears) =>
        Task.Run(() =>
        {
            var atlas = new Atlas();
            return new WorldView(WorldBuilder.Build(settings, definitions, years, atlas), atlas);
        });
}
