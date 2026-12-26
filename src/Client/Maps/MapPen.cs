using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Client.Maps;

/// <summary>Collects shapes as triangles, so that they are sharp at every size. What is drawn later covers what came before.</summary>
public sealed class MapPen
{
    private readonly List<VertexPositionColor> _corners = [];

    public int Count => _corners.Count;

    public VertexPositionColor[] ToArray() => [.. _corners];

    public void Clear() => _corners.Clear();

    public void Triangle(Vector2 a, Vector2 b, Vector2 c, Color color)
    {
        _corners.Add(new VertexPositionColor(new Vector3(a, 0f), color));
        _corners.Add(new VertexPositionColor(new Vector3(b, 0f), color));
        _corners.Add(new VertexPositionColor(new Vector3(c, 0f), color));
    }

    public void Box(float left, float top, float right, float bottom, Color color) =>
        Fan([new(left, top), new(right, top), new(right, bottom), new(left, bottom)], color);

    /// <summary>A shape of which every corner can be seen from the first.</summary>
    public void Fan(ReadOnlySpan<Vector2> corners, Color color)
    {
        for (int i = 2; i < corners.Length; i++)
        {
            Triangle(corners[0], corners[i - 1], corners[i], color);
        }
    }

    public void Line(Vector2 from, Vector2 to, float width, Color color)
    {
        Vector2 way = to - from;
        float length = way.Length();
        if (length < 1e-5f)
        {
            return;
        }
        way *= width / 2f / length;
        var aside = new Vector2(-way.Y, way.X);
        // A little longer at both ends, so that the pieces of a bent line leave no gap.
        from -= way * 0.6f;
        to += way * 0.6f;
        Fan([from + aside, to + aside, to - aside, from - aside], color);
    }

    public void Lines(ReadOnlySpan<Vector2> points, float width, Color color)
    {
        for (int i = 1; i < points.Length; i++)
        {
            Line(points[i - 1], points[i], width, color);
        }
    }

    public void Disc(Vector2 middle, float radius, Color color, int corners = 10) => Oval(middle, radius, radius, color, corners);

    public void Oval(Vector2 middle, float width, float height, Color color, int corners = 10)
    {
        Span<Vector2> rim = stackalloc Vector2[corners];
        for (int i = 0; i < corners; i++)
        {
            (float sine, float cosine) = MathF.SinCos(MathHelper.TwoPi * i / corners);
            rim[i] = middle + new Vector2(cosine * width, sine * height);
        }
        Fan(rim, color);
    }
}
