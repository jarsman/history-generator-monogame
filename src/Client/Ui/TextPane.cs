using Client.Maps;
using FontStashSharp;
using HistoryGen.Core.Legends;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input.Touch;
using Myra;
using Myra.Graphics2D;
using Myra.Graphics2D.UI;

namespace Client.Ui;

public enum TextStyle
{
    Title,

    /// <summary>Stands above several headings: larger, with a line over it.</summary>
    PartHeading,
    Heading,
    Body,

    /// <summary>One of a list, with a dot before it.</summary>
    Item,

    /// <summary>One of a list that stands out, with a bar beside it.</summary>
    MarkedItem,

    /// <summary>A line of links that do something with the page, easy to hit with a finger.</summary>
    Actions,

    /// <summary>One of a list of things to open, easy to hit with a finger. Its name ends at the first line break.</summary>
    Row,
}

public sealed record TextBlock(TextStyle Style, string Text)
{
    /// <summary>The names in the text that can be picked.</summary>
    public IReadOnlyList<NameLink> Links { get; init; } = [];

    /// <summary>What is picked anywhere else in the block.</summary>
    public LegendRef? Target { get; init; }

    /// <summary>How deep it stands in a tree.</summary>
    public int Level { get; init; }

    /// <summary>What stands before the first line of an item in place of a dot.</summary>
    public string? Sign { get; init; }

    /// <summary>The colour of a small square in place of the dot, for a key to a picture.</summary>
    public Color? Swatch { get; init; }

    /// <summary>Whether its box is ticked. Null if it has none.</summary>
    public bool? IsTicked { get; init; }

    /// <summary>Whether a story begins here. Some looks paint its first letter.</summary>
    public bool IsBeginning { get; init; }

    /// <summary>A life to show as a bar beside the text.</summary>
    public LegendLife? Life { get; init; }

    /// <summary>A picture above the text. A year in it can be picked.</summary>
    public ChartSheet? Chart { get; init; }

    /// <summary>The plan of a city, in place of a text.</summary>
    public PlanSheet? Plan { get; init; }

    /// <summary>How many cells the plan has each way.</summary>
    public int PlanSize { get; init; }
}

/// <summary>
/// Shows a long text that can be scrolled with the wheel or by dragging, and whose names can be
/// picked. Only the lines in sight are drawn, so thousands of events are no problem.
/// </summary>
public sealed class TextPane : Widget, IDisposable
{
    private const int Indent = 16;
    private const int LevelIndent = 14;
    private const int DeepestLevel = 7; // deeper ones are not moved further, or a phone has no room for them
    private const int BarWidth = 4;
    private const int RowPadding = 8;

    /// <summary>The room for a number before an item.</summary>
    private const int SignIndent = 28;

    /// <summary>The room for a box to tick after an item, and the box.</summary>
    private const int TickRoom = 34;
    private const int TickSize = 18;

    /// <summary>The part of the width that the bars of lives take.</summary>
    private const float LifePart = 0.36f;
    private const int LifeHeight = 8;
    private const int LifeRowHeight = 26;

    /// <summary>The height of a picture for each unit of its width.</summary>
    private const float PictureHeight = 0.6f;

    /// <summary>Between two of a list, so that a finger can tell the names in them apart.</summary>
    private const int ItemGap = 6;

    /// <summary>How far the pointer may slip for a press to count as a click.</summary>
    private const int Slip = 8;

    /// <summary>How far beside a name a finger still hits it.</summary>
    private const int Reach = 8;

    /// <summary>How many lines stand beside a painted letter.</summary>
    private const int LetterLines = 3;
    private const int LetterGap = 8;

    /// <summary>What is left of the speed of a flick after a second.</summary>
    private const double Glide = 0.05;

