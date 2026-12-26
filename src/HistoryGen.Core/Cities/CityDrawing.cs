using System.Globalization;
using System.Text;
using HistoryGen.Core.Legends;

namespace HistoryGen.Core.Cities;

/// <summary>Draws the plan of a city as an SVG image, with its history beside it, in the language of a book.</summary>
public sealed class CityDrawing
{
    private const int MapSize = 1600;
    private const int PanelWidth = 640;
    private const int Margin = 44;
    private const string Ink = "#2b2a33";
    private const string Quiet = "#66636b";
    private const string Paper = "#fbf8f1";
    private const string Accent = "#1f4e79";

    /// <summary>The houses of each era, the oldest darkest.</summary>
    private static readonly string[] EraColors = ["#7d2f2b", "#b5533c", "#d98a55", "#ebb98a", "#f3dcc0"];

    private readonly CityPlan _plan;
    private readonly LegendBook _book;
    private readonly StringBuilder _svg = new();

    private CityDrawing(CityPlan plan, LegendBook book) => (_plan, _book) = (plan, book);

    private Facts Facts => _book.Facts;

    private Phrasebook Phrases => _book.Phrases;

    public static string Draw(CityPlan plan, LegendBook book) => new CityDrawing(plan, book).Draw();

    private string Draw()
    {
        string name = _book.NameOf(_plan.Story.Site.Text("name_slots"));
        Line($"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {MapSize + PanelWidth} {MapSize}\" width=\"{MapSize + PanelWidth}\" height=\"{MapSize}\" font-family=\"'Noto Sans SC', 'Noto Sans', 'Segoe UI', sans-serif\">");
        Line($"<title>{Escape(name)}</title>");
        Line($"<rect width=\"100%\" height=\"100%\" fill=\"{Paper}\"/>");
        Line($"<svg width=\"{MapSize}\" height=\"{MapSize}\" viewBox=\"{-_plan.Half} {-_plan.Half} {_plan.Half * 2} {_plan.Half * 2}\">");
        DrawLand();
        DrawCity();
        Line("</svg>");
        (string Title, string[] Lines)[] entries = DrawLabels();
        DrawPanel(name, entries);
        Line("</svg>");
        return _svg.ToString();
    }

    // The map. Lengths are those of the plan, tenths of a metre.

    private void DrawLand()
    {
        (string ground, string[] crops, string tree) = _plan.BiomeKey switch
        {
            "biome.desert" or "biome.savanna" => ("#e6dcb8", new[] { "#d8cb93", "#dfd3a0", "#cfc48c", "#d6c284" }, "#94975a"),
            "biome.tundra" or "biome.glacier" or "biome.mountain" => ("#dfe2da", ["#cfd5c4", "#d5d9c8", "#c7d0bd", "#d9d8c4"], "#7d917c"),
            _ => ("#d3dcb4", ["#c1cf97", "#dcd89f", "#b5c78e", "#cdd6a4"], "#79965e"),
        };
        Line($"<rect x=\"{-_plan.Half}\" y=\"{-_plan.Half}\" width=\"100%\" height=\"100%\" fill=\"{ground}\"/>");
        foreach (IGrouping<int, Field> crop in _plan.Fields.GroupBy(f => f.Tint).OrderBy(g => g.Key))
        {
            Shapes(crop.Select(f => f.Shape), $"fill=\"{crops[crop.Key]}\"");
        }
        Line($"<g fill=\"{tree}\" stroke=\"#57714a\" stroke-width=\"5\">");
        foreach (Spot at in _plan.Trees)
        {
            Line($"<circle cx=\"{at.X}\" cy=\"{at.Y}\" r=\"{34 + (at.X & 15)}\"/>");
        }
        Line("</g>");
        // Water covers half of each line along the shore, which leaves a dark edge on the land.
        Sides(_plan.Shore, "stroke=\"#4d7d92\" stroke-width=\"60\"");
        Shapes(_plan.Water, "fill=\"#9cc3cf\" stroke=\"#9cc3cf\" stroke-width=\"6\"");
        if (_plan.River.Count > 0)
        {
            Sides(_plan.River, $"stroke=\"#4d7d92\" stroke-width=\"{_plan.RiverWidth + 34}\"");
            Sides(_plan.River, $"stroke=\"#9cc3cf\" stroke-width=\"{_plan.RiverWidth}\"");
        }
    }

