using Client.Screens;
using Client.Ui;
using Game.Base;
using HistoryGen.Core.Legends;
using HistoryGen.Core.World;
using HistoryGen.Package;

namespace HistoryGen.Tests;

/// <summary>The proof game: everything it says must come from the world package.</summary>
public sealed class BaseTests
{
    public static TheoryData<int> Seeds => [.. Enumerable.Range(1, 10)];

    [Theory]
    [MemberData(nameof(Seeds))]
    public void A_base_finds_places_neighbours_and_five_more_years(int seed)
    {
        WorldPackage package = WorldBuilder.Build(new WorldSettings(seed), Reference.ReadDefinitions());
        var game = new BaseGame(package);
        IReadOnlyList<Spot> spots = game.FindSpots();
        Assert.True(spots.Count >= 3, $"World {seed} has only {spots.Count} spots.");
        foreach (Spot spot in spots)
        {
            Assert.True(game.CanSettle(spot.X, spot.Y));
            Neighbourhood around = game.Explore(spot);
            Assert.NotEmpty(around.Neighbours);
            Assert.All(around.Neighbours, n => Assert.True(n.People > 0));
            AssertReadable(game, texts => texts.TellPlace(spot));
        }
        int year = game.Year;
        game.Settle(spots[0]);
        Game.Base.News news = game.Advance();
        Assert.Equal(year + BaseGame.YearsAtOnce, game.Year);
        Assert.NotEmpty(news.Events);
        // The neighbours in worlds 6 and 9 have five quiet years: much happens, but none of them changes.
        Assert.Equal(seed is 6 or 9, news.Changes.Count == 0);
        Assert.All(news.Events, e => Assert.InRange(e.Number("year"), year, game.Year));
        AssertReadable(game, texts => texts.TellHome(spots[0]).Concat(texts.Tell(news)).Concat(texts.TellPlace(spots[0])));
    }

    /// <summary>A game that has only the files of a world must be able to say the same.</summary>
    [Fact]
    public void A_base_in_a_world_read_from_disk_is_the_same()
    {
        string folder = Directory.CreateTempSubdirectory("base").FullName;
        try
        {
            WorldPackage made = WorldBuilder.Build(new WorldSettings(3), Reference.ReadDefinitions());
            WorldPackageFolder.Write(folder, made);
            Assert.Equal(Play(made), Play(WorldPackageFolder.Read(folder)));
        }
        finally
        {
            Directory.Delete(folder, true);
        }

        static string Play(WorldPackage package)
        {
            var game = new BaseGame(package);
            Spot spot = game.FindSpots()[0];
            game.Settle(spot);
            string before = Tell(game, "en", texts => texts.TellPlace(spot));
            Game.Base.News news = game.Advance();
            return before + Tell(game, "en", texts => texts.Tell(news));
        }
    }

    private static string Tell(BaseGame game, string language, Func<BaseTexts, IEnumerable<TextBlock>> tell)
    {
        var world = new WorldView(game.World);
        var book = new LegendBook(world.Facts, world.History, Phrasebook.Parse(Reference.ReadLocale(language)));
        return string.Join('\n', tell(new BaseTexts(game, world, book)).Select(b => b.Text));
    }

    /// <summary>In every language: no unfilled hole, no key without a text, and no fact the game could not find.</summary>
    private static void AssertReadable(BaseGame game, Func<BaseTexts, IEnumerable<TextBlock>> tell)
    {
        foreach (string language in Phrasebook.Languages)
        {
            string text = Tell(game, language, tell);
            if (Environment.GetEnvironmentVariable("BASE_TEXTS") is { Length: > 0 } folder)
            {
                File.AppendAllText(Path.Combine(folder, $"{game.World.Manifest.Seed}.{language}.txt"), text + "\n\n=====\n\n");
            }
            Assert.DoesNotContain("{", text);
            Assert.DoesNotContain("?", text);
            Assert.DoesNotMatch(@"\b(base|event|biome|domain|custom|legends|resource)\.[a-z_]+", text);
        }
    }
}