    private readonly SpriteFontBase _body = Theme.Font(16);
    private readonly SpriteFontBase _heading = Theme.TitleFont(18);
    private readonly SpriteFontBase _partHeading = Theme.TitleFont(21);
    private readonly SpriteFontBase _title = Theme.TitleFont(23);
    private readonly List<Line> _lines = [];
    private IReadOnlyList<TextBlock> _blocks = [];
    private int _wrappedWidth = -1;
    private float _height;
    private float _scroll;
    private bool _keepsPlace;
    private Point? _pressedAt;
    private int _lastY;
    private long _lastTime;
    private bool _isDragging;
    private float _speed;
    private (int Block, LegendRef Target)? _pressed;
    private bool _isName;
    private bool _isFinger;
    private LegendRef? _rested;
    private Point? _pointed;
    private MarginSheet? _margin;
    private bool _isStory;

    public TextPane()
    {
        ClipToBounds = true;
        HorizontalAlignment = HorizontalAlignment.Stretch;
        VerticalAlignment = VerticalAlignment.Stretch;
    }

    /// <summary>A name or a block was picked.</summary>
    public event Action<LegendRef>? Picked;

    /// <summary>The mouse came to a name, whose place in the widget is given, or left the last one.</summary>
    public event Action<LegendRef?, Rectangle>? NameRested;

    /// <summary>The text was touched anywhere, or moved.</summary>
    public event Action? Touched;

    /// <summary>A finger touched a name. True if that was all it should do, and the name is not picked yet.</summary>
    public Func<LegendRef, bool>? NameTouched { get; set; }

    /// <summary>How far down the reader is.</summary>
    public float Scroll => _scroll;

    /// <summary>Whether the text tells a story. Some looks put ivy beside it.</summary>
    public bool IsStory
    {
        get => _isStory;
        set
        {
            _isStory = value && Theme.Look.HasMargins;
            _wrappedWidth = -1;
        }
    }

    protected override bool AcceptsMouseWheel => true;

    /// <summary>From the left edge to the text.</summary>
    private int MarginWidth => _isStory ? MarginSheet.Width : 0;

    private int TextWidth => ActualBounds.Width - BarWidth - 6 - MarginWidth;

    private int LetterSize => LetterLines * (_body.LineHeight + 2) - 6;

    private float MaxScroll => Math.Max(0, _height - ActualBounds.Height);

    /// <summary>Shows another text.</summary>
    /// <param name="keepsPlace">
    /// The text is the last one with something new at its top. If the reader has scrolled down, the same lines stay in sight.
    /// </param>
    /// <param name="scroll">Where to begin, if the place is not kept.</param>
    public void Show(IReadOnlyList<TextBlock> blocks, bool keepsPlace = false, float scroll = 0f)
    {
        _blocks = blocks;
        _wrappedWidth = -1;
        _keepsPlace = keepsPlace && _scroll > 0;
        _pressed = null;
        RestOn(null, default);
        if (!_keepsPlace)
        {
            _scroll = scroll;
            _speed = 0f;
        }
    }

    /// <summary>Goes to where a block begins.</summary>
    public void ScrollTo(int block) => _scroll = _lines.FirstOrDefault(l => l.Block >= block)?.Top ?? _scroll;

    /// <summary>Draws the pictures in the text. Call it before anything is drawn on the screen.</summary>
    public void DrawAside()
    {
        if (_isStory && Desktop is { } screen)
        {
            _margin ??= new MarginSheet(MyraEnvironment.GraphicsDevice);
            _margin.Draw(screen.Scale.X, LetterSize);
        }
        if (Desktop is not { } desktop || !_blocks.Any(b => b.Plan is not null))
        {
            return;
        }
        WrapTo(TextWidth);
        foreach (TextBlock block in _blocks.Where(b => b.Plan is not null))
        {
            var size = new Point(_wrappedWidth, HeightOfPicture(_wrappedWidth));
            if (size.X < 1)
            {
                continue;
            }
            var camera = new MapCamera();
            camera.Resize(size);
            camera.Show(block.PlanSize);
            camera.ZoomAt(size.ToVector2() / 2f, 1f / PictureHeight); // as wide as the text, without its upper and lower end
            float scale = desktop.Scale.X;
            block.Plan!.Draw(camera, new Point((int)(size.X * scale), (int)(size.Y * scale)), scale, []);
        }
    }

