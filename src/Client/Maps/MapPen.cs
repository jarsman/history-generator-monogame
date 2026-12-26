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

    /// <summary>A shape of any kind whose sides do not cross, with its corners in either order.</summary>
    public void Area(ReadOnlySpan<Vector2> corners, Color color)
    {
        List<Vector2> left = [.. corners];
        float whole = 0f;
        for (int i = 0; i < left.Count; i++)
        {
            whole += Cross(left[i], left[(i + 1) % left.Count], Vector2.Zero);
        }
        // Cuts off one corner after another, each time one with nothing else of the shape in it.
        while (left.Count > 3)
        {
            int ear = left.FindIndex(at => IsEar(left, left.IndexOf(at), MathF.Sign(whole)));
            if (ear < 0)
            {
                break; // what is left has no width
            }
            Triangle(left[(ear + left.Count - 1) % left.Count], left[ear], left[(ear + 1) % left.Count], color);
            left.RemoveAt(ear);
        }
        if (left.Count == 3)
        {
            Triangle(left[0], left[1], left[2], color);
        }
    }

    private static bool IsEar(List<Vector2> shape, int corner, int turn)
    {
        Vector2 a = shape[(corner + shape.Count - 1) % shape.Count], b = shape[corner], c = shape[(corner + 1) % shape.Count];
        return Cross(a, b, c) * turn >= 0f && !shape.Exists(p => p != a && p != b && p != c
            && Cross(a, b, p) * turn >= 0f && Cross(b, c, p) * turn >= 0f && Cross(c, a, p) * turn >= 0f);
    }

    /// <summary>More than 0 if one turns right at b, on the way from a to c.</summary>
    private static float Cross(Vector2 a, Vector2 b, Vector2 c) => (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);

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
