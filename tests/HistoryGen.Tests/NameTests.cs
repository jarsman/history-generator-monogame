using HistoryGen.Core.Definitions;
using HistoryGen.Core.History;
using HistoryGen.Core.Legends;
using HistoryGen.Core.World;
using HistoryGen.Package;

namespace HistoryGen.Tests;

/// <summary>People, places and realms have names as in life, and those names change nothing that happens.</summary>
public class NameTests
{
    private static readonly WorldPackage World = WorldBuilder.Build(new WorldSettings(26), Reference.ReadDefinitions());
    private static readonly WorldPackage Before = WorldBuilder.Build(new WorldSettings(26), Reference.WithoutNaturalNames());

    [Theory]
    [InlineData("figure", 0)]
    [InlineData("site", 0)]
    [InlineData("dynasty", 0)]
    [InlineData("region", 0)]
    [InlineData("forebear", 0)]
    [InlineData("event_collection", 0)]
    [InlineData("artifact", 1)] // a sword is still called after what it is like
    public void What_people_name_in_earnest_has_a_natural_name(string table, int hasMeaningOnly)
    {
        Name[] names = [.. new Facts(World.Tables)[table].Select(f => Name.Parse(f.Text("name_slots")))];
        Assert.NotEmpty(names);
        Assert.All(names, n => Assert.Equal(hasMeaningOnly == 1, n.Word is null));
    }

    [Fact]
    public void No_two_people_share_a_name()
    {
        string[] words = [.. new Facts(World.Tables)["figure"].Select(f => Name.Parse(f.Text("name_slots")).Word!)];
        Assert.Equal(words.Distinct().Count(), words.Length);
        Assert.All(words, w => Assert.Matches("^[A-Z][a-z]+$", w));
    }

    [Fact]
    public void Names_change_nothing_that_happens()
    {
        static IEnumerable<string> Tell(WorldPackage world) => new Facts(world.Tables)["event"]
            .Select(e => $"{e.Number("event_id")} {e.Text("type")} {e.Number("year")} {e.Number("month")} {e.Text("params_json")}");
        Assert.Equal(Tell(Before), Tell(World));
    }

    [Fact]
    public void A_natural_name_reads_the_same_in_every_language_and_an_older_world_shows_the_meaning()
    {
        static string FirstOf(WorldPackage world, string language, NameStyle style) =>
            new LegendBook(new Facts(world.Tables), HistoryDefinitions.Parse(world.Definitions), Phrasebook.Parse(Reference.ReadLocale(language)))
            {
                NameStyle = style,
            }.NameOf(new Facts(world.Tables)["figure"][0].Text("name_slots"));
        Assert.Single(Phrasebook.Languages.Select(l => FirstOf(World, l, NameStyle.Natural)).Distinct());
        Assert.NotEqual(FirstOf(World, "en", NameStyle.Natural), FirstOf(World, "en", NameStyle.Translated));
        Assert.Equal(FirstOf(World, "en", NameStyle.Translated), FirstOf(Before, "en", NameStyle.Natural));
    }
}
