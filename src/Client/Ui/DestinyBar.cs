using Microsoft.Xna.Framework;
using Myra.Graphics2D;
using Myra.Graphics2D.UI;

namespace Client.Ui;

/// <summary>How near the world is to one ending.</summary>
public sealed class DestinyBar : Widget
{
    private const int NameSize = 13;
    private const int BarHeight = 16;

    public DestinyBar()
    {
        HorizontalAlignment = HorizontalAlignment.Stretch;
        ClipToBounds = true;
    }

    public string Name { get; set; } = "";

    /// <summary>The ending the player hopes for.</summary>
    public bool IsAim { get; set; }

    /// <summary>0 to 1000.</summary>
    public int Permille { get; set; }

    /// <summary>Where the choice that is picked would push it: 1 nearer, -1 away, 0 neither.</summary>
    public int Push { get; set; }

    public override void InternalRender(RenderContext context)
    {
        Rectangle area = ActualBounds;
        var font = Theme.Font(NameSize);
        context.DrawString(font, Name, area.Location.ToVector2(), IsAim ? Theme.Accent : Theme.Text, 0f);

        var bar = new Rectangle(area.X, area.Bottom - BarHeight, area.Width, BarHeight);
        context.FillRectangle(bar, Theme.Ground);
        context.FillRectangle(new Rectangle(bar.X, bar.Y, bar.Width * Permille / 1000, bar.Height), IsAim ? Theme.AimFill : Theme.Fill);
        context.DrawRectangle(bar, IsAim ? Theme.Accent : Theme.Line, 1f);
        context.DrawString(font, $"{Permille / 10}%", new Vector2(bar.X + 5, bar.Y - 1), Theme.Text, 0f);
        if (Push != 0)
        {
            DrawArrow(context, new Point(bar.Right - 12, bar.Center.Y), Push > 0);
        }
    }

    protected override Point InternalMeasure(Point availableSize) =>
        new(availableSize.X, Theme.Font(NameSize).LineHeight + BarHeight + 1);

    /// <summary>Points up for nearer and down for away.</summary>
    private static void DrawArrow(RenderContext context, Point middle, bool isUp)
    {
        for (int row = 0; row < 8; row++)
        {
            int half = isUp ? row : 7 - row;
            context.FillRectangle(new Rectangle(middle.X - half, middle.Y - 4 + row, half * 2 + 1, 1), Theme.Text);
        }
    }
}
