using HistoryGen.Core.World;
using Microsoft.Xna.Framework;

namespace Client.Maps;

/// <summary>
/// Turns cells of one colour into areas with smooth outlines. Neighbours share their outline, so there is never a gap between them.
/// </summary>
/// <remarks>
/// It looks at squares that have the middles of four cells as their corners. Where two corners differ, the outline crosses the
/// side between them. The crossings are moved to where the line bends least, and curves join them inside each square.
/// </remarks>
public sealed class MapOutlines
{
    /// <summary>Points of one curve. The last of one is the first of the next.</summary>
    public const int CurvePoints = 5;

    private const int Rounds = 2;
    private const float Farthest = 0.4f;

    private readonly int _size;
    private readonly int _width; // with one more cell on every side, so the areas reach the edge of the map
    private readonly Color[] _colors;
    private readonly Vector2[] _across; // where the outline crosses from a cell to the next one on the right
    private readonly Vector2[] _down; // and to the next one below
    private readonly List<Vector2> _points = [];
    private readonly List<(int From, int To)> _cells = [];
    private readonly int[] _firstCurve;

    /// <param name="colors">One for each cell, row by row.</param>
    public MapOutlines(Color[] colors, int size, MapPen fill)
    {
        _size = size;
        _width = size + 2;
        _colors = colors;
        _across = new Vector2[_width * _width];
        _down = new Vector2[_width * _width];
        _firstCurve = new int[_width * _width + 1];
        PlaceCrossings();
        for (int round = 0; round < Rounds; round++)
        {
            Smooth();
        }
        for (int y = 0; y < _width - 1; y++)
        {
            int plainFrom = -1;
            for (int x = 0; x < _width; x++)
            {
                _firstCurve[y * _width + x] = _cells.Count;
                bool isPlain = x < _width - 1 && Crossings(x, y) == 0;
                if (isPlain && plainFrom < 0)
                {
                    plainFrom = x;
                }
                else if (!isPlain && plainFrom >= 0)
                {
                    Vector2 start = Middle(plainFrom, y);
                    Vector2 end = Middle(x, y + 1);
                    fill.Box(start.X, start.Y, end.X, end.Y, ColorOf(plainFrom, y));
                    plainFrom = -1;
                }
                if (!isPlain && x < _width - 1)
                {
                    FillSquare(x, y, fill);
                }
            }
        }
        _firstCurve.AsSpan((_width - 1) * _width).Fill(_cells.Count);
    }

    /// <summary>How many curves there are on the whole map.</summary>
    public int Count => _cells.Count;

    /// <summary>The curves around the lower right corner of each cell in a part of the map.</summary>
    public IEnumerable<int> CurvesIn(Rectangle cells)
    {
        for (int y = Math.Max(0, cells.Top); y < Math.Min(_width - 1, cells.Bottom); y++)
        {
            int from = _firstCurve[y * _width + Math.Clamp(cells.Left, 0, _width - 1)];
            int to = _firstCurve[y * _width + Math.Clamp(cells.Right, 0, _width - 1)];
            for (int i = from; i < to; i++)
            {
                yield return i;
            }
        }
    }

    public Vector2[] PointsOf(int curve) => [.. _points.GetRange(curve * CurvePoints, CurvePoints)];

    /// <summary>A cell on each side of a curve.</summary>
    public (int One, int Other) CellsBeside(int curve) => _cells[curve];

    private int CellOf(int x, int y) => Math.Clamp(y - 1, 0, _size - 1) * _size + Math.Clamp(x - 1, 0, _size - 1);

    private Color ColorOf(int x, int y) => _colors[CellOf(x, y)];

    /// <summary>The middle of a cell. Those around the map lie on its edge.</summary>
    private Vector2 Middle(int x, int y) => new(Math.Clamp(x - 0.5f, 0f, _size), Math.Clamp(y - 0.5f, 0f, _size));

