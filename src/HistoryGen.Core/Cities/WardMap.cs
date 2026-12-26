using HistoryGen.Core.Random;

namespace HistoryGen.Core.Cities;

/// <summary>
/// The ground of a city, cut into wards. Everything runs along the sides of the wards: streets, walls,
/// the river and the shore. So they meet at corners, and nothing ever stands on anything else.
/// </summary>
internal sealed class WardMap
{
    /// <summary>From the middle of one ward to the next, where the city ends.</summary>
    public const int Pitch = 1400;

    /// <summary>Corners nearer to each other than this become one.</summary>
    private const int SnapDistance = 60;

    private readonly Dictionary<(int From, int To), int> _wardOfSide = [];

    public WardMap(CityLand land, int radius, int half, Pcg32 dice)
    {
        Radius = radius;
        Half = half;
        int edge = half + Pitch * 2;
        Spot[]? shore = land.Shore is { } sea ? ShoreLine(sea, land.WaterSides, dice) : null;
        Spot[]? river = land.GoesTo is { } to ? RiverLine(land.ComesFrom!.Value, to, shore, dice) : null;
        var seeds = new List<(Spot At, bool IsWater, int Bank)>();
        if (shore is not null)
        {
            AddPairs(shore, edge, seeds, side => (side < 0, 0), []);
        }
        if (river is not null)
        {
            (Spot, bool, int)[] coast = [.. seeds];
            AddPairs(river, edge, seeds, side => (false, side), coast);
        }
        AddRest(shore, river, edge, seeds, dice);
        // All land is on one side or the other, so the river has no gap where the pairs leave one, as at the mouth.
        for (int i = 0; river is not null && i < seeds.Count; i++)
        {
            if (seeds[i] is { IsWater: false, Bank: 0 })
            {
                seeds[i] = seeds[i] with { Bank = Geometry.FromLine(river, seeds[i].At).Side };
            }
        }
        Seeds = [.. seeds.Select(s => s.At)];
        IsWater = [.. seeds.Select(s => s.IsWater)];
        Banks = [.. seeds.Select(s => s.Bank)];
        Corners = [];
        Wards = CutWards(edge);
        IndexSides();
    }

    public int Radius { get; }

    public int Half { get; }

    public Spot[] Seeds { get; }

    public bool[] IsWater { get; }

    /// <summary>For each ward on which side of the river it lies: 1 or -1, and 0 for water or if there is no river.</summary>
    public int[] Banks { get; }

    /// <summary>The places of all corners. A corner that moves takes its wards with it.</summary>
    public List<Spot> Corners { get; }

    /// <summary>For each ward the numbers of its corners.</summary>
    public int[][] Wards { get; }

    public int Count => Wards.Length;

    public IEnumerable<(int From, int To)> SidesOf(int ward)
    {
        int[] corners = Wards[ward];
        for (int i = 0; i < corners.Length; i++)
        {
            yield return (corners[i], corners[(i + 1) % corners.Length]);
        }
    }

    /// <summary>The ward that has a side, seen from its own ground.</summary>
    public int WardOf((int From, int To) side) => _wardOfSide.GetValueOrDefault(side, -1);

    /// <summary>The ward on the other side, or -1 at the edge of the plan.</summary>
    public int Across((int From, int To) side) => WardOf((side.To, side.From));

    /// <summary>
    /// Whether a side can be drawn together into one corner. That is how a road gets through a wall or over
    /// the river, as mostly just three sides meet in a corner, and two of them are the wall.
    /// </summary>
    public bool CanClose((int From, int To) side) =>
        new[] { WardOf(side), Across(side) }.All(w => w >= 0 && Wards[w].Length > 3);

    /// <summary>Makes one corner of the two ends of a side, the first of them.</summary>
    public void Close((int From, int To) side)
    {
        (Spot a, Spot b) = (Corners[side.From], Corners[side.To]);
        Corners[side.From] = new Spot((a.X + b.X) / 2, (a.Y + b.Y) / 2);
        for (int ward = 0; ward < Wards.Length; ward++)
        {
            if (Wards[ward].Contains(side.To))
            {
                Wards[ward] = [.. Wards[ward].Select(c => c == side.To ? side.From : c).Distinct()];
            }
        }
        IndexSides();
    }

    public IEnumerable<int> NeighboursOf(int ward) => SidesOf(ward).Select(Across).Where(n => n >= 0).Distinct();

    public bool IsRiver((int From, int To) side, int ward) => Across(side) is >= 0 and var other && Banks[ward] * Banks[other] < 0;

    public bool IsShore((int From, int To) side, int ward) => Across(side) is >= 0 and var other && IsWater[ward] != IsWater[other];

