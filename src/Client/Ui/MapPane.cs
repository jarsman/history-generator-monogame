using Client.Maps;
using System.Globalization;
using FontStashSharp;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Myra.Graphics2D;

namespace Client.Ui;

/// <summary>The map of a world.</summary>
public sealed class MapPane : CameraPane
{
    /// <summary>Milliseconds from one beat of a ring to the next.</summary>
    private const int BeatTime = 1200;

    /// <summary>Pixels for each cell from which on every town has its name.</summary>
    private const float NamesFrom = 13f;

    /// <summary>The width of the frame, if the look has one.</summary>
    private const int FrameWidth = 10;

    private readonly GraphicsDevice _device;
    private readonly SpriteFontBase _font = Theme.Font(15);
    private readonly SpriteFontBase _digits = Theme.Font(14);
    private readonly SpriteFontBase _realmFont = Theme.TitleFont(18);
    private readonly Dictionary<int, string> _names = [];
    private readonly Dictionary<int, string> _realmNames = [];
    private MapView _view;
    private MapData? _map;
    private MapSheet? _sheet;
    private IReadOnlyList<Point> _stops = [];

    public MapPane(GraphicsDevice device) => _device = device;

    /// <summary>The pointer came to another cell.</summary>
    public event Action<Point>? CellPointed;

    /// <summary>A cell was clicked or tapped.</summary>
    public event Action<Point>? CellPicked;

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

    /// <summary>How names of realms are written. Set it again when the language changes.</summary>
    public Func<int, string> RealmNameOf
    {
        get;
        set
        {
            field = value;
            _realmNames.Clear();
        }
    } = _ => "";

    /// <summary>Cells to draw the eye to, each with a ring that beats.</summary>
    public IReadOnlyList<Point> Highlights { get; set; } = [];

    /// <summary>The cell last pointed at.</summary>
    public Point? PointedCell { get; private set; }

    protected override Texture2D? Picture => _sheet?.Picture;

    public void Show(MapData map, MapView view)
    {
        _map = map;
        _names.Clear();
        _realmNames.Clear();
        PointedCell = null;
        Highlights = [];
        _stops = [];
        _sheet?.Dispose();
        _sheet = new MapSheet(_device, map);
        SetView(view);
        Camera.Resize(ActualBounds.Size);
        Camera.Show(map.Size);
    }

    public override void Dispose()
    {
        _sheet?.Dispose();
        _sheet = null;
    }

    public void SetView(MapView view)
    {
        _view = view;
        _sheet?.Paint(view);
    }

    /// <summary>Shows the map anew after its data went to another year.</summary>
    public void Follow(bool hasNewBorders) => _sheet?.Follow(hasNewBorders);

    /// <summary>Draws the eye to one cell, and brings it into sight. Null for none.</summary>
    public void PointOut(Point? cell)
    {
        Highlights = cell is { } place ? [place] : [];
        if (cell is { } spot && !Camera.IsInView(Camera.ToView(spot.ToVector2())))
        {
            Camera.LookAt(spot.ToVector2());
        }
    }

    /// <summary>Joins places in their order, each with its number, and brings them all into sight. Empty for none.</summary>
    public void ShowRoute(IReadOnlyList<Point> stops)
    {
        _stops = stops;
        if (_sheet is not null)
        {
            _sheet.Stops = stops;
        }
        bool AreInView() => stops.All(s => Camera.IsInView(Camera.ToView(s.ToVector2())));
        if (AreInView())
        {
            return;
        }
        var middle = new Vector2((stops.Min(s => s.X) + stops.Max(s => s.X)) / 2f, (stops.Min(s => s.Y) + stops.Max(s => s.Y)) / 2f);
        Camera.LookAt(middle);
        while (!AreInView() && Camera.Zoom > Camera.FittingZoom)
        {
            Camera.ZoomAt(Camera.ToView(middle), 0.8f);
            Camera.LookAt(middle);
        }
    }

    /// <summary>The sites that can be seen and picked.</summary>
    public IReadOnlyCollection<MapMarker> MarkersShown => _sheet?.MarkersAt(Camera.Zoom) ?? [];

    /// <summary>The corner of the map on the screen.</summary>
    private Vector2 Origin => ActualBounds.Location.ToVector2();

    protected override void DrawAside(MapCamera camera, Point size, float scale) => _sheet?.Draw(camera, size, scale);

