using HistoryGen.Core.Definitions;
using HistoryGen.Core.History;
using HistoryGen.Core.World;

namespace HistoryGen.Tests;

public class BackstoryTests
{
    private static readonly WorldDefinitions World = WorldDefinitions.Parse(Reference.ReadDefinitions());
    private static readonly HistoryDefinitions History = HistoryDefinitions.Parse(Reference.ReadDefinitions());

    /// <summary>Many seeds, sizes, land shares and climates.</summary>
    [Fact]
    public void Backstories_are_the_same_as_before() => Reference.AssertUnchanged(Reference.BackstoriesFile, 162, (name, known) =>
    {
        HistoryState state = Write(name);
        return Reference.HashesOf(state, HistoryRows.Build(state), known.ContainsKey("tables"));
    });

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

    private static HistoryState Write(string name) =>
        Backstory.Write(WorldGenerator.Generate(Reference.SettingsOf(name), World), History);
}
