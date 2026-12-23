using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using HistoryGen.Core.Chronicles;
using HistoryGen.Core.Definitions;
using HistoryGen.Core.History;
using HistoryGen.Core.Legends;
using HistoryGen.Core.World;
using HistoryGen.Package;

namespace HistoryGen.Tests;

public class LegendTests
{
    private static readonly WorldDefinitions World = WorldDefinitions.Parse(Reference.ReadDefinitions());
    private static readonly HistoryDefinitions History = HistoryDefinitions.Parse(Reference.ReadDefinitions());
    private static readonly Dictionary<string, Phrasebook> Phrases =
        Phrasebook.Languages.ToDictionary(l => l, l => Phrasebook.Parse(Reference.ReadLocale(l)));

    /// <summary>The gate of porting step 5: every sentence is the same as in the Godot version, in every language.</summary>
    [Fact]
    public void Texts_match_the_Godot_version()
    {
        using JsonDocument reference = JsonDocument.Parse(File.ReadAllText(Reference.LegendsFile));
        JsonProperty[] worlds = [.. reference.RootElement.GetProperty("worlds").EnumerateObject()];
        Assert.True(worlds.Length > 50);
        Assert.Empty(worlds.AsParallel().AsOrdered().SelectMany(DifferencesIn));
    }

    [Fact]
    public void A_world_package_is_told_without_the_generator()
    {
        WorldPackage world = WorldPackageFolder.Read(Reference.World);
        var book = new LegendBook(new Facts(world.Tables), HistoryDefinitions.Parse(world.Definitions), Phrases["en"]);
        using JsonDocument reference = JsonDocument.Parse(File.ReadAllText(Reference.LegendsFile));
        Assert.Equal(
            reference.RootElement.GetProperty("worlds").GetProperty("12345_129_40_0_50").GetProperty("en").GetString(),
            HashOf(LegendDocument.Write(book, 12345)));
    }

    [Fact]
    public void Every_language_has_every_text()
    {
        foreach (Phrasebook other in Phrases.Values)
        {
            Assert.Equal(Phrases["en"].Keys.Order(StringComparer.Ordinal), other.Keys.Order(StringComparer.Ordinal));
        }
    }

    [Fact]
    public void A_text_file_is_read_with_its_escapes_and_long_lines()
    {
        Phrasebook book = Phrasebook.Parse("""
            # A comment
            msgid ""
            msgstr "Language: en\n"

            msgid "a.b"
            msgstr "One \"{x}\"\n"
            "two {y} {x}"
            """);
        Assert.Equal(["a.b"], book.Keys);
        Assert.Equal("One \"7\"\ntwo {y} 7", book.Fill("a.b", ("x", 7)));
        Assert.Equal("not.there", book["not.there"]);
        Assert.Throws<FormatException>(() => Phrasebook.Parse("msgid \"a\"\nmsgstr \"1\"\nmsgid \"a\"\nmsgstr \"2\"\n"));
    }

    [Fact]
    public void The_site_near_a_cell_is_found()
    {
        var facts = new Facts(WorldPackageFolder.Read(Reference.World).Tables);
        Fact site = facts["site"][0];
        Assert.Same(site, facts.SiteNear(site.Number("cell_x") + 1, site.Number("cell_y")));
        Assert.Null(facts.SiteNear(-50, -50));
    }

    private static IEnumerable<string> DifferencesIn(JsonProperty world)
    {
        WorldSettings settings = Reference.SettingsOf(world.Name);
        HistoryState state = Backstory.Write(WorldGenerator.Generate(settings, World), History);
        Chronicle.Run(state, int.Parse(world.Name.Split('_')[4]));
        var facts = new Facts(HistoryRows.Build(state));
        foreach ((string language, Phrasebook phrases) in Phrases)
        {
            string document = LegendDocument.Write(new LegendBook(facts, History, phrases), settings.Seed);
            if (HashOf(document) != world.Value.GetProperty(language).GetString())
            {
                yield return $"{world.Name} {language}";
            }
            if (HashOf(TellEverything(facts, phrases)) != world.Value.GetProperty(language + "_all").GetString())
            {
                yield return $"{world.Name} {language}_all";
            }
        }
    }

    private static string TellEverything(Facts facts, Phrasebook phrases)
    {
        var text = new StringBuilder();
        foreach (NameStyle style in Enum.GetValues<NameStyle>())
        {
            var book = new LegendBook(facts, History, phrases) { NameStyle = style };
            text.AppendJoin("", facts["event"].Select(book.Tell)
                .Concat(facts["site"].Select(book.TellSite))
                .Concat(facts["story_seed"].Select(book.TellSeed))
                .Concat(facts["region"].Select(r => book.NameOf(r.Text("name_slots"))))
                .Concat(facts.LivingRealms.Select(r => r.Number("entity_id"))
                    .Select(id => $"{id} {book.Display("entity", id)} {facts.Events(realm: id).Count()}"))
                .Select(line => line + "\n"));
        }
        return text.ToString();
    }

    private static string HashOf(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..16];
}