    private void DrawCity()
    {
        foreach (string style in (ReadOnlySpan<string>)["stroke=\"#a39a80\" stroke-width=\"112\"", "stroke=\"#f6efdc\" stroke-width=\"84\""])
        {
            foreach (Road road in _plan.Roads)
            {
                Line($"<polyline points=\"{Points(road.Line)}\" fill=\"none\" stroke-linejoin=\"round\" {style}/>");
            }
        }
        Shapes(_plan.Wards, "fill=\"#f1e9d6\" stroke=\"#f1e9d6\" stroke-width=\"24\"");
        if (_plan.River.Count > 0)
        {
            Sides(_plan.River, $"stroke=\"#4d7d92\" stroke-width=\"{_plan.RiverWidth + 34}\"");
            Sides(_plan.River, $"stroke=\"#9cc3cf\" stroke-width=\"{_plan.RiverWidth}\"");
        }
        Shapes(_plan.Piers, "fill=\"#8a6b4a\" stroke=\"#4a3a2b\" stroke-width=\"7\"");
        foreach (IGrouping<int, House> era in _plan.Houses.Where(h => !h.IsEmpty).GroupBy(h => h.Era).OrderBy(g => g.Key))
        {
            Shapes(era.Select(h => h.Shape), $"fill=\"{ColorOf(era.Key)}\" stroke=\"#4a2f28\" stroke-width=\"7\" stroke-linejoin=\"round\"");
        }
        Shapes(_plan.Houses.Where(h => h.IsEmpty).Select(h => h.Shape), "fill=\"none\" stroke=\"#a08f7c\" stroke-width=\"7\" stroke-dasharray=\"26 18\"");
        foreach ((Spot place, Spot way) in _plan.Roads.SelectMany(r => r.Bridges).Distinct())
        {
            Shape(Geometry.Rectangle(place, way, _plan.RiverWidth + 150, 120), $"fill=\"#f6efdc\" stroke=\"{Ink}\" stroke-width=\"14\"");
        }
        foreach (Wall wall in _plan.Walls)
        {
            (int width, int tower) = wall.IsOutgrown ? (30, 54) : (52, 96);
            string color = wall.IsOutgrown ? "#77727a" : Ink;
            Sides(wall.Sides, $"stroke=\"{color}\" stroke-width=\"{width}\"");
            foreach (Spot at in wall.Towers)
            {
                Line($"<circle cx=\"{at.X}\" cy=\"{at.Y}\" r=\"{tower / 2}\" fill=\"{color}\"/>");
            }
            foreach ((Spot place, Spot way) in wall.Gates)
            {
                Spot aside = way.Turn().WithLength(95);
                Line($"<circle cx=\"{place.X}\" cy=\"{place.Y}\" r=\"62\" fill=\"#f6efdc\"/>");
                foreach (Spot at in (ReadOnlySpan<Spot>)[place + aside, place - aside])
                {
                    Shape(Geometry.Rectangle(at, way, tower + 24, tower), $"fill=\"{color}\"");
                }
            }
        }
        foreach (Landmark landmark in _plan.Landmarks.Where(l => l.Shapes.Count > 0))
        {
            (string fill, string line) = landmark.Kind switch
            {
                LandmarkKind.Market => ("#c9b48a", "#6e5b3a"),
                LandmarkKind.PlagueField or LandmarkKind.Battlefield => ("#a9a58a", "#6f6b55"),
                _ => (Accent, "#0f2c47"),
            };
            Shapes(landmark.Shapes, $"fill=\"{fill}\" stroke=\"{line}\" stroke-width=\"14\" stroke-linejoin=\"round\"");
            Shapes(landmark.Shapes, $"fill=\"{fill}\"");
        }
    }

    // Labels. Lengths are those of the image from here on.

    private int X(Spot at) => (int)((at.X + (long)_plan.Half) * MapSize / (_plan.Half * 2));

    private int Y(Spot at) => (int)((at.Y + (long)_plan.Half) * MapSize / (_plan.Half * 2));

