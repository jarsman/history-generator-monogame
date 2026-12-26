using Client.Maps;
using Game.Fate;
using HistoryGen.Core.Chronicles;
using HistoryGen.Core.Definitions;
using HistoryGen.Core.History;
using HistoryGen.Core.Legends;
using HistoryGen.Core.World;
using HistoryGen.Package;
using Microsoft.Xna.Framework;

namespace Client.Screens;

/// <param name="Event">In the facts of now.</param>
/// <param name="IsByPlayer">Whether the player did it, or it came of what they did.</param>
public readonly record struct News(Fact Event, bool IsByPlayer);

/// <summary>A running world of the idle game, with what showing it needs. It has no texts, so it serves every language.</summary>
public sealed class FateStory
{
    /// <summary>Events at least this important are news. An untouched world has about one a year.</summary>
    private const int Major = 60;

    /// <summary>The least importance of what came of a choice of the player.</summary>
    private const int MajorIfByPlayer = 40;

    /// <summary>How many steps from a choice its effects still count as the player's work: a war, its battles, the towns taken, the fall of a realm.</summary>
    private const int LongestChain = 4;

    /// <summary>The name of the save. The free game has one.</summary>
    public const string SaveName = "fate-1";

    /// <summary>Under other rules a seed and its answers would tell another history.</summary>
    public static readonly string Rules = $"{WorldVersions.HistoryOf(WorldBuilder.GeneratorVersion)}/{FateGame.RulesVersion}";

    private int _eventsSeen;

    public FateStory(FateGame game, WorldDefinitions land, HistoryDefinitions history)
    {
        Game = game;
        History = history;
        HistoryState state = game.World.State;
        _eventsSeen = state.Events.Count;
        Facts = new Facts(HistoryRows.Build(state));
        Map = new MapData(state.Map.ToCells(), state.Map.Size, land, history, Facts);
        News = FindNews();
    }

    public FateGame Game { get; }

    public HistoryDefinitions History { get; }

    /// <summary>The world as it stood at the last <see cref="Refresh"/>.</summary>
    public Facts Facts { get; private set; }

    public MapData Map { get; }

    /// <summary>What a player should hear of, the newest first.</summary>
    public IReadOnlyList<News> News { get; private set; } = [];

    /// <summary>Makes a world away from the thread that draws. In a browser there is no other, so there it waits.</summary>
    public static Task<FateStory> BeginAsync(long seed, Destiny aim, IReadOnlyDictionary<string, string> definitions) =>
        MakeAsync(seed, past => new FateGame(past, aim), definitions);

    /// <summary>Makes the world of a save again and plays it up to where it was. The time since then has not passed in it yet.</summary>
    public static Task<FateStory> ContinueAsync(FateSave save, IReadOnlyDictionary<string, string> definitions) =>
        MakeAsync(save.Seed, past => FateGame.Replay(past, save.Aim, save.Answers, save.Months, save.LetsWorldDecide), definitions);

    private static Task<FateStory> MakeAsync(
        long seed, Func<HistoryState, FateGame> play, IReadOnlyDictionary<string, string> definitions) => Task.Run(() =>
    {
        WorldDefinitions land = WorldDefinitions.Parse(definitions);
        HistoryDefinitions history = HistoryDefinitions.Parse(definitions);
        HistoryState past = Backstory.Write(WorldGenerator.Generate(new WorldSettings(seed), land), history);
        return new FateStory(play(past), land, history);
    });

    /// <summary>Whether something happened since the last time this was asked that the player should see at once.</summary>
    public bool HasNews()
    {
        List<HistoryEvent> events = Game.World.State.Events;
        bool found = events.Skip(_eventsSeen).Any(e => e.Importance >= Major);
        _eventsSeen = events.Count;
        return found;
    }

    /// <summary>Reads the world anew. It takes some milliseconds, more in a browser, so not in every frame.</summary>
    public void Refresh()
    {
        Facts = new Facts(HistoryRows.Build(Game.World.State));
        Map.Read(Facts);
        News = FindNews();
    }

    /// <summary>The places on the map that a push is about.</summary>
    public static IReadOnlyList<Point> PlacesOf(Nudge push)
    {
        Site?[] sites = [push.Realm?.Capital, push.Other?.Capital, push.Subject as Site, (push.Subject as Figure)?.Home];
        var places = sites.OfType<Site>().Select(s => new Point(s.X, s.Y)).ToList();
        if (push.Subject is Band band)
        {
            places.Add(new Point(Math.Max(0, band.X), band.Y));
        }
        return [.. places.Distinct()];
    }

    public static Point? PlaceOf(Fact e) =>
        e.NumberOrNull("cell_x") is { } x && e.NumberOrNull("cell_y") is { } y ? new Point(x, y) : null;

    private News[] FindNews()
    {
        ILookup<int, int> causes = Facts["event_cause"].ToLookup(c => c.Number("event_id"), c => c.Number("cause_event_id"));
        // How many steps an event is away from a choice. A cause always has the smaller id.
        var steps = new Dictionary<int, int>();
        var news = new List<News>();
        foreach (Fact e in Facts.ChronicleEvents)
        {
            int id = e.Number("event_id");
            int step = e.Text("type") == "event.fate"
                ? 0
                : causes[id].Select(c => steps.GetValueOrDefault(c, LongestChain) + 1).DefaultIfEmpty(int.MaxValue).Min();
            bool isByPlayer = step <= LongestChain;
            if (isByPlayer)
            {
                steps[id] = step;
            }
            if (e.Number("importance") >= (isByPlayer ? MajorIfByPlayer : Major))
            {
                news.Add(new News(e, isByPlayer));
            }
        }
        news.Reverse();
        return [.. news];
    }
}
