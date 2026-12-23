using HistoryGen.Core.Random;

namespace HistoryGen.Core.History;

/// <summary>When realms, faiths and sites began, and how faiths split.</summary>
internal static class Founding
{
    /// <summary>Dates every realm and site. Better land was settled first.</summary>
    public static void DateRealms(HistoryState state)
    {
        Pcg32 rng = state.Stream("founding");
        int depth = state.Scale.Depth;
        foreach (Realm realm in state.LivingRealms)
        {
            realm.Founded = -rng.Range(depth * 4 / 10, depth * 9 / 10);
        }
        foreach (Realm realm in state.FallenRealms)
        {
            realm.Founded = -rng.Range(depth * 6 / 10, depth);
            int latest = -Math.Max(depth / 10, 30);
            realm.Fell = rng.Range(Math.Min(realm.Founded + Math.Max(60, depth / 5), latest), latest);
        }
        foreach (Realm realm in state.AllRealms)
        {
            List<Site> sites = state.SitesFoundedBy(realm);
            int last = realm.IsFallen ? realm.Fell - 15 : -5;
            int span = Math.Max(1, last - realm.Founded);
            int k = 0;
            foreach (Site site in sites)
            {
                if (site.IsCapital)
                {
                    site.FoundedYear = realm.Founded;
                    continue;
                }
                k++;
                int year = realm.Founded + 5 + span * k * 8 / (10 * sites.Count) + rng.Range(0, Math.Max(1, span / 8));
                site.FoundedYear = Math.Min(year, last);
            }
        }
    }

    /// <summary>One faith for each race, older than its first realm; then the realms themselves.</summary>
    public static void FoundFaithsAndRealms(HistoryState state)
    {
        Pcg32 rng = state.Stream("faith");
        foreach (Realm realm in state.AllRealms)
        {
            if (state.Faiths.Find(f => f.RaceKey == realm.RaceKey) is { } known)
            {
                realm.Faith = known;
                continue;
            }
            Entity faith = AddFaith(state, rng, realm, null, 40);
            realm.Faith = faith;
            int oldest = state.AllRealms.Where(r => r.Race == realm.Race).Min(r => r.Founded);
            int year = oldest - rng.Range(10, Math.Max(20, state.Scale.Depth / 6));
            Figure prophet = state.AddPerson(realm.Race, year - rng.Range(25, 50));
            faith.FoundedEvent = state.AddEvent("event.religion_founded", year, 60, [("faith", faith), ("figure", prophet)]);
            state.Kill(prophet, year + rng.Range(5, 30), "event.figure_died", 20, rng, cause: "cause.old_age");
        }
        foreach (Realm realm in state.AllRealms)
        {
            realm.FoundedEvent = state.AddEvent("event.civ_founded", realm.Founded, 75,
                [("civ", realm), ("site", realm.Capital), ("faith", realm.Faith)],
                [("race_key", realm.RaceKey)], [realm.Faith.FoundedEvent], realm.Capital);
        }
    }

    /// <summary>Written late, because a war can change who built a site.</summary>
    public static void TellSiteFoundings(HistoryState state)
    {
        foreach (Site site in state.Sites)
        {
            if (site.Founder is not { } founder)
            {
                continue;
            }
            site.FoundedEvent = site.IsCapital
                ? founder.FoundedEvent
                : state.AddEvent("event.site_founded", site.FoundedYear, 15 + state.Definitions.SiteType(site.Type).Rank * 5,
                    [("civ", founder), ("site", site)], causes: [founder.FoundedEvent], site: site);
        }
    }

    /// <summary>A prophet leads one realm away from its faith.</summary>
    public static void SplitFaiths(HistoryState state)
    {
        Pcg32 rng = state.Stream("schisms");
        foreach (Entity oldFaith in state.Faiths.ToArray())
        {
            Realm[] followers = [.. state.LivingRealms.Where(r => r.Faith == oldFaith)];
            if (followers.Length == 0 || !rng.ChancePermille(followers.Length >= 2 ? 550 : 250))
            {
                continue;
            }
            Realm realm = rng.Pick(followers);
            int year = -rng.Range(8, Math.Max(20, -realm.Founded - 10));
            Entity sect = AddFaith(state, rng, realm, oldFaith, 50);
            int maturity = realm.Race.MaturityAge;
            Figure prophet = state.AddPerson(realm.Race, year - rng.Range(maturity + 5, maturity * 3), realm.Capital);
            prophet.Traits["piety"] = rng.Range(80, 100);
            sect.FoundedEvent = state.AddEvent("event.schism", year, 65,
                [("faith", sect), ("old_faith", oldFaith), ("figure", prophet), ("civ", realm)],
                causes: [oldFaith.FoundedEvent], site: realm.Capital, month: HistoryState.Month(rng));
            realm.Faith = sect;
            realm.Schism = new Schism(sect.FoundedEvent, oldFaith, sect, year, prophet);
            int death = prophet.BirthYear + rng.Range(realm.Race.Lifespan);
            if (death < 0)
            {
                state.Kill(prophet, Math.Max(death, year + 1), "event.figure_died", 25, rng, cause: "cause.old_age");
            }
        }
    }

    private static Entity AddFaith(HistoryState state, Pcg32 rng, Realm realm, Entity? parent, int leastPiety)
    {
        Name name = state.Names.Pick("entity", rng, "faith", realm.Race.Language);
        var faith = new Entity(state.Entities.Count + 1, "entity.religion", realm.RaceKey, name)
        {
            Parent = parent,
            Values = { ["piety"] = rng.Range(leastPiety, 100) },
        };
        state.Entities.Add(faith);
        state.Faiths.Add(faith);
        return faith;
    }
}
