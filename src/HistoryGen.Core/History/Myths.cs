using HistoryGen.Core.Definitions;
using HistoryGen.Core.Random;
using HistoryGen.Core.Schema;

namespace HistoryGen.Core.History;

/// <summary>An oath between the first heroes of two peoples that nobody has broken.</summary>
internal sealed record OldOath(Forebear First, Forebear Second, HistoryEvent Event)
{
    /// <summary>Who has sworn or decided to keep it for as long as they rule, and between which realms.</summary>
    public HashSet<(Figure Ruler, Realm Realm, Realm Other)> Keepers { get; } = [];

    public bool Binds(string raceA, string raceB) =>
        (First.Species.RaceKey == raceA && Second.Species.RaceKey == raceB) || (First.Species.RaceKey == raceB && Second.Species.RaceKey == raceA);
}

/// <summary>What a hero called down on the one who broke an oath. It follows a ruling house until someone swears the oath again.</summary>
public sealed class Curse(string key, Forebear wronged, Forebear traitor, Dynasty house, HistoryEvent borne)
{
    public const string NoBed = "curse.no_bed";
    public const string OwnKin = "curse.own_kin";
    public const string Hunger = "curse.hunger";

    internal static readonly string[] All = [NoBed, OwnKin, Hunger];

    public string Key { get; } = key;

    public Forebear Wronged { get; } = wronged;

    public Forebear Traitor { get; } = traitor;

    /// <summary>The house that bears it.</summary>
    public Dynasty House { get; internal set; } = house;

    /// <summary>How the house came to bear it.</summary>
    public HistoryEvent BorneEvent { get; internal set; } = borne;

    /// <summary>The last time it struck, since it last came to the house.</summary>
    public HistoryEvent? LastStrike { get; internal set; }

    /// <summary>How it was lifted, or died out.</summary>
    public HistoryEvent? EndedEvent { get; internal set; }

    /// <summary>The ruler who mocked it.</summary>
    internal Figure? Mocker { get; set; }

    /// <summary>The rulers who have done what they would do about it.</summary>
    internal HashSet<Figure> Answered { get; } = [];
}

/// <summary>
/// The time between the birth of the peoples and the first realms: the first hero of each people, the
/// oaths they swore, and the one that was broken.
/// </summary>
/// <remarks>Written after <see cref="Origins"/>, with random streams of its own.</remarks>
internal static class Myths
{
    /// <summary>So many years before the first thing that is remembered of the realms.</summary>
    private static readonly IntRange BeforeRealms = new(900, 2600);

    public static void Write(HistoryState state)
    {
        Species[] peoples = [.. state.Species.Where(s => s.RaceKey is not null)];
        if (peoples.Length < 2)
        {
            return;
        }
        MythRules rules = state.Definitions.Chronicle.Myths;
        Pcg32 rng = state.Stream("myths");
        Era era = state.Era;
        int year = state.Events.Where(e => e.Era == Era.Backstory).Min(e => e.Year) - rng.Range(BeforeRealms);
        state.Era = Era.Origins;

        List<Forebear> heroes = [.. peoples.Select(p => AddHero(state, rng, p, year + rng.Range(0, 60)))];
        // The traitor's people must have a house that still rules.
        Forebear traitor = rng.Pick([.. heroes.Where(h => HousesOf(state, h).Length > 0)]);
        heroes.Remove(traitor);
        Forebear wronged = rng.Pick([.. heroes]);
        heroes.Remove(wronged);
        if (heroes.Count >= 2)
        {
            Swear(state, heroes[0], heroes[1], rng.Pick(rules.Oaths), year + rng.Range(65, 90));
        }

        string promise = rng.Pick(rules.Oaths);
        HistoryEvent oath = TellOath(state, wronged, traitor, promise, year + rng.Range(65, 90));
        int broken = oath.Year + rng.Range(2, 20);
        HistoryEvent betrayal = state.AddEvent("event.oath_betrayed", broken, 80,
            [("traitor", traitor), ("hero", wronged), ("species", traitor.Species), ("other_species", wronged.Species)], [("variant", promise)], [oath], cell: CellOf(state, wronged));
        string key = rng.Pick(rules.Curses);
        HistoryEvent cursed = state.AddEvent("event.cursed", broken, 85,
            [("hero", wronged), ("traitor", traitor), ("god", wronged.Species.Shaper)], [("curse_key", key)], [betrayal], cell: CellOf(state, wronged));

        state.Era = Era.Backstory;
        Dynasty house = rng.Pick(HousesOf(state, traitor));
        HistoryEvent borne = state.AddEvent("event.curse_borne", house.FoundedYear, 60,
            [("dynasty", house), ("civ", house.Realm), ("traitor", traitor)], [("curse_key", key)], [cursed, house.FoundedEvent], house.Realm.Capital);
        state.Curse = new Curse(key, wronged, traitor, house, borne);
        state.Era = era;
    }

    /// <summary>The houses of a hero's people that rule today.</summary>
    private static Dynasty[] HousesOf(HistoryState state, Forebear hero) =>
        [.. state.LivingRealms.Where(r => r.RaceKey == hero.Species.RaceKey).OrderBy(r => r.Id).Select(r => r.House)];

    /// <summary>The first of a people whose name is remembered, for the way of life they gave it.</summary>
    private static Forebear AddHero(HistoryState state, Pcg32 rng, Species people, int year)
    {
        Language language = state.Definitions.FindRace(people.RaceKey!)!.Language;
        Name meaning = state.Names.Pick("forebear", rng, "person", language);
        string sex = rng.ChancePermille(500) ? "sex.female" : "sex.male";
        var hero = new Forebear(state.Forebears.Count + 1, people, sex, state.Names.WithWord(meaning, "forebear", Site.WithoutPrefix(sex)));
        state.Forebears.Add(hero);
        string gift = state.LivingRealms.Where(r => r.RaceKey == people.RaceKey && r.Livelihood is not null).MinBy(r => r.Founded)?.Livelihood!.Key is { } way
            ? Site.WithoutPrefix(way) : "fire";
        hero.FirstEvent = state.AddEvent("event.hero_deed", year, 75, [("hero", hero), ("species", people), ("god", people.Shaper)],
            [("biome_key", people.BiomeKey), ("region_id", people.RegionId), ("variant", gift)], [people.EmergedEvent], cell: CellOf(state, hero));
        return hero;
    }

    private static void Swear(HistoryState state, Forebear first, Forebear second, string promise, int year)
    {
        HistoryEvent oath = TellOath(state, first, second, promise, year);
        state.OldOaths.Add(new OldOath(first, second, oath));
    }

    private static HistoryEvent TellOath(HistoryState state, Forebear first, Forebear second, string promise, int year) =>
        state.AddEvent("event.old_oath", year, 75,
            [("first", first), ("second", second), ("species", first.Species), ("other_species", second.Species)], [("variant", promise)],
            [first.FirstEvent, second.FirstEvent], cell: CellOf(state, first));

    private static (int X, int Y) CellOf(HistoryState state, Forebear hero) => (hero.Species.Cell % state.Map.Size, hero.Species.Cell / state.Map.Size);
}
