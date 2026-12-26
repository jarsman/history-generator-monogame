namespace HistoryGen.Core.Legends;

/// <summary>The legends of a whole world as one Markdown text.</summary>
public static class LegendDocument
{
    /// <summary>Less important events of the chronicle are left out.</summary>
    private const int MinImportance = 40;

    private const int Lives = 8;

    private const int Tales = 3;

    private const int AllTales = 12;

    private const int AllSagas = 3;

    /// <param name="seed">For the title.</param>
    public static string Write(LegendBook book, long seed)
    {
        Phrasebook phrases = book.Phrases;
        (string, Word) year = ("year", book.Facts.EndYear);
        var lines = new List<string> { $"# {phrases["ui.legends"]} {seed}\n" };

        void AddSection(string heading, IEnumerable<string> items)
        {
            string gap = lines.Count > 1 ? "\n" : "";
            lines.Add($"{gap}## {phrases.Fill(heading, year)}\n");
            lines.AddRange(items.Select(i => "- " + i));
        }

        AddSection("ages.title", book.TellAges());
        IReadOnlyList<Tale> tales = book.FindTales(Tales);
        if (tales.Count > 0)
        {
            AddSection("legends.tales", []);
            lines.Add(string.Join("\n\n", book.FindSagas(1).Select(book.Tell).Concat(book.FindOaths().Select(book.Tell)).Concat(tales.Select(book.Tell)).Select(Write)));
        }
        AddSection("ui.realms_end", book.TellRealms());
        AddSection("ui.courts", book.TellCourts());
        AddSection("ui.economy", book.TellTreasuries());
        AddSection("ui.wild", book.TellWild());
        AddSection("ui.disasters", book.TellDisasters());
        AddSection("ui.faiths", book.TellFaiths());
        if (book.Facts["cultivator"].Count > 0)
        {
            AddSection("ui.cultivators", book.TellCultivators());
        }
        AddSection("ui.work", book.TellWork());
        AddSection("ui.tech", book.TellKnowledge());
        AddSection("ui.trade_routes", book.TellTrade());
        if (book.Facts.OriginEvents.Any())
        {
            AddSection("legends.origins", book.Facts.OriginEvents.Select(book.Tell));
        }
        AddSection("ui.chronicle", []);
        lines.Add(book.TellChronicle());
        AddSection("ui.seeds_start", book.TellSeedOutcomes());
        AddSection("ui.seeds_end", book.TellOpenSeeds());
        AddSection("ui.filter_chronicle",
            book.Facts.ChronicleEvents.Where(e => e.Number("importance") >= MinImportance).Select(book.Tell));
        AddSection("ui.lives", []);
        lines.Add(phrases.Fill("ui.lives_intro", ("years", book.Facts.EndYear)));
        foreach (Life life in book.NotableFigures(Lives).Select(book.TellLife))
        {
            lines.Add($"\n### {life.Title}\n");
            lines.AddRange(life.Lines);
            lines.Add($"\n{phrases["ui.life_deeds"]}\n");
            lines.AddRange(life.Deeds.Select(d => "- " + d));
        }
        return string.Join('\n', lines) + "\n";
    }

    /// <summary>Only the tales of a world, but more of them, and the outlines of its novels first.</summary>
    /// <param name="seed">For the title.</param>
    public static string WriteTales(LegendBook book, long seed) =>
        $"# {book.Phrases["legends.tales"]} {seed}\n\n{string.Join("\n\n", book.FindNovels().Select(book.Tell).Concat(book.FindSagas(AllSagas).Select(book.Tell))
            .Concat(book.FindOaths().Select(book.Tell)).Concat(book.FindTales(AllTales).Select(book.Tell)).Select(Write))}\n";

    private static string Write(TaleText tale)
    {
        List<string> lines = [$"### {tale.Title}\n", string.Join("  \n", tale.About)];
        foreach (TalePart part in tale.Parts)
        {
            lines.Add($"\n#### {part.Heading}\n");
            lines.AddRange(part.Lines.Select(l => "- " + l.Text));
        }
        return string.Join('\n', lines);
    }
}
