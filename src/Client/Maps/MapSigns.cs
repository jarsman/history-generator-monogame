using HistoryGen.Core.World;
using Microsoft.Xna.Framework;

namespace Client.Maps;

/// <summary>The small pictures on the map: mountains, trees, houses and castles.</summary>
public static class MapSigns
{
    public static readonly Color Ink = new(0x2b, 0x2a, 0x33);

    /// <summary>The outline of mountains and hills.</summary>
    private static Color Pen => MapLook.Now.IsInked ? MapLook.Now.Ink : Edge;

    private static readonly Color Edge = new(0x6d, 0x5f, 0x52);
    private static readonly Color Roof = new(0xb5, 0x53, 0x3c);
    private static readonly Color Plaster = new(0xf6, 0xef, 0xdc);
    private static readonly Color Seat = new(0x1f, 0x4e, 0x79);
    private static readonly Color Ash = new(0x8a, 0x85, 0x80);
    private static readonly Color Blood = new(0x9c, 0x2b, 0x2b);

    /// <summary>What grows or rises at a place of the land.</summary>
    /// <param name="at">The middle of its foot.</param>
    /// <param name="size">The room for it, each way.</param>
    /// <param name="line">How wide a line is.</param>
    public static void DrawLand(MapPen pen, string biome, GridCell cell, Vector2 at, float size, float line, int chance)
    {
        if (biome == "biome.mountain")
        {
            Mountain(pen, at, size * (1.15f + chance % 5 * 0.07f), line, isSnowy: cell.Elevation > 2900 || cell.Temperature < -6);
            return;
        }
        if ((chance >> 4) % 100 >= MapLook.Now.SignShare * 100f)
        {
            return;
        }
        if (cell.Elevation > 1300 && chance % 3 == 0)
        {
            Hill(pen, at, size * 0.8f, line);
            return;
        }
        switch (biome)
        {
            case "biome.taiga" when chance % 8 != 0:
                Fir(pen, at, size * 0.5f, line, new(0x6f, 0x93, 0x78), new(0x48, 0x68, 0x55));
                break;
            case "biome.temperate_forest" when chance % 8 != 0:
                Tree(pen, at, size * 0.23f, line, new(0x8c, 0xaa, 0x68), new(0x57, 0x71, 0x4a));
                break;
            case "biome.temperate_rainforest":
                Tree(pen, at, size * 0.26f, line, new(0x6f, 0x9a, 0x6c), new(0x43, 0x66, 0x4a));
                break;
            case "biome.jungle":
                Tree(pen, at, size * 0.28f, line, new(0x66, 0x97, 0x55), new(0x3d, 0x63, 0x3a));
                break;
            case "biome.savanna" when chance % 5 == 0:
                pen.Line(at, at - new Vector2(0f, size * 0.3f), line, Edge);
                pen.Oval(at - new Vector2(0f, size * 0.34f), size * 0.24f, size * 0.1f, new(0x94, 0x97, 0x5a));
                break;
            case "biome.shrubland" when chance % 4 == 0:
                Tree(pen, at, size * 0.13f, line, new(0xa8, 0xa6, 0x6a), new(0x7d, 0x7a, 0x4c));
                break;
            case "biome.swamp" when chance % 2 == 0:
                foreach (float lean in (ReadOnlySpan<float>)[-0.16f, 0f, 0.16f])
                {
                    pen.Line(at + new Vector2(size * lean * 0.6f, 0f), at + new Vector2(size * lean, -size * 0.28f), line, new(0x5f, 0x7c, 0x66));
                }
                break;
            case "biome.desert" when chance % 5 == 0:
                pen.Lines([at + new Vector2(-size * 0.35f, 0f), at + new Vector2(-size * 0.12f, -size * 0.13f), at + new Vector2(size * 0.35f, 0f)],
                    line, new(0xc4, 0xb0, 0x7c));
                break;
        }
    }

    /// <summary>A town, a ruin or a lair.</summary>
    /// <param name="scale">1 on a map of a common size.</param>
    public static void DrawMarker(MapPen pen, MapMarker marker, Vector2 at, float scale)
    {
        switch (marker.Kind)
        {
            case MarkerKind.Seat:
                Castle(pen, at, scale * 1.25f);
                break;
            case MarkerKind.Ruin:
                House(pen, at, scale * 0.9f, Ash, isWhole: false);
                break;
            case MarkerKind.Lair:
                Cave(pen, at, scale, Blood);
                break;
            case MarkerKind.EmptyLair:
                Cave(pen, at, scale, Ash);
                break;
            case MarkerKind.Town when marker.Rank >= 5:
                House(pen, at + new Vector2(-4.5f, -2.5f) * scale, scale, Roof);
                House(pen, at + new Vector2(4.5f, -2f) * scale, scale * 0.9f, Roof);
                House(pen, at + new Vector2(0f, 2f) * scale, scale * 1.1f, Roof);
                break;
            case MarkerKind.Town when marker.Rank >= 3:
                House(pen, at, scale * 1.15f, Roof);
                break;
            default:
                pen.Disc(at, 2.9f * scale, Ink);
                pen.Disc(at, 1.9f * scale, marker.Rank >= 2 ? new Color(0xd9, 0x8a, 0x55) : Plaster);
                break;
        }
    }