    /// <summary>Numbers on the map, and the names of quarters and roads where there is room for them.</summary>
    /// <returns>What each number stands for, from 1.</returns>
    private (string Title, string[] Lines)[] DrawLabels()
    {
        var entries = new List<(string, string[])>();
        var used = new List<(int Left, int Top, int Right, int Bottom)>();
        var numbers = new List<(int X, int Y, int Number)>();
        void Number(Spot at, string title, string[] lines)
        {
            entries.Add((title, lines));
            int x = Math.Clamp(X(at), 30, MapSize - 30);
            int y = Math.Clamp(Y(at), 30, MapSize - 30);
            numbers.Add((x, y, entries.Count));
            used.Add((x - 18, y - 18, x + 18, y + 18));
        }
        foreach (Landmark landmark in _plan.Landmarks)
        {
            (string title, string[] lines) = Describe(landmark);
            // Above the building, not on it.
            int top = landmark.Kind is LandmarkKind.Market or LandmarkKind.Castle || landmark.Shapes.Count == 0 ? landmark.Place.Y
                : landmark.Shapes.Min(s => s.Min(p => p.Y)) - 19 * _plan.Half * 2 / MapSize;
            Number(landmark.Place with { Y = landmark.Kind == LandmarkKind.Castle ? top - 300 : top }, title, lines);
        }
        foreach (Wall wall in _plan.Walls.Where(w => w.Sides.Count > 0))
        {
            // On the longest piece, away from the gates.
            (Spot a, Spot b) = wall.Sides.MaxBy(s => (s.To - s.From).SquaredLength);
            Number(new Spot((a.X + b.X) / 2, (a.Y + b.Y) / 2), Phrases[wall.IsOutgrown ? "city.old_wall" : "city.wall"],
                [Phrases.Fill("city.wall_about", ("year", wall.Year), ("people", Phrases.Number(_plan.Story.PeopleIn(wall.Year))))]);
        }
        foreach (Road road in _plan.Roads)
        {
            string text = Phrases.Fill("city.road", ("name", _book.NameOf(Facts.Get("site", road.Site).Text("name_slots"))));
            Spot end = road.Line.First(p => Math.Max(Math.Abs(p.X), Math.Abs(p.Y)) < _plan.Half * 93 / 100);
            Label(end, text, 21, "font-style=\"italic\"", used);
        }
        foreach (Quarter quarter in _plan.Quarters.OrderByDescending(q => q.Wards).ThenByDescending(q => q.People))
        {
            Label(quarter.Place, LegendBook.Capitalize(Phrases[quarter.Key]), 19, "font-weight=\"600\"", used);
        }
        foreach ((int x, int y, int number) in numbers)
        {
            Badge(x, y, number);
        }
        DrawScale();
        return [.. entries];
    }

    private void Badge(int x, int y, int number)
    {
        Line($"<circle cx=\"{x}\" cy=\"{y}\" r=\"15\" fill=\"{Paper}\" stroke=\"{Accent}\" stroke-width=\"2.5\"/>");
        Text(x, y + 6, number.ToString(CultureInfo.InvariantCulture), 17, $"fill=\"{Accent}\" font-weight=\"700\" text-anchor=\"middle\"");
    }

    /// <summary>A name on the map, unless it would cover another.</summary>
    private void Label(Spot at, string text, int size, string style, List<(int Left, int Top, int Right, int Bottom)> used)
    {
        int half = WidthOf(text, size) / 2 + 4;
        int x = Math.Clamp(X(at), half + 8, MapSize - half - 8);
        foreach (int shift in (ReadOnlySpan<int>)[0, 24, -24, 44, -44])
        {
            int y = Math.Clamp(Y(at) + shift, 30, MapSize - 20);
            (int Left, int Top, int Right, int Bottom) box = (x - half, y - size, x + half, y + 6);
            if (used.Any(u => u.Left < box.Right && box.Left < u.Right && u.Top < box.Bottom && box.Top < u.Bottom))
            {
                continue;
            }
            used.Add(box);
            Text(x, y, text, size, $"{style} fill=\"{Ink}\" text-anchor=\"middle\" stroke=\"{Paper}\" stroke-width=\"5\" stroke-linejoin=\"round\" paint-order=\"stroke\"");
            return;
        }
    }

