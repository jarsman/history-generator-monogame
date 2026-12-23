using HistoryGen.Core.Definitions;
using HistoryGen.Core.World;

namespace HistoryGen.Core.History;

/// <summary>What settlers look for in each cell, worked out once per world.</summary>
internal sealed class LandFacts
{
    private static readonly string[] ForestBiomes =
        ["biome.temperate_forest", "biome.temperate_rainforest", "biome.taiga", "biome.jungle"];

    private readonly WorldMap _map;

    public LandFacts(WorldMap map)
    {
        _map = map;
        NearRiver = new bool[map.CellCount];
        OnCoast = new bool[map.CellCount];
        NearOre = new bool[map.CellCount];
        IsForest = new bool[map.CellCount];

        int oreMask = map.Definitions.Resources
            .Where(r => r.Kind is "ore" or "gem" or "fuel")
            .Aggregate(0, (mask, r) => mask | (1 << r.Bit));
        int mountain = map.Definitions.BiomeId("biome.mountain");
        int[] forests = [.. ForestBiomes.Select(map.Definitions.BiomeId)];
        for (int i = 0; i < map.CellCount; i++)
        {
            if (map.Water[i] != Water.Land)
            {
                continue;
            }
            LandCells++;
            IsForest[i] = forests.Contains(map.Biome[i]);
            NearOre[i] = map.Biome[i] == mountain;
            LookAround(i, oreMask);
        }
    }

    public int LandCells { get; }

    /// <summary>A river in this cell or beside it.</summary>
    public bool[] NearRiver { get; }

    /// <summary>The sea shares an edge with this cell.</summary>
    public bool[] OnCoast { get; }

    /// <summary>Mountains, or ore, gems or coal within two cells.</summary>
    public bool[] NearOre { get; }

    public bool[] IsForest { get; }

    /// <summary>How much a race likes a cell. 0: it never settles there.</summary>
    public int Score(Race race, int cell)
    {
        if (_map.Water[cell] != Water.Land)
        {
            return 0;
        }
        int preference = Preference(race, _map.Biome[cell]);
        if (preference <= 0)
        {
            return 0;
        }
        int Likes(string what) => race.Likes.GetValueOrDefault(what);

        int score = preference * 3
            + (NearRiver[cell] ? Likes("river") : 0)
            + (OnCoast[cell] ? Likes("coast") : 0)
            + Likes("fertility") * _map.Fertility[cell] / 100
            + (NearOre[cell] ? Likes("ore") : 0)
            + Likes("height") * Math.Clamp(_map.Elevation[cell], 0, 2000) / 2000
            - _map.Savagery[cell] / 4;
        return Math.Max(score, 1);
    }

    /// <summary>0 to 100.</summary>
    public int Preference(Race race, int biomeId) =>
        race.PreferredBiomes.GetValueOrDefault(_map.Definitions.Biomes[biomeId].Key);

    private void LookAround(int cell, int oreMask)
    {
        int size = _map.Size;
        int x = cell % size;
        int y = cell / size;
        for (int ny = Math.Max(y - 2, 0); ny <= Math.Min(y + 2, size - 1); ny++)
        {
            for (int nx = Math.Max(x - 2, 0); nx <= Math.Min(x + 2, size - 1); nx++)
            {
                int other = ny * size + nx;
                if ((_map.ResourceMask[other] & oreMask) != 0)
                {
                    NearOre[cell] = true;
                }
                if (Math.Abs(nx - x) > 1 || Math.Abs(ny - y) > 1)
                {
                    continue;
                }
                if (_map.RiverFlow[other] > 0)
                {
                    NearRiver[cell] = true;
                }
                if ((nx == x || ny == y) && _map.Water[other] == Water.Ocean)
                {
                    OnCoast[cell] = true;
                }
            }
        }
    }
}
