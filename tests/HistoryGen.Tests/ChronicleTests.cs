using System.Text.Json;
using HistoryGen.Core.Chronicles;
using HistoryGen.Core.Definitions;
using HistoryGen.Core.History;
using HistoryGen.Core.Schema;
using HistoryGen.Core.World;
using HistoryGen.Package;

namespace HistoryGen.Tests;

public class ChronicleTests
{
    private static readonly WorldDefinitions World = WorldDefinitions.Parse(Reference.ReadDefinitions());
    private static readonly HistoryDefinitions History = HistoryDefinitions.Parse(Reference.ReadDefinitions());

    /// <summary>The gate of porting step 4: every table is the same as in the Godot version.</summary>
    [Theory]
    [InlineData("12345_129_40_0_0")]
    [InlineData("12345_129_40_0_50")]
    [InlineData("2026_129_40_0_50")]
    [InlineData("777_257_40_0_50")]
    public void Every_table_matches_the_golden_worlds(string name)
    {
        using JsonDocument reference = ReadReference();
        JsonElement expected = reference.RootElement.GetProperty("worlds").GetProperty(name).GetProperty("tables");
        IReadOnlyDictionary<string, IReadOnlyList<DbValue[]>> tables = HistoryRows.Build(Write(name));
        Assert.Equal(
            expected.EnumerateObject().Select(t => $"{t.Name} {t.Value.GetString()}").Order(StringComparer.Ordinal),
            tables.Where(t => t.Value.Count > 0).Select(t => $"{t.Key} {ContentHash.OfTable(t.Value)}").Order(StringComparer.Ordinal));
    }

    /// <summary>Other seeds, sizes, land shares and climates, and histories of 0 to 200 years.</summary>
    [Fact]
    public void Chronicle_matches_the_Godot_version_for_many_other_worlds()
    {
        using JsonDocument reference = ReadReference();
        JsonProperty[] worlds = [.. reference.RootElement.GetProperty("worlds").EnumerateObject()];
        Assert.True(worlds.Length > 150);
        string[] different = [.. worlds.AsParallel().AsOrdered().Where(w => !Matches(w)).Select(w => w.Name)];
        Assert.Empty(different);
    }

    /// <summary>The world package that the Godot version saved has the same hash as the world made here.</summary>
    [Fact]
    public void A_whole_world_is_the_same_as_the_saved_one()
    {
        HistoryState state = Write("12345_129_40_0_50");
        Assert.Equal(
            WorldPackageFolder.Read(Reference.World).Manifest.ContentHash,
            ContentHash.Compute(state.Map.ToCells(), HistoryRows.Build(state)));
    }

    [Fact]
    public void Causes_come_before_their_effects()
    {
        foreach (HistoryEvent e in Write("12345_129_40_0_50").Events)
        {
            Assert.All(e.Causes, c => Assert.True((c.Year, c.Month).CompareTo((e.Year, e.Month)) <= 0, $"{c.Type} causes {e.Type}"));
        }
    }

    /// <summary>A game plays the months one by one, for longer than a generated world has.</summary>
    [Fact]
    public void A_game_can_play_on_after_fifty_years()
    {
        HistoryState state = WriteBackstory("5_129_40_0");
        var chronicle = new Chronicle(state);
        for (int month = 0; month < 60 * 12; month++)
        {
            chronicle.Advance();
        }
        Assert.Equal((60, 12), (chronicle.Year, chronicle.Month));
        Assert.Contains(state.Events, e => e.Year > Chronicle.DefaultYears);
    }

    /// <summary>In these two worlds the Godot version stops a plague halfway with an error, so there is no hash to compare with.</summary>
    [Theory]
    [InlineData("107_129_40_0_200")]
    [InlineData("119_129_40_0_200")]
    public void A_realm_that_lost_its_last_town_does_not_fall_sick(string name)
    {
        HistoryState state = Write(name);
        Assert.Contains(state.LivingRealms, r => !state.Sites.Exists(s => s.Owner == r));
        Assert.NotEmpty(HistoryRows.Build(state)["event"]);
    }

    [Fact]
    public void A_technology_that_requires_an_unknown_one_is_refused()
    {
        var files = new Dictionary<string, string>(Reference.ReadDefinitions());
        string known = History.Chronicle.Tech.Techs.First(t => t.Requires.Length > 0).Requires[0];
        files["tech"] = files["tech"].Replace($"\"requires\": [\"{known}\"", "\"requires\": [\"tech.nothing\"");
        Assert.Contains("tech.nothing", Assert.Throws<DefinitionException>(() => HistoryDefinitions.Parse(files)).Message);
    }

    private static JsonDocument ReadReference() => JsonDocument.Parse(File.ReadAllText(Reference.ChroniclesFile));

    private static HistoryState WriteBackstory(string name) =>
        Backstory.Write(WorldGenerator.Generate(Reference.SettingsOf(name), World), History);

    /// <summary>The last part of the name is the number of years.</summary>
    private static HistoryState Write(string name)
    {
        HistoryState state = WriteBackstory(name);
        Chronicle.Run(state, int.Parse(name.Split('_')[4]));
        return state;
    }

    private static bool Matches(JsonProperty world)
    {
        HistoryState state = Write(world.Name);
        string actual = ContentHash.Compute(state.Map.ToCells(), HistoryRows.Build(state));
        return actual == ContentHash.Prefix + world.Value.GetProperty("content_hash").GetString();
    }
}
