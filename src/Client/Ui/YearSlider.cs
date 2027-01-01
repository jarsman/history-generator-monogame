using Microsoft.Xna.Framework;
using Myra.Graphics2D;
using Myra.Graphics2D.UI;

namespace Client.Ui;

/// <summary>A line of years to drag along. The years of war stand out on it.</summary>
public sealed class YearSlider : Widget
{
    private const int KnobSize = 14;

    private bool _isHeld;

    public YearSlider()
    {
        HorizontalAlignment = HorizontalAlignment.Stretch;
        Height = Theme.FingerSize;
    }

    /// <summary>The reader went to a year.</summary>
    public event Action<int>? Picked;

    /// <summary>The year at the right end. The left one is 0.</summary>
    public int Last { get; set; }

    public int Year { get; set; }

    /// <summary>The first and the last year of each war.</summary>
    public IReadOnlyList<(int From, int To)> Wars { get; set; } = [];

    public override void InternalRender(RenderContext context)
    {
        Rectangle area = ActualBounds;
        int middle = area.Center.Y;
        int knob = PlaceOf(Year);
        context.FillRectangle(new Rectangle(area.X + KnobSize / 2, middle - 3, area.Width - KnobSize, 6), Theme.Field);
        foreach ((int from, int to) in Wars)
        {
            int left = PlaceOf(from);
            context.FillRectangle(new Rectangle(left, middle - 3, Math.Max(2, PlaceOf(to) - left), 6), Theme.Line);
        }
        context.FillRectangle(new Rectangle(area.X + KnobSize / 2, middle + 5, knob - area.X - KnobSize / 2, 2), Theme.Accent);
        context.FillRectangle(new Rectangle(knob - KnobSize / 2, middle - KnobSize / 2, KnobSize, KnobSize), Theme.Accent);
    }

    public override void OnTouchDown()
    {
        base.OnTouchDown();
        Desktop.FocusedKeyboardWidget = null;
        _isHeld = true;
        Pick();
    }

    public override void OnTouchMoved()
    {
        base.OnTouchMoved();
        if (_isHeld)
        {
            Pick();
        }
    }

    public override void OnTouchUp()
    {
        base.OnTouchUp();
        _isHeld = false;
    }

    private int PlaceOf(int year)
    {
        Rectangle area = ActualBounds;
        return area.X + KnobSize / 2 + (area.Width - KnobSize) * Math.Clamp(year, 0, Last) / Math.Max(1, Last);
    }

    private void Pick()
    {
        if (LocalTouchPosition is { } touch && ActualBounds.Width > KnobSize)
        {
            float share = (touch.X - ActualBounds.X - KnobSize / 2f) / (ActualBounds.Width - KnobSize);
            int year = (int)MathF.Round(Math.Clamp(share, 0f, 1f) * Last);
            if (year != Year)
            {
                Year = year;
                Picked?.Invoke(year);
            }
        }
    }
}
