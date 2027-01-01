using Client.Maps;
using FontStashSharp;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Myra.Graphics2D;
using Myra.Graphics2D.Brushes;
using Myra.Graphics2D.UI;
using Myra.Graphics2D.UI.Styles;

namespace Client.Ui;

/// <summary>The colours, letters and common parts of the user interface.</summary>
public static class Theme
{
    /// <summary>The look of everything. It is set once, before the first screen is made.</summary>
    public const int DoorTitleSize = 19;

    public static Look Look { get; set; } = null!;

    public static Color Ground => Look.Ground;
    public static Color Panel => Look.Panel;
    public static Color Field => Look.Field;
    public static Color FieldLit => Look.FieldLit;
    public static Color Line => Look.Line;
    public static Color Text => Look.Text;
    public static Color Faded => Look.Faded;
    public static Color Accent => Look.Accent;
    public static Color Link => Look.Link;
    public static Color Fill => Look.Fill;
    public static Color LifeBar => Look.LifeBar;
    public static Color AimFill => Look.AimFill;

    /// <summary>The least height of something to tap. The narrowest phone is 360 units wide, so a unit is about a dp.</summary>
    public const int FingerSize = 48;

    private static FontSystem? _fonts;
    private static FontSystem? _titles;
    private static IBrush? _paper;

    /// <summary>Puts on a look, and loads its fonts.</summary>
    /// <param name="readFont">Reads a file of assets/fonts.</param>
    public static void Apply(Look look, GraphicsDevice device, Func<string, byte[]> readFont)
    {
        Look = look;
        MapLook.Now = look.Map;
        byte[] every = readFont(GameFiles.EveryLanguage);
        _fonts = MakeFonts(look.BodyFont);
        _titles = look.TitleFont == look.BodyFont ? _fonts : MakeFonts(look.TitleFont);
        _paper = look.HasPaper ? new PaperBrush(device, look.Panel) : null;

        FontSystem MakeFonts(string? own)
        {
            // Letters are made twice as large as asked, so they stay sharp in a large window.
            var fonts = new FontSystem(new FontSystemSettings { FontResolutionFactor = 2f, KernelWidth = 2, KernelHeight = 2 });
            if (own is not null)
            {
                fonts.AddFont(readFont(own));
            }
            fonts.AddFont(every); // for the letters that the first one lacks
            return fonts;
        }

        ListBoxStyle list = Stylesheet.Current.ComboBoxStyle.ListBoxStyle;
        list.Background = new SolidBrush(Field);
        list.ListItemStyle.OverBackground = new SolidBrush(FieldLit);
        list.ListItemStyle.PressedBackground = new SolidBrush(Look.Pressed); // the item that is picked
    }

    public static SpriteFontBase Font(int size) =>
        (_fonts ?? throw new InvalidOperationException("The theme was not applied yet.")).GetFont(size * Look.BodyScale);

    /// <summary>For titles and headings.</summary>
    public static SpriteFontBase TitleFont(int size) =>
        (_titles ?? throw new InvalidOperationException("The theme was not applied yet.")).GetFont(size * Look.TitleScale);

    public static Label Caption(int size = 15) => new() { Font = Font(size), TextColor = Faded };

    /// <summary>Sets the text of a label as it is. Myra takes a single slash for the start of a command.</summary>
    public static void Write(this Label label, string text) => label.Text = text.Replace("/", "//", StringComparison.Ordinal);

    public static Button Button(Action press, out Label text)
    {
        text = new Label { Font = Font(17), TextColor = Text, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var button = new Button
        {
            Content = text,
            Padding = new Thickness(10, 8),
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        Dress(button);
        button.PressedBackground = new SolidBrush(Look.Pressed);
        button.Click += (_, _) => press();
        return button;
    }

    /// <summary>A large button that says where it leads, and what waits there.</summary>
    public static Button Door(Action press, out WrappedText title, out WrappedText about)
    {
        title = new WrappedText(DoorTitleSize, Accent, isTitle: true);
        about = new WrappedText(15, Text);
        var text = new VerticalStackPanel { Spacing = 4 };
        text.Widgets.Add(title);
        text.Widgets.Add(about);
        var door = new Button { Content = text, Padding = new Thickness(14, 10), HorizontalAlignment = HorizontalAlignment.Stretch };
        Dress(door);
        door.PressedBackground = new SolidBrush(Look.Pressed);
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
        button.Background = button.OverBackground = new SolidBrush(button.Enabled ? Look.Main : Field);
        button.Border = button.OverBorder = new SolidBrush(button.Enabled ? Look.Gold : Line);
        text.TextColor = button.Enabled ? Look.MainText : Faded;
    }

    /// <summary>Marks the door that most should take.</summary>
    public static void MarkMain(Button door, WrappedText title, WrappedText about)
    {
        door.Background = door.OverBackground = new SolidBrush(Look.Main);
        door.Border = door.OverBorder = new SolidBrush(Look.Gold);
        title.Color = about.Color = Look.MainText;
    }

    /// <summary>Shows whether this button is the choice that waits to be confirmed.</summary>
    public static void MarkPicked(Button button, Label text, bool isPicked)
    {
        button.Background = new SolidBrush(isPicked ? FieldLit : Field);
        button.Border = button.OverBorder = new SolidBrush(isPicked ? Accent : Line);
        text.TextColor = isPicked ? Accent : Text;
    }

    /// <summary>Shows whether the page of this tab is the open one.</summary>
    public static void MarkTab(Button tab, Label text, bool isOpen)
    {
        // The same under the pointer, as a finger leaves the pointer where it was.
        tab.Background = tab.OverBackground = new SolidBrush(isOpen ? FieldLit : Panel);
        text.TextColor = isOpen ? Accent : Faded;
    }

    public static TextBox TextBox(string text)
    {
        var box = new TextBox { Font = Font(17), TextColor = Text, Text = text, Padding = new Thickness(8, 6) };
        Dress(box);
        box.FocusedBackground = new SolidBrush(FieldLit);
        return box;
    }

    /// <summary>A panel along a side of the window.</summary>
    public static T AsPanel<T>(this T widget)
        where T : Widget
    {
        widget.Background = _paper ?? new SolidBrush(Panel);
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