    public override void InternalRender(RenderContext context)
    {
        Rectangle area = ActualBounds;
        float heightBefore = _height;
        WrapTo(TextWidth);
        if (_keepsPlace)
        {
            _scroll += _height - heightBefore;
            _keepsPlace = false;
        }
        GlideOn();
        _scroll = Math.Clamp(_scroll, 0, MaxScroll);
        DrawMargin(context, area);
        for (int i = LineAt(_scroll); i < _lines.Count && _lines[i].Top < _scroll + area.Height; i++)
        {
            DrawLine(context, _lines[i], area.X + MarginWidth, area.Y + _lines[i].Top - _scroll, TextWidth);
        }
        if (MaxScroll > 0)
        {
            int height = Math.Max(24, (int)(area.Height * area.Height / _height));
            int top = area.Y + (int)((area.Height - height) * _scroll / MaxScroll);
            context.FillRectangle(new Rectangle(area.Right - BarWidth, top, BarWidth, height), Theme.Line);
        }
    }

    public void Dispose() => _margin?.Dispose();

    /// <summary>Picks a name as if it had been clicked.</summary>
    public void Pick(LegendRef target) => Picked?.Invoke(target);

    public override void OnMouseMoved()
    {
        base.OnMouseMoved();
        if (LocalMousePosition is not { } mouse || TouchPanel.GetState().Count > 0 || _pressedAt is not null)
        {
            _pointed = null;
            return;
        }
        Point place = mouse - TextPlace;
        _pointed = mouse;
        int index = LineAt(place.Y + _scroll);
        if (index < _lines.Count && _lines[index] is var line && place.Y + _scroll <= line.Top + line.Height
            && line.Runs.FirstOrDefault(r => r.Target is not null && place.X >= r.Left && place.X <= r.Right) is { } run)
        {
            RestOn(run.Target, new Rectangle(TextPlace.X + (int)run.Left, TextPlace.Y + (int)(line.Top - _scroll), (int)(run.Right - run.Left), line.Height));
        }
        else
        {
            RestOn(null, default);
        }
    }

    public override void OnMouseLeft()
    {
        base.OnMouseLeft();
        _pointed = null;
        RestOn(null, default);
    }

    public override void OnMouseWheel(float delta)
    {
        base.OnMouseWheel(delta);
        RestOn(null, default);
        _speed = 0f;
        _scroll -= Math.Sign(delta) * _body.LineHeight * 3;
    }

    public override void OnTouchDown()
    {
        base.OnTouchDown();
        Desktop.FocusedKeyboardWidget = null; // the keys belong to the page again, after writing in a text box
        if (LocalTouchPosition is not { } touch)
        {
            return;
        }
        RestOn(null, default);
        Touched?.Invoke();
        _isFinger = TouchPanel.GetState().Count > 0;
        // A touch that stops a gliding text is not meant for what lies below it.
        _pressed = Math.Abs(_speed) > 50f ? null : TargetAt(touch - TextPlace, out _isName);
        _pressedAt = touch;
        _lastY = touch.Y;
        _lastTime = Environment.TickCount64;
        _isDragging = false;
        _speed = 0f;
    }

    public override void OnTouchMoved()
    {
        base.OnTouchMoved();
        if (_pressedAt is not { } start || LocalTouchPosition is not { } now)
        {
            return;
        }
        if (!_isDragging && Math.Abs(now.Y - start.Y) <= Slip)
        {
            return;
        }
        _isDragging = true;
        _pressed = null;
        long time = Environment.TickCount64;
        float moved = _lastY - now.Y;
        _scroll += moved;
        if (time > _lastTime)
        {
            _speed = 0.5f * _speed + 0.5f * (moved * 1000f / (time - _lastTime));
            _lastTime = time;
        }
        _lastY = now.Y;
    }

