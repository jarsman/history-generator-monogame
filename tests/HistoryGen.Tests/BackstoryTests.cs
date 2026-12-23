using System.Text.Json;
using HistoryGen.Core.Definitions;
using HistoryGen.Core.History;
using HistoryGen.Core.Schema;
using HistoryGen.Core.World;
using HistoryGen.Package;

namespace HistoryGen.Tests;

public class BackstoryTests
{
    private static readonly WorldDefinitions World = WorldDefinitions.Parse(Reference.ReadDefinitions());
    private static readonly HistoryDefinitions History = HistoryDefinitions.Parse(Reference.ReadDefinitions());

    /// <summary>The gate of porting step 3: every table is the same as in the Godot version.</summary>
    [Theory]
    [InlineData("12345_129_40_0")]
    [InlineData("2026_129_40_0")]
    [InlineData("777_257_40_0")]
    public void Every_table_matches_the_golden_worlds(string name)
    {
        using JsonDocument reference = ReadReference();
        JsonElement expected = reference.RootElement.GetProperty("worlds").GetProperty(name).GetProperty("tables");
        IReadOnlyDictionary<string, IReadOnlyList<DbValue[]>> tables = HistoryRows.Build(Write(name));
        Assert.Equal(
            expected.EnumerateObject().Select(t => $"{t.Name} {t.Value.GetString()}").Order(StringComparer.Ordinal),
            tables.Select(t => $"{t.Key} {ContentHash.OfTable(t.Value)}").Order(StringComparer.Ordinal));
    }

    /// <summary>Other seeds, sizes, land shares and climates.</summary>
    [Fact]
    public void Backstory_matches_the_Godot_version_for_many_other_worlds()
    {
        using JsonDocument reference = ReadReference();
        JsonProperty[] worlds = [.. reference.RootElement.GetProperty("worlds").EnumerateObject()];
        Assert.True(worlds.Length > 150);
        string[] different = [.. worlds.AsParallel().AsOrdered().Where(w => !Matches(w)).Select(w => w.Name)];
        Assert.Empty(different);
    }

    [Fact]
    public void Causes_come_before_their_effects()
    {
        foreach (HistoryEvent e in Write("12345_129_40_0").Events)
        {
            Assert.All(e.Causes, c => Assert.True((c.Year, c.Month).CompareTo((e.Year, e.Month)) <= 0, $"{c.Type} causes {e.Type}"));
        }
    }

    [Fact]
    public void A_name_pool_with_an_unknown_slot_is_refused()
    {
        var files = new Dictionary<string, string>(Reference.ReadDefinitions());
        files["races"] = files["races"].Replace("\"slot.anvil\"", "\"slot.anvl\"");
        Assert.Contains("slot.anvl", Assert.Throws<DefinitionException>(() => HistoryDefinitions.Parse(files)).Message);
    }

    private static JsonDocument ReadReference() => JsonDocument.Parse(File.ReadAllText(Reference.BackstoriesFile));

    private static HistoryState Write(string name) =>
        Backstory.Write(WorldGenerator.Generate(Reference.SettingsOf(name), World), History);

    private static bool Matches(JsonProperty world)
    {
        HistoryState state = Write(world.Name);
        string actual = ContentHash.Compute(state.Map.ToCells(), HistoryRows.Build(state));
        return actual == ContentHash.Prefix + world.Value.GetProperty("content_hash").GetString();
    }
}
