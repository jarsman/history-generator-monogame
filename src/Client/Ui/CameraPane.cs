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
/// Looks at something large through a camera. Drag to move it, use the wheel, two fingers or the keys + and - to zoom,
/// and click or tap a place to pick it.
/// </summary>
public abstract class CameraPane : Widget, IDisposable
{
    /// <summary>A name is written in the colour of paper this far to every side, and then in ink over it.</summary>
    internal static readonly Vector2[] Halo =
        [new(-1.5f, 0f), new(1.5f, 0f), new(0f, -1.5f), new(0f, 1.5f), new(-1.1f, -1.1f), new(1.1f, -1.1f), new(-1.1f, 1.1f), new(1.1f, 1.1f)];

    /// <summary>How far the pointer may slip, in pixels, for a press to count as a click.</summary>
    private const int Slip = 6;

    private const float KeySpeed = 700f;
    private const float WheelStep = 1.25f;


    private Point? _pressedAt;
    private Point _lastTouch;
    private bool _isDragging;
    private (Vector2 Middle, float Distance)? _pinch;

    protected CameraPane()
    {
        ClipToBounds = true;
        HorizontalAlignment = HorizontalAlignment.Stretch;
        VerticalAlignment = VerticalAlignment.Stretch;
    }

    public MapCamera Camera { get; } = new();

    /// <summary>What the picture shows. The camera itself may move before the next one.</summary>
    protected MapCamera Shown { get; } = new();

    /// <summary>What <see cref="DrawAside(MapCamera, Point, float)"/> drew last.</summary>
    protected abstract Texture2D? Picture { get; }

    protected override bool AcceptsMouseWheel => true;

    /// <summary>Frees the picture. After that the pane shows nothing.</summary>
    public abstract void Dispose();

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

    /// <summary>Draws the picture that the pane shows. Call it before anything is drawn on the screen.</summary>
    public void DrawAside()
    {
        Rectangle area = ActualBounds;
        if (Desktop is not { } desktop || !Visible || area.Width < 1 || area.Height < 1)
        {
            return;
        }
        Camera.Resize(area.Size);
        Shown.Follow(Camera);
        DrawAside(Shown, new Point((int)MathF.Round(area.Width * desktop.Scale.X), (int)MathF.Round(area.Height * desktop.Scale.Y)), desktop.Scale.X);
    }

    public override void InternalRender(RenderContext context)
    {
        if (Picture is { IsDisposed: false } picture)
        {
            Rectangle area = ActualBounds;
            context.Draw(picture, area.Location.ToVector2(), null, Color.White, 0f,
                new Vector2(area.Width / (float)picture.Width, area.Height / (float)picture.Height), 0f, TextureFiltering.Linear);
            DrawOver(context, area);
        }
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
        if (LocalMousePosition is { } mouse)
        {
            PointedAt((mouse - Inset).ToVector2());
        }
    }

    public override void OnTouchDown()
    {
        base.OnTouchDown();
        Desktop.FocusedKeyboardWidget = null; // the keys move the map again, after writing in a text box
        if (LocalTouchPosition is { } touch)
        {
            _pressedAt = _lastTouch = touch;
            _isDragging = false;
            PointedAt((touch - Inset).ToVector2()); // a finger comes down without having moved there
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
        if (_pressedAt is { } place && !_isDragging)
        {
            PickedAt((place - Inset).ToVector2());
        }
        _pressedAt = null;
    }

    /// <param name="size">The size of the picture in pixels of the screen.</param>
    /// <param name="scale">Pixels of the screen for each one of the camera.</param>
    protected abstract void DrawAside(MapCamera camera, Point size, float scale);

    /// <summary>Draws what lies over the picture, such as names.</summary>
    protected abstract void DrawOver(RenderContext context, Rectangle area);

    /// <summary>The pointer is at a place in the view.</summary>
    protected virtual void PointedAt(Vector2 place)
    {
    }

    /// <summary>A place in the view was clicked or tapped.</summary>
    protected virtual void PickedAt(Vector2 place)
    {
    }

    /// <summary>Writes a name in ink on paper, unless it would touch another.</summary>
    /// <param name="top">The middle of its upper edge on the screen.</param>
    /// <returns>Whether it is written.</returns>
    protected static bool Write(RenderContext context, SpriteFontBase font, string name, Vector2 top, Rectangle area, List<Rectangle> taken, Color? ink = null)
    {
        Vector2 size = font.MeasureString(name);
        Rectangle box = KeepWhole(new Rectangle((int)(top.X - size.X / 2f) - 4, (int)top.Y, (int)size.X + 8, (int)size.Y + 2), area);
        if (!area.Intersects(box) || taken.Any(box.Intersects))
        {
            return false;
        }
        taken.Add(box);
        var start = new Vector2(box.X + 4, box.Y + 1);
        foreach (Vector2 off in Halo)
        {
            context.DrawString(font, name, start + off, MapLook.Now.Paper, 0f);
        }
        context.DrawString(font, name, start, ink ?? MapLook.Now.Ink, 0f);
        return true;
    }

    /// <summary>Moves a name whose place is in sight so far that no edge cuts it. Others slide out of sight with their place.</summary>
    public static Rectangle KeepWhole(Rectangle name, Rectangle area)
    {
        if (!area.Contains(name.Center.X, name.Y) || name.Width > area.Width || name.Height > area.Height)
        {
            return name;
        }
        return new Rectangle(Math.Clamp(name.X, area.Left, area.Right - name.Width), Math.Clamp(name.Y, area.Top, area.Bottom - name.Height), name.Width, name.Height);
    }

    /// <summary>From the corner of the widget to that of the picture in it.</summary>
    private Point Inset => ActualBounds.Location;
}
