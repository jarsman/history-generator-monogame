using Client.Maps;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Client.Ui;

/// <summary>The ornaments of an old book: ivy on a bar for the margin, and the ground for a painted first letter.</summary>
public sealed class MarginSheet : IDisposable
{
    /// <summary>The room that the ivy takes beside the text.</summary>
    public const int Width = 40;

    /// <summary>The ivy begins again after this height.</summary>
    public const int Height = 4 * LeafStep;

    private const int LeafStep = 72;
    private const float BarLeft = 14f;

    public static readonly Color Ink = new(0x33, 0x20, 0x0f);
    public static readonly Color Vellum = new(0xf6, 0xec, 0xd0);
    public static readonly Color Lapis = new(0x2f, 0x54, 0x87);
    private static readonly Color Gold = new(0xc9, 0x98, 0x2f);
    private static readonly Color Vermilion = new(0xa3, 0x20, 0x0f);
    private static readonly Color Green = new(0x4c, 0x6b, 0x34);
    private static readonly Color Straw = new(0xe8, 0xd6, 0xa4);
    private static readonly Color[] Leaves = [Vermilion, Lapis, Gold, Green];

    private readonly Canvas _ivy;
    private readonly Canvas _letter;
    private readonly MapPen _pen = new();
    private (float Scale, int Letter) _drawn;

    public MarginSheet(GraphicsDevice device)
    {
        _ivy = new Canvas(device);
        _letter = new Canvas(device);
    }

    public Texture2D? Ivy => _ivy.Picture;

    public Texture2D? Letter => _letter.Picture;

    /// <summary>Draws both if their size has changed. Call it before anything is drawn on the screen.</summary>
    /// <param name="scale">Pixels of the screen for each unit.</param>
    /// <param name="letter">The size of the square for the letter in units.</param>
    public void Draw(float scale, int letter)
    {
        if (_drawn == (scale, letter) && Ivy is { IsDisposed: false })
        {
            return;
        }
        _drawn = (scale, letter);
        DrawIvy();
        Finish(_ivy, new Point(Width, Height), scale, scale);
        DrawLetter();
        Finish(_letter, new Point(letter, letter), scale, scale * letter / 90f);
    }

    public void Dispose()
    {
        _ivy.Dispose();
        _letter.Dispose();
    }

    private void Finish(Canvas canvas, Point size, float scale, float enlarge)
    {
        canvas.Begin(new Point((int)(size.X * scale), (int)(size.Y * scale)), Color.Transparent);
        canvas.Place(Vector2.Zero, enlarge);
        canvas.Draw(_pen);
        canvas.End();
        _pen.Clear();
    }

    private void DrawIvy()
    {
        _pen.Box(BarLeft, 0f, BarLeft + 9f, Height, Ink);
        _pen.Box(BarLeft + 1f, 0f, BarLeft + 4.5f, Height, Gold);
        _pen.Box(BarLeft + 5.5f, 0f, BarLeft + 8f, Height, Lapis);
        for (int i = 0; i < Leaves.Length; i++)
        {
            float side = i % 2 == 0 ? -1f : 1f;
            var foot = new Vector2(side < 0 ? BarLeft : BarLeft + 9f, i * LeafStep + 56f);
            Vector2 At(float x, float y) => foot + new Vector2(x * side, y);
            Curve(foot, At(6f, -20f), At(6f, -28f), 1.2f, Ink);
            Curve(At(0f, 6f), At(4f, 4f), At(5f, 0f), 1f, Ink);
            Berry(At(6f, -2f), 2.6f, Leaves[(i + 2) % Leaves.Length], Ink);
            Leaf(At(6f, -33f), Leaves[i]);
        }
    }

    /// <summary>On a square of 90 units.</summary>
    private void DrawLetter()
    {
        _pen.Box(0f, 0f, 90f, 90f, Ink);
        _pen.Box(2f, 2f, 88f, 88f, Gold);
        _pen.Box(8f, 8f, 82f, 82f, Ink);
        _pen.Box(9.5f, 9.5f, 80.5f, 80.5f, Lapis);
        foreach (float side in (ReadOnlySpan<float>)[-1f, 1f])
        {
            Vector2 At(float x, float y) => new(45f + side * x, y);
            Curve(At(33f, 78f), At(18f, 45f), At(17f, 14f), 2f, Straw);
            Curve(At(31f, 48f), At(22f, 46f), At(19f, 36f), 2f, Straw);
            Curve(At(0f, 77f), At(16f, 76f), At(24f, 64f), 2f, Straw);
            Berry(At(17f, 15f), 4f, side < 0 ? Green : Vermilion, Straw);
            Berry(At(31f, 47f), 4f, side < 0 ? Vermilion : Green, Straw);
            Berry(At(24f, 64f), 4f, side < 0 ? Green : Vermilion, Straw);
        }
    }

    private void Leaf(Vector2 middle, Color color)
    {
        // Three rounded points, first in ink and then a little smaller in colour.
        foreach ((float more, Color paint) in ((float, Color)[])[(1.1f, Ink), (0f, color)])
        {
            _pen.Disc(middle + new Vector2(-3.2f, 1.6f), 3f + more, paint, 14);
            _pen.Disc(middle + new Vector2(3.2f, 1.6f), 3f + more, paint, 14);
            _pen.Oval(middle + new Vector2(0f, -2.6f), 2.9f + more, 4f + more, paint, 14);
            _pen.Disc(middle + new Vector2(0f, 2f), 2.4f + more, paint, 14);
        }
    }

    private void Berry(Vector2 middle, float radius, Color color, Color edge)
    {
        _pen.Disc(middle, radius + 1f, edge, 14);
        _pen.Disc(middle, radius, color, 14);
    }

    private void Curve(Vector2 from, Vector2 by, Vector2 to, float width, Color color)
    {
        Span<Vector2> points = stackalloc Vector2[9];
        for (int i = 0; i < points.Length; i++)
        {
            float t = i / (points.Length - 1f);
            points[i] = Vector2.Lerp(Vector2.Lerp(from, by, t), Vector2.Lerp(by, to, t), t);
        }
        _pen.Lines(points, width, color);
    }
}
