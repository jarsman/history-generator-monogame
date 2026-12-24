using HistoryGen.Core.Definitions;
using HistoryGen.Core.History;
using HistoryGen.Core.Random;

namespace HistoryGen.Core.Chronicles;

/// <summary>The ways in which a player can push a history.</summary>
public enum NudgeKind
{
    FanWar,
    BlessHost,
    SwearPeace,
    GuideSeeker,
    CallSeeker,
    DimAltar,
    LoosePlague,
    BreakEarth,
    RouseWild,
    SendRain,
}

/// <summary>One push, aimed at someone.</summary>
/// <param name="Realm">The realm it is about. Null if it is about the whole world.</param>
/// <param name="Other">The second realm of a war or a peace.</param>
/// <param name="Subject">The town, mortal, god or band it is about, if there is one.</param>
public sealed record Nudge(NudgeKind Kind, Realm? Realm = null, Realm? Other = null, Subject? Subject = null);

/// <summary>
/// What a player can change in a history that runs by itself. Each push is an event,
/// and what comes of it links back to it. Looking for something to push changes
/// nothing: a history that is never pushed is exactly the one the generator tells.
/// </summary>
public sealed class HandOfFate
{
    private const int WarCoins = 300;
    private const int HostPercent = 40;
    private const int HostYears = 15;
    private const int HostEnvy = -10;
    private const int PeaceStanding = 40;

    /// <summary>Added to the odds of a breakthrough, in permille.</summary>
    private const int SeekerLuck = 525;

    /// <summary>Added to what a mortal at the threshold can do.</summary>
    private const int SeekerStrength = 37;

    private const int CalledStage = 1;
    private const int AltarLoss = -40;

    /// <summary>A god with less devotion than this has nothing left to lose.</summary>
    private const int LeastDevotion = 20;

    private const int QuakePercent = 12;
    private const int QuakeDoubt = -7;
    private const int RousedStrength = 60;
    private const int RainPercent = 12;

    private readonly Chronicle _story;
    private readonly List<(Realm Realm, int LastTick)> _hosts = [];
    private Pcg32? _dice;
    private int _firstPeople;

    internal HandOfFate(Chronicle story) => _story = story;

    private HistoryState State => _story.State;

    private int Year => _story.Year;

    /// <summary>Made when first needed, so that it only exists in histories that are pushed.</summary>
    private Pcg32 Dice => _dice ??= State.Stream("fate");

    // How the world stands.

    /// <summary>The share of all owned land that the largest realm holds, in permille.</summary>
    public int LargestRealmPermille()
    {
        Dictionary<int, int> land = LandOfRealms();
        return land.Count == 0 ? 0 : (int)(land.Values.Max() * 1000L / land.Values.Sum());
    }

    /// <summary>How many mortals took the throne of a god.</summary>
    public int ThronesTaken => _story.Records.Cultivators.Count(c => c.State == CultivatorState.Ascended);

    /// <summary>The people of all realms, in permille of those when the chronicle began.</summary>
    public int PeoplePermille() => (int)(CountEveryone() * 1000L / Math.Max(1, _firstPeople));

    // Pushing.

