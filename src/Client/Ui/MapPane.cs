using Client.Maps;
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

    private readonly GraphicsDevice _device;
    private readonly SpriteFontBase _font = Theme.Font(15);
    private readonly Dictionary<int, string> _names = [];
    private MapData? _map;
    private MapSheet? _sheet;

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

    /// <summary>Cells to draw the eye to, each with a ring that beats.</summary>
    public IReadOnlyList<Point> Highlights { get; set; } = [];

    /// <summary>The cell last pointed at.</summary>
    public Point? PointedCell { get; private set; }

    protected override Texture2D? Picture => _sheet?.Picture;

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

    public override void Dispose()
    {
        _sheet?.Dispose();
        _sheet = null;
    }

    public void SetView(MapView view) => _sheet?.Paint(view);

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

    protected override void DrawAside(MapCamera camera, Point size, float scale) => _sheet?.Draw(camera, size, scale);

    protected override void DrawOver(RenderContext context, Rectangle area)
    {
        if (_map is null)
        {
            return;
        }
        Vector2 origin = area.Location.ToVector2();
        // Names come last, so no marker covers them. The seats of realms go first, as names that would touch another are left out.
        var taken = new List<Rectangle>();
        foreach (MapMarker marker in _map.Markers.Where(m => m.Kind == MarkerKind.Seat || (m.Kind == MarkerKind.Town && Shown.Zoom >= NamesFrom))
            .OrderBy(m => m.Kind != MarkerKind.Seat).ThenByDescending(m => m.Rank))
        {
            DrawName(context, marker, area, taken);
        }
        foreach (Point cell in Highlights)
        {
            DrawRing(context, Shown.ToView(new Vector2(cell.X + 0.5f, cell.Y + 0.5f)) + origin);
        }
    }

    private void DrawRing(RenderContext context, Vector2 place)
    {
        float beat = Environment.TickCount64 % BeatTime / (float)BeatTime;
        float radius = 10f + 8f * beat;
        context.DrawCircle(place, radius, 24, Theme.Night, 5f);
        context.DrawCircle(place, radius, 24, Theme.Gold, 2f);
    }

    private void DrawName(RenderContext context, MapMarker marker, Rectangle area, List<Rectangle> taken)
    {
        if (!_names.TryGetValue(marker.SiteId, out string? name))
        {
            _names[marker.SiteId] = name = NameOf(marker.SiteId);
        }
        Vector2 place = Shown.ToView(new Vector2(marker.X + 0.5f, marker.Y + 0.5f)) + area.Location.ToVector2();
        Write(context, _font, name, place + new Vector2(0f, 8f + Shown.Zoom / 3f), area, taken);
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
