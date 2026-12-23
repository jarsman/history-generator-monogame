using HistoryGen.Core.Random;

namespace HistoryGen.Core.History;

/// <summary>Wars between realms: why they began, their battles, and what they changed.</summary>
internal static class Wars
{
    /// <summary>Realms count as neighbours when they share at least this many cell edges.</summary>
    public const int MinSharedBorder = 3;

    /// <summary>Up to three wars between each pair of living neighbours.</summary>
    public static void BetweenNeighbours(HistoryState state)
    {
        Pcg32 rng = state.Stream("wars");
        // The pairs are in the order of their text ("1|10" before "1|2"), as in the first version.
        IEnumerable<(int A, int B)> pairs = RealmPlacement.SharedBorders(state)
            .Where(b => b.Value >= MinSharedBorder)
            .Select(b => b.Key)
            .OrderBy(p => $"{p.A}|{p.B}", StringComparer.Ordinal);
        foreach ((int idA, int idB) in pairs)
        {
            FightOverTheYears(state, rng, (Realm)state.Entities[idA - 1], (Realm)state.Entities[idB - 1]);
        }
    }

    /// <summary>One war: its declaration and its battles. How it ends is up to the caller.</summary>
    /// <param name="lastStand">If given, the last battle is here and the attacker wins it.</param>
    public static War Fight(
        HistoryState state, Pcg32 rng, Realm attacker, Realm defender, int start, int end, string causeKey,
        HistoryEvent? causedBy = null, Site? lastStand = null)
    {
        Name name = state.Names.Pick("collection", rng, "war", attacker.Race.Language);
        var collection = new EventCollection(state.Collections.Count + 1, "collection.war", name, start, end);
        state.Collections.Add(collection);
        var war = new War(attacker, defender, collection)
        {
            LastEvent = state.AddEvent("event.war_declared", start, 70, [("attacker", attacker), ("defender", defender)],
                [("cause_key", causeKey)], [causedBy], near: defender.Capital, collection: collection, month: HistoryState.Month(rng)),
        };
        int battles = rng.Range(1, 3) + (end - start > 6 ? 1 : 0);
        int wonByAttacker = 0;
        for (int k = 0; k < battles; k++)
        {
            int year = start + (end - start) * (k + 1) / (battles + 1);
            bool isLastStand = k == battles - 1 && lastStand is not null;
            Site? site = isLastStand ? lastStand : PickBattlefield(state, rng, war, year);
            if (site is null)
            {
                continue;
            }
            int attack = attacker.Race.Values["war"] + rng.Range(0, 100);
            int defence = defender.Race.Values["war"] + rng.Range(0, 100) + (site.Founder == defender ? 25 : 0);
            bool attackerWon = attack >= defence || isLastStand;
            wonByAttacker += attackerWon ? 1 : 0;
            int casualties = rng.Range(40, 900) * (state.Definitions.SiteType(site.Type).Rank >= 5 ? 2 : 1);
            war.LastEvent = state.AddEvent("event.battle", year, 50,
                [("victor", attackerWon ? attacker : defender), ("loser", attackerWon ? defender : attacker), ("site", site)],
                [("casualties", casualties)], [war.LastEvent], site, collection: collection, month: HistoryState.Month(rng));
            war.Battles.Add(new Battle(year, site, war.LastEvent));
        }
        war.AttackerWon = wonByAttacker * 2 > war.Battles.Count;
        state.Wars.Add(war);
        return war;
    }

    public static string PickCause(Pcg32 rng, Realm attacker, Realm defender, bool foughtBefore)
    {
        if (foughtBefore && rng.ChancePermille(500))
        {
            return "cause.revenge";
        }
        if (attacker.Faith != defender.Faith && rng.ChancePermille(300))
        {
            return "cause.faith";
        }
        return rng.Pick<string>(["cause.border", "cause.border", "cause.plunder", "cause.claim"]);
    }

