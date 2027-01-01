using FontStashSharp;
using Microsoft.Xna.Framework;
using Myra.Graphics2D;
using Myra.Graphics2D.UI;

namespace Client.Ui;

/// <summary>A short text over as many lines as its width needs, in every language. A label of Myra breaks lines only at spaces.</summary>
public sealed class WrappedText : Widget
{
    private const int LineGap = 2;

    private string[] _lines = [];
    private int _wrappedWidth = -1;

    private readonly bool _isTitle;

    /// <param name="isTitle">Whether it has the letters of a title.</param>
    public WrappedText(int size, Color color, bool isTitle = false)
    {
        _isTitle = isTitle;
        Size = size;
        Color = color;
        HorizontalAlignment = HorizontalAlignment.Stretch;
    }

    /// <summary>The size of the letters.</summary>
    public int Size
    {
        get;
        set
        {
            field = value;
            Font = _isTitle ? Theme.TitleFont(value) : Theme.Font(value);
            _wrappedWidth = -1;
            InvalidateMeasure();
        }
    }

    public SpriteFontBase Font { get; private set; } = null!;

    public Color Color { get; set; }

    public string Text
    {
        get;
        set
        {
            field = value;
            _wrappedWidth = -1;
            InvalidateMeasure();
        }
    } = "";

    public override void InternalRender(RenderContext context)
    {
        WrapTo(ActualBounds.Width);
        for (int i = 0; i < _lines.Length; i++)
        {
            context.DrawString(Font, _lines[i], new Vector2(ActualBounds.X, ActualBounds.Y + i * (Font.LineHeight + LineGap)), Color, 0f);
        }
    }

    protected override Point InternalMeasure(Point availableSize)
    {
        WrapTo(availableSize.X);
        return new Point(availableSize.X, _lines.Length * (Font.LineHeight + LineGap));
    }

    private void WrapTo(int width)
    {
        if (width > 0 && width != _wrappedWidth)
        {
            _wrappedWidth = width;
            _lines = Text == "" ? [] : [.. TextWrapper.Wrap(Text, width, t => Font.MeasureString(t).X)];
        }
    }
}