    public override void OnTouchUp()
    {
        base.OnTouchUp();
        const int Rest = 100; // milliseconds without a move, after which the finger had stopped
        if (!_isDragging || Environment.TickCount64 - _lastTime > Rest)
        {
            _speed = 0f;
        }
        LegendRef? picked = _pressedAt is null ? null : _pressed?.Target;
        _pressedAt = null;
        _pressed = null;
        _lastTime = Environment.TickCount64;
        if (picked is { } target && !(_isFinger && _isName && NameTouched?.Invoke(target) == true))
        {
            Picked?.Invoke(target);
        }
    }

    private Point TextPlace => ActualBounds.Location + new Point(MarginWidth, 0);

    private void RestOn(LegendRef? name, Rectangle place)
    {
        if (name != _rested)
        {
            _rested = name;
            NameRested?.Invoke(name, place);
        }
    }

    private static int IndentOf(TextBlock block) =>
        (block.Sign is not null || block.Swatch is not null ? SignIndent : block.Style is TextStyle.Item or TextStyle.MarkedItem ? Indent : 0) + Math.Min(block.Level, DeepestLevel) * LevelIndent;

    private SpriteFontBase FontOf(TextStyle style) => style switch
    {
        TextStyle.Title => _title,
        TextStyle.PartHeading => _partHeading,
        TextStyle.Heading => _heading,
        _ => _body,
    };

    /// <summary>After a flick the text goes on by itself, slower and slower.</summary>
    private void GlideOn()
    {
        if (_pressedAt is not null || _speed == 0f)
        {
            return;
        }
        long time = Environment.TickCount64;
        float seconds = Math.Min(0.1f, (time - _lastTime) / 1000f);
        _lastTime = time;
        _scroll += _speed * seconds;
        _speed *= (float)Math.Pow(Glide, seconds);
        if (Math.Abs(_speed) < 10f || _scroll < 0f || _scroll > MaxScroll)
        {
            _speed = 0f;
        }
    }

    /// <summary>The ivy moves with the text.</summary>
    private void DrawMargin(RenderContext context, Rectangle area)
    {
        if (!_isStory || _margin?.Ivy is not { IsDisposed: false } ivy)
        {
            return;
        }
        for (float y = -(_scroll % MarginSheet.Height); y < area.Height; y += MarginSheet.Height)
        {
            context.Draw(ivy, new Vector2(area.X, area.Y + y), null, Color.White, 0f,
                new Vector2(MarginSheet.Width / (float)ivy.Width, MarginSheet.Height / (float)ivy.Height), 0f, TextureFiltering.Linear);
        }
    }

    private void DrawLetter(RenderContext context, string letter, float left, float y)
    {
        if (_margin?.Letter is { IsDisposed: false } ground)
        {
            context.Draw(ground, new Vector2(left, y), null, Color.White, 0f, new Vector2(LetterSize / (float)ground.Width), 0f, TextureFiltering.Linear);
        }
        SpriteFontBase font = Theme.TitleFont((int)(LetterSize * 0.56f));
        Vector2 size = font.MeasureString(letter);
        var place = new Vector2(left + (LetterSize - size.X) / 2f, y + (LetterSize - font.LineHeight) / 2f);
        foreach (Vector2 off in CameraPane.Halo)
        {
            context.DrawString(font, letter, place + off * 1.3f, MarginSheet.Ink, 0f);
        }
        context.DrawString(font, letter, place, MarginSheet.Vellum, 0f);
    }