    protected override void DrawOver(RenderContext context, Rectangle area)
    {
        if (_map is null)
        {
            return;
        }
        Vector2 origin = area.Location.ToVector2();
        Rectangle whole = area;
        if (Theme.Look.HasFrames)
        {
            area.Inflate(-FrameWidth - 2, -FrameWidth - 2); // no name lies under the frame
        }
        // Names come last, so no marker covers them. The seats of realms go first, as names that would touch another are left out.
        var taken = new List<Rectangle>();
        for (int i = 0; i < _stops.Count; i++)
        {
            if (MapSheet.HasBadge(_stops, i, Shown.Zoom))
            {
                Vector2 at = Shown.ToView(_stops[i].ToVector2() + new Vector2(0.5f)) + origin;
                string number = (i + 1).ToString(CultureInfo.InvariantCulture);
                context.DrawString(_digits, number, at - _digits.MeasureString(number) / 2f - new Vector2(0f, 1f), MapLook.Now.Ink, 0f);
                const int Half = (int)MapSheet.BadgeSize + 1;
                taken.Add(new Rectangle((int)at.X - Half, (int)at.Y - Half, Half * 2, Half * 2));
            }
        }
        foreach (MapMarker marker in _map.Markers.Where(m => m.Kind == MarkerKind.Seat).OrderByDescending(m => m.Rank))
        {
            DrawName(context, marker, area, taken);
        }
        if (_view == MapView.Realms)
        {
            // The seats themselves stay in sight too.
            const int SeatHalf = 9;
            taken.AddRange(_map.Markers.Where(m => m.Kind == MarkerKind.Seat).Select(m => Shown.ToView(new Vector2(m.X + 0.5f, m.Y + 0.5f)) + origin)
                .Select(at => new Rectangle((int)at.X - SeatHalf, (int)at.Y - SeatHalf, SeatHalf * 2, SeatHalf * 2)));
            foreach (RealmMark realm in _map.Realms)
            {
                DrawRealm(context, realm, area, taken);
            }
        }
        foreach (MapMarker marker in _sheet!.MarkersAt(Shown.Zoom).Where(m => m.Kind == MarkerKind.Town && Shown.Zoom >= NamesFrom).OrderByDescending(m => m.Rank))
        {
            DrawName(context, marker, area, taken);
        }
        foreach (Point cell in Highlights)
        {
            DrawRing(context, Shown.ToView(new Vector2(cell.X + 0.5f, cell.Y + 0.5f)) + origin);
        }
        if (Theme.Look.HasFrames)
        {
            DrawFrame(context, whole);
        }
    }

    /// <summary>Gold between two lines of ink.</summary>
    private static void DrawFrame(RenderContext context, Rectangle area)
    {
        foreach ((int inset, int width, Color color) in ((int, int, Color)[])[(0, FrameWidth, MapLook.Now.Ink), (2, FrameWidth - 4, Theme.Look.Gold)])
        {
            Rectangle edge = area;
            edge.Inflate(-inset, -inset);
            context.FillRectangle(new Rectangle(edge.X, edge.Y, edge.Width, width), color);
            context.FillRectangle(new Rectangle(edge.X, edge.Bottom - width, edge.Width, width), color);
            context.FillRectangle(new Rectangle(edge.X, edge.Y, width, edge.Height), color);
            context.FillRectangle(new Rectangle(edge.Right - width, edge.Y, width, edge.Height), color);
        }
    }

    private void DrawRing(RenderContext context, Vector2 place)
    {
        float beat = Environment.TickCount64 % BeatTime / (float)BeatTime;
        float radius = 10f + 8f * beat;
        context.DrawCircle(place, radius, 24, Theme.Ground, 5f);
        context.DrawCircle(place, radius, 24, Theme.Accent, 2f);
    }

    private void DrawName(RenderContext context, MapMarker marker, Rectangle area, List<Rectangle> taken)
    {
        if (!_names.TryGetValue(marker.SiteId, out string? name))
        {
            _names[marker.SiteId] = name = NameOf(marker.SiteId);
        }
        Vector2 place = Shown.ToView(new Vector2(marker.X + 0.5f, marker.Y + 0.5f)) + Origin;
        Write(context, _font, name, place + new Vector2(0f, 8f + Shown.Zoom / 3f), area, taken);
    }

    /// <summary>Writes the name of a realm in its middle, or a little above or below, if its land is large enough for that.</summary>
    private void DrawRealm(RenderContext context, RealmMark realm, Rectangle area, List<Rectangle> taken)
    {
        if (!_realmNames.TryGetValue(realm.Id, out string? name))
        {
            _realmNames[realm.Id] = name = RealmNameOf(realm.Id);
        }
        Vector2 size = _realmFont.MeasureString(name);
        if (size.X > MathF.Sqrt(realm.Cells) * Shown.Zoom * 1.1f)
        {
            return;
        }
        Vector2 middle = Shown.ToView(new Vector2(realm.X + 0.5f, realm.Y + 0.5f)) + Origin - new Vector2(0f, size.Y / 2f);
        float[] ways = [0f, -1f, 1f, -2f, 2f];
        _ = ways.Any(way => Write(context, _realmFont, name, middle + new Vector2(0f, way * size.Y), area, taken, MapLook.Now.Realm));
    }

    protected override void PointedAt(Vector2 place)
    {
        if (CellAt(place) is { } cell && cell != PointedCell)
        {
            PointedCell = cell;
            CellPointed?.Invoke(cell);
        }
    }

    protected override void PickedAt(Vector2 place)
    {
        if (CellAt(place) is { } cell)
        {
            CellPicked?.Invoke(cell);
        }
    }

    private Point? CellAt(Vector2 place)
    {
        Vector2 cell = Camera.ToCell(place);
        var found = new Point((int)MathF.Floor(cell.X), (int)MathF.Floor(cell.Y));
        return _map?.Contains(found.X, found.Y) == true ? found : null;
    }
}
