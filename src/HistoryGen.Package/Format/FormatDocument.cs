using System.Globalization;
using System.Text;
using HistoryGen.Core.Definitions;
using HistoryGen.Core.Legends;
using HistoryGen.Core.Schema;

namespace HistoryGen.Package.Format;

/// <summary>Writes docs/world-format.md, the reference for those who make a game with a world.</summary>
/// <remarks>Everything in it comes from the schema, the notes, the vocabulary, the English texts and a real world, so it cannot fall behind.</remarks>
public sealed class FormatDocument
{
    /// <summary>More values than this are only in docs/world-format.json.</summary>
    private const int MostValues = 14;

    private const string English = "en";

    private readonly Vocabulary _vocabulary;
    private readonly WorldPackage _example;
    private readonly IReadOnlyDictionary<string, Phrasebook> _phrases;
    private readonly StringBuilder _output = new();

    private FormatDocument(Vocabulary vocabulary, WorldPackage example, IReadOnlyDictionary<string, Phrasebook> phrases) =>
        (_vocabulary, _example, _phrases) = (vocabulary, example, phrases);

    /// <param name="example">The world that the example is taken from.</param>
    /// <param name="phrases">The texts of every language, by its code.</param>
    public static string Write(Vocabulary vocabulary, WorldPackage example, IReadOnlyDictionary<string, Phrasebook> phrases)
    {
        var document = new FormatDocument(vocabulary, example, phrases);
        document.AddIntroduction();
        document.AddFiles();
        document.AddTables();
        document.AddSentences();
        document.AddShapes("Events", "What each type of event says in English, who takes part in it, and its details in `params_json`.", vocabulary.Events);
        document.AddShapes("Story seeds", "Open tensions that a game can pick up. The parties are in `story_seed_party`.", vocabulary.StorySeeds);
        document.AddContinuing();
        document.AddRecipes();
        return document._output.ToString();
    }

    private void AddIntroduction() => Add($"""
        # World format {WorldSchema.FormatVersion}

        <!-- Written by "historygen format docs". Do not edit it: change SchemaNotes.cs, or the texts in locale/. -->

        A world is a folder that a game can read without this generator. `historygen generate 12345 worlds/12345` makes one.

        | File | What is in it |
        |---|---|
        | `manifest.json` | What the world is and how it was made |
        | `grid.bin` | The land, cell by cell |
        | `world.histdb` | The history, a SQLite database with {WorldSchema.Tables.Count} tables |
        | `defs/*.json` | The rules it was made with: peoples, biomes, goods and so on |

        The words are not in the world. They are in `locale/en.po`, `zh_Hans.po` and `id.po` of this repository, by key.
        All keys that can appear are in [world-format.json](world-format.json), for tools.

        ## How to read it

        - **Ids.** A column that ends in `_figure_id` holds the `figure_id` of a row in `figure`, and so on for `_entity_id`, `_site_id`,
          `_event_id` and the others; `collection_id` is in `event_collection`. Columns with a kind next to them, such as `kind` and `ref_id`,
          point into the table that the kind names. Ids count from 1 and never point at nothing.
        - **Keys.** A text such as `site.city` is a key. Look it up in a `.po` file to show it.
        - **Years.** Year 1 is the first of the chronicle. Year 0 and those below it came before. The present is `calendar.now_year` in the manifest.
        - **Names.** `name_slots` is JSON: `lang` is a language of `lang_word`, `slots` are two meanings, and `word` is the name as in life.
          Show `word` if it is there, else the two meanings by the text `name.pattern`.
        - **Empty.** An empty value means "none" or "not yet": a figure without `death_year` is alive, and a realm without `ended_event_id` stands.
        - **Numbers** are whole. There are no decimals anywhere.
        - **Versions.** Before 1.0 a program reads only worlds with the same first two numbers of the format version. From 1.0 on, 1.1 and
          later only add tables, and columns at the end of a table. So a game made for 1.0 reads every 1.x world, if it asks for columns by name.

        """);

