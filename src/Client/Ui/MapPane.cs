using Client.Maps;
using FontStashSharp;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Microsoft.Xna.Framework.Input.Touch;
using Myra.Graphics2D;
using Myra.Graphics2D.UI;

namespace Client.Ui;

/// <summary>
/// The map of a world. Drag to move it, use the wheel, two fingers or the keys + and - to zoom,
/// and click or tap a cell to pick it.
/// </summary>
public sealed class MapPane : Widget
{
    /// <summary>How far the pointer may slip, in pixels, for a press to count as a click.</summary>
    private const int Slip = 6;

    /// <summary>Milliseconds from one beat of a ring to the next.</summary>
    private const int BeatTime = 1200;

    private const float KeySpeed = 700f;
    private const float WheelStep = 1.25f;

    /// <summary>Pixels for each cell from which on every town has its name.</summary>
    private const float NamesFrom = 13f;

    /// <summary>A name is written in the colour of paper this far to every side, and then in ink over it.</summary>
    private static readonly Vector2[] Halo =
        [new(-1.5f, 0f), new(1.5f, 0f), new(0f, -1.5f), new(0f, 1.5f), new(-1.1f, -1.1f), new(1.1f, -1.1f), new(-1.1f, 1.1f), new(1.1f, 1.1f)];

    private readonly GraphicsDevice _device;
    private readonly SpriteFontBase _font = Theme.Font(15);
    private readonly Dictionary<int, string> _names = [];
    private MapData? _map;
    private readonly MapCamera _shown = new(); // what the picture shows. The camera itself may move before the next one
    private MapSheet? _sheet;
    private Point? _pressedAt;
    private Point _lastTouch;
    private bool _isDragging;
    private (Vector2 Middle, float Distance)? _pinch;

    public MapPane(GraphicsDevice device)
    {
        _device = device;
        ClipToBounds = true;
        HorizontalAlignment = HorizontalAlignment.Stretch;
        VerticalAlignment = VerticalAlignment.Stretch;
    }

    /// <summary>The pointer came to another cell.</summary>
    public event Action<Point>? CellPointed;

    /// <summary>A cell was clicked or tapped.</summary>
    public event Action<Point>? CellPicked;

    public MapCamera Camera { get; } = new();

    /// <summary>How names of sites are written. Set it again when the language changes.</summary>
    public Func<int, string> NameOf
    {
        get;
        set
        {
            field = value;
            _names.Clear();
        }
    } = _ => "";

    /// <summary>Cells to draw the eye to, each with a ring that beats.</summary>
    public IReadOnlyList<Point> Highlights { get; set; } = [];

    /// <summary>The cell last pointed at.</summary>
    public Point? PointedCell { get; private set; }

    protected override bool AcceptsMouseWheel => true;

    public void Show(MapData map, MapView view)
    {
        _map = map;
        _names.Clear();
        PointedCell = null;
        Highlights = [];
        _sheet?.Dispose();
        _sheet = new MapSheet(_device, map);
        SetView(view);
        Camera.Resize(ActualBounds.Size);
        Camera.Show(map.Size);
    }

    public void SetView(MapView view) => _sheet?.Paint(view);

    /// <summary>Draws the eye to one cell, and brings it into sight. Null for none.</summary>
    public void PointOut(Point? cell)
    {
        Highlights = cell is { } place ? [place] : [];
        if (cell is { } spot && !Camera.IsInView(Camera.ToView(spot.ToVector2())))
        {
            Camera.LookAt(spot.ToVector2());
        }
    }

    /// <summary>Moves and zooms by the keys that are down.</summary>
    public void UpdateKeys(KeyboardState keys, float seconds)
    {
        float Axis(Keys less, Keys more) => (keys.IsKeyDown(less) ? 1f : 0f) - (keys.IsKeyDown(more) ? 1f : 0f);
        var move = new Vector2(Axis(Keys.Left, Keys.Right) + Axis(Keys.A, Keys.D), Axis(Keys.Up, Keys.Down) + Axis(Keys.W, Keys.S));
        if (move != Vector2.Zero)
        {
            Camera.Drag(move * KeySpeed * seconds);
        }
        float zoom = Math.Clamp(Axis(Keys.OemPlus, Keys.OemMinus) + Axis(Keys.Add, Keys.Subtract), -1f, 1f);
        if (zoom != 0f)
        {
            Camera.ZoomAt(ActualBounds.Size.ToVector2() / 2f, MathF.Pow(4f, zoom * seconds));
        }
    }

    /// <summary>Moves and zooms by two fingers. One finger works as the mouse does.</summary>
    public void UpdateFingers(TouchCollection touches)
    {
        Vector2[] fingers = [.. touches
            .Where(t => t.State is TouchLocationState.Pressed or TouchLocationState.Moved)
            .Select(t => ToLocal(t.Position) - Inset.ToVector2())];
        if (fingers.Length != 2 || (_pinch is null && !fingers.All(Camera.IsInView)))
        {
            _pinch = null;
            return;
        }
        (Vector2 Middle, float Distance) now = ((fingers[0] + fingers[1]) / 2f, Math.Max(1f, Vector2.Distance(fingers[0], fingers[1])));
        if (_pinch is { } last)
        {
            Camera.Drag(now.Middle - last.Middle);
            Camera.ZoomAt(now.Middle, now.Distance / last.Distance);
        }
        _pinch = now;
        _pressedAt = null; // the first finger no longer drags or picks
    }

