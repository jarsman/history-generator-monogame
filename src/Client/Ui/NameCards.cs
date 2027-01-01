using HistoryGen.Core.Legends;
using Microsoft.Xna.Framework;
using Myra.Graphics2D;
using Myra.Graphics2D.Brushes;
using Myra.Graphics2D.UI;

namespace Client.Ui;

/// <summary>
/// Says who a name in a text is without leaving the page. A mouse that rests on a name shows a small card beside it.
/// A finger cannot rest, so its first touch brings the card, and a button on it opens the page.
/// </summary>
public sealed class NameCards
{
    /// <summary>Seconds that a mouse rests on a name before its card comes.</summary>
    private const float Rest = 0.35f;
    private const int Width = 340;
    private const int Margin = 8;

    private readonly WrappedText _name = new(19, Theme.Accent, isTitle: true);
    private readonly WrappedText _about = new(15, Theme.Faded);
    private readonly WrappedText _deed = new(15, Theme.Text);
    private readonly Button _open;
    private readonly Label _openText;
    private readonly Button _close;
    private readonly Label _closeText;
    private readonly Grid _buttons;
    private readonly VerticalStackPanel _card = new() { Spacing = 4, Padding = new Thickness(14, 10), Visible = false };
    private (TextPane Pane, LegendRef Target, Rectangle Place)? _rested;
    private float _time;
    private (TextPane Pane, LegendRef Target)? _shown;

    public NameCards()
    {
        _card.Background = new SolidBrush(Theme.Panel);
        _card.Border = new SolidBrush(Theme.Look.Gold);
        _card.BorderThickness = new Thickness(Theme.Look.CardEdgeWidth);
        _open = Theme.TallButton(OpenShown, out _openText);
        _close = Theme.TallButton(Hide, out _closeText);
        Theme.MarkMain(_open, _openText);
        _buttons = new Layout().Even(8, _open, _close);
        _buttons.Margin = new Thickness(0, 6, 0, 0);
        foreach (Widget part in (Widget[])[_name, _about, _deed, _buttons])
        {
            _card.Widgets.Add(part);
        }
    }

    /// <summary>The card. It lies over everything else on the screen.</summary>
    public Widget Root => _card;

    /// <summary>Tells who somebody is, or null if there is nothing to tell.</summary>
    public Func<LegendRef, LegendCard?> Introduce { get; set; } = _ => null;

    public void Translate(Phrasebook phrases)
    {
        Hide();
        _openText.Write(phrases["card.open"]);
        _closeText.Write(phrases["card.close"]);
    }

    /// <summary>Gives the names in a text their cards.</summary>
    public void Watch(TextPane pane)
    {
        pane.NameRested += (target, place) =>
        {
            Hide();
            _rested = target is { } name ? (pane, name, place) : null;
            _time = 0f;
        };
        pane.NameTouched = target =>
        {
            if (Introduce(target) is not { } card)
            {
                return false;
            }
            Show(pane, target, card);
            _buttons.Visible = true;
            _card.Width = null;
            _card.Left = _card.Top = 0;
            _card.HorizontalAlignment = HorizontalAlignment.Stretch;
            _card.VerticalAlignment = VerticalAlignment.Bottom;
            return true;
        };
        pane.Touched += Hide;
    }

    public void Hide()
    {
        _card.Visible = false;
        _shown = null;
        _rested = null;
    }

    public void Update(float seconds)
    {
        if (_rested is not { } rested || _card.Visible || (_time += seconds) < Rest)
        {
            return;
        }
        if (Introduce(rested.Target) is not { } card || _card.Parent is not { } screen)
        {
            _rested = null;
            return;
        }
        Show(rested.Pane, rested.Target, card);
        _buttons.Visible = false;
        _card.HorizontalAlignment = HorizontalAlignment.Left;
        _card.VerticalAlignment = VerticalAlignment.Top;
        _card.Width = Width;
        Rectangle area = screen.ActualBounds;
        int height = _card.Measure(new Point(Width, area.Height)).Y;
        Point corner = screen.ToLocal(rested.Pane.ToGlobal(rested.Place.Location));
        Point place = Place(new Rectangle(corner, rested.Place.Size), new Point(Width, height), area);
        (_card.Left, _card.Top) = (place.X, place.Y);
    }

    /// <summary>Below a name, or above it where there is no room, and wholly on the screen.</summary>
    public static Point Place(Rectangle name, Point card, Rectangle screen)
    {
        int below = name.Bottom + Margin;
        int top = below + card.Y <= screen.Bottom ? below : name.Top - Margin - card.Y;
        return new Point(Math.Max(screen.Left, Math.Min(name.Left, screen.Right - card.X)), Math.Max(screen.Top, top));
    }

    private void Show(TextPane pane, LegendRef target, LegendCard card)
    {
        _name.Text = card.Name;
        _about.Text = card.About;
        _deed.Text = card.Deed ?? "";
        _deed.Visible = card.Deed is not null;
        _shown = (pane, target);
        _card.Visible = true;
    }

    private void OpenShown()
    {
        if (_shown is { } shown)
        {
            Hide();
            shown.Pane.Pick(shown.Target);
        }
    }
}
