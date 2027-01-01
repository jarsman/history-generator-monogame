using System.Globalization;
using System.Text.Json;
using Client.Maps;
using Microsoft.Xna.Framework;

namespace Client.Ui;

/// <summary>
/// How everything looks: the colours, letters and ornaments of one file in assets/themes. A new look needs only a new file there.
/// </summary>
public sealed record Look
{
    /// <summary>Behind everything.</summary>
    public required Color Ground { get; init; }

    public required Color Panel { get; init; }

    /// <summary>What can be pressed or written in.</summary>
    public required Color Field { get; init; }

    public required Color FieldLit { get; init; }

    /// <summary>A button under a finger, and the picked one of a list.</summary>
    public required Color Pressed { get; init; }

    public required Color Line { get; init; }

    public required Color Text { get; init; }

    public required Color Faded { get; init; }

    /// <summary>What stands out: headings, signs and marks.</summary>
    public required Color Accent { get; init; }

    /// <summary>The title of a page.</summary>
    public required Color Title { get; init; }

    /// <summary>A name that opens the page of what it names.</summary>
    public required Color Link { get; init; }

    /// <summary>What fills a bar. Text is easy to read on both.</summary>
    public required Color Fill { get; init; }

    /// <summary>The bar of a life. The accent and the panel are both easy to tell from it.</summary>
    public required Color LifeBar { get; init; }

    public required Color AimFill { get; init; }

    /// <summary>The button that most should take, and what is written on it.</summary>
    public required Color Main { get; init; }

    public required Color MainText { get; init; }

    /// <summary>The edges of what matters most, and the years on a throne in a chart. Texts call it gold.</summary>
    public required Color Gold { get; init; }

    public required int CardEdgeWidth { get; init; }

    /// <summary>Files in assets/fonts, or null for the font that has every language. That one fills in what another lacks.</summary>
    public string? BodyFont { get; init; }

    public string? TitleFont { get; init; }

    /// <summary>How much larger the letters must be to look as large as those of the font that has every language.</summary>
    public required float BodyScale { get; init; }

    public required float TitleScale { get; init; }

    /// <summary>Whether panels look like old paper.</summary>
    public required bool HasPaper { get; init; }

    /// <summary>Whether the map has a frame.</summary>
    public required bool HasFrames { get; init; }

    /// <summary>Whether a story has ivy in its margin and a painted first letter.</summary>
    public required bool HasMargins { get; init; }

    public required bool UnderlinesLinks { get; init; }

    /// <summary>What stands before one of a list.</summary>
    public required string Bullet { get; init; }

    public required MapLook Map { get; init; }

    /// <param name="json">A file of assets/themes.</param>
    public static Look Parse(string json)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        JsonElement colors = document.RootElement.GetProperty("colors");
        JsonElement fonts = document.RootElement.GetProperty("fonts");
        JsonElement ornaments = document.RootElement.GetProperty("ornaments");
        JsonElement map = document.RootElement.GetProperty("map");
        Color ColorOf(string name) => Read(colors, name);
        return new Look
        {
            Ground = ColorOf("ground"),
            Panel = ColorOf("panel"),
            Field = ColorOf("field"),
            FieldLit = ColorOf("fieldLit"),
            Pressed = ColorOf("pressed"),
            Line = ColorOf("line"),
            Text = ColorOf("text"),
            Faded = ColorOf("faded"),
            Accent = ColorOf("accent"),
            Title = ColorOf("title"),
            Link = ColorOf("link"),
            Fill = ColorOf("fill"),
            LifeBar = ColorOf("lifeBar"),
            AimFill = ColorOf("aimFill"),
            Main = ColorOf("main"),
            MainText = ColorOf("mainText"),
            Gold = ColorOf("gold"),
            CardEdgeWidth = ornaments.GetProperty("cardEdge").GetInt32(),
            BodyFont = fonts.GetProperty("body").GetString(),
            TitleFont = fonts.GetProperty("title").GetString(),
            BodyScale = fonts.GetProperty("bodyScale").GetSingle(),
            TitleScale = fonts.GetProperty("titleScale").GetSingle(),
            HasPaper = ornaments.GetProperty("paper").GetBoolean(),
            HasFrames = ornaments.GetProperty("frames").GetBoolean(),
            HasMargins = ornaments.GetProperty("margins").GetBoolean(),
            UnderlinesLinks = ornaments.GetProperty("underlines").GetBoolean(),
            Bullet = ornaments.GetProperty("bullet").GetString()!,
            Map = new MapLook
            {
                IsInked = map.GetProperty("inked").GetBoolean(),
                IsDetailed = map.GetProperty("detailed").GetBoolean(),
                SignShare = map.GetProperty("signShare").GetSingle(),
                MarkerRoom = map.GetProperty("markerRoom").GetSingle(),
                Paper = Read(map, "paper"),
                Ink = Read(map, "ink"),
                Around = Read(map, "around"),
                Sea = [.. map.GetProperty("sea").EnumerateArray().Select(c => Read(c.GetString()!))],
                Coast = Read(map, "coast"),
                River = Read(map, "river"),
                Border = Read(map, "border"),
                Realm = Read(map, "realm"),
            },
        };
    }

    private static Color Read(JsonElement colors, string name) => Read(colors.GetProperty(name).GetString()!);

    private static Color Read(string color)
    {
        int value = int.Parse(color.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return new Color((value >> 16) & 255, (value >> 8) & 255, value & 255);
    }
}
