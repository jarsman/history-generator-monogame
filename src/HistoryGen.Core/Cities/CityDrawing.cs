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

    private readonly CityPlan _plan;
    private readonly LegendBook _book;
    private readonly CityLegend _legend;
    private readonly StringBuilder _svg = new();

    private CityDrawing(CityPlan plan, LegendBook book) => (_plan, _book, _legend) = (plan, book, new CityLegend(plan, book));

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
        ground = _plan.Style == PlanStyle.Grove ? "#b9cb94" : ground;
        Line($"<rect x=\"{-_plan.Half}\" y=\"{-_plan.Half}\" width=\"100%\" height=\"100%\" fill=\"{(_plan.Style == PlanStyle.Hall ? "#6d6763" : ground)}\"/>");
        Shapes(_plan.Open, "fill=\"#4a4542\" stroke=\"#4a4542\" stroke-width=\"70\"");
        Shapes(_plan.Open, $"fill=\"{ground}\" stroke=\"{ground}\" stroke-width=\"6\"");
        foreach (IGrouping<int, Field> crop in _plan.Fields.GroupBy(f => f.Tint).OrderBy(g => g.Key))
        {
            Shapes(crop.Select(f => f.Shape), $"fill=\"{crops[crop.Key]}\"");
        }
        if (_plan.Style == PlanStyle.Camp)
        {
            Shapes(_plan.Fields.Select(f => f.Shape), "fill=\"none\" stroke=\"#6b4b32\" stroke-width=\"16\"");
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
        if (_plan.Style == PlanStyle.Hall)
        {
            Sides(_plan.Paths, "stroke=\"#35302e\" stroke-width=\"62\"");
            Sides(_plan.Paths, "stroke=\"#a99d8b\" stroke-width=\"42\"");
            Shapes(_plan.Wards, "fill=\"none\" stroke=\"#35302e\" stroke-width=\"30\"");
        }
        Marks(MarkKind.Ore, "fill=\"#e2b83c\" stroke=\"#6e5b3a\" stroke-width=\"5\"");
        Shapes(_plan.Wards, _plan.Style == PlanStyle.Hall ? "fill=\"#e4dac6\"" : _plan.Style == PlanStyle.Grove ? "fill=\"#dbe3b8\"" : "fill=\"#f1e9d6\" stroke=\"#f1e9d6\" stroke-width=\"24\"");
        Marks(MarkKind.Canopy, "fill=\"#6f9a5c\" stroke=\"#456640\" stroke-width=\"10\"");
        if (_plan.Style == PlanStyle.Grove)
        {
            Sides(_plan.Paths, "stroke=\"#4a3a2b\" stroke-width=\"30\"");
            Sides(_plan.Paths, "stroke=\"#d9b98a\" stroke-width=\"18\"");
        }
        Marks(MarkKind.Trunk, "fill=\"#6b4b32\" stroke=\"#3f2c1e\" stroke-width=\"8\"");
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
            string color = _plan.ColorOf(wall);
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
        Marks(MarkKind.Fire, "fill=\"#e8863a\" stroke=\"#8c3a1c\" stroke-width=\"9\"");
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
        foreach (CityEntry entry in _legend.Entries)
        {
            Number(entry.Place, entry.Title, [.. entry.Lines]);
        }
        foreach (CityLabel label in _legend.Labels)
        {
            Label(label.Place, label.Text, label.IsRoad ? 21 : 19, label.IsRoad ? "font-style=\"italic\"" : "font-weight=\"600\"", used);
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
        foreach (string line in Wrap(_legend.AboutColors, 17, width))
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
            Key(_legend.NameOfEra(era), $"fill=\"{ColorOf(era)}\" stroke=\"#4a2f28\"");
        }
        if (_plan.Houses.Any(h => h.IsEmpty))
        {
            Key(_legend.NameOfEmpty, "fill=\"none\" stroke=\"#a08f7c\" stroke-dasharray=\"4 3\"");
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

    // SVG.

    private string ColorOf(int era) => _plan.ColorOf(era);

    private void Line(string text) => _svg.Append(text).Append('\n');

    private void Shapes(IEnumerable<Spot[]> shapes, string style)
    {
        string path = string.Concat(shapes.Select(s => $"M{Points(s)}Z"));
        if (path != "")
        {
            Line($"<path d=\"{path}\" {style}/>");
        }
    }

    private void Marks(MarkKind kind, string style)
    {
        foreach (Mark mark in _plan.Marks.Where(m => m.Kind == kind))
        {
            Line($"<circle cx=\"{mark.Place.X}\" cy=\"{mark.Place.Y}\" r=\"{mark.Radius}\" {style}/>");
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