    private void DrawScale()
    {
        int metres = _plan.Half > 6000 ? 200 : 100;
        int length = metres * 10 * MapSize / (_plan.Half * 2);
        int y = MapSize - 34;
        Line($"<rect x=\"24\" y=\"{y - 34}\" width=\"{length + 32}\" height=\"52\" rx=\"4\" fill=\"{Paper}\" fill-opacity=\"0.9\"/>");
        Line($"<path d=\"M40 {y - 4}v10h{length}v-10\" fill=\"none\" stroke=\"{Ink}\" stroke-width=\"2.5\"/>");
        Text(40 + length / 2, y - 12, Phrases.Fill("city.metres", ("number", metres)), 17, $"fill=\"{Ink}\" text-anchor=\"middle\"");
    }

    // The panel.

    private void DrawPanel(string name, (string Title, string[] Lines)[] entries)
    {
        CityStory story = _plan.Story;
        int left = MapSize + Margin;
        int width = PanelWidth - Margin * 2;
        int y = 92;
        Text(left - 2, y, name, 62, $"fill=\"{Ink}\" font-weight=\"700\"");
        if (story.Realm is { } realm)
        {
            y += 40;
            Text(left, y, Phrases.Fill(story.IsCapital ? "city.capital" : "city.belongs", ("realm", _book.Display("entity", realm.Number("entity_id")))), 23, $"fill=\"{Ink}\"");
        }
        y += 32;
        Text(left, y, Phrases.Fill("city.people", ("people", Phrases.Number(story.PeopleNow)), ("year", Facts.EndYear)), 23, $"fill=\"{Quiet}\"");
        y = DrawGrowth(left, y + 52, width);
        // The list is as large as the room allows.
        foreach (int size in (ReadOnlySpan<int>)[20, 18, 17, 16, 15, 14])
        {
            var list = new List<(int Number, string Title, string[] Lines)>();
            int height = 0;
            foreach (((string title, string[] lines), int i) in entries.Select((e, i) => (e, i)))
            {
                string[] wrapped = [.. lines.SelectMany(l => Wrap(l, size, width - 44))];
                list.Add((i + 1, title, wrapped));
                height += size * 14 / 10 + wrapped.Length * (size * 13 / 10) + size * 7 / 10;
            }
            if (y + height > MapSize - 30 && size > 14)
            {
                continue;
            }
            foreach ((int number, string title, string[] lines) in list)
            {
                y += size * 14 / 10;
                Badge(left + 15, y - size * 35 / 100, number);
                Text(left + 44, y, title, size, $"fill=\"{Ink}\" font-weight=\"700\"");
                foreach (string line in lines)
                {
                    y += size * 13 / 10;
                    Text(left + 44, y, line, size, $"fill=\"{Quiet}\"");
                }
                y += size * 7 / 10;
            }
            break;
        }
    }

