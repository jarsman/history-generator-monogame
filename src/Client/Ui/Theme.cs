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

    /// <summary>A name that opens the page of what it names.</summary>
    public static readonly Color Link = new(150, 196, 236);

    /// <summary>What fills a bar. Paper is easy to read on both.</summary>
    public static readonly Color Fill = new(74, 70, 98);

    /// <summary>The bar of a life. Gold and the panel are both easy to tell from it.</summary>
    public static readonly Color LifeBar = new(112, 116, 156);
    public static readonly Color AimFill = new(122, 84, 28);

    /// <summary>The least height of something to tap. The narrowest phone is 360 units wide, so a unit is about a dp.</summary>
    public const int FingerSize = 48;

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
        text = new Label { Font = Font(17), TextColor = Paper, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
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

    /// <summary>A large button that says where it leads, and what waits there.</summary>
    public static Button Door(Action press, out WrappedText title, out WrappedText about)
    {
        title = new WrappedText(19, Gold);
        about = new WrappedText(15, Paper);
        var text = new VerticalStackPanel { Spacing = 4 };
        text.Widgets.Add(title);
        text.Widgets.Add(about);
        var door = new Button { Content = text, Padding = new Thickness(14, 10), HorizontalAlignment = HorizontalAlignment.Stretch };
        Dress(door);
        door.PressedBackground = new SolidBrush(Line);
        door.Click += (_, _) => press();
        return door;
    }

    /// <summary>A button that is easy to hit with a finger.</summary>
    public static Button TallButton(Action press, out Label text)
    {
        Button button = Button(press, out text);
        button.Height = FingerSize;
        return button;
    }

    /// <summary>Marks the button that goes on, of all on the screen, as long as it can be pressed.</summary>
    public static void MarkMain(Button button, Label text)
    {
        button.Border = button.OverBorder = new SolidBrush(button.Enabled ? Gold : Line);
        text.TextColor = button.Enabled ? Gold : Faded;
    }

    /// <summary>Marks the door that most should take.</summary>
    public static void MarkMain(Button door)
    {
        door.Background = new SolidBrush(FieldLit);
        door.Border = door.OverBorder = new SolidBrush(Gold);
    }

    /// <summary>Shows whether this button is the choice that waits to be confirmed.</summary>
    public static void MarkPicked(Button button, Label text, bool isPicked)
    {
        button.Background = new SolidBrush(isPicked ? FieldLit : Field);
        button.Border = button.OverBorder = new SolidBrush(isPicked ? Gold : Line);
        text.TextColor = isPicked ? Gold : Paper;
    }

    /// <summary>Shows whether the page of this tab is the open one.</summary>
    public static void MarkTab(Button tab, Label text, bool isOpen)
    {
        // The same under the pointer, as a finger leaves the pointer where it was.
        tab.Background = tab.OverBackground = new SolidBrush(isOpen ? FieldLit : Panel);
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