    public Corner[] ShapeOf(int ward) => [.. Wards[ward].Select((c, i) => new Corner(Corners[c], i))];

    /// <summary>The sides that a condition holds for, each once.</summary>
    public (int From, int To)[] Sides(Func<(int From, int To), int, bool> isMeant)
    {
        var found = new List<(int, int)>();
        for (int ward = 0; ward < Count; ward++)
        {
            foreach ((int From, int To) side in SidesOf(ward))
            {
                if ((side.From < side.To || Across(side) < 0) && isMeant(side, ward))
                {
                    found.Add(side);
                }
            }
        }
        return [.. found];
    }

    private void IndexSides()
    {
        _wardOfSide.Clear();
        for (int ward = 0; ward < Wards.Length; ward++)
        {
            foreach ((int from, int to) in SidesOf(ward))
            {
                _wardOfSide.TryAdd((from, to), ward);
            }
        }
    }

    /// <summary>Makes a line of sides less crooked. Its ends, and corners where it forks, stay.</summary>
    public void Straighten(IReadOnlyCollection<(int From, int To)> sides, HashSet<int> fixedCorners)
    {
        var near = new Dictionary<int, List<int>>();
        foreach ((int from, int to) in sides)
        {
            (near.TryGetValue(from, out List<int>? a) ? a : near[from] = []).Add(to);
            (near.TryGetValue(to, out List<int>? b) ? b : near[to] = []).Add(from);
        }
        (int Corner, Spot At)[] moved =
        [
            .. near.Where(n => n.Value.Count == 2 && !fixedCorners.Contains(n.Key)).Select(n =>
            {
                Spot here = Corners[n.Key];
                Spot sum = here + here + Corners[n.Value[0]] + Corners[n.Value[1]];
                return (n.Key, new Spot(sum.X / 4, sum.Y / 4));
            }),
        ];
        foreach ((int corner, Spot at) in moved)
        {
            Corners[corner] = at;
        }
    }

    /// <summary>Wards are smaller in the old middle of the city, and larger in the fields. In percent.</summary>
    private int SizeAt(int distance) => distance < Radius ? 70 + 30 * distance / Radius : 100 + Math.Min(40, 40 * (distance - Radius) / Radius);

    /// <summary>The shore as a line, with the land on its right.</summary>
    private Spot[] ShoreLine(Spot sea, int waterSides, Pcg32 dice)
    {
        Spot way = sea.WithLength(1000);
        // The land is on the right of who walks this way.
        Spot along = way.Turn();
        var points = new List<Spot>();
        for (int k = -4; k <= 4; k++)
        {
            // With water on most sides the shore bends around the city.
            int bend = Math.Max(0, waterSides - 3) * k * k * 3;
            long distance = (long)Radius * (82 + dice.Range(-9, 9) - bend) / 100;
            long step = (long)Half * k * 45 / 100;
            points.Add(new Spot((int)((way.X * distance - along.X * step) / 1000), (int)((way.Y * distance - along.Y * step) / 1000)));
        }
        Spot[] line = Geometry.Smooth([.. points], 3);
        return Geometry.FromLine(line, new Spot(0, 0)).Side > 0 ? line : [.. line.Reverse()];
    }

    /// <summary>The river from where it comes, past the middle of the city, to where it goes or to the shore.</summary>
    private Spot[] RiverLine(Spot from, Spot to, Spot[]? shore, Pcg32 dice)
    {
        Spot flow = (to - from).WithLength(1000);
        Spot aside = dice.ChancePermille(500) ? flow.Turn() : new Spot(0, 0) - flow.Turn();
        Spot At(Spot way, int distance, int off) =>
            new((int)(((long)way.X * distance + (long)aside.X * off) / 1000), (int)(((long)way.Y * distance + (long)aside.Y * off) / 1000));
        int past = Radius * dice.Range(28, 40) / 100;
        Spot[] line = Geometry.Smooth(
        [
            At(from, Half * 2, 0),
            At(from, Half * 9 / 10, dice.Range(-Radius / 4, Radius / 3)),
            At(from, Radius * 6 / 10, past + dice.Range(-Radius / 8, Radius / 5)),
            At(flow, 0, past),
            At(to, Radius * 6 / 10, past + dice.Range(-Radius / 5, Radius / 8)),
            At(to, Half * 9 / 10, dice.Range(-Radius / 4, Radius / 3)),
            At(to, Half * 2, 0),
        ], 4);
        int end = shore is null ? -1 : Array.FindIndex(line, p => Geometry.FromLine(shore, p) is { Side: < 0 } && p.Length < Half * 2);
        return end < 2 ? line : line[..(end + 1)];
    }