    /// <summary>The number of people through the years, in the colours of the eras. It is also the key to them.</summary>
    private int DrawGrowth(int left, int y, int width)
    {
        IReadOnlyList<(int Year, int People)> people = _plan.Story.People;
        if (people.Count < 2)
        {
            return y;
        }
        const int Height = 130;
        Text(left, y, Phrases["city.growth"], 20, $"fill=\"{Ink}\" font-weight=\"700\"");
        y += 26;
        foreach (string line in Wrap(Phrases["city.growth_about"], 17, width))
        {
            Text(left, y, line, 17, $"fill=\"{Quiet}\"");
            y += 23;
        }
        int top = y + 14;
        int bottom = top + Height;
        int years = people[^1].Year - people[0].Year;
        int most = Math.Max(1, people.Max(p => p.People));
        int At(int year) => left + (year - people[0].Year) * width / years;
        for (int era = 0; era < _plan.Eras.Count; era++)
        {
            int from = Math.Max(_plan.Eras[era], people[0].Year);
            int to = era + 1 < _plan.Eras.Count ? _plan.Eras[era + 1] : people[^1].Year;
            IEnumerable<string> points = people.Where(p => p.Year >= from && p.Year <= to).Select(p => $"{At(p.Year)} {bottom - (int)((long)p.People * Height / most)}");
            Line($"<path d=\"M{At(from)} {bottom}L{string.Join('L', points)}L{At(to)} {bottom}Z\" fill=\"{ColorOf(era)}\"/>");
        }
        (int peak, int high) = people.MaxBy(p => p.People);
        Text(Math.Clamp(At(peak), left + 40, left + width - 34), top - 4, Phrases.Number(high), 15, $"fill=\"{Quiet}\" text-anchor=\"middle\"");
        Line($"<path d=\"M{left} {bottom}h{width}\" stroke=\"{Ink}\" stroke-width=\"1.5\"/>");
        y = bottom + 30;
        int x = left;
        for (int era = 0; era < _plan.Eras.Count; era++)
        {
            string text = _plan.Eras.Count == 1 ? Phrases.Fill("city.era", ("from", people[0].Year), ("to", people[^1].Year))
                : era == 0 ? Phrases.Fill("city.era_first", ("year", _plan.Eras[1]))
                : era + 1 == _plan.Eras.Count ? Phrases.Fill("city.era_last", ("year", _plan.Eras[era]))
                : Phrases.Fill("city.era", ("from", _plan.Eras[era]), ("to", _plan.Eras[era + 1]));
            Key(text, $"fill=\"{ColorOf(era)}\" stroke=\"#4a2f28\"");
        }
        if (_plan.Houses.Any(h => h.IsEmpty))
        {
            Key(Phrases["city.empty"], "fill=\"none\" stroke=\"#a08f7c\" stroke-dasharray=\"4 3\"");
        }
        return y + 28;

        void Key(string text, string style)
        {
            int room = 24 + WidthOf(text, 17) + 18;
            if (x + room > left + width + 18)
            {
                x = left;
                y += 26;
            }
            Line($"<rect x=\"{x}\" y=\"{y - 14}\" width=\"16\" height=\"16\" {style}/>");
            Text(x + 24, y, text, 17, $"fill=\"{Ink}\"");
            x += room;
        }
    }

    // What history says about each landmark.

    private (string Title, string[] Lines) Describe(Landmark landmark)
    {
        CityStory story = _plan.Story;
        Fact? cause = landmark.Event == 0 ? null : Facts.Get("event", landmark.Event);
        string Party(string role, string kind) => cause is not null && story.PartyOf(cause, role) is { } id ? _book.Display(kind, id) : "";
        string realm = story.Realm is { } owner ? _book.Display("entity", owner.Number("entity_id")) : "";
        int year = cause?.Number("year") ?? 0;
        switch (landmark.Kind)
        {
            case LandmarkKind.Market:
                var lines = new List<string>();
                if (cause is not null)
                {
                    lines.Add(Phrases.Fill("city.market_about", ("ago", When(cause))));
                }
                if (story.Events("event.site_sacked").LastOrDefault() is { } sack && story.PartyOf(sack, "attacker") is { } attacker)
                {
                    lines.Add(LegendBook.Capitalize(Phrases.Fill("city.sacked", ("attacker", _book.Display("entity", attacker)), ("ago", When(sack)))));
                }
                return (Phrases["city.market"], [.. lines]);
            case LandmarkKind.Castle:
                return (Phrases["city.castle"], [story.CapitalSince is > 0 and var since
                    ? Phrases.Fill("city.castle_about", ("realm", realm), ("year", since)) : Phrases.Fill("city.castle_old", ("realm", realm))]);
            case LandmarkKind.Temple or LandmarkKind.Hall:
                string builder = Party("ruler", "figure");
                Fact? faith = Facts["realm_faith"].LastOrDefault(f => story.Realm is { } r && f.Number("entity_id") == r.Number("entity_id") && f.Number("year") <= year);
                return (landmark.Kind == LandmarkKind.Hall ? Phrases["city.hall"] : faith is null ? Phrases["city.temple"]
                    : Phrases.Fill("city.temple_of", ("faith", _book.Display("entity", faith.Number("faith_entity_id")))),
                    [builder == "" ? Phrases.Fill("city.built", ("year", year)) : Phrases.Fill("city.built_by", ("year", year), ("name", builder))]);
            case LandmarkKind.Guild:
                return (LegendBook.Capitalize(_book.Display("entity", landmark.Entity)),
                    cause is null ? [] : [Phrases.Fill("city.guild_about", ("year", year), ("name", Party("figure", "figure")))]);
            case LandmarkKind.University:
                return (Phrases["city.university"], [Phrases.Fill("city.university_about", ("number", WorkersOf("occupation.professor")))]);
            case LandmarkKind.Shrine:
                return (Phrases.Fill("city.shrine", ("name", Party("figure", "figure"))), [Phrases.Fill("city.shrine_about", ("year", year))]);
            case LandmarkKind.Harbour:
                return (Phrases["city.harbour"], [Phrases.Fill("city.harbour_about",
                    ("number", WorkersOf("occupation.boatwright", "occupation.navigator", "occupation.fisher")))]);
            case LandmarkKind.PlagueField:
                Fact[] plagues = [.. story.Events("event.plague").Where(e => e.Number("year") > 0)];
                return (Phrases["city.plague"], [Phrases.Fill("city.plague_about", ("count", plagues.Length), ("year", year))]);
            default:
                return (Phrases["city.battlefield"], [Phrases.Fill("city.battlefield_about", ("year", year), ("victor", Party("victor", "entity")),
                    ("loser", Party("loser", "entity")), ("number", Phrases.Number(cause!.Json("params_json").GetProperty("casualties").GetInt32())))]);
        }
    }

