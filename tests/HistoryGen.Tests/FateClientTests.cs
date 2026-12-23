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

    private static Task<FateStory> Begin(long seed, Destiny aim = Destiny.OneCrown) =>
        FateStory.BeginAsync(seed, aim, Reference.ReadDefinitions());
}
