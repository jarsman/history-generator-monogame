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

/// <summary>Gives every cell of a world its colour. What it paints is only looked at, so it may use fractions.</summary>
public sealed class MapPainter
{
    private static readonly Color DeepSea = Rgb(0.04f, 0.12f, 0.3f);
    private static readonly Color DarkWater = Rgb(0.12f, 0.2f, 0.35f);

    private readonly MapData _map;
    private readonly Color[] _biomes;

    public MapPainter(MapData map)
    {
        _map = map;
        _biomes = [.. map.Land.Biomes.Select(b => FromHex(b.Color))];
    }

    /// <summary>The colour of a realm, by its place in the list of realms. Neighbours in the list differ much.</summary>
    public static Color RealmColor(int number) => FromHsv(
        (0.02f + number * 0.618034f) % 1f,
        number % 2 == 0 ? 0.75f : 0.55f,
        number % 3 == 2 ? 0.75f : 0.95f);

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
        Water water = _map.WaterOf(i);
        switch (view)
        {
            case MapView.Realms:
                return RealmsAt(i, water);
            case MapView.Elevation:
                return ElevationColor(cell.Elevation);
            case MapView.Temperature:
                return Blend((cell.Temperature + 25) / 60f, Rgb(0.15f, 0.3f, 0.9f), Rgb(0.95f, 0.95f, 0.85f), Rgb(0.85f, 0.15f, 0.1f));
            case MapView.Rainfall:
                return Blend(cell.Rainfall / 2500f, Rgb(0.85f, 0.75f, 0.5f), Rgb(0.3f, 0.7f, 0.3f), Rgb(0.1f, 0.3f, 0.75f));
            case MapView.Rivers when water == Water.Ocean:
                return Rgb(0.1f, 0.15f, 0.3f);
            case MapView.Rivers when water == Water.Lake:
                return Rgb(0.35f, 0.65f, 1f);
            case MapView.Rivers when cell.RiverFlow > 0:
                return Color.Lerp(Rgb(0.3f, 0.6f, 1f), Rgb(0.7f, 0.9f, 1f), WidthOf(cell));
            case MapView.Rivers:
                return Shade(Rgb(0.2f, 0.2f, 0.2f), i);
            case MapView.Fertility or MapView.Resources when water != Water.Land:
                return DarkWater;
            case MapView.Fertility:
                return Color.Lerp(Rgb(0.55f, 0.45f, 0.35f), Rgb(0.2f, 0.75f, 0.15f), cell.Fertility / 100f);
            case MapView.Resources:
                return ResourceColor(cell, i);
            case MapView.Regions:
                long hash = IntNoise.Hash2((int)cell.RegionId, 17, 99);
                var region = new Color(80 + (int)(hash & 0x7F), 80 + (int)((hash >> 8) & 0x7F), 80 + (int)((hash >> 16) & 0x7F));
                return water == Water.Land ? region : Scale(region, 0.4f);
            default:
                return BiomeAt(i, water);
        }
    }

    private Color BiomeAt(int i, Water water)
    {
        GridCell cell = _map.Cells[i];
        if (water == Water.Land && cell.RiverFlow > 0)
        {
            return Color.Lerp(Rgb(0.2f, 0.45f, 0.85f), Rgb(0.1f, 0.3f, 0.75f), WidthOf(cell));
        }
        Color color = _biomes[cell.BiomeId];
        return water == Water.Ocean ? Color.Lerp(color, DeepSea, -cell.Elevation / 4000f) : Shade(color, i);
    }

    /// <summary>The land of each realm in its colour, with a dark border.</summary>
    private Color RealmsAt(int i, Water water)
    {
        Color land = BiomeAt(i, water);
        if (water != Water.Land)
        {
            return land;
        }
        int owner = _map.OwnerOf(i);
        if (owner == 0)
        {
            return Color.Lerp(land, Color.Gray, 0.35f);
        }
        Color realm = RealmColor(_map.NumberOf(owner));
        return IsBorder(i, owner) ? Scale(realm, 0.55f) : Color.Lerp(land, realm, 0.55f);
    }

    private bool IsBorder(int i, int owner)
    {
        int x = i % _map.Size;
        int y = i / _map.Size;
        bool IsForeign(int nx, int ny)
        {
            int n = ny * _map.Size + nx;
            return _map.Contains(nx, ny) && _map.OwnerOf(n) != owner && _map.WaterOf(n) == Water.Land;
        }
        return IsForeign(x + 1, y) || IsForeign(x - 1, y) || IsForeign(x, y + 1) || IsForeign(x, y - 1);
    }

    private Color ResourceColor(GridCell cell, int i)
    {
        uint found = cell.ResourceMask;
        return found switch
        {
            _ when (found & 0xF00) != 0 => Rgb(0.9f, 0.2f, 0.8f), // gems
            _ when (found & 0x18) != 0 => Rgb(1f, 0.85f, 0.1f), // silver and gold
            _ when (found & 0x7) != 0 => Rgb(0.85f, 0.4f, 0.2f), // iron, copper and tin
            _ when (found & 0x20) != 0 => Rgb(0.1f, 0.1f, 0.1f), // coal
            _ => Shade((cell.GeologyId % 4) switch
            {
                0 => Rgb(0.75f, 0.7f, 0.6f),
                1 => Rgb(0.6f, 0.55f, 0.6f),
                2 => Rgb(0.45f, 0.4f, 0.4f),
                _ => Rgb(0.65f, 0.6f, 0.7f),
            }, i),
        };
    }

    /// <summary>Lighter on slopes that rise away from the upper left, and darker on those that fall.</summary>
    private Color Shade(Color color, int i)
    {
        int x = i % _map.Size;
        if (_map.WaterOf(i) != Water.Land || x == 0 || i < _map.Size)
        {
            return color;
        }
        int rise = _map.Cells[i].Elevation - Math.Max((short)0, _map.Cells[i - _map.Size - 1].Elevation);
        return Scale(color, Math.Clamp(1f + rise / 900f, 0.7f, 1.25f));
    }

    private static Color ElevationColor(int metres)
    {
        Color plain = Rgb(0.35f, 0.62f, 0.3f);
        Color hill = Rgb(0.55f, 0.6f, 0.32f);
        Color mountain = Rgb(0.48f, 0.38f, 0.28f);
        return metres switch
        {
            < 0 => Color.Lerp(Rgb(0.18f, 0.45f, 0.75f), Rgb(0.04f, 0.12f, 0.35f), -metres / 4000f),
            < 60 => Rgb(0.86f, 0.8f, 0.58f),
            < 1200 => Color.Lerp(plain, hill, metres / 1200f),
            < 2800 => Color.Lerp(hill, mountain, (metres - 1200) / 1600f),
            _ => Color.Lerp(mountain, Rgb(0.95f, 0.95f, 0.97f), (metres - 2800) / 1200f),
        };
    }

    /// <summary>0 for a brook and 1 for the widest rivers.</summary>
    private static float WidthOf(GridCell cell) => MathF.Log(cell.RiverFlow) / 9f;

    /// <summary>From the first colour at 0 over the second to the third at 1.</summary>
    private static Color Blend(float amount, Color low, Color middle, Color high) =>
        amount < 0.5f ? Color.Lerp(low, middle, amount * 2f) : Color.Lerp(middle, high, amount * 2f - 1f);

    private static Color Rgb(float red, float green, float blue) => new(red, green, blue);

    private static Color Scale(Color color, float amount) => new(color.ToVector3() * amount);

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
