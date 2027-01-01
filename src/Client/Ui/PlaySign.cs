using Microsoft.Xna.Framework;
using Myra.Graphics2D;
using Myra.Graphics2D.UI;

namespace Client.Ui;

/// <summary>The sign on a button that plays or pauses.</summary>
public sealed class PlaySign : Widget
{
    private const int Size = 18;

    public PlaySign()
    {
        Width = Height = Size;
        HorizontalAlignment = HorizontalAlignment.Center;
        VerticalAlignment = VerticalAlignment.Center;
    }

    public bool IsPlaying { get; set; }

    public override void InternalRender(RenderContext context)
    {
        Rectangle area = ActualBounds;
        if (IsPlaying)
        {
            context.FillRectangle(new Rectangle(area.X + 2, area.Y + 1, 5, Size - 2), Theme.Accent);
            context.FillRectangle(new Rectangle(area.Right - 7, area.Y + 1, 5, Size - 2), Theme.Accent);
            return;
        }
        for (int column = 0; column < Size - 3; column++)
        {
            int half = (Size - 3 - column) * Size / 2 / (Size - 3);
            context.FillRectangle(new Rectangle(area.X + 3 + column, area.Center.Y - half, 1, half * 2), Theme.Accent);
        }
    }
}