    /// <summary>The sides of a square that an outline crosses, as bits: 1 top, 2 right, 4 bottom, 8 left.</summary>
    private int Crossings(int x, int y)
    {
        Color a = ColorOf(x, y), b = ColorOf(x + 1, y), c = ColorOf(x + 1, y + 1), d = ColorOf(x, y + 1);
        return (a != b ? 1 : 0) | (b != c ? 2 : 0) | (c != d ? 4 : 0) | (d != a ? 8 : 0);
    }

    private ref Vector2 Crossing(int x, int y, int side)
    {
        int i = y * _width + x;
        switch (side)
        {
            case 0:
                return ref _across[i];
            case 1:
                return ref _down[i + 1];
            case 2:
                return ref _across[i + _width];
            default:
                return ref _down[i];
        }
    }

    /// <summary>In the middle of each side at first, but a little off, as no coast is drawn with a ruler.</summary>
    private void PlaceCrossings()
    {
        for (int y = 0; y < _width; y++)
        {
            for (int x = 0; x < _width; x++)
            {
                int i = y * _width + x;
                long hash = IntNoise.Hash2(x, y, 4711);
                float Off(int shift) => ((hash >> shift) & 0xFF) / 255f - 0.5f;
                Vector2 here = Middle(x, y);
                _across[i] = Vector2.Lerp(here, Middle(x + 1, y), 0.5f + 0.5f * Off(0)) + new Vector2(0f, IsInside(y) ? 0.4f * Off(8) : 0f);
                _down[i] = Vector2.Lerp(here, Middle(x, y + 1), 0.5f + 0.5f * Off(16)) + new Vector2(IsInside(x) ? 0.4f * Off(24) : 0f, 0f);
            }
        }
    }

    private bool IsInside(int place) => place > 0 && place < _width - 1;

    private void Smooth()
    {
        var across = (Vector2[])_across.Clone();
        var down = (Vector2[])_down.Clone();
        for (int y = 1; y < _width - 1; y++)
        {
            for (int x = 1; x < _width - 1; x++)
            {
                int i = y * _width + x;
                if (ColorOf(x, y) != ColorOf(x + 1, y))
                {
                    across[i] = Ease(_across[i], Next(x, y - 1, 2), Next(x, y, 0), (Middle(x, y) + Middle(x + 1, y)) / 2f);
                }
                if (ColorOf(x, y) != ColorOf(x, y + 1))
                {
                    down[i] = Ease(_down[i], Next(x - 1, y, 1), Next(x, y, 3), (Middle(x, y) + Middle(x, y + 1)) / 2f);
                }
            }
        }
        across.CopyTo(_across, 0);
        down.CopyTo(_down, 0);
    }

    private static Vector2 Ease(Vector2 at, Vector2 last, Vector2 next, Vector2 home)
    {
        Vector2 away = at * 0.5f + (last + next) * 0.25f - home;
        float length = away.Length();
        return home + (length > Farthest ? away * (Farthest / length) : away);
    }

    /// <summary>Where the outline goes inside a square that it entered by a side.</summary>
    private Vector2 Next(int x, int y, int side)
    {
        int sides = Crossings(x, y);
        int others = sides & ~(1 << side);
        return int.PopCount(others) == 1 ? Crossing(x, y, int.TrailingZeroCount(others)) : Meeting(x, y, sides);
    }

    /// <summary>Where three or four areas meet.</summary>
    private Vector2 Meeting(int x, int y, int sides)
    {
        Vector2 sum = Vector2.Zero;
        for (int side = 0; side < 4; side++)
        {
            sum += (sides >> side & 1) == 1 ? Crossing(x, y, side) : Vector2.Zero;
        }
        return sum / int.PopCount(sides);
    }

    /// <summary>From where the outline came to a side of this square.</summary>
    private Vector2? Before(int x, int y, int side)
    {
        (int bx, int by) = side switch { 0 => (x, y - 1), 1 => (x + 1, y), 2 => (x, y + 1), _ => (x - 1, y) };
        return bx < 0 || by < 0 || bx > _width - 2 || by > _width - 2 ? null : Next(bx, by, side ^ 2);
    }

