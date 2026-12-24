using HistoryGen.Core.History;

namespace HistoryGen.Core.Chronicles;

/// <summary>
/// How a realm loses its towns, its seat and at last itself. A living realm always
/// has a town, and its seat is one of its own towns.
/// </summary>
internal sealed class Downfall(Chronicle story) : Chapter(story)
{
    /// <summary>A town is left in ruins. If it was the seat of its realm, the realm finds another, or falls apart.</summary>
    /// <param name="causeKey">Why the realm falls apart, if this was its last town.</param>
    public void Ruin(Site site, HistoryEvent why, string causeKey)
    {
        Realm? owner = site.Owner;
        site.Ruin(Year, why);
        site.ChangeEvent = why;
        Story.Relics.FollowOwnerOf(site);
        if (IsLive(owner) && owner.Capital == site)
        {
            if (!MoveSeat(owner, why))
            {
                Collapse(owner, why, causeKey);
            }
        }
        // Whoever lived there and still has a realm goes to its seat.
        foreach (Figure figure in Story.Living.Where(f => f.IsAlive && f.Home == site && IsLive(f.Realm)))
        {
            figure.Home = figure.Realm!.Capital;
        }
    }

    /// <summary>
    /// Call this after a town changed hands. If it was the seat of the loser, the loser
    /// finds another. A realm that lost its last town is no more, and all it had goes to the victor.
    /// </summary>
    public void OnTownLost(Site site, Realm loser, Realm victor, HistoryEvent why, EventCollection collection)
    {
        if (loser.Capital != site)
        {
            return;
        }
        if (!MoveSeat(loser, why))
        {
            Conquer(loser, victor, why, collection);
        }
    }

    /// <returns>False if there is no town left.</returns>
    private bool MoveSeat(Realm realm, HistoryEvent why)
    {
        realm.Capital.IsCapital = false;
        if (Chronicle.Largest(Story.SitesOf(realm)) is not { } seat)
        {
            return false;
        }
        realm.Capital = seat;
        seat.IsCapital = true;
        foreach (Artifact relic in Story.Relics.HeldBy(realm))
        {
            relic.GiveTo(realm, seat);
        }
        Tell("event.capital_moved", 55, [("civ", realm), ("site", seat)], causes: [why], site: seat);
        return true;
    }

    private void Conquer(Realm loser, Realm victor, HistoryEvent why, EventCollection collection)
    {
        HistoryEvent conquest = Tell("event.civ_conquered", 85, [("civ", loser), ("conqueror", victor)],
            causes: [why], site: loser.Capital, collection: collection);
        Dissolve(loser, conquest, "outcome.conquest");
        Story.GiveAllLand(loser, victor);
        foreach (Artifact relic in Story.Relics.HeldBy(loser))
        {
            relic.TakenFrom = loser;
            RelicKeeper.Give(relic, victor, victor.Capital, Tell("event.artifact_stolen", 60,
                [("artifact", relic), ("thief", victor), ("victim", loser)], causes: [conquest], site: loser.Capital));
        }
        Figure ruler = loser.Ruler;
        if (ruler.IsAlive)
        {
            Story.Court.LeaveThrone(loser, ruler);
            if (victor.Race.Aggression >= 50 && victor.Dice.ChancePermille(500))
            {
                Story.Kill(ruler, "event.executed", 70, [("civ", victor)], [("cause_key", "cause.conquest")], [conquest], loser.Capital);
            }
            else
            {
                Story.Court.Exile(loser, ruler, conquest);
            }
        }
        foreach (Figure figure in Story.Living.Where(f => f.IsAlive && f.Realm == loser))
        {
            figure.Realm = figure.House is null ? victor : null;
        }
    }

    /// <summary>Nobody took it: its land goes back to the wild, and its people scatter.</summary>
    private void Collapse(Realm realm, HistoryEvent why, string causeKey)
    {
        HistoryEvent end = Tell("event.civ_collapsed", 80, [("civ", realm)], [("cause_key", causeKey)], [why], realm.Capital);
        Dissolve(realm, end, "outcome.realm_fell");
        Story.AbandonAllLand(realm);
        Story.Court.LeaveThrone(realm, realm.Ruler);
        foreach (Artifact relic in Story.Relics.HeldBy(realm))
        {
            RelicKeeper.Lose(relic, realm.Capital.Cell, Tell("event.artifact_lost", 60,
                [("artifact", relic), ("site", realm.Capital)], causes: [end], site: realm.Capital));
        }
        foreach (Figure figure in Story.Living.Where(f => f.IsAlive && f.Realm == realm))
        {
            figure.Realm = null;
        }
    }

    private void Dissolve(Realm realm, HistoryEvent end, string outcome)
    {
        foreach (Figure holder in realm.Offices.Values.ToArray())
        {
            Story.Offices.Vacate(holder);
        }
        realm.IsFallen = true;
        realm.Fell = Year;
        realm.EndedEvent = end;
        realm.House.EndedYear = Year;
        State.LivingRealms.Remove(realm);
        State.FallenRealms.Add(realm);
        Story.War.EndConflictsOf(realm, outcome);
        foreach (Realm other in State.LivingRealms)
        {
            other.SwornAllies.Remove(realm);
            other.Grudges.Remove(realm);
        }
    }
}
