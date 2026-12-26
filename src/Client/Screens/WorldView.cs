using Client.Maps;
using HistoryGen.Core.Chronicles;
using HistoryGen.Core.Definitions;
using HistoryGen.Core.Legends;
using HistoryGen.Core.World;
using HistoryGen.Package;

namespace Client.Screens;

/// <summary>A world with everything that showing it needs. It has no texts, so it serves every language.</summary>
public sealed class WorldView
{
    private WorldView(WorldPackage package)
    {
        Package = package;
        Land = WorldDefinitions.Parse(package.Definitions);
        History = HistoryDefinitions.Parse(package.Definitions);
        Facts = new Facts(package.Tables);
        Map = new MapData(package.Cells, package.Manifest.WorldSize[0], Land, History, Facts);
    }

    public WorldPackage Package { get; }

    public WorldDefinitions Land { get; }

    public HistoryDefinitions History { get; }

    public Facts Facts { get; }

    public MapData Map { get; }

    /// <summary>Makes a world away from the thread that draws, so the window stays alive.</summary>
    /// <param name="years">How long the chronicle is.</param>
    public static Task<WorldView> MakeAsync(
        WorldSettings settings, IReadOnlyDictionary<string, string> definitions, int years = Chronicle.DefaultYears) =>
        Task.Run(() => new WorldView(WorldBuilder.Build(settings, definitions, years)));
}