    private void FillSquare(int x, int y, MapPen fill)
    {
        int sides = Crossings(x, y);
        int count = int.PopCount(sides);
        Span<int> crossed = stackalloc int[4];
        int n = 0;
        for (int side = 0; side < 4; side++)
        {
            if ((sides >> side & 1) == 1)
            {
                crossed[n++] = side;
            }
        }
        Span<Vector2> curves = stackalloc Vector2[4 * CurvePoints];
        if (count == 2)
        {
            Vector2 a = Crossing(x, y, crossed[0]);
            Vector2 b = Crossing(x, y, crossed[1]);
            Curve(a, b, b - (Before(x, y, crossed[0]) ?? a), (Before(x, y, crossed[1]) ?? b) - a, curves);
            Keep(curves[..CurvePoints], x, y, crossed[0]);
        }
        else
        {
            Vector2 meeting = Meeting(x, y, sides);
            for (int i = 0; i < count; i++)
            {
                Vector2 a = Crossing(x, y, crossed[i]);
                Span<Vector2> curve = curves.Slice(i * CurvePoints, CurvePoints);
                Curve(a, meeting, meeting - (Before(x, y, crossed[i]) ?? a), meeting - a, curve);
                Keep(curve, x, y, crossed[i]);
            }
        }
        Span<Vector2> shape = stackalloc Vector2[4 + 2 * CurvePoints];
        for (int i = 0; i < count; i++)
        {
            // The area from one crossed side to the next, clockwise. Corner c lies between the sides c - 1 and c.
            int first = crossed[i] + 1;
            int last = i + 1 < count ? crossed[i + 1] : crossed[0] + 4;
            int corners = last - first + 1;
            // It begins at its middle corner, from where all of it can be seen.
            int start = first + (corners - 1) / 2;
            int length = 0;
            for (int c = start; c <= last; c++)
            {
                shape[length++] = Corner(x, y, c & 3);
            }
            if (count == 2)
            {
                for (int p = 0; p < CurvePoints; p++)
                {
                    shape[length++] = curves[i == 0 ? CurvePoints - 1 - p : p];
                }
            }
            else
            {
                Span<Vector2> inward = curves.Slice((i + 1) % count * CurvePoints, CurvePoints);
                Span<Vector2> outward = curves.Slice(i * CurvePoints, CurvePoints);
                for (int p = 0; p < CurvePoints; p++)
                {
                    shape[length++] = inward[p];
                }
                for (int p = CurvePoints - 2; p >= 0; p--)
                {
                    shape[length++] = outward[p];
                }
            }
            for (int c = first; c < start; c++)
            {
                shape[length++] = Corner(x, y, c & 3);
            }
            fill.Fan(shape[..length], _colors[CornerCell(x, y, first & 3)]);
        }
    }

    private void Keep(ReadOnlySpan<Vector2> curve, int x, int y, int side)
    {
        _points.AddRange(curve);
        _cells.Add((CornerCell(x, y, side), CornerCell(x, y, (side + 1) & 3)));
    }

    private Vector2 Corner(int x, int y, int corner) => Middle(x + (corner is 1 or 2 ? 1 : 0), y + (corner >= 2 ? 1 : 0));

    private int CornerCell(int x, int y, int corner) => CellOf(x + (corner is 1 or 2 ? 1 : 0), y + (corner >= 2 ? 1 : 0));

    /// <param name="wayOut">Twice the direction in which the curve leaves its start.</param>
    /// <param name="wayIn">Twice the direction in which it comes to its end.</param>
    private static void Curve(Vector2 from, Vector2 to, Vector2 wayOut, Vector2 wayIn, Span<Vector2> points)
    {
        for (int i = 0; i < CurvePoints; i++)
        {
            points[i] = Vector2.Hermite(from, wayOut / 2f, to, wayIn / 2f, i / (CurvePoints - 1f));
        }
    }
}
