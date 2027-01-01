using HistoryGen.Core.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Client.Maps;

/// <summary>
/// The drawing of a map. The areas are made once. Lines and signs keep about the same size on the screen, so they are
/// made anew for each step of the zoom, and only for the parts in sight.
/// </summary>
public sealed class MapSheet : IDisposable
{
    /// <summary>Steps of the zoom until everything is twice as large.</summary>
    private const float StepsToDouble = 2f;

    /// <summary>About how wide a part is on the screen, and the room for each mountain or tree.</summary>
    private const float PartWidth = 400f;
    private const float SignWidth = 11f;

    private static readonly Color Green = new(0x7d, 0x9a, 0x6c);

    private readonly MapLook _look = MapLook.Now;
    private readonly Canvas _canvas;
    private readonly MapData _map;
    private readonly MapPainter _painter;
    private readonly Dictionary<Point, Part> _parts = [];
    private readonly MapPen _pen = new();
    private MapView _view;
    private MapOutlines? _outlines;
    private VertexBuffer? _areas;
    private readonly (Vector2 Place, float Size)[] _seaMarks;
    private int _step = int.MinValue;
    private (Vector2 Center, float Zoom, Point Size)? _drawn;
    private (IReadOnlyList<MapMarker> Of, float Zoom, HashSet<MapMarker> Markers)? _shown;

    /// <summary>How large the badge of a stop is, in pixels of the camera.</summary>
    public const float BadgeSize = 11f;

    public MapSheet(GraphicsDevice device, MapData map)
    {
        _canvas = new Canvas(device);
        _map = map;
        _painter = new MapPainter(map, _look);
        _seaMarks = _look.IsDetailed ? FindOpenSea() : [];
    }

    private bool HasSigns => _view is MapView.Realms or MapView.Biome;

    private bool HasRivers => _view is MapView.Realms or MapView.Biome or MapView.Rivers or MapView.Elevation;

    /// <summary>Paints the whole map anew, as another view or after its realms changed.</summary>
    public void Paint(MapView view)
    {
        _view = view;
        _drawn = null;
        _pen.Clear();
        _outlines = new MapOutlines(_painter.Paint(view), _map.Size, _pen);
        _areas?.Dispose();
        _areas = _canvas.Store(_pen);
        ForgetParts();
    }

    /// <summary>Follows the map to another year.</summary>
    /// <param name="hasNewBorders">Whether land has changed hands, and not only the sites.</param>
    public void Follow(bool hasNewBorders)
    {
        if (hasNewBorders && _view == MapView.Realms)
        {
            Paint(_view);
        }
        _drawn = null;
    }

    /// <summary>Cells on a way, in order. A line joins them, and each has a badge for its number.</summary>
    public IReadOnlyList<Point> Stops
    {
        get;
        set
        {
            field = value;
            _drawn = null;
        }
    } = [];

    /// <summary>Whether a stop has a badge. One too near to an earlier one gets it only when the map is larger.</summary>
    public static bool HasBadge(IReadOnlyList<Point> stops, int stop, float zoom) =>
        !stops.Take(stop).Any(s => Vector2.Distance(s.ToVector2(), stops[stop].ToVector2()) * zoom < BadgeSize * 1.6f);

    /// <summary>The sites with a sign. Of two that are too near to each other, the lesser one waits until the map is larger.</summary>
    public IReadOnlyCollection<MapMarker> MarkersAt(float zoom)
    {
        if (_look.MarkerRoom <= 0f)
        {
            return _map.Markers;
        }
        if (_shown is not { } last || last.Of != _map.Markers || last.Zoom != zoom)
        {
            _shown = last = (_map.Markers, zoom, Spread(_map.Markers, _look.MarkerRoom / zoom));
        }
        return last.Markers;
    }

    /// <summary>The markers that are at least this many cells from every greater one. All seats of realms are among them.</summary>
    public static HashSet<MapMarker> Spread(IEnumerable<MapMarker> markers, float room)
    {
        var kept = new HashSet<MapMarker>();
        foreach (MapMarker marker in markers.OrderByDescending(m => m.Kind == MarkerKind.Seat).ThenByDescending(m => m.Kind == MarkerKind.Town).ThenByDescending(m => m.Rank).ThenBy(m => m.SiteId))
        {
            if (marker.Kind == MarkerKind.Seat || !kept.Any(k => Vector2.Distance(new(k.X, k.Y), new(marker.X, marker.Y)) < room))
            {
                kept.Add(marker);
            }
        }
        return kept;
    }

    /// <summary>What the camera sees. Null as long as nothing was drawn.</summary>
    public Texture2D? Picture => _canvas.Picture;

