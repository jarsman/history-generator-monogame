namespace HistoryGen.Core.Cities;

/// <summary>A place on the plan of a city, in tenths of a metre from its middle: x to the east, y to the south.</summary>
public readonly record struct Spot(int X, int Y)
{
    public static Spot operator +(Spot a, Spot b) => new(a.X + b.X, a.Y + b.Y);

    public static Spot operator -(Spot a, Spot b) => new(a.X - b.X, a.Y - b.Y);

    public static Spot operator *(Spot a, int times) => new(a.X * times, a.Y * times);

    public static Spot operator /(Spot a, int parts) => new(a.X / parts, a.Y / parts);

    public long SquaredLength => (long)X * X + (long)Y * Y;

    public int Length => Geometry.Root(SquaredLength);

    /// <summary>The same direction with another length.</summary>
    public Spot WithLength(int length)
    {
        // In 256ths, as a direction can be as short as one step on the map.
        long now = Geometry.Root(SquaredLength << 16);
        return now == 0 ? this : new((int)(((long)X * length << 8) / now), (int)(((long)Y * length << 8) / now));
    }

    /// <summary>A quarter turn to the right, as seen on the plan. Not a property, as a record would print it, and its own, without end.</summary>
    public Spot Turn() => new(-Y, X);
}

/// <summary>A corner of a shape, and what lies beyond the side that begins there: a number that the cut which made the side was given.</summary>
internal readonly record struct Corner(Spot At, int Beyond);

/// <summary>
/// Shapes on whole numbers, so that a plan is the same on every computer. The corners of a shape go
/// clockwise as seen on the plan, so its inside is to the right of every side.
/// </summary>
internal static class Geometry
{
    /// <summary>The whole part of a square root.</summary>
    public static int Root(long square)
    {
        if (square <= 0)
        {
            return 0;
        }
        long root = 1L << ((64 - System.Numerics.BitOperations.LeadingZeroCount((ulong)square) + 1) / 2);
        while (true)
        {
            long next = (root + square / root) / 2;
            if (next >= root)
            {
                return (int)root;
            }
            root = next;
        }
    }

    public static long Cross(Spot a, Spot b) => (long)a.X * b.Y - (long)a.Y * b.X;

    public static long Dot(Spot a, Spot b) => (long)a.X * b.X + (long)a.Y * b.Y;

    public static Corner[] Square(int half, int beyond) =>
        [new(new(-half, -half), beyond), new(new(half, -half), beyond), new(new(half, half), beyond), new(new(-half, half), beyond)];

    /// <summary>In square tenths of a metre.</summary>
    public static long AreaOf(ReadOnlySpan<Corner> shape)
    {
        long twice = 0;
        for (int i = 0; i < shape.Length; i++)
        {
            twice += Cross(shape[i].At, shape[(i + 1) % shape.Length].At);
        }
        return twice / 2;
    }

    public static Spot MiddleOf(IReadOnlyList<Corner> shape) =>
        new((int)(shape.Sum(c => (long)c.At.X) / shape.Count), (int)(shape.Sum(c => (long)c.At.Y) / shape.Count));

    /// <summary>What is left of a shape on the side of a line where the value is not negative.</summary>
    /// <param name="value">A linear function of the place, 0 on the line.</param>
    /// <param name="beyond">For the new side.</param>
    public static Corner[] Cut(Corner[] shape, Func<Spot, long> value, int beyond)
    {
        var left = new List<Corner>(shape.Length + 1);
        void Add(Corner corner)
        {
            if (left.Count > 0 && left[^1].At == corner.At)
            {
                left[^1] = corner;
                return;
            }
            left.Add(corner);
        }
        for (int i = 0; i < shape.Length; i++)
        {
            Corner here = shape[i];
            Spot next = shape[(i + 1) % shape.Length].At;
            long now = value(here.At);
            long then = value(next);
            if (now >= 0)
            {
                Add(here);
            }
            if (now >= 0 != then >= 0)
            {
                Spot way = next - here.At;
                // Scaled down first, as the product of three lengths can be too large.
                long whole = now - then;
                long part = now;
                while (Math.Abs(whole) > 1L << 40)
                {
                    whole /= 2;
                    part /= 2;
                }
                var crossing = new Spot(here.At.X + (int)(way.X * part / whole), here.At.Y + (int)(way.Y * part / whole));
                Add(new Corner(crossing, now >= 0 ? beyond : here.Beyond));
            }
        }
        if (left.Count > 1 && left[0].At == left[^1].At)
        {
            left.RemoveAt(left.Count - 1);
        }
        return left.Count < 3 ? [] : [.. left];
    }

    /// <summary>The part of a shape that is at least so far to the right of the line from a to b.</summary>
    public static Corner[] CutAlong(Corner[] shape, Spot a, Spot b, int distance, int beyond)
    {
        Spot way = b - a;
        long shift = (long)distance * way.Length;
        return Cut(shape, p => Cross(way, p - a) - shift, beyond);
    }

    /// <summary>A shape made smaller, each side by its own distance.</summary>
    public static Corner[] Inset(Corner[] shape, Func<int, int> distanceOfSide)
    {
        Corner[] left = shape;
        for (int i = 0; i < shape.Length && left.Length > 0; i++)
        {
            Spot a = shape[i].At;
            Spot b = shape[(i + 1) % shape.Length].At;
            if (a != b)
            {
                left = CutAlong(left, a, b, distanceOfSide(i), shape[i].Beyond);
            }
        }
        return left;
    }

