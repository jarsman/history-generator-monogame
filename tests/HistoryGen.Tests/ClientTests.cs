using System.Buffers.Binary;
using Client.Maps;
using Client.Screens;
using Client.Ui;
using HistoryGen.Core.Chronicles;
using HistoryGen.Core.Cities;
using HistoryGen.Core.Legends;
using HistoryGen.Core.World;
using HistoryGen.Package;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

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
    public void Names_at_the_edge_of_a_map_are_whole()
    {
        var area = new Rectangle(10, 20, 300, 400);
        Assert.Equal(new Rectangle(230, 100, 80, 18), CameraPane.KeepWhole(new Rectangle(260, 100, 80, 18), area));
        Assert.Equal(new Rectangle(10, 402, 80, 18), CameraPane.KeepWhole(new Rectangle(-20, 415, 80, 18), area));
        // A name whose place is out of sight does not stick to the edge.
        Assert.Equal(new Rectangle(280, 100, 80, 18), CameraPane.KeepWhole(new Rectangle(280, 100, 80, 18), area));
    }

    [Fact]
    public void The_font_has_every_character_of_our_texts()
    {
        HashSet<int> font = CharactersOf(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "assets", "fonts", "NotoSansSC-Regular.ttf")));
        IEnumerable<char> used = Phrasebook.Languages.Select(l => Phrasebook.Parse(Reference.ReadLocale(l)))
            .SelectMany(p => p.Keys.SelectMany(k => p[k]))
            .Where(c => !char.IsControl(c));
        Assert.Empty(used.Where(c => !font.Contains(c)).Distinct());
    }

    private static Look ReadLook(string name) => Look.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "assets", "themes", name + ".json")));

    [Theory]
    [InlineData("night")]
    [InlineData("manuscript")]
    [InlineData("illuminated")]
    public void A_look_is_easy_to_read(string name)
    {
        Look look = ReadLook(name);
        static double Light(Color color)
        {
            static double Of(byte part) => part / 255.0 is var x && x <= 0.04045 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4);
            return 0.2126 * Of(color.R) + 0.7152 * Of(color.G) + 0.0722 * Of(color.B);
        }
        static void AssertClear(Color text, Color ground) =>
            Assert.InRange((Math.Max(Light(text), Light(ground)) + 0.05) / (Math.Min(Light(text), Light(ground)) + 0.05), 4.5, 21);
        foreach (Color ground in (Color[])[look.Panel, look.Field])
        {
            Assert.All((Color[])[look.Text, look.Faded, look.Accent, look.Title, look.Link], c => AssertClear(c, ground));
        }
        AssertClear(look.Text, look.FieldLit);
        AssertClear(look.Text, look.Pressed);
        AssertClear(look.MainText, look.Main);
        foreach (string font in new[] { look.BodyFont, look.TitleFont }.OfType<string>())
        {
            HashSet<int> has = CharactersOf(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "assets", "fonts", font)));
            Assert.All("ABCXYZabcxyz0123456789.,:;!?'()-", c => Assert.Contains(c, has));
        }
    }

    [Fact]
    public void The_sea_tells_how_deep_it_is()
    {
        var book = new LegendBook(World.Facts, World.History, Phrasebook.Parse(Reference.ReadLocale("en")));
        int deepest = Enumerable.Range(0, World.Map.Cells.Count).MinBy(i => World.Map.Cells[i].Elevation);
        string text = WorldTexts.Cell(World, book, new Point(deepest % World.Map.Size, deepest / World.Map.Size), null);
        Assert.Contains($"{-World.Map.Cells[deepest].Elevation:#,0} m deep", text);
        int shallow = Enumerable.Range(0, World.Map.Cells.Count).First(i => World.Map.WaterOf(i) == Water.Ocean && World.Map.Cells[i].Elevation > -250);
        Color[] colors = new MapPainter(World.Map, ReadLook("manuscript").Map).Paint(MapView.Realms);
        Assert.NotEqual(colors[shallow], colors[deepest]);
    }

    [Fact]
    public void Of_two_near_sites_the_lesser_one_waits_for_a_larger_map()
    {
        MapMarker seat = new(1, 10, 10, MarkerKind.Seat, 1), other = new(2, 12, 10, MarkerKind.Seat, 5);
        MapMarker city = new(3, 14, 10, MarkerKind.Town, 5), town = new(4, 20, 10, MarkerKind.Town, 3), ruin = new(5, 22, 10, MarkerKind.Ruin, 9);
        MapMarker[] all = [ruin, town, city, other, seat];
        Assert.Equal([1, 2, 4], MapSheet.Spread(all, 4f).Select(m => m.SiteId).Order());
        Assert.Equal([1, 2, 3, 4, 5], MapSheet.Spread(all, 2f).Select(m => m.SiteId).Order());
    }

    [Fact]
    public void A_text_goes_around_its_first_letter() =>
        Assert.Equal(["aa bb", "cc dd", "ee ff", "gg hh ii", "jj"], TextPane.WrapBeside("aa bb cc dd ee ff gg hh ii jj", 8, 3, t => t.Length));

    [Theory]
    [InlineData("night")]
    [InlineData("manuscript")]
    [InlineData("illuminated")]
    public void Every_view_of_the_map_has_a_name_and_a_picture(string look)
    {
        var painter = new MapPainter(World.Map, ReadLook(look).Map);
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

    [Theory]
    [InlineData(MapView.Realms, "night")]
    [InlineData(MapView.Realms, "manuscript")]
    [InlineData(MapView.Realms, "illuminated")]
    [InlineData(MapView.Rainfall, "night")]
    [InlineData(MapView.Regions, "night")]
    public void The_smooth_areas_cover_the_whole_map_once(MapView view, string look)
    {
        int size = World.Map.Size;
        Color[] colors = new MapPainter(World.Map, ReadLook(look).Map).Paint(view);
        var pen = new MapPen();
        var outlines = new MapOutlines(colors, size, pen);
        Assert.True(outlines.Count > size);

        double covered = 0;
        double hidden = 0;
        var painted = new Color[colors.Length];
        VertexPositionColor[] corners = pen.ToArray();
        for (int i = 0; i < corners.Length; i += 3)
        {
            Vector2 At(int corner) => new(corners[i + corner].Position.X, corners[i + corner].Position.Y);
            (Vector2 a, Vector2 b, Vector2 c) = (At(0), At(1), At(2));
            float Turn(Vector2 from, Vector2 to, Vector2 at) => (to.X - from.X) * (at.Y - from.Y) - (to.Y - from.Y) * (at.X - from.X);
            float area = Turn(a, b, c) / 2f;
            covered += area;
            hidden += Math.Max(0f, -area);
            // The middle of a cell keeps the colour of the cell.
            for (int y = (int)Math.Min(a.Y, Math.Min(b.Y, c.Y)); y < Math.Min(size, Math.Max(a.Y, Math.Max(b.Y, c.Y))); y++)
            {
                for (int x = (int)Math.Min(a.X, Math.Min(b.X, c.X)); x < Math.Min(size, Math.Max(a.X, Math.Max(b.X, c.X))); x++)
                {
                    var middle = new Vector2(x + 0.5f, y + 0.5f);
                    if (Turn(a, b, middle) >= 0 && Turn(b, c, middle) >= 0 && Turn(c, a, middle) >= 0)
                    {
                        painted[y * size + x] = corners[i].Color;
                    }
                }
            }
        }
        Assert.Equal(size * size, covered, 1.0);
        Assert.True(hidden < size * size / 1000.0, $"{hidden} cells are folded over");
        Assert.Equal(colors, painted);
    }

    /// <summary>Streets bend some wards inward, which a fan of triangles would paint over.</summary>
    [Fact]
    public void Plans_are_cut_into_triangles_without_a_gap()
    {
        CityPlan[] plans = [.. World.Facts["site"].Select(s => World.PlanOf(s.Number("site_id"))).OfType<CityPlan>()];
        Assert.NotEmpty(plans);
        foreach (Spot[] shape in plans.SelectMany(p => p.Wards.Concat(p.Water).Concat(p.Houses.Select(h => h.Shape))))
        {
            Vector2[] corners = [.. shape.Select(s => new Vector2(s.X, s.Y))];
            var pen = new MapPen();
            pen.Area(corners, Color.White);
            Assert.Equal(AreaOf(corners), pen.ToArray().Chunk(3).Sum(t => AreaOf([.. t.Select(c => new Vector2(c.Position.X, c.Position.Y))])), 200.0);
        }

        static double AreaOf(Vector2[] shape) => Math.Abs(Enumerable.Range(0, shape.Length).Sum(i =>
        {
            (Vector2 a, Vector2 b) = (shape[i], shape[(i + 1) % shape.Length]);
            return (double)a.X * b.Y - (double)a.Y * b.X;
        })) / 2;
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

    /// <summary>The name of a realm stands on its own land, as deep in it as it gets.</summary>
    [Fact]
    public void Each_realm_has_a_place_for_its_name()
    {
        MapData map = World.Map;
        int[] owners = [.. Enumerable.Range(0, map.Cells.Count).Select(map.OwnerOf)];
        Assert.Equal(owners.Where(o => o != 0).CountBy(o => o).OrderBy(o => o.Key), map.Realms.Select(r => KeyValuePair.Create(r.Id, r.Cells)).OrderBy(r => r.Key));
        int DepthOf(int cell) => Enumerable.Range(1, map.Size).First(d => Enumerable.Range(0, owners.Length)
            .Any(c => owners[c] != owners[cell] && Math.Abs(c % map.Size - cell % map.Size) + Math.Abs(c / map.Size - cell / map.Size) <= d));
        RealmMark largest = map.Realms[0];
        int place = largest.Y * map.Size + largest.X;
        Assert.Equal(largest.Id, owners[place]);
        int depth = DepthOf(place);
        Assert.All(Enumerable.Range(0, owners.Length).Where(c => c % 7 == 0 && owners[c] == largest.Id), c => Assert.True(DepthOf(c) <= depth));
    }

    /// <summary>A card stands below its name, above it at the lower edge, and never leaves the screen.</summary>
    [Fact]
    public void A_card_stays_on_the_screen()
    {
        var screen = new Rectangle(0, 0, 800, 600);
        var card = new Point(340, 120);
        Assert.Equal(new Point(100, 128), NameCards.Place(new Rectangle(100, 100, 60, 20), card, screen));
        Assert.Equal(new Point(460, 572 - 120), NameCards.Place(new Rectangle(700, 580, 60, 20), card, screen));
        Assert.Equal(new Point(0, 0), NameCards.Place(new Rectangle(-5, 50, 60, 20), new Point(340, 580), screen));
    }

    /// <summary>An event is told in the year in which it was, and a long history does not run away from what is being read.</summary>
    [Theory]
    [InlineData(300)]
    [InlineData(1000)]
    public void Years_that_are_played_wait_for_their_news(int last)
    {
        int[] great = [3, 4, 40, 41, 90, 200, 280, 290, .. Enumerable.Range(0, 20).Select(i => 310 + (i * 30)), last];
        var tour = new YearTour(0, last, (after, upTo) => great.Where(y => y > after && y <= upTo).Select(y => new LegendNews(y, null!, null)).FirstOrDefault());
        LegendNews? before = null;
        var told = new List<int>();
        float seconds = 0f;
        while (!tour.IsOver && seconds < 400f)
        {
            tour.Advance(0.05f);
            seconds += 0.05f;
            if (tour.News is { } news)
            {
                if (news != before)
                {
                    told.Add(news.Year);
                    Assert.Equal(news.Year, tour.Year);
                }
                Assert.InRange(tour.Year - news.Year, 0, 15);
            }
            before = tour.News;
        }
        Assert.Equal(last, tour.Year);
        Assert.Equal(great.Where(y => y <= last).Distinct(), told);
    }

    /// <summary>Of two stops that would lie over one another, the first keeps its number.</summary>
    [Fact]
    public void Stops_too_near_to_one_another_share_a_badge()
    {
        Point[] stops = [new(10, 10), new(11, 10), new(30, 10)];
        Assert.Equal([true, false, true], stops.Select((_, i) => MapSheet.HasBadge(stops, i, 4f)));
        Assert.All(stops.Select((_, i) => i), i => Assert.True(MapSheet.HasBadge(stops, i, 40f)));
    }

    /// <summary>The last year of the atlas is the map in the tables, whichever year was shown before, and keeping it changes no history.</summary>
    [Fact]
    public void The_map_can_go_to_any_year()
    {
        var settings = new WorldSettings(7);
        var atlas = new Atlas();
        WorldPackage package = WorldBuilder.Build(settings, Reference.ReadDefinitions(), 300, atlas);
        Assert.Equal(WorldBuilder.Build(settings, Reference.ReadDefinitions(), 300).Manifest.ContentHash, package.Manifest.ContentHash);
        Assert.Equal(300, atlas.EndYear);

        var world = new WorldView(package, atlas);
        MapData map = world.Map;
        int[] Owners() => [.. Enumerable.Range(0, map.Cells.Count).Select(map.OwnerOf)];
        MapMarker[] Markers() => [.. map.Markers.OrderBy(m => m.SiteId)];
        (int[] owners, MapMarker[] markers) = (Owners(), Markers());
        Assert.False(map.Show(atlas, world.Facts, 300)); // already there
        Assert.Equal(markers, Markers());

        Assert.True(map.Show(atlas, world.Facts, 0));
        Assert.True(map.Markers.Count < markers.Length);
        for (int year = 1; year <= 300; year++)
        {
            int[] before = Owners();
            Assert.Equal(map.Show(atlas, world.Facts, year), !before.AsSpan().SequenceEqual(Owners()));
            if (year is 1 or 150)
            {
                // Who owned a site then is in the tables too.
                Assert.All(world.Facts["site_snapshot"].Where(s => s.Number("year") == year && s.Has("owner_entity_id")), s =>
                {
                    Fact site = world.Facts.Get("site", s.Number("site_id"));
                    Assert.Equal(s.Number("owner_entity_id"), map.OwnerOf(site.Number("cell_y") * map.Size + site.Number("cell_x")));
                });
            }
        }
        Assert.Equal(owners, Owners());
        Assert.Equal(markers, Markers());
        map.Show(atlas, world.Facts, 40);
        int[] forty = Owners();
        map.Show(atlas, world.Facts, 200);
        map.Show(atlas, world.Facts, 40);
        Assert.Equal(forty, Owners());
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
                WorldTexts.Summary(World, phrases), WorldTexts.Cell(World, book, new Point(seat.X, seat.Y), seat.SiteId),
                WorldTexts.Cell(World, book, new Point(seat.X, seat.Y), seat.SiteId, isToday: false), WorldTexts.Line(World, book, new Point(seat.X, seat.Y)),
                WorldTexts.Cell(World, book, Point.Zero, null),
            ];
            Assert.All(texts, t => Assert.DoesNotMatch(@"\{\w+\}|\b(ui|event|biome|name|seed)\.\w", t));
        }
    }

    [Fact]
    public void The_last_world_is_remembered()
    {
        var last = new ViewerSave("a \"seed\" of words", Size: 2, Climate: 0, Years: 6, Names: 3, HasEntered: true);
        Assert.Equal(last, ViewerSave.Parse(last.ToText()));
        Assert.All((string?[])[null, "", "{", "[]", "{}", "{\"seed\":7}"], text => Assert.Equal(ViewerSave.First, ViewerSave.Parse(text)));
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
