using Client.Ui;
using Game.Fate;
using HistoryGen.Core.Chronicles;
using HistoryGen.Core.History;
using HistoryGen.Core.Legends;

namespace Client.Screens;

/// <summary>The texts of the idle game, in the language of a book.</summary>
public static class FateTexts
{
    /// <summary>How many of the newest events the chronicle shows.</summary>
    private const int LongestChronicle = 120;

    /// <summary>How many events tell what happened while the player was away.</summary>
    private const int MostAway = 5;

    /// <summary>Makes what came of a choice more important to the one who made it.</summary>
    private const int BonusIfByPlayer = 15;

    public static string NameOf(Destiny destiny, Phrasebook phrases) => phrases[KeyOf(destiny)];

    /// <summary>When it comes true.</summary>
    public static string RuleOf(Destiny destiny, Phrasebook phrases) => phrases[KeyOf(destiny) + ".rule"];

    public static string TitleOf(NudgeKind kind, Phrasebook phrases) => phrases[KeyOf(kind)];

    /// <summary>What it costs, or may bring besides.</summary>
    public static string PriceOf(NudgeKind kind, Phrasebook phrases) => phrases[KeyOf(kind) + ".price"];

    /// <summary>What it does, with the names of those it is about.</summary>
    public static string EffectOf(Nudge push, LegendBook book)
    {
        var names = new List<(string, Word)>();
        void Add(string role, Subject? subject)
        {
            if (subject is not null)
            {
                names.Add((role, book.Display(subject.Kind, subject.Id)));
            }
        }
        Add("civ", push.Realm);
        Add("other", push.Other);
        Add(push.Subject switch { Site => "site", Figure => "figure", Deity => "god", _ => "band" }, push.Subject);
        string text = book.Phrases.Fill(KeyOf(push.Kind) + ".effect", [.. names]);
        return char.ToUpperInvariant(text[0]) + text[1..];
    }

    /// <summary>Which ending it pushes the world towards or away from: "+ One Crown".</summary>
    public static string PushOf(NudgeKind kind, Phrasebook phrases)
    {
        foreach (Destiny destiny in Enum.GetValues<Destiny>())
        {
            if (Destinies.EffectOf(kind, destiny) is not 0 and var push)
            {
                return (push > 0 ? "+ " : "− ") + NameOf(destiny, phrases);
            }
        }
        return "";
    }

    /// <summary>The year, and what the world is doing.</summary>
    public static (string Year, string State) Status(FateGame game, bool isPaused, Phrasebook phrases)
    {
        int month = game.HasEnded ? game.Months - 1 : game.Months; // an ended world stays in its last month
        return (phrases.Fill("fate.year", ("year", 1 + month / 12), ("month", 1 + month % 12)),
            game.HasEnded ? phrases["fate.ended"]
            : game.IsHeld ? phrases["fate.held"]
            : isPaused ? phrases["fate.paused"]
            : phrases.Fill("fate.next", ("year", NextCrossroads(game))));
    }

    /// <summary>What to do while no crossroads waits.</summary>
    public static string Quiet(FateGame game, Phrasebook phrases) =>
        phrases.Fill(game.LetsWorldDecide ? "fate.quiet_decides" : "fate.quiet", ("year", NextCrossroads(game)));

    public static string Tell(News news, LegendBook book) =>
        news.IsByPlayer ? book.Phrases.Fill("fate.by_you", ("event", book.Tell(news.Event))) : book.Tell(news.Event);

    public static IReadOnlyList<TextBlock> Chronicle(FateStory story, LegendBook book)
    {
        if (story.News.Count == 0)
        {
            return [new TextBlock(TextStyle.Body, book.Phrases["fate.no_news"])];
        }
        return [.. story.News.Take(LongestChronicle)
            .Select(n => new TextBlock(n.IsByPlayer ? TextStyle.MarkedItem : TextStyle.Item, Tell(n, book)))];
    }