    private string When(Fact e) => _book.DateOf(e);

    private string WorkersOf(params string[] trades) => Phrases.Number(_plan.Story.Trades.Where(t => trades.Contains(t.Key)).Sum(t => t.Workers));

    // SVG.

    private string ColorOf(int era) => _plan.Eras.Count switch
    {
        1 => EraColors[1],
        2 => EraColors[era * 2 + 1],
        3 => EraColors[era + 1],
        _ => EraColors[era],
    };

    private void Line(string text) => _svg.Append(text).Append('\n');

    private void Shapes(IEnumerable<Spot[]> shapes, string style)
    {
        string path = string.Concat(shapes.Select(s => $"M{Points(s)}Z"));
        if (path != "")
        {
            Line($"<path d=\"{path}\" {style}/>");
        }
    }

    private void Shape(Spot[] shape, string style) => Shapes([shape], style);

    private void Sides(IEnumerable<(Spot From, Spot To)> sides, string style) =>
        Line($"<path d=\"{string.Concat(sides.Select(s => $"M{Points([s.From, s.To])}"))}\" fill=\"none\" stroke-linecap=\"round\" {style}/>");

    private static string Points(Spot[] line) => string.Join(' ', line.Select(p => $"{p.X},{p.Y}"));

    private void Text(int x, int y, string text, int size, string style) =>
        Line($"<text x=\"{x}\" y=\"{y}\" font-size=\"{size}\" {style}>{Escape(text)}</text>");

    private static string Escape(string text) => text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");

    /// <summary>About how wide a text is. SVG cannot break lines itself, and Core knows no fonts.</summary>
    private static int WidthOf(string text, int size) => text.Sum(c => c switch
    {
        >= '\u2e80' => 100,
        'i' or 'l' or 'j' or 't' or 'f' or 'r' or 'I' or '.' or ',' or ' ' or '\'' => 33,
        'm' or 'w' or 'M' or 'W' => 87,
        >= 'A' and <= 'Z' => 67,
        _ => 57,
    }) * size / 100;

    private static List<string> Wrap(string text, int size, int width)
    {
        var lines = new List<string>();
        var line = new StringBuilder();
        // Chinese can break after any character, the others only after a space.
        foreach (string word in System.Text.RegularExpressions.Regex.Split(text, "(?<= )|(?<=[\u2e80-\uffff])(?![，。；、）])"))
        {
            if (line.Length > 0 && WidthOf((line + word).TrimEnd(), size) > width)
            {
                lines.Add(line.ToString().TrimEnd());
                line.Clear();
            }
            line.Append(word);
        }
        lines.Add(line.ToString().TrimEnd());
        return lines;
    }
}
