using System.Globalization;
using HistoryGen.Core.Legends;
using HistoryGen.Core.World;
using Microsoft.Xna.Framework;

namespace Client.Screens;

/// <summary>The texts beside the map, in the language of a book.</summary>
public static class WorldTexts
{
    /// <summary>How long it took to make the world, for whoever looked away meanwhile.</summary>
    public static string MadeIn(int years, TimeSpan time, Phrasebook phrases)
    {
        int seconds = Math.Max(1, (int)Math.Round(time.TotalSeconds));
        string length = seconds < 60
            ? phrases.Fill("ui.seconds", ("seconds", seconds))
            : phrases.Fill("ui.minutes", ("minutes", seconds / 60), ("seconds", seconds % 60));
        return phrases.Fill("ui.made_in", ("years", years), ("time", length));
    }

    /// <summary>How large the world is, in land and in history.</summary>
    public static string Summary(WorldView world, Phrasebook phrases)
    {
        Facts facts = world.Facts;
        int living = facts.LivingRealms.Count();
        int NumberOf(string name) => world.Package.Manifest.WorldStats[name]!.GetValue<int>();
        string land = phrases.Fill("ui.world_summary",
                ("regions", NumberOf("regions")), ("lakes", NumberOf("lakes")), ("rivers", NumberOf("river_cells")),
                ("deposits", phrases.Number(world.Package.Manifest.WorldStats["deposits"]!.AsObject().Sum(d => d.Value!.GetValue<int>()))));
        string history = phrases.Fill("ui.history_summary",
                ("civs", living), ("fallen", facts.Realms.Count() - living), ("sites", facts["site"].Count),
                ("figures", phrases.Number(facts["figure"].Count)), ("events", phrases.Number(facts["event"].Count)));
        return $"{history}\n{land}";
    }

    public static string Hint(Phrasebook phrases) => $"{phrases["ui.cell_hint"]}\n{phrases["ui.click_site"]}\n\n{phrases["ui.map_key"]}";

    /// <summary>What matters most about a place, in one line. Of the sea, how deep it is.</summary>
    public static string Line(WorldView world, LegendBook book, Point place)
    {
        int index = place.Y * world.Map.Size + place.X;
        GridCell cell = world.Map.Cells[index];
        Fact? region = world.Facts["region"].FirstOrDefault(r => r.Number("region_id") == cell.RegionId);
        string text = book.Phrases.Fill(
            world.Map.WaterOf(index) switch { Water.Ocean => "ui.cell_sea", Water.Lake => "ui.cell_lake", _ => "ui.cell_land" },
            ("region", region is null ? "" : book.NameOf(region.Text("name_slots"))), ("biome", book.Phrases[world.Land.Biomes[cell.BiomeId].Key]),
            ("depth", book.Phrases.Number(Math.Max(1, -cell.Elevation))), ("elevation", book.Phrases.Number(cell.Elevation)), ("temperature", cell.Temperature));
        return world.Map.OwnerOf(index) is > 0 and var owner ? $"{text}, {book.Display("entity", owner)}" : text;
    }

    /// <summary>Everything about one cell. Who lives there comes before the land, for most who ask want to know that.</summary>
    /// <param name="site">The site there in the year that the map shows, if there is one.</param>
    /// <param name="isToday">Whether that is the last year. How a site was before is not told.</param>
    public static string Cell(WorldView world, LegendBook book, Point place, int? site, bool isToday = true)
    {
        Phrasebook phrases = book.Phrases;
        int index = place.Y * world.Map.Size + place.X;
        GridCell cell = world.Map.Cells[index];
        if (world.Map.WaterOf(index) != Water.Land)
        {
            return Line(world, book, place);
        }
        string[] found = [.. world.Land.Resources.Where(r => (cell.ResourceMask & (1u << r.Bit)) != 0).Select(r => phrases[r.Key])];
        Fact? region = world.Facts["region"].FirstOrDefault(r => r.Number("region_id") == cell.RegionId);
        string land = phrases.Fill("ui.cell_info",
            ("x", place.X), ("y", place.Y),
            ("biome", phrases[world.Land.Biomes[cell.BiomeId].Key]),
            ("region", region is null ? "" : book.NameOf(region.Text("name_slots"))),
            ("elevation", cell.Elevation), ("temperature", cell.Temperature), ("rainfall", cell.Rainfall),
            ("river", (cell.RiverFlow / 10m).ToString("0.0", CultureInfo.InvariantCulture)),
            ("fertility", cell.Fertility), ("drainage", cell.Drainage),
            ("geology", phrases[world.Land.Geology[cell.GeologyId].Key]),
            ("resources", found.Length == 0 ? "-" : phrases.Join(found)),
            ("savagery", cell.Savagery), ("strangeness", cell.Strangeness));
        string text = "";
        if (site is { } id)
        {
            text += (isToday ? book.TellSite(world.Facts.Get("site", id)) : phrases.Fill("ui.cell_site", ("site", book.Display("site", id)))) + "\n";
        }
        if (world.Map.OwnerOf(index) is > 0 and var owner)
        {
            text += phrases.Fill("ui.cell_realm", ("civ", book.Display("entity", owner))) + "\n";
        }
        return text == "" ? land : text + "\n" + land;
    }
}