    private void DrawLine(RenderContext context, Line line, float left, float y, int width)
    {
        TextBlock block = _blocks[line.Block];
        bool isPressed = _pressed?.Block == line.Block;
        if (isPressed && _pressed?.Target == block.Target)
        {
            context.FillRectangle(left, y, width, line.Height, Theme.FieldLit);
        }
        if (block.Style == TextStyle.Row && line.IsLast)
        {
            context.FillRectangle(left, y + line.Height - 1, width, 1, Theme.Field);
        }
        if (block.Plan is { } plan)
        {
            if (plan.Picture is { IsDisposed: false } picture)
            {
                context.Draw(picture, new Vector2(left, y), null, Color.White, 0f, new Vector2(width / (float)picture.Width), 0f, TextureFiltering.Linear);
            }
            return;
        }
        if (line.IsPicture)
        {
            float? pointed = _pointed is { } at && at.Y >= y && at.Y < y + line.Height ? at.X - left : null;
            block.Chart!.Draw(context, new Rectangle((int)left, (int)y, width, line.Height), pointed);
            return;
        }
        if (block.Life is { } life)
        {
            DrawLife(context, block, life, line, left, y, width);
        }
        if (block.Style == TextStyle.PartHeading && line.IsFirst)
        {
            context.FillRectangle(left, y - RowPadding, width, 1, Theme.Line);
        }
        if (block.Swatch is { } swatch)
        {
            if (line.IsFirst)
            {
                context.FillRectangle(left + 4, y + line.Height / 2f - 7f, 14, 14, swatch);
            }
        }
        else if (block.Sign is { } sign)
        {
            if (line.IsFirst && line.Letter is null)
            {
                context.DrawString(_body, sign, new Vector2(left + IndentOf(block) - 8 - _body.MeasureString(sign).X, y), Theme.Accent, 0f);
            }
        }
        else if (block.Style == TextStyle.Item && line.IsFirst && block.Life is null && line.Letter is null)
        {
            context.DrawString(_body, Theme.Look.Bullet, new Vector2(left + IndentOf(block) - Indent + 2, y), Theme.Accent, 0f);
        }
        if (line.Letter is { } letter)
        {
            DrawLetter(context, letter, left, y + 3);
        }
        if (block.IsTicked is { } isTicked && line.IsFirst)
        {
            var box = new Rectangle((int)left + width - TickSize - 6, (int)y + 1, TickSize, TickSize);
            context.FillRectangle(box, isTicked ? Theme.Accent : Theme.Line);
            box.Inflate(-2, -2);
            context.FillRectangle(box, Theme.Panel);
            if (isTicked)
            {
                box.Inflate(-3, -3);
                context.FillRectangle(box, Theme.Accent);
            }
        }
        if (block.Style == TextStyle.MarkedItem)
        {
            context.FillRectangle(left + 2, y, 4, line.Height, Theme.Accent);
        }
        Color color = block.Style switch
        {
            TextStyle.Title => Theme.Look.Title,
            TextStyle.PartHeading or TextStyle.Heading => Theme.Accent,
            TextStyle.Row => line.IsName ? Theme.Link : Theme.Faded,
            TextStyle.Actions => Theme.Line,
            _ => Theme.Text,
        };
        foreach (Run run in line.Runs)
        {
            var place = new Vector2(left + run.Left, y + line.Inset);
            bool isPicked = isPressed && run.Target is not null && _pressed?.Target == run.Target;
            context.DrawString(line.Font, run.Text, place, isPicked ? Theme.Accent : run.Target is null ? color : Theme.Link, 0f);
            if (Theme.Look.UnderlinesLinks && run.Target is not null)
            {
                context.FillRectangle(place.X, place.Y + line.Font.LineHeight * 0.88f, run.Right - run.Left, 1, Theme.Link * 0.45f);
            }
        }
    }

