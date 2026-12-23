using FontStashSharp;
using Microsoft.Xna.Framework;
using Myra.Graphics2D;
using Myra.Graphics2D.Brushes;
using Myra.Graphics2D.UI;
using Myra.Graphics2D.UI.Styles;

namespace Client.Ui;

/// <summary>The colours, letters and common parts of the user interface.</summary>
public static class Theme
{
    public static readonly Color Night = new(18, 15, 24);
    public static readonly Color Panel = new(30, 26, 38);
    public static readonly Color Field = new(48, 40, 52);
    public static readonly Color FieldLit = new(82, 60, 44);
    public static readonly Color Line = new(115, 92, 58);
    public static readonly Color Paper = new(230, 220, 200);
    public static readonly Color Faded = new(160, 150, 140);
    public static readonly Color Gold = new(242, 209, 97);

    private static FontSystem? _fonts;

    /// <summary>Loads the font, which has the letters of every language of the game.</summary>
    public static void Apply(byte[] font)
    {
        // Letters are made twice as large as asked, so they stay sharp in a large window.
        _fonts = new FontSystem(new FontSystemSettings { FontResolutionFactor = 2f, KernelWidth = 2, KernelHeight = 2 });
        _fonts.AddFont(font);

        ListBoxStyle list = Stylesheet.Current.ComboBoxStyle.ListBoxStyle;
        list.Background = new SolidBrush(Field);
        list.ListItemStyle.OverBackground = new SolidBrush(FieldLit);
        list.ListItemStyle.PressedBackground = new SolidBrush(Line); // the item that is picked
    }

    public static SpriteFontBase Font(int size) =>
        (_fonts ?? throw new InvalidOperationException("The theme was not applied yet.")).GetFont(size);

    public static Label Caption(int size = 15) => new() { Font = Font(size), TextColor = Faded };

    /// <summary>Sets the text of a label as it is. Myra takes a single slash for the start of a command.</summary>
    public static void Write(this Label label, string text) => label.Text = text.Replace("/", "//", StringComparison.Ordinal);

    public static Button Button(Action press, out Label text)
    {
        text = new Label { Font = Font(17), TextColor = Paper, HorizontalAlignment = HorizontalAlignment.Center };
        var button = new Button
        {
            Content = text,
            Padding = new Thickness(10, 8),
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        Dress(button);
        button.PressedBackground = new SolidBrush(Line);
        button.Click += (_, _) => press();
        return button;
    }

    /// <summary>Shows whether the page of this tab is the open one.</summary>
    public static void MarkTab(Button tab, Label text, bool isOpen)
    {
        tab.Background = new SolidBrush(isOpen ? FieldLit : Panel);
        text.TextColor = isOpen ? Gold : Faded;
    }

    public static TextBox TextBox(string text)
    {
        var box = new TextBox { Font = Font(17), TextColor = Paper, Text = text, Padding = new Thickness(8, 6) };
        Dress(box);
        box.FocusedBackground = new SolidBrush(FieldLit);
        return box;
    }

    /// <summary>A panel along a side of the window.</summary>
    public static T AsPanel<T>(this T widget)
        where T : Widget
    {
        widget.Background = new SolidBrush(Panel);
        widget.Padding = new Thickness(14);
        return widget;
    }

    internal static void Dress(Widget widget)
    {
        widget.Background = new SolidBrush(Field);
        widget.OverBackground = new SolidBrush(FieldLit);
        widget.DisabledBackground = new SolidBrush(Panel);
        widget.Border = new SolidBrush(Line);
        widget.BorderThickness = new Thickness(1);
    }
}
