using HistoryGen.Core.Definitions;

namespace HistoryGen.Core.World;

/// <summary>
/// Makes the land that history happens on. The passes run in a fixed order, and
/// each has its own random stream, so a change to one does not reshuffle the others.
/// </summary>
public static class WorldGenerator
{
    private const int MaxAttempts = 8;

    /// <summary>
    /// Makes a world. One that is no good to play on is thrown away and made again
    /// from the next elevation stream; the last attempt is kept in any case.
    /// </summary>
    public static WorldMap Generate(WorldSettings settings, WorldDefinitions definitions)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(settings.Size, 17);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(settings.Size, 1025);
        ArgumentOutOfRangeException.ThrowIfLessThan(settings.LandPercent, 0);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(settings.LandPercent, 100);
        for (int attempt = 0; ; attempt++)
        {
            WorldMap map = MakeOnce(settings, definitions, attempt);
            if (attempt == MaxAttempts - 1 || Problems(map).Count == 0)
            {
                return map;
            }
        }
    }

    /// <summary>Why a world is no good to play on. Empty if it is fine.</summary>
    public static IReadOnlyList<string> Problems(WorldMap map)
    {
        var problems = new List<string>();
        int land = map.Water.Count(w => w == Water.Land);
        if ((long)land * 1000 / map.CellCount < map.Settings.LandPercent * 10 * 7 / 10)
        {
            problems.Add("too little land");
        }
        if (map.Rivers.RiverCells < map.Size / 2)
        {
            problems.Add("too few rivers");
        }
        if (map.Rivers.MaxFlow < 40 * map.Size / 129)
        {
            problems.Add("no navigable river");
        }
        if (map.Regions.Count(r => r.CellCount >= 50 && r.BiomeId > 1) < 3)
        {
            problems.Add("too few land regions");
        }
        return problems;
    }

    private static WorldMap MakeOnce(WorldSettings settings, WorldDefinitions definitions, int attempt)
    {
        var map = new WorldMap(settings, definitions, attempt)
        {
            Elevation = Heightmap.Generate(settings.Seed, settings.Size, settings.LandPercent, attempt),
        };
        Hydrology.MarkOcean(map);
        Climate.SetTemperature(map);
        Climate.SetRainfall(map);
        Hydrology.Drainage drainage = Hydrology.Route(map);
        int lakes = Hydrology.FillLakes(map, drainage);
        map.Rivers = Hydrology.RunRivers(map, drainage, lakes);
        Hydrology.SetSoilDrainage(map);
        RegionBuilder.AssignBiomes(map);
        RegionBuilder.Build(map);
        Ground.SetGeology(map);
        Ground.PlaceResources(map);
        Ground.SetFertility(map);
        Ground.SetCharacter(map);
        return map;
    }
}