    /// <summary>Draws the picture anew if anything changed since the last time.</summary>
    /// <param name="size">The size of the picture in pixels of the screen.</param>
    /// <param name="scale">Pixels of the screen for each one of the camera.</param>
    public void Draw(MapCamera camera, Point size, float scale)
    {
        if (_areas is null || size.X < 1 || size.Y < 1 || (_drawn == (camera.Center, camera.Zoom, size)))
        {
            return;
        }
        _drawn = (camera.Center, camera.Zoom, size);
        _canvas.Begin(size, _painter.Beyond(_view));
        _canvas.Place(camera.ToView(Vector2.Zero) * scale, camera.Zoom * scale);
        _canvas.Draw(_areas, 0, _areas.VertexCount);

        Part[] parts = [.. PartsInSight(camera, size.ToVector2() / scale)];
        foreach (Part part in parts)
        {
            _canvas.Draw(part.Shapes, 0, part.Lines);
        }
        // All signs come after all lines, as they may reach into the next part.
        foreach (Part part in parts)
        {
            _canvas.Draw(part.Shapes, part.Lines, (part.Shapes?.VertexCount ?? 0) - part.Lines);
        }

        _pen.Clear();
        float markerSize = MathF.Round(Math.Clamp(0.45f + camera.Zoom / 16f, 0.6f, 2.2f), 2);
        // The largest come last, and lie over the others.
        foreach (MapMarker marker in MarkersAt(camera.Zoom).OrderBy(m => m.Kind == MarkerKind.Seat).ThenBy(m => m.Rank))
        {
            Vector2 place = camera.ToView(new Vector2(marker.X + 0.5f, marker.Y + 0.5f));
            if (camera.IsInView(place))
            {
                MapSigns.DrawMarker(_pen, marker, place, markerSize);
            }
        }
        if (HasSigns)
        {
            DrawSeaMarks(camera);
        }
        DrawStops(camera);
        _canvas.Place(Vector2.Zero, scale);
        _canvas.Draw(_pen);
        _canvas.End();
    }

    /// <summary>The two widest places of the sea: one for a compass and one for a serpent, each with its size in cells.</summary>
    private (Vector2 Place, float Size)[] FindOpenSea()
    {
        int size = _map.Size;
        int[] land = [.. Enumerable.Range(0, _map.Cells.Count).Where(IsLand).Where(i =>
            i % size == 0 || i % size == size - 1 || i < size || i >= _map.Cells.Count - size || !IsLand(i - 1) || !IsLand(i + 1) || !IsLand(i - size) || !IsLand(i + size))];
        var found = new List<(Vector2 Place, float Size)>();
        int step = Math.Max(1, size / 64);
        foreach (float least in (ReadOnlySpan<float>)[0.055f, 0.05f])
        {
            (Vector2 Place, float Size) best = default;
            for (int y = step; y < size; y += step)
            {
                for (int x = step; x < size; x += step)
                {
                    if (_map.WaterOf(y * size + x) != Water.Ocean)
                    {
                        continue;
                    }
                    var place = new Vector2(x, y);
                    float room = Math.Min(Math.Min(x, size - x), Math.Min(y, size - y));
                    foreach ((Vector2 other, float taken) in found)
                    {
                        room = Math.Min(room, Vector2.Distance(other, place) - taken - size * 0.25f);
                    }
                    for (int i = 0; i < land.Length && room > best.Size; i++)
                    {
                        room = Math.Min(room, Vector2.Distance(place, new Vector2(land[i] % size, land[i] / size)));
                    }
                    if (room > best.Size)
                    {
                        best = (place, room);
                    }
                }
            }
            if (best.Size < size * least)
            {
                break;
            }
            found.Add((best.Place, Math.Min(best.Size * 0.65f, size * 0.065f)));
        }
        return [.. found];
    }

    private void DrawSeaMarks(MapCamera camera)
    {
        for (int i = 0; i < _seaMarks.Length; i++)
        {
            (Vector2 place, float size) = _seaMarks[i];
            Vector2 at = camera.ToView(place);
            if (i == 0)
            {
                MapSigns.DrawCompass(_pen, at, size * camera.Zoom, _look);
            }
            else
            {
                MapSigns.DrawSerpent(_pen, at, size * camera.Zoom, _look.Ink, Green);
            }
        }
    }

    private void DrawStops(MapCamera camera)
    {
        Vector2[] places = [.. Stops.Select(s => camera.ToView(s.ToVector2() + new Vector2(0.5f)))];
        _pen.Lines(places, 5f, _look.Paper);
        _pen.Lines(places, 2.5f, _look.Border);
        for (int i = places.Length - 1; i >= 0; i--)
        {
            if (HasBadge(Stops, i, camera.Zoom))
            {
                _pen.Disc(places[i], BadgeSize, _look.Border, 24);
                _pen.Disc(places[i], BadgeSize - 1.5f, _look.Paper, 24);
            }
        }
    }

