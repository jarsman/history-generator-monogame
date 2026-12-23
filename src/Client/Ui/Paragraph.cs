using FontStashSharp;
using Microsoft.Xna.Framework;
using Myra.Graphics2D;
using Myra.Graphics2D.UI;

namespace Client.Ui;

/// <param name="Aside">A few words at the right end of the line, if there is room, and below it if not.</param>
public readonly record struct TextPart(string Text, int Size, Color Color, string? Aside = null);

/// <summary>A short text that takes as many lines as it needs. Unlike a label it also breaks Chinese, which has no spaces.</summary>
public class Paragraph : Widget
{
    private const int LineGap = 2;
    private const int AsideGap = 12;

    private readonly List<(string Text, SpriteFontBase Font, Color Color, Vector2 Place)> _lines = [];
    private IReadOnlyList<TextPart> _parts = [];
    private int _wrappedWidth = -1;
    private int _height;

    public Paragraph() => HorizontalAlignment = HorizontalAlignment.Stretch;

    public void Write(params IReadOnlyList<TextPart> parts)
    {
        if (!_parts.SequenceEqual(parts))
        {
            _parts = parts;
            _wrappedWidth = -1;
            InvalidateMeasure();
        }
    }

    public override void InternalRender(RenderContext context)
    {
        Rectangle area = ActualBounds;
        WrapTo(area.Width);
        foreach ((string text, SpriteFontBase font, Color color, Vector2 place) in _lines)
        {
            context.DrawString(font, text, area.Location.ToVector2() + place, Enabled ? color : Theme.Faded, 0f);
        }
    }

    protected override Point InternalMeasure(Point availableSize)
    {
        WrapTo(availableSize.X);
        return new Point(availableSize.X, _height);
    }

    private void WrapTo(int width)
    {
        if (width == _wrappedWidth || width <= 0)
        {
            return;
        }
        _wrappedWidth = width;
        _lines.Clear();
        _height = 0;
        foreach (TextPart part in _parts)
        {
            SpriteFontBase font = Theme.Font(part.Size);
            void Add(string text, float x)
            {
                _lines.Add((text, font, part.Color, new Vector2(x, _height)));
                _height += font.LineHeight + LineGap;
            }
            if (part.Aside is { } aside)
            {
                float left = width - font.MeasureString(aside).X;
                if (font.MeasureString(part.Text).X + AsideGap <= left)
                {
                    _lines.Add((aside, font, part.Color, new Vector2(left, _height)));
                    Add(part.Text, 0f);
                    continue;
                }
            }
            foreach (string line in TextWrapper.Wrap(part.Text, width, t => font.MeasureString(t).X)
                .Concat(part.Aside is null ? [] : TextWrapper.Wrap(part.Aside, width, t => font.MeasureString(t).X)))
            {
                Add(line, 0f);
            }
        }
    }
}
