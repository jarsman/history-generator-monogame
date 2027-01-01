using Myra.Graphics2D;
using Myra.Graphics2D.Brushes;

namespace Client.Ui;

/// <summary>One of a few things to choose from, with a text of several lines. A click only picks it.</summary>
public sealed class ChoiceCard : Paragraph
{
    private readonly Action _picked;

    public ChoiceCard(Action picked)
    {
        _picked = picked;
        MinHeight = Theme.FingerSize;
        Theme.Dress(this);
        Padding = new Thickness(11, 6);
        IsPicked = false;
    }

    public bool IsPicked
    {
        get;
        set
        {
            field = value;
            // The thicker border takes its room from the padding, so that the text stays where it is.
            BorderThickness = new Thickness(value ? 3 : 1);
            Padding = value ? new Thickness(9, 4) : new Thickness(11, 6);
            Border = OverBorder = new SolidBrush(value ? Theme.Accent : Theme.Line);
            Background = new SolidBrush(value ? Theme.FieldLit : Theme.Field);
        }
    }

    public override void OnTouchDown()
    {
        base.OnTouchDown();
        _picked();
    }
}
