using System.Buffers.Binary;
using Client.Maps;
using Client.Screens;
using Client.Ui;
using HistoryGen.Core.Legends;
using HistoryGen.Core.World;
using HistoryGen.Package;
using Microsoft.Xna.Framework;

namespace HistoryGen.Tests;

/// <summary>The parts of the client that need no window.</summary>
public class ClientTests
{
    private static readonly WorldView World = WorldView.MakeAsync(new WorldSettings(12345), Reference.ReadDefinitions()).Result;

    [Theory]
    [InlineData("the realm sued for peace", 10, "the realm|sued for|peace")]
    [InlineData("a word", 100, "a word")]
    [InlineData("unbelievable", 5, "unbel|ievab|le")]
    [InlineData("one\n\ntwo", 10, "one||two")]
    [InlineData("鹿月王国的都城", 3, "鹿月王|国的都|城")]
    [InlineData("鹿月王，都城", 3, "鹿月|王，都|城")] // a line does not begin with a comma
    [InlineData("", 10, "")]
    public void Text_is_broken_into_lines(string text, int width, string lines) =>
        Assert.Equal(lines, string.Join('|', TextWrapper.Wrap(text, width, t => t.Length)));

    /// <summary>A character that the font lacks would be shown as nothing.</summary>
    [Fact]
    public void The_font_has_every_character_of_our_texts()
    {
        HashSet<int> font = CharactersOf(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "assets", "fonts", "NotoSansSC-Regular.ttf")));
        IEnumerable<char> used = Phrasebook.Languages.Select(l => Phrasebook.Parse(Reference.ReadLocale(l)))
            .SelectMany(p => p.Keys.SelectMany(k => p[k]))
            .Where(c => !char.IsControl(c));
        Assert.Empty(used.Where(c => !font.Contains(c)).Distinct());
    }

    [Fact]
    public void Every_view_of_the_map_has_a_name_and_a_picture()
    {
        var painter = new MapPainter(World.Map);
        var pictures = new HashSet<string>();
        foreach (MapView view in Enum.GetValues<MapView>())
        {
            Color[] picture = painter.Paint(view);
            Assert.All(picture, c => Assert.Equal(255, c.A));
            Assert.True(pictures.Add(string.Join(',', picture.Select(c => c.PackedValue))), $"{view} looks like another view");
            foreach (string language in Phrasebook.Languages)
            {
                Assert.Contains("map." + view.ToString().ToLowerInvariant(), Phrasebook.Parse(Reference.ReadLocale(language)).Keys);
            }
        }
    }

    [Fact]
    public void The_map_knows_who_owns_the_land()
    {
        Assert.Equal(
            World.Package.Manifest.WorldStats["land_cells"]!.GetValue<int>(),
            Enumerable.Range(0, World.Map.Cells.Count).Count(i => World.Map.WaterOf(i) == Water.Land));
        MapMarker[] seats = [.. World.Map.Markers.Where(m => m.Kind == MarkerKind.Seat)];
        Assert.Equal(World.Facts.LivingRealms.Count(), seats.Length);
        Assert.All(seats, s => Assert.Equal(
            World.Facts.Get("site", s.SiteId).Number("owner_entity_id"), World.Map.OwnerOf(s.Y * World.Map.Size + s.X)));
    }

    [Fact]
    public void Everything_beside_the_map_can_be_told_in_every_language()
    {
        MapMarker seat = World.Map.Markers.First(m => m.Kind == MarkerKind.Seat);
        foreach (Phrasebook phrases in Phrasebook.Languages.Select(l => Phrasebook.Parse(Reference.ReadLocale(l))))
        {
            var book = new LegendBook(World.Facts, World.History, phrases);
            string[] texts =
            [
                WorldTexts.Hint(phrases), WorldTexts.MadeIn(50, TimeSpan.Zero, phrases), WorldTexts.MadeIn(1000, TimeSpan.FromSeconds(65), phrases),
                WorldTexts.Summary(World, phrases), WorldTexts.Cell(World, book, new Point(seat.X, seat.Y)),
            ];
            Assert.All(texts, t => Assert.DoesNotMatch(@"\{\w+\}|\b(ui|event|biome|name|seed)\.\w", t));
        }
    }

    [Theory]
    [InlineData(0.2, "50 years of history, made in 1 s.")]
    [InlineData(59.4, "50 years of history, made in 59 s.")]
    [InlineData(59.6, "50 years of history, made in 1 min 0 s.")]
    [InlineData(125, "50 years of history, made in 2 min 5 s.")]
    public void The_time_it_took_is_told(double seconds, string expected) =>
        Assert.Equal(expected, WorldTexts.MadeIn(50, TimeSpan.FromSeconds(seconds), Phrasebook.Parse(Reference.ReadLocale("en"))));

    [Fact]
    public void Zooming_keeps_the_cell_under_the_pointer()
    {
        var camera = new MapCamera();
        camera.Resize(new Point(800, 600));
        camera.Show(129);
        Assert.Equal(camera.FittingZoom, camera.Zoom);
        var pointer = new Vector2(430, 280);
        Vector2 cell = camera.ToCell(pointer);
        camera.ZoomAt(pointer, 3f);
        Assert.Equal(cell.X, camera.ToCell(pointer).X, 0.01f);
        Assert.Equal(cell.Y, camera.ToCell(pointer).Y, 0.01f);
        Assert.Equal(pointer.X, camera.ToView(cell).X, 0.1f);

        camera.Drag(new Vector2(100000, 100000));
        Assert.Equal(0f, camera.ToCell(Vector2.Zero).X, 0.01f);
        camera.ZoomAt(pointer, 0.001f);
        Assert.Equal(new Vector2(64.5f), camera.Center);
        Assert.Equal(camera.FittingZoom, camera.Zoom);
    }

    /// <summary>The characters in the "cmap" table of a TrueType font, from its subtable of format 4.</summary>
    private static HashSet<int> CharactersOf(ReadOnlySpan<byte> font)
    {
        static int U16(ReadOnlySpan<byte> d, int at) => BinaryPrimitives.ReadUInt16BigEndian(d[at..]);
        static int U32(ReadOnlySpan<byte> d, int at) => BinaryPrimitives.ReadInt32BigEndian(d[at..]);
        int cmap = 0;
        for (int i = 0; i < U16(font, 4); i++)
        {
            if (font.Slice(12 + i * 16, 4).SequenceEqual("cmap"u8))
            {
                cmap = U32(font, 12 + i * 16 + 8);
            }
        }
        var found = new HashSet<int>();
        for (int i = 0; i < U16(font, cmap + 2); i++)
        {
            ReadOnlySpan<byte> table = font[(cmap + U32(font, cmap + 4 + i * 8 + 4))..];
            if (U16(table, 0) != 4)
            {
                continue;
            }
            int twice = U16(table, 6);
            for (int s = 0; s < twice; s += 2)
            {
                int last = U16(table, 14 + s);
                for (int c = U16(table, 16 + twice + s); c <= last && c != 0xFFFF; c++)
                {
                    found.Add(c);
                }
            }
        }
        return found;
    }
}
