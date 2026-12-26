using Microsoft.Xna.Framework;
using Myra.Graphics2D;
using Myra.Graphics2D.UI;

namespace Client.Ui;

/// <summary>A list to pick one thing from, with a caption above it.</summary>
public sealed class Picker
{
    /// <summary>The languages of the game, each in its own words, in the order of Phrasebook.Languages.</summary>
    public static readonly string[] LanguageNames = ["English", "简体中文", "Bahasa Indonesia"];

    private readonly Label _caption = Theme.Caption();
    private readonly ComboView _list = new() { HorizontalAlignment = HorizontalAlignment.Stretch, DropdownMaximumHeight = 360 };
    private readonly int _firstIndex;
    private bool _isFilling;
    private bool _isTall;
    private string[] _items = [];
    private ButtonBase? _touched;
    private int _touchedAt;
    private int _scrollBefore;

    /// <param name="picked">Called when the player picks something, and not when the items change.</param>
    /// <param name="index">What is picked before the player picks anything.</param>
    public Picker(Action picked, int index = 0)
    {
        _firstIndex = index;
        Theme.Dress(_list);
        _list.SelectedIndexChanged += (_, _) =>
        {
            if (!_isFilling)
            {
                picked();
            }
        };
        ListView items = _list.ListView;
        items.TouchDown += (_, _) => BeginDrag(items);
        items.TouchMoved += (_, _) => Drag(items);
        items.TouchUp += (_, _) => EndDrag();
        items.TouchLeft += (_, _) => EndDrag();
        Root = new VerticalStackPanel { Spacing = 3 };
        Root.Widgets.Add(_caption);
        Root.Widgets.Add(_list);
    }

    /// <summary>How far a finger may slip for a touch to pick the item below it.</summary>
    private const int Slip = 8;

    public VerticalStackPanel Root { get; }

    /// <summary>Makes it easy to hit with a finger.</summary>
    public Picker AsTall(bool isTall = true)
    {
        _isTall = isTall;
        _list.Height = isTall ? Theme.FingerSize : null;
        if (_items.Length > 0)
        {
            FillList(Index);
        }
        return this;
    }

    private Thickness ItemPadding => _isTall ? new Thickness(8, 13) : new Thickness(6, 5);

    public int Index => _list.SelectedIndex ?? _firstIndex;

    /// <summary>Writes the caption and the items anew.</summary>
    /// <param name="index">What is picked now.</param>
    public void Fill(string caption, IEnumerable<string> items, int index)
    {
        _caption.Write(caption);
        _items = [.. items];
        FillList(index);
    }

    private void FillList(int index)
    {
        _isFilling = true;
        _list.Widgets.Clear();
        foreach (string item in _items)
        {
            var label = new Label { Font = Theme.Font(16), TextColor = Theme.Paper, Padding = ItemPadding };
            label.Write(item);
            _list.Widgets.Add(label);
        }
        _list.SelectedIndex = index;
        _isFilling = false;
    }

    // Myra scrolls a list only by its thin bar or a wheel. These let a finger drag it.

    private void BeginDrag(ListView items)
    {
        EndDrag();
        _touched = items.Widgets.Select(item => item.Parent).OfType<ButtonBase>().FirstOrDefault(b => b.IsTouchInside); // null on the bar
        _touchedAt = items.LocalTouchPosition?.Y ?? 0;
        _scrollBefore = items.ScrollViewer.ScrollPosition.Y;
    }

    private void Drag(ListView items)
    {
        ScrollViewer view = items.ScrollViewer;
        if (_touched is null || items.LocalTouchPosition is not { } touch || view.ScrollMaximum.Y == 0)
        {
            return;
        }
        int way = touch.Y - _touchedAt;
        if (!_touched.ReadOnly && Math.Abs(way) <= Slip)
        {
            return;
        }
        if (!_touched.ReadOnly)
        {
            _touched.ReadOnly = true; // it is not picked when the finger leaves
            if (items.SelectedItem?.Parent is ButtonBase picked)
            {
                picked.IsPressed = true; // the touch had marked the other one
            }
        }
        view.ScrollPosition = new Point(0, Math.Clamp(_scrollBefore - way, 0, view.ScrollMaximum.Y));
    }

    private void EndDrag()
    {
        if (_touched is not null)
        {
            _touched.ReadOnly = false;
            _touched = null;
        }
    }
}