    /// <summary>A star of eight points, with the north the longest.</summary>
    /// <param name="size">From the middle to the tip of a long point.</param>
    public static void DrawCompass(MapPen pen, Vector2 at, float size, MapLook look)
    {
        Ring(size * 0.74f, size * 0.03f);
        for (int i = 7; i >= 0; i--)
        {
            bool isLong = i % 2 == 0;
            (float sine, float cosine) = MathF.SinCos(MathHelper.PiOver4 * i);
            Vector2 At(float x, float y) => at + new Vector2(x * cosine - y * sine, x * sine + y * cosine) * size;
            Vector2 tip = At(0f, i == 0 ? -1.15f : isLong ? -1f : -0.62f);
            pen.Triangle(at, At(0.14f, -0.2f), tip, isLong ? look.Ink : look.Border);
            pen.Triangle(at, At(-0.14f, -0.2f), tip, look.Paper);
            pen.Lines([at, At(-0.14f, -0.2f), tip, at], size * 0.025f, look.Ink);
        }
        pen.Disc(at, size * 0.12f, look.Ink, 16);
        pen.Disc(at, size * 0.08f, new(0xc9, 0x98, 0x2f), 16);

        void Ring(float radius, float width)
        {
            Span<Vector2> rim = stackalloc Vector2[33];
            for (int i = 0; i < rim.Length; i++)
            {
                (float sine, float cosine) = MathF.SinCos(MathHelper.TwoPi * i / (rim.Length - 1));
                rim[i] = at + new Vector2(cosine, sine) * radius;
            }
            pen.Lines(rim, width, look.Ink);
        }
    }

    /// <summary>Three bows of a back out of the water, and a neck with a head.</summary>
    public static void DrawSerpent(MapPen pen, Vector2 at, float size, Color ink, Color skin)
    {
        Vector2 At(float x, float y) => at + new Vector2(x, y) * size;
        foreach ((float more, Color color) in ((float, Color)[])[(0.07f, ink), (0f, skin)])
        {
            Bow(At(-1.05f, 0.2f), At(-0.85f, -0.3f), At(-0.62f, 0.2f), 0.11f + more, color);
            Bow(At(-0.5f, 0.2f), At(-0.2f, -0.6f), At(0.1f, 0.2f), 0.14f + more, color);
            Bow(At(0.22f, 0.2f), At(0.4f, -0.5f), At(0.66f, -0.55f), 0.14f + more, color);
            pen.Oval(At(0.76f, -0.5f), size * (0.17f + more / 2f), size * (0.1f + more / 2f), color, 14);
        }
        pen.Disc(At(0.78f, -0.53f), size * 0.03f, ink);
        for (int i = 0; i < 4; i++)
        {
            Bow(At(-1.2f + i * 0.5f, 0.27f), At(-1.05f + i * 0.5f, 0.17f), At(-0.9f + i * 0.5f, 0.27f), 0.03f, ink);
        }

        void Bow(Vector2 from, Vector2 by, Vector2 to, float width, Color color)
        {
            Span<Vector2> points = stackalloc Vector2[11];
            for (int i = 0; i < points.Length; i++)
            {
                float t = i / (points.Length - 1f);
                points[i] = Vector2.Lerp(Vector2.Lerp(from, by, t), Vector2.Lerp(by, to, t), t);
            }
            pen.Lines(points, width * size, color);
        }
    }

    /// <summary>A colour as a pen on old paper has it.</summary>
    private static Color Aged(Color color) => MapLook.Now.IsInked ? Color.Lerp(color, new(0x9a, 0x7c, 0x3f), 0.3f) : color;

    private static void Mountain(MapPen pen, Vector2 at, float size, float line, bool isSnowy)
    {
        Vector2 left = at + new Vector2(-size * 0.52f, size * 0.1f);
        Vector2 right = at + new Vector2(size * 0.52f, size * 0.1f);
        Vector2 top = at + new Vector2(-size * 0.04f, -size * 0.62f);
        Vector2 ridge = at + new Vector2(size * 0.1f, size * 0.1f);
        pen.Triangle(left, top, ridge, Aged(new(0xe7, 0xdd, 0xca)));
        pen.Triangle(ridge, top, right, Aged(new(0xb3, 0xa4, 0x90)));
        if (isSnowy)
        {
            Vector2 snowLeft = Vector2.Lerp(top, left, 0.38f), snowMiddle = Vector2.Lerp(top, ridge, 0.5f), snowRight = Vector2.Lerp(top, right, 0.38f);
            pen.Triangle(top, snowLeft, snowMiddle, new(0xfd, 0xfd, 0xfb));
            pen.Triangle(top, snowMiddle, snowRight, new(0xdc, 0xe2, 0xe4));
        }
        if (MapLook.Now.IsDetailed)
        {
            // The side in the shade is hatched.
            for (int i = 1; i <= 3; i++)
            {
                Vector2 from = Vector2.Lerp(top, right, 0.12f + i * 0.2f);
                pen.Line(from, Vector2.Lerp(from, new Vector2(from.X - size * 0.1f, right.Y), 0.75f), line * 0.7f, MapLook.Now.Ink);
            }
        }
        pen.Lines([left, top, right], line, Pen);
    }