    public static (Spot From, Spot To) LongestSide(ReadOnlySpan<Corner> shape)
    {
        int best = 0;
        long length = -1;
        for (int i = 0; i < shape.Length; i++)
        {
            long here = (shape[(i + 1) % shape.Length].At - shape[i].At).SquaredLength;
            if (here > length)
            {
                (best, length) = (i, here);
            }
        }
        return (shape[best].At, shape[(best + 1) % shape.Length].At);
    }

    /// <summary>A rectangle around a middle.</summary>
    /// <param name="way">The direction of its long side.</param>
    public static Spot[] Rectangle(Spot middle, Spot way, int length, int width)
    {
        Spot along = way.WithLength(length / 2);
        Spot across = way.Turn().WithLength(width / 2);
        return [middle - along - across, middle + along - across, middle + along + across, middle - along + across];
    }

    /// <summary>A direction as a length of about 1000: 0 degrees is east, and 90 is south.</summary>
    public static Spot Direction(long degrees)
    {
        // Bhaskara's formula, which is right to two in a thousand.
        static int Sine(long angle)
        {
            angle = (angle % 360 + 360) % 360;
            long half = angle % 180;
            long part = half * (180 - half);
            return (int)(4000 * part / (40500 - part)) * (angle < 180 ? 1 : -1);
        }
        return new Spot(Sine(degrees + 90), Sine(degrees));
    }

    public static Spot Rotate(Spot spot, int degrees)
    {
        Spot way = Direction(degrees);
        return new Spot((int)(((long)spot.X * way.X - (long)spot.Y * way.Y) / 1000), (int)(((long)spot.X * way.Y + (long)spot.Y * way.X) / 1000));
    }

    /// <summary>A shape with so many equal sides.</summary>
    public static Spot[] Round(Spot middle, int radius, int corners) =>
        [.. Enumerable.Range(0, corners).Select(k => middle + Direction(k * 360L / corners).WithLength(radius))];

    /// <summary>Where a line crosses another, with the direction of the first one there.</summary>
    public static IEnumerable<(Spot Place, Spot Way)> Crossings(Spot[] line, Spot[] other)
    {
        for (int i = 0; i + 1 < line.Length; i++)
        {
            for (int k = 0; k + 1 < other.Length; k++)
            {
                (Spot a, Spot way, Spot c, Spot d) = (line[i], line[i + 1] - line[i], other[k], other[k + 1]);
                long from = Cross(way, c - a);
                long to = Cross(way, d - a);
                long start = Cross(d - c, a - c);
                long end = Cross(d - c, line[i + 1] - c);
                if (from >= 0 != to >= 0 && start >= 0 != end >= 0)
                {
                    long part = Math.Abs(start) * 1024 / Math.Max(1, Math.Abs(start) + Math.Abs(end));
                    yield return (a + new Spot((int)(way.X * part / 1024), (int)(way.Y * part / 1024)), way);
                }
            }
        }
    }

    /// <summary>Whether a spot lies in a shape whose corners go clockwise, or on its edge.</summary>
    public static bool IsWithin(Spot[] shape, Spot spot) =>
        Enumerable.Range(0, shape.Length).All(i => Cross(shape[(i + 1) % shape.Length] - shape[i], spot - shape[i]) >= 0);

    public static bool Contains(IReadOnlyList<Corner> shape, Spot spot)
    {
        for (int i = 0; i < shape.Count; i++)
        {
            Spot a = shape[i].At;
            if (Cross(shape[(i + 1) % shape.Count].At - a, spot - a) < 0)
            {
                return false;
            }
        }
        return true;
    }

    /// <summary>A smooth line along some points, by cutting off its corners.</summary>
    public static Spot[] Smooth(Spot[] line, int times)
    {
        for (; times > 0; times--)
        {
            var next = new List<Spot> { line[0] };
            for (int i = 0; i + 1 < line.Length; i++)
            {
                Spot way = line[i + 1] - line[i];
                next.Add(line[i] + new Spot(way.X / 4, way.Y / 4));
                next.Add(line[i] + new Spot(way.X * 3 / 4, way.Y * 3 / 4));
            }
            next.Add(line[^1]);
            line = [.. next];
        }
        return line;
    }

    /// <summary>How far a spot is from a line, and on which side: 1 on its right, -1 on its left.</summary>
    public static (int Distance, int Side) FromLine(Spot[] line, Spot spot)
    {
        long nearest = long.MaxValue;
        int side = 1;
        long height = 0;
        for (int i = 0; i + 1 < line.Length; i++)
        {
            Spot way = line[i + 1] - line[i];
            if (way.SquaredLength == 0)
            {
                continue;
            }
            long part = Math.Clamp(Dot(spot - line[i], way) * 1024 / way.SquaredLength, 0, 1024);
            Spot foot = line[i] + new Spot((int)(way.X * part / 1024), (int)(way.Y * part / 1024));
            long distance = (spot - foot).SquaredLength;
            // Off a bend both pieces are as near. The one that the spot is further away from sideways knows the side.
            long across = Cross(way, spot - line[i]) / way.Length;
            if (distance < nearest || (distance == nearest && Math.Abs(across) > height))
            {
                nearest = distance;
                height = Math.Abs(across);
                side = across >= 0 ? 1 : -1;
            }
        }
        return (Root(nearest), side);
    }
}