    /// <summary>The bar of a life, gold for the years on a throne, and the branch of the tree that leads to it.</summary>
    private void DrawLife(RenderContext context, TextBlock block, LegendLife life, Line line, float left, float y, int width)
    {
        int step = StepOf(width);
        for (int i = 0; i < life.Branches.Count; i++)
        {
            float x = left + i * step + 5;
            bool isLast = i == life.Branches.Count - 1;
            float middle = LifeRowHeight / 2f;
            float height = life.Branches[i] ? line.Height : isLast && line.IsFirst ? middle : 0f;
            context.FillRectangle(x, y, 1, height, Theme.Line);
            if (isLast && line.IsFirst)
            {
                context.FillRectangle(x, y + middle, step - 3, 1, Theme.Line);
            }
        }
        if (!line.IsFirst)
        {
            return;
        }
        float room = width * LifePart - 6;
        float start = left + width - room - 4;
        float PlaceOf(int year) => start + room * Math.Clamp((year - life.From) / (float)(life.To - life.From), 0f, 1f);
        float top = y + (LifeRowHeight - LifeHeight) / 2f;
        void Fill(int from, int to, Color color) => context.FillRectangle(PlaceOf(from), top, Math.Max(2f, PlaceOf(to) - PlaceOf(from)), LifeHeight, color);
        context.FillRectangle(start, top + LifeHeight / 2f, room, 1, Theme.Field);
        Fill(life.Born, life.Died ?? life.To, Theme.LifeBar);
        foreach ((int from, int to) in life.Reigns)
        {
            Fill(Math.Max(from, life.Born), to, Theme.Look.Gold);
        }
    }

    /// <summary>How far a branch of a tree goes to the right. A phone has less room for it.</summary>
    private static int StepOf(int width) => Math.Clamp(width / 40, 8, 14);

    /// <summary>The name at a place in the widget, or else what its block opens.</summary>
    /// <param name="isName">Whether it is a name in the text.</param>
    private (int Block, LegendRef Target)? TargetAt(Point place, out bool isName)
    {
        isName = false;
        float y = place.Y + _scroll;
        int index = LineAt(y);
        if (index >= _lines.Count || y > _lines[index].Top + _lines[index].Height)
        {
            return null;
        }
        Line line = _lines[index];
        if (line.IsPicture)
        {
            return (line.Block, new LegendRef(ChartSheet.YearKind, _blocks[line.Block].Chart!.YearAt(place.X, _wrappedWidth)));
        }
        float DistanceTo(Run run) => Math.Max(0f, Math.Max(run.Left - place.X, place.X - run.Right));
        Run? near = line.Runs.Where(r => r.Target is not null && DistanceTo(r) <= Reach).MinBy(DistanceTo);
        isName = near is not null;
        return (near?.Target ?? _blocks[line.Block].Target) is { } target ? (line.Block, target) : null;
    }

    /// <summary>The last line that begins above a place in the text.</summary>
    private int LineAt(float y)
    {
        int low = 0;
        int high = _lines.Count;
        while (low < high)
        {
            int middle = (low + high) / 2;
            if (_lines[middle].Top <= y)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }
        return Math.Max(0, low - 1);
    }

    private static int HeightOfPicture(int width) => (int)(width * PictureHeight);