    private void AddFiles()
    {
        Add($"## manifest.json\n\n{SchemaNotes.Files["manifest"]}\n\n| Member | Meaning |\n|---|---|");
        foreach ((string name, string note) in SchemaNotes.Files.Where(n => n.Key.StartsWith("manifest.", StringComparison.Ordinal)))
        {
            Add($"| `{name["manifest.".Length..]}` | {note} |");
        }
        Add($"\n## grid.bin\n\n{SchemaNotes.Files["cell"]}\n\n| Byte | Type | Field | Meaning |\n|---|---|---|---|");
        foreach (GridField field in _example.Manifest.Grid.Fields)
        {
            Add($"| {field.Offset} | {field.Type} | `{field.Name}` | {SchemaNotes.Files["cell." + field.Name]} |");
        }
    }

    private void AddTables()
    {
        Add("\n## Tables\n");
        Add(string.Join(", ", WorldSchema.Tables.Select(t => $"[{t.Name}](#{t.Name})")) + "\n");
        foreach (Table table in WorldSchema.Tables)
        {
            Add($"### {table.Name}\n\n{SchemaNotes.Tables[table.Name]}{Since(table.Since)} One row for each {string.Join(" and ", table.PrimaryKey.Select(k => $"`{k}`"))}.\n");
            Add("| Column | Holds | Meaning |\n|---|---|---|");
            foreach (Column column in table.Columns)
            {
                string name = $"{table.Name}.{column.Name}";
                string holds = WorldSchema.TargetOf(table, column) is { } target ? $"id in [{target.Name}](#{target.Name})"
                    : column.Type == ColumnType.Integer ? "number"
                    : Vocabulary.HoldsKeys(column) ? "key"
                    : column.Name == "word" ? "text" : "JSON";
                string values = _vocabulary.Columns.TryGetValue(name, out SortedSet<string>? keys) && name != "event.type" ? " " + ListOf(keys) : "";
                Add($"| `{column.Name}` | {holds} | {SchemaNotes.Tables[name]}{Since(column.Since)}{values} |");
            }
            Add("");
        }
    }

    private static string Since(string? version) => version is null ? "" : $" New in {version}, and empty in older worlds.";

    private void AddSentences()
    {
        Add("""
            ## From an event to a sentence

            An event holds no text, only its type, those who took part and some details. In C# one call makes the sentence:

            ```csharp
            WorldPackage world = WorldPackageFolder.Read("worlds/12345");
            var facts = new Facts(world.Tables);
            var book = new LegendBook(facts, HistoryDefinitions.Parse(world.Definitions), Phrasebook.Parse(File.ReadAllText("locale/en.po")));
            foreach (Fact e in facts.Events(minImportance: 60))
            {
                Console.WriteLine(book.Tell(e));
            }
            ```

            In another language, do this:

            1. Take the text whose key is the `type`. If the details have a `variant`, add a dot and the variant to the key. If they have a
               `how_key`, add a dot and what comes after the first dot in it. For `event.figure_born` without a `parent2`, add `.one_parent`,
               or `.no_parent` if there is no `parent` either. For `event.embezzlement_discovered` with an `amount` of 0, add `.in_time`.
            2. Fill each place in braces that is a role with the name of that participant. Realms, sites, houses, wars and some others are
               shown with their kind, by texts such as `civform.kingdom` and `siteform.town`: "the Kingdom of Halavia".
            3. Fill `{site}` with the site of the event and `{war}` with its collection, unless a role has that name.
            4. Fill each place that is a detail. For `position_key` the place is `{position}`, and what goes into it is the text of the key,
               with its own places filled in the same way. For `region_id` it is `{region}`, the name of that region.
            5. Fill `{date}` from `year`, `month` and `date_precision`, with the texts that begin with `date.`.

            """);
        var facts = new Facts(_example.Tables);
        // One with people, a realm and a key, so that every step can be seen.
        Fact e = facts["event"].First(x => x.Text("type") == "event.appointed");
        string row = string.Join(", ", new[] { "event_id", "year", "month" }.Select(c => $"`{c}` {e.Number(c)}"));
        Add($"For example, the world {_example.Manifest.Seed} has this event: `{e.Text("type")}`, {row}, `params_json` `{e.Text("params_json")}`.\n");
        Add("| Role | Kind | Id |\n|---|---|---|");
        foreach (Fact participant in facts.ParticipantsOf(e))
        {
            Add($"| `{participant.Text("role")}` | {participant.Text("kind")} | {participant.Number("ref_id")} |");
        }
        Add("");
        HistoryDefinitions definitions = HistoryDefinitions.Parse(_example.Definitions);
        foreach (string language in Phrasebook.Languages)
        {
            Add($"- `{language}`: {_phrases[language][e.Text("type")]}  \n  {new LegendBook(facts, definitions, _phrases[language]).Tell(e)}");
        }
    }

