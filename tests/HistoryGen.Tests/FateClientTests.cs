using Client;
using Client.Maps;
using Client.Screens;
using Client.Ui;
using Game.Fate;
using HistoryGen.Core.Chronicles;
using HistoryGen.Core.History;
using HistoryGen.Core.Legends;
using HistoryGen.Core.Random;
using HistoryGen.Core.World;

namespace HistoryGen.Tests;

/// <summary>The parts of the idle game's screens that need no window.</summary>
public class FateClientTests
{
    static FateClientTests() =>
        Theme.Look = Look.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "assets", "themes", "night.json")));

    private const string Untold = @"\{\w+\}|\b(ui|event|fate|nudge|destiny|cause)\.\w|\?";

    private static Phrasebook[] Languages => [.. Phrasebook.Languages.Select(l => Phrasebook.Parse(Reference.ReadLocale(l)))];

    [Fact]
    public async Task The_map_follows_a_world_that_goes_on()
    {
        FateStory story = await Begin(3);
        story.Game.LetsWorldDecide = true;
        while (story.Game.Months < 60 * 12 && story.Game.Advance())
        {
        }
        HistoryState state = story.Game.World.State;
        int[] Shown() => [.. Enumerable.Range(0, state.Territory.Length).Select(story.Map.OwnerOf)];
        Assert.NotEqual(state.Territory, Shown());
        story.Refresh();
        Assert.Equal(state.Territory, Shown());
        Assert.Equal(state.Sites.Count, story.Map.Markers.Count);
        Assert.All(Shown().Where(owner => owner > 0).Distinct(), owner => Assert.True(story.Map.NumberOf(owner) >= 0));
    }

    [Fact]
    public async Task Every_kind_of_card_can_be_read_in_every_language()
    {
        Phrasebook[] languages = Languages;
        var seen = new HashSet<NudgeKind>();
        for (int seed = 1; seed <= 8 && seen.Count < Enum.GetValues<NudgeKind>().Length; seed++)
        {
            FateStory story = await Begin(seed);
            story.Game.LetsWorldDecide = true;
            var dice = new Pcg32((ulong)seed, 1);
            while (story.Game.Months < 40 * 12 && story.Game.Advance())
            {
                if (story.Game.Months % 120 != 0)
                {
                    continue;
                }
                story.Refresh();
                foreach (Nudge push in Enum.GetValues<NudgeKind>().Select(k => story.Game.World.Fate.Find(k, dice)).OfType<Nudge>())
                {
                    seen.Add(push.Kind);
                    Assert.All(FateStory.PlacesOf(push), p => Assert.True(story.Map.Contains(p.X, p.Y)));
                    foreach (Phrasebook phrases in languages)
                    {
                        var book = new LegendBook(story.Facts, story.History, phrases);
                        string[] texts =
                        [
                            FateTexts.TitleOf(push.Kind, phrases), FateTexts.EffectOf(push, book),
                            FateTexts.PriceOf(push.Kind, phrases), FateTexts.PushOf(push.Kind, phrases),
                        ];
                        Assert.All(texts, t => Assert.DoesNotMatch(Untold, t));
                        Assert.All(texts, Assert.NotEmpty);
                    }
                }
            }
        }
        Assert.Equal(Enum.GetValues<NudgeKind>(), seen.Order());
    }

    /// <summary>The player has to see what came of a choice, and only of a choice.</summary>
    [Fact]
    public async Task News_tells_what_the_player_did_and_what_came_of_it()
    {
        for (int seed = 1; seed < 20; seed++)
        {
            FateStory story = await Begin(seed);
            for (int month = 0; month < 5 * 12; month++)
            {
                story.Game.Advance();
            }
            story.Refresh();
            Assert.DoesNotContain(story.News, n => n.IsByPlayer);
            int card = story.Game.Cards().ToList().FindIndex(c => c.Kind == NudgeKind.FanWar);
            if (card < 0)
            {
                continue;
            }
            story.HasNews();
            story.Game.Choose(card);
            Assert.True(story.HasNews());
            Assert.False(story.HasNews());
            story.Refresh();
            string[] mine = [.. story.News.Where(n => n.IsByPlayer).Select(n => n.Event.Text("type"))];
            Assert.Contains("event.fate", mine);
            Assert.Contains("event.war_declared", mine);
            Assert.Contains(story.News, n => !n.IsByPlayer);
            return;
        }
        Assert.Fail("No world offered a war.");
    }

    [Theory]
    [InlineData(Destiny.OneCrown)]
    [InlineData(Destiny.MortalHeaven)]
    [InlineData(Destiny.LongSilence)]
    public async Task Every_world_ends_with_a_text(Destiny aim)
    {
        FateStory story = await Begin(2, aim);
        foreach (Phrasebook phrases in Languages)
        {
            Assert.DoesNotMatch(Untold, FateTexts.NameOf(aim, phrases) + FateTexts.RuleOf(aim, phrases));
            Assert.DoesNotMatch(Untold, string.Concat(FateTexts.Status(story.Game, false, phrases)) + FateTexts.Quiet(story.Game, phrases));
        }
        SimulatedPlayer.Play(story.Game, PlayStyle.Aim);
        story.Refresh();
        foreach (Phrasebook phrases in Languages)
        {
            var book = new LegendBook(story.Facts, story.History, phrases);
            IEnumerable<TextBlock> texts = [.. FateTexts.EndingOf(story, book), .. FateTexts.Chronicle(story, book)];
            Assert.All(texts, t => Assert.DoesNotMatch(Untold, t.Text));
            Assert.Contains($"{story.Game.Ending!.Year}", FateTexts.Status(story.Game, false, phrases).Year);
        }
    }

    /// <summary>Closed in the middle of a run and opened again: the same world, with the time away still to come.</summary>
    [Fact]
    public async Task A_saved_world_goes_on_where_it_was()
    {
        FateStory story = await Begin(3, Destiny.MortalHeaven);
        var clock = new WorldClock(story.Game, 0, 100);
        clock.CatchUp(6 * 12 * 100);
        story.Game.Choose(1);
        clock.CatchUp(12 * 12 * 100 + 50);
        string text = FateSave.Of(story.Game, clock, isPaused: true, FateStory.Rules).ToText();

        FateSave save = FateSave.Parse(text)!;
        Assert.Equal((FateStory.Rules, 100, true, false), (save.Rules, save.TimePerMonth, save.IsPaused, save.HasEnded));
        FateStory again = await FateStory.ContinueAsync(save, Reference.ReadDefinitions());
        Assert.Equal((story.Game.Months, story.Game.Waiting, story.Game.Aim), (again.Game.Months, again.Game.Waiting, again.Game.Aim));
        story.Refresh();
        Assert.Equal(story.News.Count, again.News.Count);

        var clockAgain = new WorldClock(again.Game, save.PlayedUntil, save.TimePerMonth);
        const int Later = 17 * 12 * 100;
        Assert.Equal(60, clockAgain.MonthsBehind(Later));
        while (clockAgain.MonthsBehind(Later) > 0)
        {
            Assert.Equal(1, clockAgain.CatchUp(Later, most: 1));
        }
        clock.CatchUp(Later);
        Assert.Equal(clock.PlayedUntil, clockAgain.PlayedUntil);
        Assert.Equal(story.Game.World.State.Territory, again.Game.World.State.Territory);
        Assert.Equal(story.Game.World.State.Events.Count, again.Game.World.State.Events.Count);

        again.Refresh();
        foreach (Phrasebook phrases in Languages)
        {
            var book = new LegendBook(again.Facts, again.History, phrases);
            IReadOnlyList<TextBlock> away = FateTexts.Away(again, book, save.Months);
            Assert.InRange(away.Count, 2, 6);
            Assert.All(away, t => Assert.DoesNotMatch(Untold, t.Text));
        }
    }

    [Fact]
    public async Task A_finished_world_can_be_taken_from_the_shelf()
    {
        var saves = new MemorySaves();
        Assert.Empty(FateShelf.Read(saves));
        FateStory story = await Begin(2, Destiny.LongSilence);
        SimulatedPlayer.Play(story.Game, PlayStyle.Aim);
        FateSave save = FateSave.Of(story.Game, new WorldClock(story.Game, 0), isPaused: false, FateStory.Rules);
        Assert.True(FateShelf.Add(saves, new FinishedWorld(save, story.Game.Ending!)));
        Assert.True(FateShelf.Add(saves, new FinishedWorld(save with { Rules = "old" }, new Ending(null, 200))));

        IReadOnlyList<FinishedWorld> shelf = FateShelf.Read(saves);
        Assert.Equal([new Ending(null, 200), story.Game.Ending!], shelf.Select(w => w.Ending));
        FateStory again = await FateStory.ContinueAsync(shelf[1].Save, Reference.ReadDefinitions());
        Assert.Equal(story.Game.Ending, again.Game.Ending);
        Assert.Equal(story.Game.World.State.Territory, again.Game.World.State.Territory);
        foreach (Phrasebook phrases in Languages)
        {
            Assert.All(shelf.SelectMany(w => FateTexts.OnShelf(w, canOpen: false, phrases)), t => Assert.DoesNotMatch(Untold, t.Text + t.Aside));
        }

        saves.Write("fate-shelf", "[{\"destiny\":7},3,");
        Assert.Empty(FateShelf.Read(saves));
    }

    [Fact]
    public void A_shelf_that_cannot_be_read_is_not_written_over()
    {
        var saves = new MemorySaves();
        Assert.True(FateShelf.Add(saves, Finished(1)));
        saves.CanRead = false;
        Assert.False(FateShelf.Add(saves, Finished(2)));
        Assert.Empty(FateShelf.Read(saves));
        saves.CanRead = true;
        Assert.True(FateShelf.Add(saves, Finished(2)));
        Assert.Equal([2, 1], FateShelf.Read(saves).Select(w => w.Save.Seed));
    }

    [Fact]
    public void A_damaged_shelf_is_set_aside()
    {
        var saves = new MemorySaves();
        foreach (string damaged in new[] { "[{\"destiny\":7},3,", "{}" })
        {
            saves.Write("fate-shelf", damaged);
            Assert.True(FateShelf.Add(saves, Finished(5)));
            Assert.Equal(5, Assert.Single(FateShelf.Read(saves)).Save.Seed);
        }
        Assert.Equal("[{\"destiny\":7},3,", saves.Read("fate-shelf-damaged-1"));
        Assert.Equal("{}", saves.Read("fate-shelf-damaged-2"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("{}")]
    [InlineData("[1]")]
    [InlineData("{\"rules\":\"x\",\"seed\":\"1\",\"aim\":9,\"months\":1")]
    public void A_damaged_save_is_no_save(string text) => Assert.Null(FateSave.Parse(text));

    [Fact]
    public void Saves_are_kept_in_a_folder()
    {
        string folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        var saves = new FolderSaves(folder);
        Assert.Null(saves.Read("world"));
        Assert.True(saves.Write("world", "one"));
        Assert.True(saves.Write("world", "two"));
        Assert.Equal("two", new FolderSaves(folder).Read("world"));
        Assert.True(saves.TryRead("none", out string? none));
        Assert.Null(none);
        Directory.CreateDirectory(Path.Combine(folder, "locked.json")); // something is there, but it cannot be read
        Assert.False(saves.TryRead("locked", out _));
        Directory.Delete(folder, recursive: true);
        File.WriteAllText(folder, "a file where the folder should be");
        Assert.False(saves.Write("world", "three"));
        File.Delete(folder);
    }

    private sealed class MemorySaves : ISaves
    {
        private readonly Dictionary<string, string> _texts = [];

        public bool CanRead { get; set; } = true;

        public bool TryRead(string name, out string? text)
        {
            text = CanRead ? _texts.GetValueOrDefault(name) : null;
            return CanRead;
        }

        public bool Write(string name, string text)
        {
            _texts[name] = text;
            return true;
        }
    }

    private static FinishedWorld Finished(long seed) =>
        new(new FateSave(FateStory.Rules, seed, Destiny.OneCrown, [], 2400, false, 0, 1, false, true), new Ending(null, 200));

    private static Task<FateStory> Begin(long seed, Destiny aim = Destiny.OneCrown) =>
        FateStory.BeginAsync(seed, aim, Reference.ReadDefinitions());
}