    public void Dispose()
    {
        ForgetParts();
        _areas?.Dispose();
        _canvas.Dispose();
    }

    private void ForgetParts()
    {
        foreach (Part part in _parts.Values)
        {
            part.Shapes?.Dispose();
        }
        _parts.Clear();
    }

    /// <summary>The parts of the map in sight, from top to bottom.</summary>
    private List<Part> PartsInSight(MapCamera camera, Vector2 view)
    {
        int step = (int)MathF.Round(MathF.Log2(camera.Zoom) * StepsToDouble);
        if (step != _step)
        {
            _step = step;
            ForgetParts();
        }
        float zoom = MathF.Pow(2f, step / StepsToDouble);
        int width = 1 << Math.Clamp((int)MathF.Ceiling(MathF.Log2(PartWidth / zoom)), 3, 10);
        Vector2 from = camera.ToCell(Vector2.Zero) / width;
        Vector2 to = camera.ToCell(view) / width;
        int last = _map.Size / width;
        var parts = new List<Part>();
        for (int y = Math.Max(0, (int)from.Y); y <= Math.Min(last, (int)to.Y); y++)
        {
            for (int x = Math.Max(0, (int)from.X); x <= Math.Min(last, (int)to.X); x++)
            {
                var place = new Point(x, y);
                if (!_parts.TryGetValue(place, out Part? part))
                {
                    _parts[place] = part = MakePart(new Rectangle(x * width, y * width, width, width), zoom);
                }
                parts.Add(part);
            }
        }
        return parts;
    }

    private Part MakePart(Rectangle cells, float zoom)
    {
        _pen.Clear();
        float line = 1f / zoom;
        // One further than the map on two sides, where the last curves are.
        Rectangle squares = cells with { Width = cells.Width + (cells.Right >= _map.Size ? 2 : 0), Height = cells.Height + (cells.Bottom >= _map.Size ? 2 : 0) };
        int[] curves = [.. _outlines!.CurvesIn(squares)];
        if (_view == MapView.Realms)
        {
            DrawCurves(curves, IsBorder, line * Math.Clamp(1.1f + zoom / 14f, 1.2f, 3f), _look.Border, isDashed: _look.IsDetailed);
        }
        if (_look.IsDetailed)
        {
            DrawCurves(curves, IsSeaLine, line * 0.8f, Color.Lerp(_look.Around, _look.Ink, 0.5f));
        }
        if (HasRivers)
        {
            DrawRivers(cells, zoom);
        }
        DrawCurves(curves, IsCoast, line * Math.Clamp(0.9f + zoom / 14f, 1.1f, 2.8f), _look.Coast);
        int lines = _pen.Count;
        if (HasSigns)
        {
            DrawLandSigns(cells, zoom);
        }
        return new Part(_canvas.Store(_pen), lines);
    }

    private bool IsLand(int cell) => _map.WaterOf(cell) == Water.Land;

    private bool IsCoast(int one, int other) => IsLand(one) != IsLand(other);

    private bool IsSeaLine(int one, int other) => !IsLand(one) && !IsLand(other) && _painter.RingOf(one) != _painter.RingOf(other);

    private bool IsBorder(int one, int other) => IsLand(one) && IsLand(other) && _map.OwnerOf(one) != _map.OwnerOf(other);

    private void DrawCurves(int[] curves, Func<int, int, bool> isDrawn, float width, Color color, bool isDashed = false)
    {
        foreach (int curve in curves)
        {
            (int one, int other) = _outlines!.CellsBeside(curve);
            if (isDrawn(one, other))
            {
                Vector2[] points = _outlines.PointsOf(curve);
                _pen.Lines(isDashed ? points.AsSpan(1, points.Length - 2) : points, width, color);
            }
        }
    }