    private void WrapTo(int width)
    {
        if (width == _wrappedWidth || width <= 0)
        {
            return;
        }
        _wrappedWidth = width;
        _lines.Clear();
        _height = 0;
        for (int i = 0; i < _blocks.Count; i++)
        {
            TextBlock block = _blocks[i];
            SpriteFontBase font = FontOf(block.Style);
            int lineHeight = font.LineHeight + 2;
            int indent = block.Life is { } life ? 4 + block.Level * StepOf(width) + (life.Branches.Count > 0 ? 6 : 0) : IndentOf(block);
            if (block.Style is TextStyle.PartHeading or TextStyle.Heading && _lines.Count > 0)
            {
                _height += lineHeight;
            }
            if (block.Plan is not null)
            {
                int height = HeightOfPicture(width);
                _height += ItemGap;
                _lines.Add(new Line(i, font, true, true, false, _height, height, 0, []));
                _height += height + ItemGap;
                continue;
            }
            if (block.Chart is not null)
            {
                _height += ItemGap;
                _lines.Add(new Line(i, font, true, true, false, _height, ChartSheet.Height, 0, []) { IsPicture = true });
                _height += ChartSheet.Height + ItemGap;
            }
            if (block.Life is not null)
            {
                lineHeight = LifeRowHeight;
            }
            int room = width - indent - (block.IsTicked is null ? 0 : TickRoom) - (block.Life is null ? 0 : (int)(width * LifePart));
            string? letter = _isStory && block.IsBeginning && block.Text.Length > 1 && char.IsLetter(block.Text[0]) ? block.Text[..1] : null;
            if (letter is not null)
            {
                room += indent;
                indent = 0;
            }
            int beside = letter is null ? 0 : LetterSize + LetterGap;
            string[] texts = letter is null ? [.. TextWrapper.Wrap(block.Text, room, t => font.MeasureString(t).X)]
                : WrapBeside(block.Text[1..], room, beside, t => font.MeasureString(t).X);
            int from = letter is null ? 0 : 1;
            int nameEnd = block.Text.IndexOf('\n');
            for (int n = 0; n < texts.Length; n++)
            {
                // Only spaces and line breaks are lost between two lines.
                from = block.Text.IndexOf(texts[n], from, StringComparison.Ordinal);
                bool isFirst = n == 0;
                bool isLast = n == texts.Length - 1;
                bool isName = nameEnd < 0 || from < nameEnd;
                int inset = block.Life is null ? 0 : (LifeRowHeight - font.LineHeight) / 2;
                int above = block.Style is TextStyle.Row or TextStyle.Actions && isFirst ? RowPadding : 0;
                int below = block.Style is TextStyle.Row or TextStyle.Actions && isLast ? RowPadding : 0;
                _lines.Add(new Line(i, font, isFirst, isLast, isName, _height, above + lineHeight + below, above + inset, RunsOf(block, texts[n], from, font, indent + (n < LetterLines ? beside : 0))) { Letter = isFirst ? letter : null });
                _height += above + lineHeight + below;
                from += texts[n].Length;
            }
            if (letter is not null)
            {
                _height += Math.Max(0, LetterLines - texts.Length) * lineHeight;
            }
            if (block.Style is TextStyle.Item or TextStyle.MarkedItem && block.Life is null)
            {
                _height += ItemGap;
            }
        }
    }

    /// <summary>Breaks a text whose first lines are shorter than the others.</summary>
    public static string[] WrapBeside(string text, int width, int beside, Func<string, float> measure)
    {
        string[] first = [.. TextWrapper.Wrap(text, width - beside, measure).Take(LetterLines)];
        int end = 0;
        foreach (string line in first)
        {
            end = text.IndexOf(line, end, StringComparison.Ordinal) + line.Length;
        }
        string rest = text[end..].TrimStart();
        return rest == "" ? first : [.. first, .. TextWrapper.Wrap(rest, width, measure)];
    }

    /// <summary>Cuts a line into names and what is between them.</summary>
    /// <param name="start">Where the line begins in the text of its block.</param>
    private static Run[] RunsOf(TextBlock block, string line, int start, SpriteFontBase font, float left)
    {
        var runs = new List<Run>();
        int done = 0;
        void AddUpTo(int end, LegendRef? target)
        {
            if (end > done)
            {
                string text = line[done..end];
                float width = font.MeasureString(text).X;
                runs.Add(new Run(text, left, left + width, target));
                left += width;
                done = end;
            }
        }
        foreach (NameLink link in block.Links.Where(l => l.Start < start + line.Length && l.End > start))
        {
            AddUpTo(Math.Max(0, link.Start - start), null);
            AddUpTo(Math.Min(line.Length, link.End - start), link.Target);
        }
        AddUpTo(line.Length, null);
        return [.. runs];
    }

    private sealed record Run(string Text, float Left, float Right, LegendRef? Target);

    /// <param name="IsName">Whether it is part of the name of a row, which a narrow screen may break into several lines.</param>
    /// <param name="Inset">From the top of the line to that of its letters.</param>
    private sealed record Line(int Block, SpriteFontBase Font, bool IsFirst, bool IsLast, bool IsName, float Top, int Height, int Inset, Run[] Runs)
    {
        /// <summary>Whether the chart of the block stands here.</summary>
        public bool IsPicture { get; init; }

        /// <summary>The painted letter that begins here.</summary>
        public string? Letter { get; init; }
    }
}
