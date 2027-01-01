using Microsoft.Xna.Framework;
using Myra.Graphics2D;
using Myra.Graphics2D.UI;

namespace Client.Ui;

/// <summary>A quiet arrow that takes one step when it is pressed, and goes on while it is held.</summary>
public sealed class StepButton : Widget
{
    private const int SignWidth = 7;
    private const float SecondsToRepeat = 0.45f;
    private const float SecondsBetween = 0.09f;

    private readonly int _step;
    private bool _isHeld;
    private float _wait;

    /// <param name="step">-1 points to the left, and 1 to the right.</param>
    public StepButton(int step)
    {
        _step = step;
        Width = 40;
        Height = Theme.FingerSize;
    }

    public event Action<int>? Stepped;

    /// <summary>Takes the further steps of an arrow that is held.</summary>
    public void Update(float seconds)
    {
        if (!_isHeld)
        {
            return;
        }
        _wait -= seconds;
        if (_wait <= 0f)
        {
            _wait = SecondsBetween;
            Stepped?.Invoke(_step);
        }
    }

    public override void OnTouchDown()
    {
        base.OnTouchDown();
        Desktop.FocusedKeyboardWidget = null;
        _isHeld = true;
        _wait = SecondsToRepeat;
        Stepped?.Invoke(_step);
    }

    public override void OnTouchUp()
    {
        base.OnTouchUp();
        _isHeld = false;
    }

    public override void OnTouchLeft()
    {
        base.OnTouchLeft();
        _isHeld = false;
    }

    public override void InternalRender(RenderContext context)
    {
        Point middle = ActualBounds.Center;
        for (int column = 0; column <= SignWidth; column++)
        {
            int x = middle.X + (_step * (SignWidth / 2 - column));
            context.FillRectangle(new Rectangle(x, middle.Y - column - 1, 2, 2), Theme.Accent);
            context.FillRectangle(new Rectangle(x, middle.Y + column - 1, 2, 2), Theme.Accent);
        }
    }
}
