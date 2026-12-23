using FontStashSharp;
using Microsoft.Xna.Framework;
using Myra.Graphics2D;
using Myra.Graphics2D.UI;

namespace Client.Ui;

public enum TextStyle
{
    Heading,
    Body,

    /// <summary>One of a list, with a dot before it.</summary>
    Item,

    /// <summary>One of a list that stands out, with a bar beside it.</summary>
    MarkedItem,
}

public readonly record struct TextBlock(TextStyle Style, string Text);

/// <summary>
/// Shows a long text that can be scrolled with the wheel or by dragging. Only the lines in
/// sight are drawn, so thousands of events are no problem.
/// </summary>
public sealed class TextPane : Widget
{
    private const int Indent = 16;
    private const int BarWidth = 4;

    private readonly SpriteFontBase _body = Theme.Font(16);
    private readonly SpriteFontBase _heading = Theme.Font(18);
    private readonly List<(string Text, TextStyle Style, bool IsFirst)> _lines = [];
    private readonly int _lineHeight;
    private IReadOnlyList<TextBlock> _blocks = [];
    private int _wrappedWidth = -1;
    private float _scroll;
    private int? _dragY;
    private bool _keepsPlace;

    public TextPane()
    {
        _lineHeight = _body.LineHeight + 2;
        ClipToBounds = true;
        HorizontalAlignment = HorizontalAlignment.Stretch;
        VerticalAlignment = VerticalAlignment.Stretch;
    }

    protected override bool AcceptsMouseWheel => true;

    private float MaxScroll => Math.Max(0, _lines.Count * _lineHeight - ActualBounds.Height);

    /// <summary>Shows another text, from its beginning.</summary>
    /// <param name="keepsPlace">
    /// The text is the last one with something new at its top. If the reader has scrolled down, the same lines stay in sight.
    /// </param>
    public void Show(IReadOnlyList<TextBlock> blocks, bool keepsPlace = false)
    {
        _blocks = blocks;
        _wrappedWidth = -1;
        _keepsPlace = keepsPlace && _scroll > 0;
        if (!_keepsPlace)
        {
            _scroll = 0;
        }
    }

    public override void InternalRender(RenderContext context)
    {
        Rectangle area = ActualBounds;
        int linesBefore = _lines.Count;
        WrapTo(area.Width - BarWidth - 6);
        if (_keepsPlace)
        {
            _scroll += (_lines.Count - linesBefore) * _lineHeight;
            _keepsPlace = false;
        }
        _scroll = Math.Clamp(_scroll, 0, MaxScroll);
        int first = (int)_scroll / _lineHeight;
        for (int i = first; i < _lines.Count && i * _lineHeight < _scroll + area.Height; i++)
        {
            (string text, TextStyle style, bool isFirst) = _lines[i];
            float y = area.Y + i * _lineHeight - _scroll;
            bool isHeading = style == TextStyle.Heading;
            if (style == TextStyle.Item && isFirst)
            {
                context.DrawString(_body, "•", new Vector2(area.X + 2, y), Theme.Gold, 0f);
            }
            if (style == TextStyle.MarkedItem)
            {
                context.FillRectangle(area.X + 2, y, 4, _lineHeight, Theme.Gold);
            }
            context.DrawString(isHeading ? _heading : _body, text,
                new Vector2(area.X + IndentOf(style), y), isHeading ? Theme.Gold : Theme.Paper, 0f);
        }
        if (MaxScroll > 0)
        {
            float part = area.Height / (float)(_lines.Count * _lineHeight);
            int height = Math.Max(24, (int)(area.Height * part));
            int top = area.Y + (int)((area.Height - height) * _scroll / MaxScroll);
            context.FillRectangle(new Rectangle(area.Right - BarWidth, top, BarWidth, height), Theme.Line);
        }
    }

    public override void OnMouseWheel(float delta)
    {
        base.OnMouseWheel(delta);
        _scroll -= Math.Sign(delta) * _lineHeight * 3;
    }

    public override void OnTouchDown()
    {
        base.OnTouchDown();
        _dragY = LocalTouchPosition?.Y;
    }

    public override void OnTouchMoved()
    {
        base.OnTouchMoved();
        if (_dragY is { } from && LocalTouchPosition is { } now)
        {
            _scroll -= now.Y - from;
            _dragY = now.Y;
        }
    }

    public override void OnTouchUp()
    {
        base.OnTouchUp();
        _dragY = null;
    }

    private static int IndentOf(TextStyle style) => style is TextStyle.Item or TextStyle.MarkedItem ? Indent : 0;

    private void WrapTo(int width)
    {
        if (width == _wrappedWidth || width <= 0)
        {
            return;
        }
        _wrappedWidth = width;
        _lines.Clear();
        foreach (TextBlock block in _blocks)
        {
            SpriteFontBase font = block.Style == TextStyle.Heading ? _heading : _body;
            if (block.Style == TextStyle.Heading && _lines.Count > 0)
            {
                _lines.Add(("", TextStyle.Body, true));
            }
            bool isFirst = true;
            foreach (string line in TextWrapper.Wrap(block.Text, width - IndentOf(block.Style), t => font.MeasureString(t).X))
            {
                _lines.Add((line, block.Style, isFirst));
                isFirst = false;
            }
        }
    }
}
