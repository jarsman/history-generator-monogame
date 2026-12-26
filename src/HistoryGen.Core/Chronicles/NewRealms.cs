using HistoryGen.Core.History;
using HistoryGen.Core.Random;

namespace HistoryGen.Core.Chronicles;

/// <summary>
/// Realms that begin in the chronicle, in an uprising (see <see cref="Uprisings"/>) or
/// with pioneers. Pioneers leave an old realm for a ruin or for land that nobody
/// holds. They set out more often when the world has become emptier than it was.
/// </summary>
internal sealed class NewRealms(Chronicle story) : Chapter(story)
{
    /// <summary>The chance in a year that pioneers set out, in permille: at any time, and for each realm that is missing.</summary>
    private const int Wanderlust = 2;
    private const int CallOfTheEmptyLand = 8;

    /// <summary>The months in which a new realm starts no war.</summary>
    private const int MonthsOfPeace = 180;

    /// <summary>A town with fewer people sends nobody.</summary>
    private const int LeastPeople = 400;

    private const int Tries = 60;

    private Pcg32 _dice = null!;
    private int _usual;

    public void SetUp()
    {
        _dice = State.Stream("chronicle_pioneers");
        _usual = State.LivingRealms.Count;
    }

    public void EndYear()
    {
        int missing = _usual - State.LivingRealms.Count;
        if (missing < 0 || !_dice.ChancePermille(Wanderlust + CallOfTheEmptyLand * missing))
        {
            return;
        }
        Realm[] crowded = [.. Story.LivingRealms.Where(r => Chronicle.Largest(Story.SitesOf(r))?.TotalPopulation >= LeastPeople)];
        if (crowded.Length == 0)
        {
            return;
        }
        Realm origin = _dice.Pick(crowded);
        Site? ruin = PickRuin();
        (int X, int Y)? wild = PickWilderness(origin);
        if (ruin is not null && (wild is null || _dice.ChancePermille(450)))
        {
            SetOut(origin, ruin, ruin.Cell);
        }
        else if (wild is { } cell)
        {
            SetOut(origin, null, cell);
        }
    }

    /// <summary>A realm that has a name and nothing else yet. The caller gives it a seat.</summary>
    /// <param name="parent">The realm its people come from.</param>
    public Realm Raise(Realm parent, Name name, int cell, Dictionary<string, int> values)
    {
        var realm = new Realm(State.Entities.Count + 1, parent.Race, name, cell)
        {
            IsFallen = false,
            Parent = parent,
            Values = values,
            Founded = Year,
            Faith = parent.Faith,
            Weariness = MonthsOfPeace,
        };
        realm.Dice = State.Stream("chronicle_realm", realm.Id);
        State.Entities.Add(realm);
        State.LivingRealms.Add(realm);
        return realm;
    }

    /// <summary>Once it has its land: neighbours, knowledge, gods, a market and a ruler.</summary>
    /// <param name="origin">The realm it was part of until now.</param>
    public void Establish(Realm realm, Realm origin, Figure founder, bool isHeir)
    {
        HistoryEvent founding = realm.FoundedEvent!;
        Story.Livelihoods.Enrol(realm);
        Story.MeetOthers(realm);
        Story.Tech.Inherit(realm, origin, founding);
        Religion.Enrol(realm);
        Story.Economy.Enrol(realm);
        Story.Occupations.Enrol(realm);
        Story.Court.EnthroneFounder(realm, founder, isHeir, founding);
    }

    /// <summary>The ruin of the largest kind of place that nobody owns, once ten years have passed.</summary>
    private Site? PickRuin() => State.Sites
        .Where(s => s.IsRuined && !s.IsLair && !s.IsNest && s.RuinedYear < Year - 10 && State.Territory[Story.CellOf(s)] == 0)
        .MaxBy(s => State.Definitions.SiteType(s.Type).Rank);

    /// <summary>The best of some random spots that are free and away from every town.</summary>
    private (int X, int Y)? PickWilderness(Realm origin)
    {
        int size = State.Map.Size;
        int distance = Story.Placement.Spacing * 3 / 2;
        (int X, int Y)? best = null;
        int highest = 0;
        for (int k = 0; k < Tries; k++)
        {
            int x = _dice.Index(size);
            int y = _dice.Index(size);
            int score = State.Territory[y * size + x] == 0 ? Story.Land.Score(origin.Race, y * size + x) : 0;
            if (score > highest && !State.Sites.Exists(s => s.SquaredDistanceTo(x, y) < distance * distance))
            {
                highest = score;
                best = (x, y);
            }
        }
        return best;
    }

    private void SetOut(Realm origin, Site? ruin, (int X, int Y) place)
    {
        Site home = Chronicle.Largest(Story.SitesOf(origin))!;
        int maturity = origin.Race.MaturityAge;
        Figure leader = Story.Court.RestlessNobleOf(origin)
            ?? Story.AddPerson(origin, _dice.Range(maturity + 5, maturity + 25), home);
        var values = origin.Values.OrderBy(v => v.Key, StringComparer.Ordinal)
            .ToDictionary(v => v.Key, v => Math.Clamp(v.Value + _dice.Range(-15, 15), 0, 100));
        int cell = place.Y * State.Map.Size + place.X;
        Realm realm = Raise(origin, State.Names.Pick("entity", _dice, "place", origin.Race.Language, "realm"), cell, values);
        Site seat = ruin ?? Story.Placement.AddSite(_dice, realm, cell, Towns.ColonyTypeOf(origin.Race));
        (string, Subject)[] who = [("civ", realm), ("from", origin), ("site", seat), ("figure", leader)];
        realm.FoundedEvent = Tell("event.civ_settled", 75, who, [("variant", ruin is null ? "wild" : "ruin")],
            [ruin?.RuinedEvent, leader.Goal?.Cause], seat);
        if (ruin is null)
        {
            seat.FoundedYear = Year;
            seat.FoundedEvent = seat.ChangeEvent = realm.FoundedEvent;
        }
        else
        {
            Story.Towns.Reoccupy(ruin, realm, _dice, realm.FoundedEvent);
        }
        realm.Capital = seat;
        seat.IsCapital = true;
        Story.Towns.MovePeople(home, seat, _dice);
        Story.ClaimLandAround(seat, realm);
        Establish(realm, origin, leader, isHeir: false);
        Story.ShiftStanding(origin, realm, 20);
    }
}