    private void AddShapes(string title, string about, SortedDictionary<string, Vocabulary.Shape> shapes)
    {
        Add($"\n## {title}\n\n{about} \"Maybe\" marks what is not always there.\n");
        Phrasebook english = _phrases[English];
        foreach ((string type, Vocabulary.Shape shape) in shapes)
        {
            Add($"### {type}\n");
            foreach (string key in english.Keys.Where(k => k == type || k.StartsWith(type + ".", StringComparison.Ordinal)))
            {
                Add($"- {(key == type ? "" : $"`{key[(type.Length + 1)..]}`: ")}{english[key]}");
            }
            Add("");
            if (shape.Roles.Count > 0)
            {
                Add($"Roles: {string.Join("; ", shape.Roles.Select(r => $"`{r.Key}` ({(r.Value.IsOptional ? "maybe " : "")}{string.Join(" or ", r.Value.Kinds)})"))}.  ");
            }
            if (shape.Details.Count > 0)
            {
                Add($"Details: {string.Join("; ", shape.Details.Select(d => $"`{d.Key}` ({(d.Value.IsOptional ? "maybe " : "")}{Describe(d.Value)})"))}.  ");
            }
            Add($"Era: {string.Join(", ", shape.Eras)}.\n");
        }
    }

    private static string Describe(Vocabulary.Part detail) =>
        detail.Values is { } values ? $"{string.Join(" or ", detail.Kinds)}: {ListOf(values)}" : string.Join(" or ", detail.Kinds);

    private void AddContinuing() => Add("""
        ## Going on with the history

        A saved world holds what happened, not the dice of what comes next. So a history goes on by being played again from its seed, which
        always gives the same one:

        ```csharp
        WorldPackage later = WorldBuilder.Continue(world, years: 5);
        ```

        or `historygen continue worlds/12345 worlds/12345-later 5`. All that happened before stays as it was, and every id of an event, figure,
        site, entity, artifact and dynasty stays the same, so a game can keep them in its own saves. What stands at the end of the story is
        written anew: who holds an office, where the borders are, what the markets ask, and which story seeds are open.

        This needs the same `generator_version`. Another version may give another history, so `Continue` refuses it.

        A game that runs for long keeps the history in memory instead. `new Chronicle(state)` begins one, `Advance()` plays one month, and
        `HistoryRows.Build(state)` gives the tables at any time. `Chronicle.Fate` lets a player change what happens. Then a saved game is
        the seed and what the player did, and is loaded by playing it again; `Game.Fate` does this.

        """);

    private void AddRecipes()
    {
        Add("## Questions a game asks\n");
        foreach ((string question, string sql) in Recipes.All)
        {
            Add($"{question}\n\n```sql\n{sql}\n```\n");
        }
    }

    private static string ListOf(SortedSet<string> keys) =>
        string.Join(", ", keys.Take(MostValues).Select(k => $"`{k}`"))
        + (keys.Count > MostValues ? string.Create(CultureInfo.InvariantCulture, $" and {keys.Count - MostValues} more") : "");

    private void Add(string text) => _output.Append(text.ReplaceLineEndings("\n")).Append('\n');
}