    /// <summary>Draws the map into a picture, which the pane shows. Call it before anything is drawn on the screen.</summary>
    public void DrawAside()
    {
        Rectangle area = ActualBounds;
        if (_sheet is null || Desktop is not { } desktop || area.Width < 1 || area.Height < 1)
        {
            return;
        }
        Camera.Resize(area.Size);
        _shown.Follow(Camera);
        _sheet.Draw(_shown, new Point((int)MathF.Round(area.Width * desktop.Scale.X), (int)MathF.Round(area.Height * desktop.Scale.Y)), desktop.Scale.X);
    }

    public override void InternalRender(RenderContext context)
    {
        if (_map is null || _sheet is null)
        {
            return;
        }
        Rectangle area = ActualBounds;
        Vector2 origin = area.Location.ToVector2();
        if (_sheet.Picture is { } picture)
        {
            context.Draw(picture, origin, null, Color.White, 0f, new Vector2(area.Width / (float)picture.Width, area.Height / (float)picture.Height), 0f, TextureFiltering.Linear);
        }

        // Names come last, so no marker covers them. The seats of realms go first, as names that would touch another are left out.
        var taken = new List<Rectangle>();
        foreach (MapMarker marker in _map.Markers.Where(m => m.Kind == MarkerKind.Seat || (m.Kind == MarkerKind.Town && _shown.Zoom >= NamesFrom))
            .OrderBy(m => m.Kind != MarkerKind.Seat).ThenByDescending(m => m.Rank))
        {
            DrawName(context, marker, area, taken);
        }
        foreach (Point cell in Highlights)
        {
            DrawRing(context, _shown.ToView(new Vector2(cell.X + 0.5f, cell.Y + 0.5f)) + origin);
        }
    }

    private void DrawRing(RenderContext context, Vector2 place)
    {
        float beat = Environment.TickCount64 % BeatTime / (float)BeatTime;
        float radius = 10f + 8f * beat;
        context.DrawCircle(place, radius, 24, Theme.Night, 5f);
        context.DrawCircle(place, radius, 24, Theme.Gold, 2f);
    }

    public override void OnMouseWheel(float delta)
    {
        base.OnMouseWheel(delta);
        if (LocalMousePosition is { } mouse)
        {
            Camera.ZoomAt((mouse - Inset).ToVector2(), delta > 0 ? WheelStep : 1f / WheelStep);
        }
    }

    public override void OnMouseMoved()
    {
        base.OnMouseMoved();
        PointAt(LocalMousePosition);
    }

    public override void OnTouchDown()
    {
        base.OnTouchDown();
        Desktop.FocusedKeyboardWidget = null; // the keys move the map again, after writing in a text box
        if (LocalTouchPosition is { } touch)
        {
            _pressedAt = _lastTouch = touch;
            _isDragging = false;
            PointAt(touch); // a finger comes down without having moved there
        }
    }

    public override void OnTouchMoved()
    {
        base.OnTouchMoved();
        if (_pressedAt is not { } start || LocalTouchPosition is not { } touch)
        {
            return;
        }
        _isDragging |= Math.Abs(touch.X - start.X) > Slip || Math.Abs(touch.Y - start.Y) > Slip;
        if (_isDragging)
        {
            Camera.Drag((touch - _lastTouch).ToVector2());
            _lastTouch = touch;
        }
    }

    public override void OnTouchUp()
    {
        base.OnTouchUp();
        if (_pressedAt is { } place && !_isDragging && CellAt(place) is { } cell)
        {
            CellPicked?.Invoke(cell);
        }
        _pressedAt = null;
    }

    /// <summary>From the corner of the widget to that of the map in it.</summary>
    private Point Inset => ActualBounds.Location;

    private void PointAt(Point? place)
    {
        if (place is { } spot && CellAt(spot) is { } cell && cell != PointedCell)
        {
            PointedCell = cell;
            CellPointed?.Invoke(cell);
        }
    }

    private Point? CellAt(Point place)
    {
        Vector2 cell = Camera.ToCell((place - Inset).ToVector2());
        var found = new Point((int)MathF.Floor(cell.X), (int)MathF.Floor(cell.Y));
        return _map?.Contains(found.X, found.Y) == true ? found : null;
    }

    private void DrawName(RenderContext context, MapMarker marker, Rectangle area, List<Rectangle> taken)
    {
        if (!_names.TryGetValue(marker.SiteId, out string? name))
        {
            _names[marker.SiteId] = name = NameOf(marker.SiteId);
        }
        Vector2 place = _shown.ToView(new Vector2(marker.X + 0.5f, marker.Y + 0.5f)) + area.Location.ToVector2();
        Vector2 size = _font.MeasureString(name);
        var box = new Rectangle((int)(place.X - size.X / 2f) - 4, (int)(place.Y + 8f + _shown.Zoom / 3f), (int)size.X + 8, (int)size.Y + 2);
        if (!area.Intersects(box) || taken.Any(box.Intersects))
        {
            return;
        }
        taken.Add(box);
        var start = new Vector2(box.X + 4, box.Y + 1);
        foreach (Vector2 off in Halo)
        {
            context.DrawString(_font, name, start + off, MapPainter.Paper, 0f);
        }
        context.DrawString(_font, name, start, MapSigns.Ink, 0f);
    }
}