    /// <summary>Someone to aim a push at, or null if this kind makes no sense now.</summary>
    public Nudge? Find(NudgeKind kind, Pcg32 dice)
    {
        // A realm can lose its last town and still have a ruler. Nothing can be done for it, or to it.
        Realm[] realms = [.. State.LivingRealms.Where(HasTowns)];
        if (realms.Length == 0)
        {
            return null;
        }
        Dictionary<int, int> land = LandOfRealms();
        Realm largest = realms.MaxBy(r => land.GetValueOrDefault(r.Id))!;
        Nudge? found = kind switch
        {
            NudgeKind.FanWar => FindWar(largest, realms),
            NudgeKind.BlessHost => new Nudge(kind, largest),
            NudgeKind.SwearPeace => realms.Where(r => CanSwear(largest, r)).MinBy(r => _story.StandingOf(largest, r)) is { } other
                ? new Nudge(kind, largest, other)
                : null,
            NudgeKind.GuideSeeker => _story.Ascension.Walking.Where(CanGuide)
                .OrderByDescending(c => c.Stage).ThenByDescending(c => c.Talent).FirstOrDefault() is { } seeker
                ? new Nudge(kind, Subject: seeker.Figure)
                : null,
            NudgeKind.CallSeeker => TownNudge(kind, dice.Pick(realms), dice),
            NudgeKind.DimAltar => _story.Ascension.WeakestGod() is { } god ? new Nudge(kind, Subject: god) : null,
            NudgeKind.LoosePlague => new Nudge(kind, realms.MaxBy(_story.PeopleOf)),
            NudgeKind.BreakEarth => TownNudge(kind, dice.Pick(realms), dice),
            NudgeKind.RouseWild => _story.Wild.Bands.MaxBy(b => b.Strength) is { } band ? new Nudge(kind, Subject: band) : null,
            NudgeKind.SendRain => new Nudge(kind, dice.Pick(realms)),
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
        return found is not null && IsPossible(found) ? found : null;
    }

    /// <summary>Whether a push found earlier still makes sense.</summary>
    public bool IsPossible(Nudge nudge)
    {
        if (_story.Year == 0 || (nudge.Realm is { } realm && !HasTowns(realm)) || (nudge.Other is { } other && !HasTowns(other)))
        {
            return false;
        }
        return nudge.Kind switch
        {
            NudgeKind.FanWar => nudge.Subject is Site prize && prize.Owner == nudge.Other && !prize.IsRuined
                && CanFight(nudge.Realm!, nudge.Other!),
            NudgeKind.BlessHost => nudge.Realm!.HostBlessing == 0,
            NudgeKind.SwearPeace => CanSwear(nudge.Realm!, nudge.Other!),
            NudgeKind.GuideSeeker => SeekerOf(nudge) is { } seeker && CanGuide(seeker),
            NudgeKind.CallSeeker => !_story.Ascension.IsFull && IsTownOf(nudge),
            NudgeKind.DimAltar => _story.Ascension.FollowersOf((Deity)nudge.Subject!).Any(r => r.Devotion >= LeastDevotion),
            NudgeKind.LoosePlague => _story.Disasters.Outbreaks.Count == 0,
            NudgeKind.BreakEarth => IsTownOf(nudge),
            NudgeKind.RouseWild => _story.Wild.Bands.Exists(b => b.Strength < Wild.MaxStrength),
            _ => true,
        };
    }

    /// <summary>Pushes the history.</summary>
    /// <returns>The event of the push. What came of it at once is told after it.</returns>
    public HistoryEvent Push(Nudge nudge)
    {
        if (!IsPossible(nudge))
        {
            throw new InvalidOperationException($"{nudge.Kind} is not possible now.");
        }
        return nudge.Kind switch
        {
            NudgeKind.FanWar => FanWar(nudge.Realm!, nudge.Other!, (Site)nudge.Subject!),
            NudgeKind.BlessHost => BlessHost(nudge.Realm!),
            NudgeKind.SwearPeace => SwearPeace(nudge.Realm!, nudge.Other!),
            NudgeKind.GuideSeeker => GuideSeeker(SeekerOf(nudge)!),
            NudgeKind.CallSeeker => CallSeeker(nudge.Realm!, (Site)nudge.Subject!),
            NudgeKind.DimAltar => DimAltar((Deity)nudge.Subject!),
            NudgeKind.LoosePlague => LoosePlague(nudge.Realm!),
            NudgeKind.BreakEarth => BreakEarth(nudge.Realm!, (Site)nudge.Subject!),
            NudgeKind.RouseWild => RouseWild(),
            _ => SendRain(nudge.Realm!),
        };
    }

    internal void CountThePeople() => _firstPeople = CountEveryone();

    internal void EndMonth()
    {
        foreach ((Realm realm, int lastTick) in _hosts.ToArray())
        {
            if (_story.Tick >= lastTick)
            {
                realm.HostBlessing = 0;
                _hosts.Remove((realm, lastTick));
            }
        }
    }

    private int CountEveryone() => State.LivingRealms.Sum(_story.PeopleOf);

    private Dictionary<int, int> LandOfRealms() =>
        State.Territory.Where(id => id > 0).CountBy(id => id).ToDictionary(r => r.Key, r => r.Value);

    private bool HasTowns(Realm realm) => Chronicle.IsLive(realm) && _story.SitesOf(realm).Length > 0;

    private HistoryEvent Tell(
        string variant, int importance, (string Role, Subject Subject)[] who, Site? site = null, HistoryEvent? cause = null) =>
        _story.Tell("event.fate", importance, who, [("variant", variant)], [cause], site);

    private Nudge? TownNudge(NudgeKind kind, Realm realm, Pcg32 dice) =>
        new(kind, realm, Subject: dice.Pick(_story.SitesOf(realm)));

    private static bool IsTownOf(Nudge nudge) => nudge.Subject is Site { IsRuined: false } town && town.Owner == nudge.Realm;

    // War and peace.

    private Nudge? FindWar(Realm attacker, Realm[] realms)
    {
        Realm? defender = realms.Where(r => CanFight(attacker, r)).MinBy(_story.ArmyOf);
        if (defender is null)
        {
            return null;
        }
        Site[] towns = _story.SitesOf(defender);
        Site prize = Chronicle.Nearest(towns.Where(s => !s.IsCapital), attacker.Capital) ?? towns[0];
        return new Nudge(NudgeKind.FanWar, attacker, defender, prize);
    }

    private bool CanFight(Realm attacker, Realm defender) =>
        attacker != defender && !_story.War.InWar(attacker) && !_story.War.InWar(defender)
        && !_story.War.AreAtWar(attacker, defender) && !_story.War.HasRebellion(attacker)
        && _story.AreNeighbours(attacker, defender);

    private bool CanSwear(Realm a, Realm b) =>
        a != b && !a.SwornAllies.Contains(b) && !_story.War.AreAtWar(a, b) && _story.RelationOf(a, b) is not null;

    private HistoryEvent FanWar(Realm attacker, Realm defender, Site prize)
    {
        HistoryEvent push = Tell("war", 60, [("civ", attacker), ("other", defender), ("site", prize)], prize);
        if (attacker.SwornAllies.Contains(defender))
        {
            _story.War.BreakAlliance(attacker, defender, push);
        }
        attacker.Treasury += WarCoins;
        _story.War.Declare(attacker, defender, "cause.claim", prize, push);
        return push;
    }

    /// <summary>Neighbours who are no friends envy the blessed.</summary>
    private HistoryEvent BlessHost(Realm realm)
    {
        realm.HostBlessing = HostPercent;
        _hosts.Add((realm, _story.Tick + HostYears * 12));
        HistoryEvent push = Tell("host", 55, [("civ", realm)], realm.Capital);
        foreach (Realm other in State.LivingRealms)
        {
            if (other != realm && _story.AreNeighbours(realm, other) && !realm.SwornAllies.Contains(other)
                && _story.StandingOf(realm, other) < 0)
            {
                other.Grudges.TryAdd(realm, new Grudge("cause.envy", push));
                _story.ShiftStanding(realm, other, HostEnvy, push);
            }
        }
        return push;
    }

    private HistoryEvent SwearPeace(Realm a, Realm b)
    {
        HistoryEvent push = Tell("peace", 55, [("civ", a), ("other", b)], a.Capital);
        a.Grudges.Remove(b);
        b.Grudges.Remove(a);
        _story.SetStanding(a, b, Math.Max(PeaceStanding, _story.StandingOf(a, b)));
        _story.War.SwearAlliance(a, b, push);
        return push;
    }

    // Seekers and gods.

    private Cultivator? SeekerOf(Nudge nudge) => _story.Ascension.Walking.FirstOrDefault(c => c.Figure == nudge.Subject);

    /// <summary>At the threshold there is no next stage, only strength for the fight with a god.</summary>
    private bool CanGuide(Cultivator seeker) =>
        seeker.Figure.IsAlive
        && (!_story.Ascension.IsAtThreshold(seeker) || seeker.Figure.Traits["skill_lore"] < 100 || seeker.Figure.Traits["skill_war"] < 100);

    private HistoryEvent GuideSeeker(Cultivator seeker)
    {
        HistoryEvent push = Tell("guide", 45, [("figure", seeker.Figure)], seeker.Figure.Home, seeker.LastEvent);
        seeker.LastEvent = push;
        if (_story.Ascension.IsAtThreshold(seeker))
        {
            Ascension.Harden(seeker.Figure, SeekerStrength);
            seeker.Progress = Math.Max(seeker.Progress, _story.Ascension.StageOf(seeker).Need);
        }
        else
        {
            _story.Ascension.BreakThrough(seeker, SeekerLuck);
        }
        return push;
    }

    private HistoryEvent CallSeeker(Realm realm, Site home)
    {
        int maturity = realm.Race.MaturityAge;
        Figure figure = _story.AddPerson(realm, Dice.Range(maturity, maturity + 15), home);
        Cultivator seeker = _story.Ascension.Begin(figure, CalledStage, null);
        HistoryEvent push = Tell("call", 45, [("figure", figure), ("site", home)], home);
        seeker.LastEvent = push;
        return push;
    }

    private HistoryEvent DimAltar(Deity god)
    {
        foreach (Realm realm in _story.Ascension.FollowersOf(god))
        {
            Religion.Inspire(realm, AltarLoss);
            Religion.Please(realm, AltarLoss);
        }
        return Tell("altar", 50, [("god", god)]);
    }

    // The land and its people.

    private HistoryEvent LoosePlague(Realm realm)
    {
        HistoryEvent push = Tell("plague", 55, [("civ", realm)], realm.Capital);
        _story.Towns.BreakOut(realm, push, Dice);
        return push;
    }

    /// <summary>The whole realm suffers, and its people doubt their gods.</summary>
    private HistoryEvent BreakEarth(Realm realm, Site center)
    {
        HistoryEvent push = Tell("earth", 55, [("civ", realm), ("site", center)], center);
        int deaths = 0;
        foreach (Site site in _story.SitesOf(realm))
        {
            int dead = site.TotalPopulation * QuakePercent / 100;
            Chronicle.AddPeople(site, -dead);
            site.State = "state.declining";
            deaths += dead;
        }
        _story.Tell("event.disaster", 65, [("civ", realm), ("site", center)],
            [("variant", "earthquake"), ("severity_key", "severity.terrible"), ("deaths", deaths)], [push], center);
        Religion.Inspire(realm, QuakeDoubt);
        return push;
    }

    private HistoryEvent RouseWild()
    {
        Band strongest = _story.Wild.Bands.MaxBy(b => b.Strength)!;
        HistoryEvent push = Tell("wild", 50, [("band", strongest)], cause: strongest.FoundedEvent);
        foreach (Band band in _story.Wild.Bands)
        {
            band.Strength = Math.Min(Wild.MaxStrength, band.Strength + RousedStrength);
            band.RousedEvent = push;
        }
        return push;
    }

    private HistoryEvent SendRain(Realm realm)
    {
        foreach (Site site in _story.SitesOf(realm))
        {
            Chronicle.AddPeople(site, site.TotalPopulation * RainPercent / 100);
            site.State = "state.thriving";
        }
        realm.DroughtUntil = Math.Min(realm.DroughtUntil, Year - 1);
        return Tell("rain", 50, [("civ", realm)], realm.Capital);
    }
}