    /// <summary>A finished world, in two or three lines.</summary>
    public static IReadOnlyList<TextPart> OnShelf(FinishedWorld world, bool canOpen, Phrasebook phrases)
    {
        string ending = world.Ending.Destiny is { } destiny ? KeyOf(destiny) : "destiny.none";
        var parts = new List<TextPart>
        {
            new(phrases[ending], 16, Theme.Gold, phrases.Fill("fate.shelf_year", ("year", world.Ending.Year))),
            new(world.Ending.Destiny == world.Save.Aim
                ? phrases["fate.aim_met"]
                : phrases.Fill("fate.shelf_aim", ("destiny", NameOf(world.Save.Aim, phrases))), 14, Theme.Paper),
        };
        if (!canOpen)
        {
            parts.Add(new(phrases["fate.shelf_old"], 14, Theme.Paper));
        }
        return parts;
    }

    /// <summary>What a player missed.</summary>
    /// <param name="since">The month from which on they were away.</param>
    public static IReadOnlyList<TextBlock> Away(FateStory story, LegendBook book, int since)
    {
        Phrasebook phrases = book.Phrases;
        News[] greatest = [.. story.News
            .Where(n => (n.Event.Number("year") - 1) * 12 + n.Event.Number("month") - 1 >= since)
            .OrderByDescending(n => n.Event.Number("importance") + (n.IsByPlayer ? BonusIfByPlayer : 0))
            .Take(MostAway)
            .OrderBy(n => n.Event.Number("event_id"))];
        return
        [
            new TextBlock(TextStyle.Heading, phrases.Fill("fate.away_heading", ("from", 1 + since / 12), ("to", 1 + (story.Game.Months - 1) / 12))),
            .. greatest.Length == 0
                ? [new TextBlock(TextStyle.Body, phrases["fate.no_news"])]
                : greatest.Select(n => new TextBlock(n.IsByPlayer ? TextStyle.MarkedItem : TextStyle.Item, Tell(n, book))),
        ];
    }

    /// <summary>How the world ended, and what the player did for it.</summary>
    public static IReadOnlyList<TextBlock> EndingOf(FateStory story, LegendBook book)
    {
        Phrasebook phrases = book.Phrases;
        Ending ending = story.Game.Ending!;
        string key = ending.Destiny is { } destiny ? KeyOf(destiny) : "destiny.none";
        News[] pushes = [.. story.News.Where(n => n.Event.Text("type") == "event.fate").Reverse()];
        return
        [
            new TextBlock(TextStyle.Heading, phrases[key]),
            new TextBlock(TextStyle.Body, phrases.Fill(key + ".ending", ("year", ending.Year))),
            new TextBlock(TextStyle.Body, phrases[ending.Destiny == story.Game.Aim ? "fate.aim_met" : "fate.aim_missed"]),
            new TextBlock(TextStyle.Heading, phrases["fate.your_hand"]),
            .. pushes.Length == 0
                ? [new TextBlock(TextStyle.Body, phrases["fate.no_push"])]
                : pushes.Select(p => new TextBlock(TextStyle.Item, book.Tell(p.Event))),
        ];
    }

    private static int NextCrossroads(FateGame game) =>
        (game.Months / 12 / FateGame.YearsBetweenCrossroads + 1) * FateGame.YearsBetweenCrossroads;

    private static string KeyOf(Destiny destiny) => destiny switch
    {
        Destiny.OneCrown => "destiny.crown",
        Destiny.MortalHeaven => "destiny.heaven",
        _ => "destiny.silence",
    };

    private static string KeyOf(NudgeKind kind) => kind switch
    {
        NudgeKind.FanWar => "nudge.war",
        NudgeKind.BlessHost => "nudge.host",
        NudgeKind.SwearPeace => "nudge.peace",
        NudgeKind.GuideSeeker => "nudge.guide",
        NudgeKind.CallSeeker => "nudge.call",
        NudgeKind.DimAltar => "nudge.altar",
        NudgeKind.LoosePlague => "nudge.plague",
        NudgeKind.BreakEarth => "nudge.earth",
        NudgeKind.RouseWild => "nudge.wild",
        _ => "nudge.rain",
    };
}
