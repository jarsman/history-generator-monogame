using HistoryGen.Core.Random;

namespace HistoryGen.Core.History;

/// <summary>How the fallen realms ended, what became of their sites, and the plagues that emptied others.</summary>
internal static class Falls
{
    public static void EndRealms(HistoryState state)
    {
        Pcg32 rng = state.Stream("falls");
        foreach (Realm realm in state.FallenRealms)
        {
            // The nearest living realm that was there at the time.
            Realm? rival = state.LivingRealms
                .Where(r => r.Founded <= realm.Fell - 20)
                .MinBy(r => r.Capital.SquaredDistanceTo(realm.Capital));
            int reach = state.Map.Size * 45 / 100;
            if (rival is not null && rival.Capital.SquaredDistanceTo(realm.Capital) <= reach * reach && rng.ChancePermille(650))
            {
                Conquer(state, rng, realm, rival);
            }
            else
            {
                Collapse(state, rng, realm);
            }
            foreach (Site site in state.SitesFoundedBy(realm))
            {
                DecideFate(state, rng, realm, site);
            }
        }
    }

    public static void SpreadPlagues(HistoryState state)
    {
        Pcg32 rng = state.Stream("plagues");
        int plagues = state.Scale.Depth / 200 + rng.Range(0, 1);
        for (int k = 0; k < plagues; k++)
        {
            int year = -rng.Range(5, state.Scale.Depth * 8 / 10);
            Realm[] realms = [.. state.LivingRealms.Where(r => r.Founded < year - 20)];
            if (realms.Length > 0)
            {
                SpreadPlague(state, rng, rng.Pick(realms), year);
            }
        }
    }

    private static void Conquer(HistoryState state, Pcg32 rng, Realm realm, Realm conqueror)
    {
        int start = realm.Fell - rng.Range(2, 9);
        string cause = Wars.PickCause(rng, conqueror, realm, foughtBefore: false);
        War war = Wars.Fight(state, rng, conqueror, realm, start, realm.Fell, cause, lastStand: realm.Capital);
        war.AttackerWon = true;
        war.Collection.OutcomeKey = "outcome.conquest";
        realm.EndedEvent = state.AddEvent("event.civ_conquered", realm.Fell, 85, [("civ", realm), ("conqueror", conqueror)],
            causes: [war.LastEvent], site: realm.Capital, collection: war.Collection, month: HistoryState.Month(rng));
        realm.Conqueror = conqueror;
        realm.LastWar = war;
    }

    private static void Collapse(HistoryState state, Pcg32 rng, Realm realm)
    {
        Site capital = realm.Capital;
        string cause = rng.Pick<string>(["cause.collapse_plague", "cause.collapse_famine", "cause.collapse_civil_war"]);
        int reach = state.Map.Size / 5;
        HistoryEvent? attack = null;
        // If a beast lived nearby, it was the beast.
        if (state.Lairs.Find(l => l.Arrived < realm.Fell - 5 && l.Site.SquaredDistanceTo(capital) <= reach * reach) is { } lair)
        {
            cause = "cause.collapse_beast";
            int deaths = capital.TotalPopulation * rng.Range(20, 60) / 100;
            attack = state.AddEvent("event.beast_attack", realm.Fell - 1, 65,
                [("beast", lair.Beast), ("site", capital), ("civ", realm)], [("deaths", deaths)], [lair.ArrivedEvent], capital,
                month: HistoryState.Month(rng));
            realm.DestroyedBy = lair;
        }
        realm.EndedEvent = state.AddEvent("event.civ_collapsed", realm.Fell, 80, [("civ", realm)], [("cause_key", cause)],
            [attack], capital, month: HistoryState.Month(rng));
        realm.CollapseCause = cause;
    }

    /// <summary>A site of a fallen realm was taken over, sacked or abandoned, and perhaps settled again.</summary>
    private static void DecideFate(HistoryState state, Pcg32 rng, Realm realm, Site site)
    {
        Realm? holder = state.RealmAt(site);
        HistoryEvent end;
        if (realm.Conqueror is { } conqueror)
        {
            if (holder == conqueror && rng.ChancePermille(650))
            {
                HandOver(state, rng, site, conqueror, realm.Fell, state.AddEvent("event.site_captured", realm.Fell, 60,
                    [("civ", conqueror), ("loser", realm), ("site", site)], causes: [realm.EndedEvent], site: site,
                    collection: realm.LastWar!.Collection, month: HistoryState.Month(rng)));
                return;
            }
            end = state.AddEvent("event.site_sacked", realm.Fell, site.IsCapital ? 60 : 40,
                [("site", site), ("attacker", conqueror)], causes: [realm.EndedEvent], site: site, month: HistoryState.Month(rng));
        }
        else
        {
            int abandoned = Math.Min(realm.Fell + rng.Range(0, 25), -2);
            end = state.AddEvent("event.site_abandoned", abandoned, site.IsCapital ? 45 : 30, [("site", site)],
                [("cause_key", "cause.realm_fell")], [realm.EndedEvent], site, month: HistoryState.Month(rng));
        }
        site.Ruin(realm.Fell, end);

        if (holder is null || !rng.ChancePermille(350))
        {
            return;
        }
        int resettled = Math.Max(end.Year, holder.Founded) + rng.Range(10, 60);
        if (resettled <= -3)
        {
            site.EmptySince = site.RuinedYear;
            site.RuinedYear = null;
            site.RuinedEvent = null;
            HandOver(state, rng, site, holder, resettled, state.AddEvent("event.site_resettled", resettled, 45,
                [("civ", holder), ("site", site)], causes: [end], site: site, month: HistoryState.Month(rng)));
        }
    }

    internal static void HandOver(HistoryState state, Pcg32 rng, Site site, Realm realm, int year, HistoryEvent why)
    {
        site.Owner = realm;
        site.ChangedYear = year;
        site.CapturedEvent = why;
        site.Kin = null;
        site.State = "state.thriving";
        site.RaceKey = realm.RaceKey;
        site.ThemeKey = Site.ThemeOf(site.Type);
        state.Populate(site, rng);
    }

    private static void SpreadPlague(HistoryState state, Pcg32 rng, Realm realm, int year)
    {
        Site[] sites = [.. state.SitesFoundedBy(realm).Where(s => s.ExistsIn(year))];
        // It began in the largest place the realm held.
        Site origin = sites.Where(s => s.OwnerIn(year) == realm && s.TotalPopulation > 0).MaxBy(s => s.TotalPopulation)
            ?? realm.Capital;
        int deaths = 0;
        foreach (Site site in sites)
        {
            deaths += site.TotalPopulation * rng.Range(5, 30) / 100;
        }
        HistoryEvent plague = state.AddEvent("event.plague", year, 60, [("civ", realm), ("site", origin)],
            [("deaths", Math.Max(deaths, 10))], site: origin, month: HistoryState.Month(rng));
        state.Plagues.Add(new Plague(realm, year, plague));
        if (year > -40)
        {
            origin.State = "state.declining";
        }
        // One small place may be left empty.
        if (rng.ChancePermille(450)
            && Array.Find(sites, s => !s.IsCapital && s.ChangedYear is null && state.Definitions.SiteType(s.Type).Rank <= 2) is { } small)
        {
            int abandoned = Math.Min(year + rng.Range(1, 4), -2);
            small.Ruin(abandoned, state.AddEvent("event.site_abandoned", abandoned, 40, [("site", small)],
                [("cause_key", "cause.plague")], [plague], small, month: HistoryState.Month(rng)));
        }
    }
}
