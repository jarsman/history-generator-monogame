using Microsoft.Xna.Framework;

namespace Client.Maps;

/// <summary>Which part of the map is in sight. The map never leaves the view for good.</summary>
public sealed class MapCamera
{
    private const float MaxZoom = 48f;

    private int _mapSize = 1;
    private Point _view = new(1, 1);

    /// <summary>The cell in the middle of the view.</summary>
    public Vector2 Center { get; private set; }

    /// <summary>Pixels for each cell.</summary>
    public float Zoom { get; private set; } = 1f;

    /// <summary>The zoom at which the whole map just fits.</summary>
    public float FittingZoom => Math.Min(_view.X, _view.Y) / (float)_mapSize;

    /// <summary>Shows a whole map of so many cells each way.</summary>
    public void Show(int mapSize)
    {
        _mapSize = mapSize;
        Center = new Vector2(mapSize / 2f);
        Zoom = FittingZoom;
    }

    /// <summary>Looks at the same as another camera.</summary>
    public void Follow(MapCamera other) =>
        (_mapSize, _view, Center, Zoom) = (other._mapSize, other._view, other.Center, other.Zoom);

    /// <summary>The view got another size. A map that was wholly in sight stays so.</summary>
    public void Resize(Point view)
    {
        if (view == _view || view.X < 1 || view.Y < 1)
        {
            return;
        }
        bool wasWhole = Zoom <= FittingZoom;
        _view = view;
        Zoom = wasWhole ? FittingZoom : Math.Clamp(Zoom, FittingZoom, Math.Max(FittingZoom, MaxZoom));
        KeepInside();
    }

    /// <summary>Moves the map by so many pixels.</summary>
    public void Drag(Vector2 pixels)
    {
        Center -= pixels / Zoom;
        KeepInside();
    }

    /// <summary>Moves the map so that this cell comes to the middle, or as near to it as the edge allows.</summary>
    public void LookAt(Vector2 cell)
    {
        Center = cell;
        KeepInside();
    }

    /// <summary>Makes the map larger or smaller. The cell at this place in the view stays there.</summary>
    public void ZoomAt(Vector2 place, float factor)
    {
        Vector2 cell = ToCell(place);
        Zoom = Math.Clamp(Zoom * factor, FittingZoom, Math.Max(FittingZoom, MaxZoom));
        Center = cell - (place - _view.ToVector2() / 2f) / Zoom;
        KeepInside();
    }

    public bool IsInView(Vector2 place) => place.X >= 0 && place.Y >= 0 && place.X < _view.X && place.Y < _view.Y;

    public Vector2 ToView(Vector2 cell) => (cell - Center) * Zoom + _view.ToVector2() / 2f;

    public Vector2 ToCell(Vector2 place) => (place - _view.ToVector2() / 2f) / Zoom + Center;

    private void KeepInside()
    {
        float Keep(float center, int view)
        {
            float half = view / Zoom / 2f;
            return half * 2f >= _mapSize ? _mapSize / 2f : Math.Clamp(center, half, _mapSize - half);
        }
        Center = new Vector2(Keep(Center.X, _view.X), Keep(Center.Y, _view.Y));
    }
}