    private static void Hill(MapPen pen, Vector2 at, float size, float line)
    {
        Span<Vector2> arc = stackalloc Vector2[7];
        for (int i = 0; i < arc.Length; i++)
        {
            float angle = MathHelper.Pi * i / (arc.Length - 1);
            arc[i] = at + new Vector2(-MathF.Cos(angle) * size * 0.42f, -MathF.Sin(angle) * size * 0.32f);
        }
        pen.Fan(arc, new(0xdc, 0xd1, 0xb6));
        pen.Lines(arc, line, Pen);
    }

    private static void Tree(MapPen pen, Vector2 at, float radius, float line, Color leaves, Color edge)
    {
        Vector2 middle = at - new Vector2(0f, radius);
        pen.Disc(middle, radius + line * 0.7f, Aged(edge));
        pen.Disc(middle, radius, Aged(leaves));
    }

    private static void Fir(MapPen pen, Vector2 at, float height, float line, Color leaves, Color edge)
    {
        float half = height * 0.33f;
        pen.Triangle(at + new Vector2(-half - line, line * 0.7f), at + new Vector2(half + line, line * 0.7f), at - new Vector2(0f, height + line * 1.8f), Aged(edge));
        pen.Triangle(at - new Vector2(half, 0f), at + new Vector2(half, 0f), at - new Vector2(0f, height), Aged(leaves));
    }

    private static void House(MapPen pen, Vector2 at, float scale, Color roof, bool isWhole = true)
    {
        Vector2 At(float x, float y) => at + new Vector2(x, y) * scale;
        void Body(float more, Color walls, Color top)
        {
            Vector2 from = At(-3.2f - more, -1.2f - more), to = At(3.2f + more, 4f + more);
            pen.Box(from.X, from.Y, to.X, to.Y, walls);
            if (isWhole)
            {
                pen.Triangle(At(-4.4f - more * 1.8f, -1f + more), At(4.4f + more * 1.8f, -1f + more), At(0f, -5.4f - more * 1.5f), top);
            }
            else
            {
                // What is left of the walls.
                pen.Triangle(At(-3.2f - more, -1f), At(-0.4f + more, -1f), At(-3.2f - more, -5f - more * 2f), top);
                pen.Triangle(At(1.2f - more, -1f), At(3.2f + more, -1f), At(3.2f + more, -3f - more * 2f), top);
            }
        }
        Body(1f, Ink, Ink);
        Body(0f, isWhole ? Plaster : roof, roof);
    }

    private static void Castle(MapPen pen, Vector2 at, float scale)
    {
        void Body(float more, Color color)
        {
            void Box(float left, float top, float right, float bottom) => pen.Box(
                at.X + (left - more) * scale, at.Y + (top - more) * scale, at.X + (right + more) * scale, at.Y + (bottom + more) * scale, color);
            Box(-5f, -1.5f, 5f, 4.5f);
            Box(-6.8f, -5f, -3.4f, 4.5f);
            Box(3.4f, -5f, 6.8f, 4.5f);
            Box(-1.8f, -7f, 1.8f, 0f);
        }
        Body(2.2f, Plaster);
        Body(1.2f, Ink);
        Body(0f, MapLook.Now.IsInked ? Plaster : Seat);
        if (MapLook.Now.IsInked)
        {
            void Top(float middle, float foot, float half) => pen.Triangle(
                at + new Vector2(middle - half, foot) * scale, at + new Vector2(middle + half, foot) * scale, at + new Vector2(middle, foot - half * 1.9f) * scale, Roof);
            Top(-5.1f, -4.2f, 2.5f);
            Top(5.1f, -4.2f, 2.5f);
            Top(0f, -6f, 2.6f);
            pen.Box(at.X - 1.3f * scale, at.Y + 1.4f * scale, at.X + 1.3f * scale, at.Y + 4.5f * scale, Ink);
            return;
        }
        pen.Box(at.X - 1.3f * scale, at.Y + 1.4f * scale, at.X + 1.3f * scale, at.Y + 4.5f * scale, Plaster);
    }

    private static void Cave(MapPen pen, Vector2 at, float scale, Color color)
    {
        Vector2 At(float x, float y) => at + new Vector2(x, y) * scale;
        pen.Fan([At(-6.4f, 4.6f), At(-4.6f, -2.4f), At(0f, -6.2f), At(4.6f, -2.4f), At(6.4f, 4.6f)], Ink);
        pen.Fan([At(-5f, 3.6f), At(-3.7f, -1.9f), At(0f, -4.9f), At(3.7f, -1.9f), At(5f, 3.6f)], color);
        pen.Fan([At(-2.3f, 3.6f), At(-1.6f, 0.2f), At(0f, -1.2f), At(1.6f, 0.2f), At(2.3f, 3.6f)], Ink);
    }
}