    /// <summary>A ward on each side of a line at the same distance, so that the side between them runs along it.</summary>
    private void AddPairs(Spot[] line, int edge, List<(Spot At, bool IsWater, int Bank)> seeds, Func<int, (bool, int)> kindOf, (Spot At, bool, int)[] others)
    {
        long walked = 0;
        long next = 0;
        for (int i = 0; i + 1 < line.Length; i++)
        {
            Spot way = line[i + 1] - line[i];
            int length = way.Length;
            while (length > 0 && next <= walked + length)
            {
                Spot at = line[i] + way.WithLength((int)(next - walked));
                int size = Pitch * SizeAt(at.Length) / 100;
                next += size * 9 / 10;
                if (Math.Abs(at.X) > edge || Math.Abs(at.Y) > edge)
                {
                    continue;
                }
                Spot off = way.Turn().WithLength(size * 45 / 100);
                Spot[] pair = [at + off, at - off];
                if (pair.Any(p => others.Any(o => (o.At - p).Length < size * 7 / 10)))
                {
                    continue;
                }
                for (int k = 0; k < 2; k++)
                {
                    (bool isWater, int bank) = kindOf(k == 0 ? 1 : -1);
                    seeds.Add((pair[k], isWater, bank));
                }
            }
            walked += length;
        }
    }

    /// <summary>All other wards, a bit irregular.</summary>
    private void AddRest(Spot[]? shore, Spot[]? river, int edge, List<(Spot At, bool IsWater, int Bank)> seeds, Pcg32 dice)
    {
        int reach = edge / Pitch + 2;
        for (int row = -reach; row <= reach; row++)
        {
            for (int column = -reach; column <= reach; column++)
            {
                var plain = new Spot(column * Pitch + (row % 2 == 0 ? 0 : Pitch / 2), row * Pitch * 866 / 1000);
                int size = SizeAt(plain.Length);
                int shake = Pitch * size / 100 * 24 / 100;
                Spot at = new Spot((int)((long)plain.X * size / 100), (int)((long)plain.Y * size / 100)) + new Spot(dice.Range(-shake, shake), dice.Range(-shake, shake));
                if (Math.Abs(at.X) > edge || Math.Abs(at.Y) > edge)
                {
                    continue;
                }
                int room = Pitch * size / 100 * 90 / 100;
                bool isWater = false;
                if (shore is not null)
                {
                    (int distance, int side) = Geometry.FromLine(shore, at);
                    if (distance < room)
                    {
                        continue;
                    }
                    isWater = side < 0;
                }
                if (river is null || isWater || Geometry.FromLine(river, at).Distance >= room)
                {
                    seeds.Add((at, isWater, 0));
                }
            }
        }
    }

    /// <summary>To each ward belongs the ground that is nearer to its seed than to any other.</summary>
    private int[][] CutWards(int edge)
    {
        var shapes = new Spot[Seeds.Length][];
        for (int ward = 0; ward < Seeds.Length; ward++)
        {
            Spot seed = Seeds[ward];
            Corner[] shape = Geometry.Square(edge + Pitch, -1);
            foreach (int other in Enumerable.Range(0, Seeds.Length).Where(o => o != ward).OrderBy(o => (Seeds[o] - seed).SquaredLength).ThenBy(o => o).Take(40))
            {
                Spot rival = Seeds[other];
                shape = Geometry.Cut(shape, p => (p - rival).SquaredLength - (p - seed).SquaredLength, other);
            }
            shapes[ward] = [.. shape.Select(c => c.At)];
        }
        return NumberCorners(shapes);
    }

    /// <summary>
    /// Gives the corners their numbers. Those near each other get the same, also when only others in between join
    /// them. Otherwise two wards could have different corners at the ends of the side between them.
    /// </summary>
    private int[][] NumberCorners(Spot[][] shapes)
    {
        Spot[] all = [.. shapes.SelectMany(s => s)];
        int[] numbers = new int[all.Length];
        Array.Fill(numbers, -1);
        for (int first = 0; first < all.Length; first++)
        {
            if (numbers[first] >= 0)
            {
                continue;
            }
            var open = new Queue<int>([first]);
            numbers[first] = Corners.Count;
            while (open.TryDequeue(out int here))
            {
                for (int near = first + 1; near < all.Length; near++)
                {
                    if (numbers[near] < 0 && (all[near] - all[here]).SquaredLength < SnapDistance * SnapDistance)
                    {
                        numbers[near] = Corners.Count;
                        open.Enqueue(near);
                    }
                }
            }
            Corners.Add(all[first]);
        }
        int next = 0;
        return [.. shapes.Select(s => s.Select(_ => numbers[next++]).Distinct().ToArray())];
    }
}