    /// <summary>Each river bends through the middle of its cells. The smallest are left out where the map is small.</summary>
    private void DrawRivers(Rectangle cells, float zoom)
    {
        float least = Math.Clamp(0.45f - zoom * 0.06f, 0f, 0.45f);
        Span<Vector2> bend = stackalloc Vector2[5];
        for (int y = cells.Top; y < Math.Min(cells.Bottom, _map.Size); y++)
        {
            for (int x = cells.Left; x < Math.Min(cells.Right, _map.Size); x++)
            {
                if (SizeOfRiver(x, y) < least)
                {
                    continue;
                }
                Vector2 here = RiverPlace(x, y);
                Point? to = Downstream(x, y);
                Vector2 end = to is not { } next ? here : IsLand(next.Y * _map.Size + next.X) ? (here + RiverPlace(next.X, next.Y)) / 2f : RiverPlace(next.X, next.Y);
                bool hasSource = false;
                for (int direction = 0; direction < 8; direction++)
                {
                    Point from = Step(new Point(x, y), direction);
                    if (!_map.Contains(from.X, from.Y) || SizeOfRiver(from.X, from.Y) < least || Downstream(from.X, from.Y) != new Point(x, y))
                    {
                        continue;
                    }
                    hasSource = true;
                    Vector2 start = (here + RiverPlace(from.X, from.Y)) / 2f;
                    for (int i = 0; i < bend.Length; i++)
                    {
                        float t = i / (bend.Length - 1f);
                        bend[i] = Vector2.Lerp(Vector2.Lerp(start, here, t), Vector2.Lerp(here, end, t), t);
                    }
                    // As wide as the water that comes this way.
                    _pen.Lines(bend, WidthOf(SizeOfRiver(from.X, from.Y)), _look.River);
                }
                if (!hasSource)
                {
                    _pen.Line(here, end, WidthOf(SizeOfRiver(x, y)), _look.River);
                }
            }
        }

        float WidthOf(float size) => (0.7f + size * 1.8f + zoom * size * 0.14f) / zoom;
    }

    /// <summary>From 0 for a brook to 1 for the widest rivers, and less than 0 where there is none.</summary>
    private float SizeOfRiver(int x, int y)
    {
        int i = y * _map.Size + x;
        int flow = _map.Cells[i].RiverFlow;
        return flow > 0 && IsLand(i) ? MathF.Log(flow) / 11f : -1f;
    }

    private Point? Downstream(int x, int y)
    {
        byte direction = _map.Cells[y * _map.Size + x].FlowDirection;
        Point to = Step(new Point(x, y), direction);
        return direction != GridCell.NoFlow && _map.Contains(to.X, to.Y) ? to : null;
    }

    /// <summary>The next cell in a direction: 0 = N, clockwise to 7 = NW.</summary>
    private static Point Step(Point from, int direction) => new(
        from.X + (direction is 1 or 2 or 3 ? 1 : direction is 5 or 6 or 7 ? -1 : 0),
        from.Y + (direction is 7 or 0 or 1 ? -1 : direction is 3 or 4 or 5 ? 1 : 0));

    private static Vector2 RiverPlace(int x, int y)
    {
        long hash = IntNoise.Hash2(x, y, 1201);
        return new Vector2(x + 0.25f + (hash & 0xFF) / 510f, y + 0.25f + ((hash >> 8) & 0xFF) / 510f);
    }

    /// <summary>One sign for each square of a grid, whose squares are about as large as a sign.</summary>
    private void DrawLandSigns(Rectangle cells, float zoom)
    {
        float room = MathF.Pow(2f, MathF.Ceiling(MathF.Log2(SignWidth / zoom)));
        var taken = new HashSet<Point>();
        foreach ((int x, int y) in _map.Places)
        {
            // A sign stands on its square and rises into the one above.
            var at = new Point((int)((x + 0.5f) / room), (int)((y + 0.5f) / room));
            taken.Add(at);
            taken.Add(at + new Point(0, 1));
        }
        float size = Math.Max(room, SignWidth / zoom);
        for (int row = (int)(cells.Top / room); row * room < Math.Min(cells.Bottom, _map.Size); row++)
        {
            for (int column = (int)(cells.Left / room); column * room < Math.Min(cells.Right, _map.Size); column++)
            {
                int chance = (int)(IntNoise.Hash2(column, row, 90210) & 0xFFFFFF);
                var at = new Vector2(
                    (column + 0.1f + (row & 1) * 0.3f + (chance >> 8 & 0xF) / 30f) * room,
                    (row + 0.4f + (chance >> 12 & 0xF) / 28f) * room);
                int cell = Math.Min(_map.Size - 1, (int)at.Y) * _map.Size + Math.Min(_map.Size - 1, (int)at.X);
                if (IsLand(cell) && !taken.Contains(new Point(column, row)) && (room > 1f || _map.Cells[cell].RiverFlow == 0))
                {
                    MapSigns.DrawLand(_pen, _map.Land.Biomes[_map.Cells[cell].BiomeId].Key, _map.Cells[cell], at, size, 1f / zoom, chance);
                }
            }
        }
    }

    /// <param name="Lines">How many corners belong to lines. The rest belong to signs.</param>
    private sealed record Part(VertexBuffer? Shapes, int Lines);
}
