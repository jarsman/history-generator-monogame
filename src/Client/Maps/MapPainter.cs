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
    private static readonly Color Paper = new(0xfb, 0xf8, 0xf1);

    /// <summary>An inked sea, lighter with every line that follows the coast.</summary>
    private static readonly Color[] InkedSea = [new(0xcf, 0xb2, 0x79), new(0xd4, 0xb9, 0x84), new(0xd8, 0xbf, 0x8c), new(0xdc, 0xc5, 0x94)];
    private static readonly Color InkedLake = new(0xc6, 0xad, 0x79);

    /// <summary>How wide the tinted edge of a realm is, and how far apart the lines along the coast are, in cells of a Small map.</summary>
    private const float EdgeWidth = 2f;

    private static readonly Color Sea = new(0x90, 0xba, 0xc8);
    private const float Deepest = 0.36f;
    private static readonly Color DeepInk = new(0x3f, 0x66, 0x74);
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
    private readonly MapLook _look;
    private readonly int _edge;
    private readonly int[] _fromLand;
    private int[] _fromBorder = [];

    public MapPainter(MapData map, MapLook? look = null)
    {
        _map = map;
        _look = look ?? MapLook.Now;
        _edge = Math.Max(1, (int)MathF.Round(EdgeWidth * map.Size / 129f));
        _fromLand = _look.IsDetailed ? StepsFrom(i => map.WaterOf(i) == Water.Land, _edge * (InkedSea.Length - 1)) : [];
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
        if (_look.IsInked && view == MapView.Realms)
        {
            _fromBorder = StepsFrom(IsBesideAnotherRealm, _edge - 1);
        }
        Parallel.For(0, colors.Length, i => colors[i] = ColorOf(view, i));
        return colors;
    }

    /// <summary>Which of the lines along the coast a cell of the sea lies behind, from 0 next to the land. All are 0 where there are no lines.</summary>
    public int RingOf(int cell) => _look.IsDetailed && _map.WaterOf(cell) == Water.Ocean ? Math.Min(InkedSea.Length - 1, (_fromLand[cell] - 1) / _edge) : 0;

    /// <summary>How many steps each cell is from the nearest one of a kind. More than the most is not counted further.</summary>
    private int[] StepsFrom(Func<int, bool> isStart, int most)
    {
        int size = _map.Size;
        var steps = new int[_map.Cells.Count];
        var queue = new Queue<int>();
        for (int i = 0; i < steps.Length; i++)
        {
            bool isFirst = isStart(i);
            steps[i] = isFirst ? 0 : most + 1;
            if (isFirst)
            {
                queue.Enqueue(i);
            }
        }
        while (queue.TryDequeue(out int cell))
        {
            int next = steps[cell] + 1;
            if (next > most)
            {
                continue;
            }
            int x = cell % size;
            // Every second step goes to the corners too, so that the lines are round.
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    int to = cell + dy * size + dx;
                    if ((dx == 0 || dy == 0 || next % 2 == 0) && x + dx >= 0 && x + dx < size && to >= 0 && to < steps.Length && steps[to] > next)
                    {
                        steps[to] = next;
                        queue.Enqueue(to);
                    }
                }
            }
        }
        return steps;
    }

    private bool IsBesideAnotherRealm(int cell)
    {
        int size = _map.Size;
        int x = cell % size;
        int owner = _map.OwnerOf(cell);
        bool Differs(int other) => _map.WaterOf(other) == Water.Land && _map.OwnerOf(other) != owner;
        return owner != 0 && ((x > 0 && Differs(cell - 1)) || (x < size - 1 && Differs(cell + 1))
            || (cell >= size && Differs(cell - size)) || (cell < _map.Cells.Count - size && Differs(cell + size)));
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
                return WaterAt(view, i);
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
                return _look.IsInked ? Color.Lerp(_biomes[cell.BiomeId], _look.Paper, 0.3f) : _biomes[cell.BiomeId];
        }
    }

    /// <summary>Beside the map. On an inked one, the sea goes on there.</summary>
    public Color Beyond(MapView view) => _look is { IsInked: true, IsDetailed: false } && view == MapView.Elevation ? Color.Lerp(_look.Sea[2], DeepInk, Deepest) : _look.Around;

    /// <summary>Darker the deeper it is. Only the map of heights tells more than three depths apart.</summary>
    private Color WaterAt(MapView view, int i)
    {
        int depth = -_map.Cells[i].Elevation;
        if (_look.IsDetailed)
        {
            return _map.WaterOf(i) == Water.Lake ? InkedLake : InkedSea[RingOf(i)];
        }
        if (_map.WaterOf(i) == Water.Lake)
        {
            return _look.Sea[0];
        }
        Color color = _look.Sea[depth switch { < 250 => 0, < 1500 => 1, _ => 2 }];
        return view == MapView.Elevation && _look.IsInked
            ? Color.Lerp(color, DeepInk, depth switch { < 100 => 0f, < 250 => 0.08f, < 700 => 0.1f, < 1500 => 0.18f, < 2500 => 0.25f, _ => Deepest })
            : color;
    }

    /// <summary>The land of each realm in its colour. What nobody owns is pale.</summary>
    private Color RealmsAt(int i)
    {
        Color land = _biomes[_map.Cells[i].BiomeId];
        int owner = _map.OwnerOf(i);
        if (_look.IsInked)
        {
            land = Color.Lerp(_look.Paper, land, 0.15f);
            return owner == 0 ? land : Color.Lerp(land, RealmColor(_map.NumberOf(owner)), _fromBorder[i] < _edge ? 0.45f : 0.17f);
        }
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

    public static Color FromHex(string hex)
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
