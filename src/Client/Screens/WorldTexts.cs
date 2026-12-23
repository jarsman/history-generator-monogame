using System.Globalization;
using Client.Ui;
using HistoryGen.Core.Legends;
using HistoryGen.Core.World;
using Microsoft.Xna.Framework;

namespace Client.Screens;

/// <summary>What the legends beside the map tell.</summary>
public enum LegendFilter
{
    Major,
    All,
    Chronicle,
    Backstory,

    /// <summary>Everything about one realm.</summary>
    Realm,
}

/// <summary>The texts beside the map, in the language of a book.</summary>
public static class WorldTexts
{
    /// <summary>Events at least this important are major.</summary>
    private const int Major = 45;

    /// <summary>The world, or a part of it.</summary>
    /// <param name="realm">Which one, if the filter is Realm.</param>
    /// <param name="site">A site to tell about first.</param>
    public static IReadOnlyList<TextBlock> Legends(LegendBook book, LegendFilter filter, int? realm, int? site)
    {
        Phrasebook phrases = book.Phrases;
        (string, Word) year = ("year", book.Facts.EndYear);
        var blocks = new List<TextBlock>();
        void AddHeading(string text) => blocks.Add(new TextBlock(TextStyle.Heading, text));
        void AddItems(IEnumerable<string> items) => blocks.AddRange(items.Select(i => new TextBlock(TextStyle.Item, i)));

        if (site is { } id)
        {
            AddHeading(phrases.Fill("ui.site_history", ("site", book.Display("site", id))));
            blocks.Add(new TextBlock(TextStyle.Body, book.TellSite(book.Facts.Get("site", id))));
            AddItems(book.Facts.Events(site: id).Select(book.Tell));
        }
        if (filter is LegendFilter.Major or LegendFilter.All or LegendFilter.Chronicle)
        {
            AddHeading(phrases.Fill("ui.realms_end", year));
            AddItems(book.TellRealms());
            AddHeading(phrases["ui.chronicle"]);
            blocks.Add(new TextBlock(TextStyle.Body, book.TellChronicle()));
            AddHeading(phrases.Fill("ui.seeds_end", year));
            AddItems(book.TellOpenSeeds());
        }
        AddHeading(phrases[filter == LegendFilter.Chronicle ? "ui.chronicle" : "ui.history"]);
        AddItems(book.Facts.Events(filter == LegendFilter.Major ? Major : 0, realm)
            .Where(e => filter switch
            {
                LegendFilter.Chronicle => e.Number("era") == 1,
                LegendFilter.Backstory => e.Number("era") == 0,
                _ => true,
            })
            .Select(book.Tell));
        return blocks;
    }

    /// <summary>How large the world is, in land and in history.</summary>
    public static string Summary(WorldView world, Phrasebook phrases)
    {
        Facts facts = world.Facts;
        int living = facts.LivingRealms.Count();
        int NumberOf(string name) => world.Package.Manifest.WorldStats[name]!.GetValue<int>();
        return phrases.Fill("ui.world_summary",
                ("regions", NumberOf("regions")), ("lakes", NumberOf("lakes")), ("rivers", NumberOf("river_cells")),
                ("deposits", world.Package.Manifest.WorldStats["deposits"]!.AsObject().Sum(d => d.Value!.GetValue<int>())))
            + "\n"
            + phrases.Fill("ui.history_summary",
                ("civs", living), ("fallen", facts.Realms.Count() - living), ("sites", facts["site"].Count),
                ("figures", facts["figure"].Count), ("events", facts["event"].Count));
    }

    public static string Hint(Phrasebook phrases) => $"{phrases["ui.cell_hint"]}\n{phrases["ui.click_site"]}\n\n{phrases["ui.map_key"]}";

    /// <summary>Everything about one cell.</summary>
    public static string Cell(WorldView world, LegendBook book, Point place)
    {
        Phrasebook phrases = book.Phrases;
        int index = place.Y * world.Map.Size + place.X;
        GridCell cell = world.Map.Cells[index];
        string[] found = [.. world.Land.Resources.Where(r => (cell.ResourceMask & (1u << r.Bit)) != 0).Select(r => phrases[r.Key])];
        Fact? region = world.Facts["region"].FirstOrDefault(r => r.Number("region_id") == cell.RegionId);
        string text = phrases.Fill("ui.cell_info",
            ("x", place.X), ("y", place.Y),
            ("biome", phrases[world.Land.Biomes[cell.BiomeId].Key]),
            ("region", region is null ? "" : book.NameOf(region.Text("name_slots"))),
            ("elevation", cell.Elevation), ("temperature", cell.Temperature), ("rainfall", cell.Rainfall),
            ("river", (cell.RiverFlow / 10m).ToString("0.0", CultureInfo.InvariantCulture)),
            ("fertility", cell.Fertility), ("drainage", cell.Drainage),
            ("geology", phrases[world.Land.Geology[cell.GeologyId].Key]),
            ("resources", found.Length == 0 ? "-" : phrases.Join(found)),
            ("savagery", cell.Savagery), ("strangeness", cell.Strangeness));
        if (world.Map.OwnerOf(index) is > 0 and var owner)
        {
            text += "\n" + phrases.Fill("ui.cell_realm", ("civ", book.Display("entity", owner)));
        }
        if (world.Facts.SiteNear(place.X, place.Y) is { } site)
        {
            text += "\n" + book.TellSite(site);
        }
        return text;
    }
}
