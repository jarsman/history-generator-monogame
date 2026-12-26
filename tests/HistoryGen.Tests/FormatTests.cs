using System.Text.Json;
using System.Text.Json.Nodes;
using Game.Fate;
using HistoryGen.Core.Definitions;
using HistoryGen.Core.History;
using HistoryGen.Core.Legends;
using HistoryGen.Core.Schema;
using HistoryGen.Core.World;
using HistoryGen.Package;
using HistoryGen.Package.Format;
using Microsoft.Data.Sqlite;

namespace HistoryGen.Tests;

/// <summary>The reference in docs/ says all that a world can hold, and a history can go on.</summary>
public class FormatTests
{
    private const string Remedy = """run "historygen format docs" and commit what it changes""";

    private static readonly string Docs = Path.Combine(AppContext.BaseDirectory, "docs");
    private static readonly Dictionary<string, Phrasebook> Phrases =
        Phrasebook.Languages.ToDictionary(l => l, l => Phrasebook.Parse(Reference.ReadLocale(l)));

    private static string KnownWords => File.ReadAllText(Path.Combine(Docs, "world-format.json"));

    [Fact]
    public void Every_table_and_column_has_a_note_and_no_note_is_left_over()
    {
        IEnumerable<string> names = WorldSchema.Tables.SelectMany(t => t.Columns.Select(c => $"{t.Name}.{c.Name}").Prepend(t.Name));
        Assert.Equal(names.Order(StringComparer.Ordinal), SchemaNotes.Tables.Keys.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Every_member_of_the_manifest_and_every_field_of_a_cell_has_a_note()
    {
        WorldPackage world = WorldPackageFolder.Read(Reference.World);
        IEnumerable<string> members = JsonNode.Parse(world.Manifest.ToJson())!.AsObject().SelectMany(m => m.Key is "calendar" or "parameters"
            ? m.Value!.AsObject().Select(inner => $"manifest.{m.Key}.{inner.Key}")
            : [$"manifest.{m.Key}"]);
        IEnumerable<string> names = members.Concat(world.Manifest.Grid.Fields.Select(f => "cell." + f.Name)).Append("manifest").Append("cell");
        Assert.Equal(names.Order(StringComparer.Ordinal), SchemaNotes.Files.Keys.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Every_column_that_ends_in_id_says_where_it_points()
    {
        string[] withKindOrFile = ["artifact.holder_id", "event_participant.ref_id", "figure.goal_ref_id", "region.biome_id", "story_seed_party.ref_id"];
        IEnumerable<string> unclear = WorldSchema.Tables.SelectMany(t => t.Columns
            .Where(c => c.Name.EndsWith("_id", StringComparison.Ordinal) && !(t.PrimaryKey is [var own] && own == c.Name) && WorldSchema.TargetOf(t, c) is null)
            .Select(c => $"{t.Name}.{c.Name}"));
        Assert.Equal(withKindOrFile, unclear.Order(StringComparer.Ordinal));
        Assert.Equal("figure", TargetOf("cultivator", "figure_id"));
        Assert.Equal("event_collection", TargetOf("event", "collection_id"));
        Assert.Equal("entity", TargetOf("holy_site", "faith_entity_id"));
        Assert.Null(TargetOf("figure", "figure_id"));

        static string? TargetOf(string table, string column)
        {
            Table found = WorldSchema.Tables.Single(t => t.Name == table);
            return WorldSchema.TargetOf(found, found.Columns.Single(c => c.Name == column))?.Name;
        }
    }

    [Fact]
    public void Every_type_of_event_and_story_seed_with_a_text_is_in_the_reference()
    {
        Vocabulary known = Vocabulary.Parse(KnownWords);
        string[] TypesOf(string prefix) => [.. Phrases["en"].Keys.Where(k => k.StartsWith(prefix, StringComparison.Ordinal))
            .Select(k => string.Join('.', k.Split('.').Take(2))).Select(k => k.EndsWith("_late", StringComparison.Ordinal) ? k[..^5] : k).Distinct()];
        Assert.True(TypesOf("event.").Length > 200);
        Assert.Empty(TypesOf("event.").Except(known.Events.Keys));
        Assert.Empty(TypesOf("seed.").Except(known.StorySeeds.Keys));
        Assert.All(known.Events.Keys.Concat(known.StorySeeds.Keys), k =>
            Assert.Contains(Phrases["en"].Keys, t => t == k || t.StartsWith(k + ".", StringComparison.Ordinal)));
    }

    [Fact]
    public void Worlds_hold_nothing_that_is_not_in_the_reference()
    {
        IReadOnlyDictionary<string, string> files = Reference.ReadDefinitions();
        Vocabulary vocabulary = Vocabulary.Parse(KnownWords);
        foreach (IReadOnlyDictionary<string, IReadOnlyList<DbValue[]>> tables in Enumerable.Range(101, 12).AsParallel().Select(seed => seed % 4 == 0
            ? PlayedByFate(seed, files)
            : WorldBuilder.Build(new WorldSettings(seed), files, seed % 4 == 1 ? 300 : 50).Tables))
        {
            vocabulary.Learn(tables);
        }
        Assert.True(KnownWords == vocabulary.ToJson(), $"The worlds say something new: {Remedy}. New: {FirstDifference(KnownWords, vocabulary.ToJson())}");
    }

    [Fact]
    public void The_reference_is_up_to_date()
    {
        string written = FormatDocument.Write(Vocabulary.Parse(KnownWords), WorldPackageFolder.Read(Reference.World), Phrases);
        string known = File.ReadAllText(Path.Combine(Docs, "world-format.md")).ReplaceLineEndings("\n");
        Assert.True(known == written, $"docs/world-format.md is old: {Remedy}. {FirstDifference(known, written)}");
    }

    [Fact]
    public void Every_recipe_finds_something()
    {
        using var db = new SqliteConnection($"Data Source={Path.Combine(Reference.World, "world.histdb")};Mode=ReadOnly;Pooling=False");
        db.Open();
        Assert.All(Recipes.All, recipe =>
        {
            using SqliteCommand command = db.CreateCommand();
            command.CommandText = recipe.Sql;
            using SqliteDataReader rows = command.ExecuteReader();
            Assert.True(rows.Read(), recipe.Question);
        });
    }

    [Theory]
    [InlineData(3, 50, 5)]
    [InlineData(8, 100, 20)]
    public void A_history_goes_on_as_if_it_had_never_stopped(int seed, int years, int more)
    {
        IReadOnlyDictionary<string, string> files = Reference.ReadDefinitions();
        WorldPackage before = WorldBuilder.Build(new WorldSettings(seed, TempOffset: -8), files, years);
        WorldPackage after = WorldBuilder.Continue(before, more);

        Assert.Equal(WorldBuilder.Build(new WorldSettings(seed, TempOffset: -8), files, years + more).Manifest.ContentHash, after.Manifest.ContentHash);
        Assert.Equal(years + more, after.Manifest.Calendar.NowYear);
        Assert.True(after.Tables["event"].Count > before.Tables["event"].Count);
        // Whoever keeps an id finds the same thing behind it: the names do not change.
        foreach (string table in new[] { "figure", "site", "entity", "artifact", "dynasty", "event_collection" })
        {
            Table schema = WorldSchema.Tables.Single(t => t.Name == table);
            int name = schema.Columns.Index().Single(c => c.Item.Name == "name_slots").Index;
            Assert.Equal(before.Tables[table].Select(r => (r[0], r[name])), after.Tables[table].Take(before.Tables[table].Count).Select(r => (r[0], r[name])));
        }
    }

    [Fact]
    public void A_world_of_other_rules_or_with_a_changed_history_does_not_go_on()
    {
        WorldPackage world = WorldPackageFolder.Read(Reference.World);
        WorldPackage older = With(world.Manifest with { GeneratorVersion = "0.1.0" }, world.Tables);
        Assert.Contains("0.1.0", Assert.Throws<WorldPackageException>(() => WorldBuilder.Continue(older, 1)).Message);

        var tables = new Dictionary<string, IReadOnlyList<DbValue[]>>(world.Tables) { ["event"] = [.. world.Tables["event"].Skip(1)] };
        Assert.Throws<WorldPackageException>(() => WorldBuilder.Continue(With(world.Manifest, tables), 1));

        WorldPackage With(Manifest manifest, IReadOnlyDictionary<string, IReadOnlyList<DbValue[]>> changed) =>
            new() { Manifest = manifest, Cells = world.Cells, Tables = changed, Definitions = world.Definitions };
    }

    private static IReadOnlyDictionary<string, IReadOnlyList<DbValue[]>> PlayedByFate(int seed, IReadOnlyDictionary<string, string> files)
    {
        var game = new FateGame(
            Backstory.Write(WorldGenerator.Generate(new WorldSettings(seed), WorldDefinitions.Parse(files)), HistoryDefinitions.Parse(files)), Destiny.OneCrown);
        SimulatedPlayer.Play(game, PlayStyle.Random);
        return HistoryRows.Build(game.World.State);
    }

    private static string FirstDifference(string known, string now) =>
        known.Split('\n').Zip(now.Split('\n')).Where(l => l.First != l.Second).Select(l => $"\"{l.First}\" is now \"{l.Second}\"").FirstOrDefault("the end");
}