    private static void FightOverTheYears(HistoryState state, Pcg32 rng, Realm a, Realm b)
    {
        int aggression = (a.Race.Aggression + b.Race.Aggression) / 2;
        int wars = 0;
        for (int k = 0; k < 3; k++)
        {
            wars += rng.ChancePermille(250 + aggression * 6 - k * 250) ? 1 : 0;
        }
        int year = Math.Max(a.Founded, b.Founded) + 15;
        if (year > -6)
        {
            return;
        }
        War? previous = null;
        for (int k = 0; k < wars; k++)
        {
            int gap = Math.Max(5, -year / (wars - k + 1));
            int start = year + rng.Range(gap / 2, gap);
            int end = start + rng.Range(2, 12);
            if (end > -2)
            {
                break;
            }
            bool aAttacks = rng.ChancePermille(500 + (a.Race.Aggression - b.Race.Aggression) * 4);
            (Realm attacker, Realm defender) = aAttacks ? (a, b) : (b, a);
            string cause = PickCause(rng, attacker, defender, previous is not null);
            War war = Fight(state, rng, attacker, defender, start, end, cause, previous?.PeaceEvent);
            string outcome = "outcome.stalemate";
            if (war.Battles.Count > 0)
            {
                outcome = war.AttackerWon ? "outcome.attacker_won" : "outcome.defender_won";
                if (rng.ChancePermille(550))
                {
                    CaptureSite(state, rng, war);
                }
            }
            war.Collection.OutcomeKey = outcome;
            war.PeaceEvent = state.AddEvent("event.peace_treaty", end, 55, [("party_a", attacker), ("party_b", defender)],
                [("outcome_key", outcome)], [war.LastEvent], near: attacker.Capital, collection: war.Collection,
                month: HistoryState.Month(rng));
            previous = war;
            year = end;
        }
    }

    /// <summary>One of the defender's sites near the attacker, or the other way round if the tide turned.</summary>
    private static Site? PickBattlefield(HistoryState state, Pcg32 rng, War war, int year)
    {
        Realm host = rng.ChancePermille(700) ? war.Defender : war.Attacker;
        Site enemyCapital = war.EnemyOf(host).Capital;
        Site? best = null;
        int shortest = int.MaxValue;
        foreach (Site site in state.SitesFoundedBy(host).Where(s => s.ExistsIn(year)))
        {
            bool foughtOver = war.Battles.Exists(b => b.Site == site);
            int distance = site.SquaredDistanceTo(enemyCapital) + rng.Index(200) + (foughtOver ? 100000 : 0);
            if (distance < shortest)
            {
                shortest = distance;
                best = site;
            }
        }
        return best;
    }

    /// <summary>
    /// The winner took a site from the loser. The borders of today are already
    /// drawn, so a site of the winner near the loser is now said to be built by the loser.
    /// </summary>
    private static void CaptureSite(HistoryState state, Pcg32 rng, War war)
    {
        (Realm winner, Realm loser) = war.AttackerWon ? (war.Attacker, war.Defender) : (war.Defender, war.Attacker);
        Site? site = state.SitesFoundedBy(winner)
            .Where(s => !s.IsCapital && s.ChangedYear is null && !s.IsRuined && s.FoundedYear < war.Start - 3
                && loser.Race.SiteTypes.ContainsKey(s.Type)) // only what the loser's people would build
            .MinBy(s => s.SquaredDistanceTo(loser.Capital));
        if (site is null)
        {
            return;
        }
        int founded = Math.Max(site.FoundedYear, loser.Founded + 5);
        if (founded >= war.Start - 2)
        {
            return;
        }
        site.FoundedYear = founded;
        site.Founder = loser;
        site.ChangedYear = war.End;
        site.CapturedFrom = loser;
        site.CapturedEvent = state.AddEvent("event.site_captured", war.End, 65,
            [("civ", winner), ("loser", loser), ("site", site)], causes: [war.LastEvent], site: site,
            collection: war.Collection, month: HistoryState.Month(rng));
    }
}
