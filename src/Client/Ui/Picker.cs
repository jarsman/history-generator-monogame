using Myra.Graphics2D;
using Myra.Graphics2D.UI;

namespace Client.Ui;

/// <summary>A list to pick one thing from, with a caption above it.</summary>
public sealed class Picker
{
    private readonly Label _caption = Theme.Caption();
    private readonly ComboView _list = new() { HorizontalAlignment = HorizontalAlignment.Stretch, DropdownMaximumHeight = 360 };
    private readonly int _firstIndex;
    private bool _isFilling;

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
        Root = new VerticalStackPanel { Spacing = 3 };
        Root.Widgets.Add(_caption);
        Root.Widgets.Add(_list);
    }

    public VerticalStackPanel Root { get; }

    public int Index => _list.SelectedIndex ?? _firstIndex;

    /// <summary>Writes the caption and the items anew.</summary>
    /// <param name="index">What is picked now.</param>
    public void Fill(string caption, IEnumerable<string> items, int index)
    {
        _isFilling = true;
        _caption.Write(caption);
        _list.Widgets.Clear();
        foreach (string item in items)
        {
            var label = new Label { Font = Theme.Font(16), TextColor = Theme.Paper, Padding = new Thickness(6, 5) };
            label.Write(item);
            _list.Widgets.Add(label);
        }
        _list.SelectedIndex = index;
        _isFilling = false;
    }
}
