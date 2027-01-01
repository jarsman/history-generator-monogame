using HistoryGen.Core.Definitions;
using HistoryGen.Core.Legends;
using HistoryGen.Core.World;
using HistoryGen.Package;

namespace HistoryGen.Tests;

/// <summary>Everyone has a portrait that stays the same, and those who meet at a court are not alike.</summary>
public class PortraitTests
{
    private static readonly WorldPackage World = WorldBuilder.Build(new WorldSettings(5), Reference.ReadDefinitions());

    private static readonly LegendBook Book = Open("en");

    private static IEnumerable<Fact> People => Book.Facts["figure"].Where(f => !Facts.IsBeast(f));

    private static LegendBook Open(string language) =>
        new(new Facts(World.Tables), HistoryDefinitions.Parse(World.Definitions), Phrasebook.Parse(Reference.ReadLocale(language)));

    [Fact]
    public void Everyone_has_a_portrait_in_every_language()
    {
        foreach (LegendBook book in Phrasebook.Languages.Select(Open))
        {
            Assert.All(People, f => Assert.DoesNotMatch(@"\{\w+\}|\b(portrait|look|habit|speech|keepsake)\.\w|_\d", book.PortraitOf(f)));
        }
    }

    [Fact]
    public void A_portrait_stays_the_same()
    {
        LegendBook again = Open("en");
        Assert.All(People, f => Assert.Equal(Book.PortraitOf(f), again.PortraitOf(f)));
    }

    /// <summary>The look is the first of the four, and the keepsake the last.</summary>
    [Fact]
    public void Those_who_serve_a_realm_do_not_look_alike()
    {
        HashSet<int> known = [.. Book.Facts["position_held"].Select(p => p.Number("figure_id"))];
        Assert.All(People.Where(f => known.Contains(f.Number("figure_id"))).GroupBy(f => (f.NumberOrNull("entity_id"), f.Text("race_key"))), court =>
        {
            Fact[] first = [.. court.OrderBy(f => f.Number("figure_id")).Take(12)];
            Assert.Equal(first.Length, first.Select(f => Book.PortraitOf(f).Split("; ")[0]).Distinct().Count());
        });
    }

    /// <summary>A child who died at the age of five was no master with a blade, whatever it was born to become.</summary>
    [Fact]
    public void A_small_child_has_only_a_look()
    {
        Fact[] small = [.. People.Where(f => f.NumberOrNull("death_year") - f.Number("birth_year") < 10)];
        Assert.NotEmpty(small);
        Assert.All(small, f => Assert.DoesNotContain(";", Book.PortraitOf(f)));
        var pages = new LegendPages(Book);
        Assert.All(small, f => Assert.DoesNotMatch("(Character|Skills): ", pages.Open(new LegendRef("figure", f.Number("figure_id"))).Write()));
    }
}
