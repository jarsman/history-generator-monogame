using System.Globalization;
using HistoryGen.Core.World;
using Microsoft.Xna.Framework;

namespace Client.Maps;

public enum MapView
{
    Realms,
    Biome,
    Elevation,
    Temperature,
    Rainfall,
    Rivers,
    Fertility,
    Resources,
    Regions,
}

/// <summary>Gives every cell of a world its colour, in few and calm tones, so that cells of one kind make one area on the map.</summary>
public sealed class MapPainter
{
    // The colours of the plans of cities, which CityDrawing draws.
    public static readonly Color Shallows = new(0x9c, 0xc3, 0xcf);
    public static readonly Color Paper = new(0xfb, 0xf8, 0xf1);

    private static readonly Color Sea = new(0x90, 0xba, 0xc8);
    private static readonly Color Deep = new(0x83, 0xb0, 0xc1);
    private static readonly Color Plain = new(0xe9, 0xe3, 0xd0);

    private static readonly Dictionary<string, Color> Biomes = new()
    {
        ["biome.lake"] = Shallows,
        ["biome.glacier"] = new(0xf4, 0xf6, 0xf4),
        ["biome.tundra"] = new(0xdf, 0xe2, 0xda),
        ["biome.taiga"] = new(0xb9, 0xcb, 0xb0),
        ["biome.temperate_forest"] = new(0xbf, 0xd0, 0x98),
        ["biome.temperate_rainforest"] = new(0xa9, 0xc6, 0x9c),
        ["biome.grassland"] = new(0xd6, 0xdf, 0xb0),
        ["biome.shrubland"] = new(0xde, 0xd9, 0xab),
        ["biome.desert"] = new(0xef, 0xe3, 0xbd),
        ["biome.savanna"] = new(0xe6, 0xd8, 0x9d),
        ["biome.jungle"] = new(0x9f, 0xc2, 0x86),
        ["biome.swamp"] = new(0xb8, 0xc5, 0xa4),
        ["biome.mountain"] = new(0xd8, 0xce, 0xbb),
    };

    private static readonly Color[] Heights =
        [new(0xd3, 0xdc, 0xb4), new(0xe0, 0xe0, 0xb3), new(0xec, 0xdc, 0xab), new(0xdf, 0xc2, 0x8f), new(0xc9, 0xa2, 0x78), new(0xb0, 0x8a, 0x70), new(0xf4, 0xf1, 0xec)];

    private readonly MapData _map;
    private readonly Color[] _biomes;

    public MapPainter(MapData map)
    {
        _map = map;
        _biomes = [.. map.Land.Biomes.Select(b => Biomes.TryGetValue(b.Key, out Color color) ? color : Color.Lerp(FromHex(b.Color), Paper, 0.5f))];
    }

    /// <summary>The colour of a realm, by its place in the list of realms. Neighbours in the list differ much.</summary>
    public static Color RealmColor(int number) => FromHsv(
        (0.02f + number * 0.618034f) % 1f,
        number % 2 == 0 ? 0.62f : 0.45f,
        number % 3 == 2 ? 0.68f : 0.86f);

    /// <summary>One colour for each cell, row by row.</summary>
    public Color[] Paint(MapView view)
    {
        var colors = new Color[_map.Cells.Count];
        Parallel.For(0, colors.Length, i => colors[i] = ColorOf(view, i));
        return colors;
    }

    private Color ColorOf(MapView view, int i)
    {
        GridCell cell = _map.Cells[i];
        bool isLand = _map.WaterOf(i) == Water.Land;
        switch (view)
        {
            case MapView.Regions:
                long hash = IntNoise.Hash2((int)cell.RegionId, 17, 99);
                var region = new Color((int)(hash & 0xFF), (int)((hash >> 8) & 0xFF), (int)((hash >> 16) & 0xFF));
                return Color.Lerp(region, isLand ? Paper : Sea, isLand ? 0.62f : 0.85f);
            case var _ when !isLand:
                return WaterAt(i);
            case MapView.Temperature:
                return Blend(Step((cell.Temperature + 25) / 60f, 12), new(0x7f, 0xa3, 0xc9), new(0xf3, 0xee, 0xda), new(0xc9, 0x6a, 0x50));
            case MapView.Rainfall:
                return Blend(Step(cell.Rainfall / 2500f, 10), new(0xec, 0xdd, 0xb5), new(0xa9, 0xc9, 0x9a), new(0x5f, 0x8f, 0xb8));
            case MapView.Realms:
                return RealmsAt(i);
            case MapView.Elevation:
                return Heights[cell.Elevation switch { < 150 => 0, < 400 => 1, < 800 => 2, < 1400 => 3, < 2100 => 4, < 3000 => 5, _ => 6 }];
            case MapView.Rivers:
                return Plain;
            case MapView.Fertility:
                return Color.Lerp(new(0xe8, 0xdc, 0xc4), new(0x7f, 0xa8, 0x5c), Step(cell.Fertility / 100f, 8));
            case MapView.Resources:
                return ResourceColor(cell);
            default:
                return _biomes[cell.BiomeId];
        }
    }

    private Color WaterAt(int i) => _map.WaterOf(i) == Water.Lake ? Shallows : _map.Cells[i].Elevation switch
    {
        > -250 => Shallows,
        > -1500 => Sea,
        _ => Deep,
    };

    /// <summary>The land of each realm in its colour. What nobody owns is pale.</summary>
    private Color RealmsAt(int i)
    {
        Color land = _biomes[_map.Cells[i].BiomeId];
        int owner = _map.OwnerOf(i);
        return owner == 0 ? Color.Lerp(land, Paper, 0.45f) : Color.Lerp(land, RealmColor(_map.NumberOf(owner)), 0.45f);
    }

    private static Color ResourceColor(GridCell cell) => cell.ResourceMask switch
    {
        uint found when (found & 0xF00) != 0 => new(0xa8, 0x5c, 0x9c), // gems
        uint found when (found & 0x18) != 0 => new(0xe2, 0xb8, 0x3c), // silver and gold
        uint found when (found & 0x7) != 0 => new(0xc0, 0x6a, 0x42), // iron, copper and tin
        uint found when (found & 0x20) != 0 => new(0x4a, 0x47, 0x50), // coal
        _ => (cell.GeologyId % 4) switch
        {
            0 => new(0xea, 0xe2, 0xcd),
            1 => new(0xdf, 0xd8, 0xda),
            2 => new(0xd2, 0xcc, 0xc6),
            _ => new(0xe2, 0xdc, 0xe6),
        },
    };

    /// <summary>The nearest of so many even steps from 0 to 1.</summary>
    private static float Step(float amount, int steps) => MathF.Round(Math.Clamp(amount, 0f, 1f) * steps) / steps;

    /// <summary>From the first colour at 0 over the second to the third at 1.</summary>
    private static Color Blend(float amount, Color low, Color middle, Color high) =>
        amount < 0.5f ? Color.Lerp(low, middle, amount * 2f) : Color.Lerp(middle, high, amount * 2f - 1f);

    private static Color FromHex(string hex)
    {
        int value = int.Parse(hex.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return new Color((value >> 16) & 255, (value >> 8) & 255, value & 255);
    }

    private static Color FromHsv(float hue, float saturation, float value)
    {
        float Channel(float offset)
        {
            float k = (offset + hue * 6f) % 6f;
            return value - value * saturation * Math.Clamp(Math.Min(k, 4f - k), 0f, 1f);
        }
        return new Color(Channel(5f), Channel(3f), Channel(1f));
    }
}
