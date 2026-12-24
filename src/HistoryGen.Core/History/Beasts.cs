using HistoryGen.Core.Random;

namespace HistoryGen.Core.History;

/// <summary>The great beasts: when they came, whom they raided, and the heroes who went after them.</summary>
internal static class Beasts
{
    public static void Arrive(HistoryState state)
    {
        Pcg32 rng = state.Stream("beasts");
        int depth = state.Scale.Depth;
        foreach (Lair lair in state.Lairs)
        {
            lair.Beast = state.AddBeast(lair.Creature, -depth - rng.Range(50, 900), lair.Site);
            lair.Arrived = -rng.Range(15, depth * 8 / 10);
            lair.ArrivedEvent = state.AddEvent("event.beast_arrived", lair.Arrived, 55,
                [("beast", lair.Beast), ("site", lair.Site)], [("creature_key", lair.Creature.Key)], site: lair.Site);
            lair.Site.FoundedYear = lair.Arrived;
            lair.Site.FoundedEvent = lair.ArrivedEvent;
        }
    }

    public static void Raid(HistoryState state)
    {
        Pcg32 rng = state.Stream("beast_attacks");
        foreach (Lair lair in state.Lairs)
        {
            int raids = rng.Range(0, 3);
            int year = lair.Arrived;
            for (int k = 0; k < raids; k++)
            {
                year += rng.Range(3, Math.Max(6, -year / 3));
                if (year > -2 || !Attack(state, rng, lair, year))
                {
                    break;
                }
            }
            // Someone from the last place it raided may put an end to it.
            if (lair.Attacks.Count > 0 && rng.ChancePermille(400))
            {
                SendHero(state, rng, lair, year);
            }
        }
    }

    /// <summary>Raids a site nearby. False if there is none.</summary>
    private static bool Attack(HistoryState state, Pcg32 rng, Lair lair, int year)
    {
        int reach = state.Map.Size / 5;
        Site[] targets = [.. state.Sites.Where(s =>
            !s.IsLair && s.ExistsIn(year) && s.SquaredDistanceTo(lair.Site) <= reach * reach)];
        if (targets.Length == 0)
        {
            return false;
        }
        Site target = rng.Pick(targets);
        Realm? owner = target.OwnerIn(year);
        int deaths = Math.Max(2, target.TotalPopulation * rng.Range(3, 25) / 100);
        (string, Subject)[] who = [("beast", lair.Beast), ("site", target)];
        HistoryEvent attack = state.AddEvent("event.beast_attack", year, 50,
            owner is null ? who : [.. who, ("civ", owner)], [("deaths", deaths)],
            [lair.Attacks.Count > 0 ? lair.Attacks[^1].Event : lair.ArrivedEvent], target, month: HistoryState.Month(rng));
        lair.Attacks.Add(new BeastAttack(year, target, attack, owner));

        bool isSmall = state.Definitions.SiteType(target.Type).Rank <= 2 && !target.IsCapital;
        if (isSmall && rng.ChancePermille(300))
        {
            target.Ruin(year, state.AddEvent("event.site_destroyed_by_beast", year, 60,
                [("site", target), ("beast", lair.Beast)], causes: [attack], site: target, month: HistoryState.Month(rng)));
        }
        return true;
    }

    private static void SendHero(HistoryState state, Pcg32 rng, Lair lair, int year)
    {
        BeastAttack last = lair.Attacks[^1];
        if (last.Site.OwnerIn(year) is not { } realm)
        {
            return;
        }
        int slain = Math.Min(year + rng.Range(1, 20), -1);
        // The beast that ended a realm was still alive then.
        foreach (Realm victim in state.FallenRealms.Where(r => r.DestroyedBy == lair))
        {
            slain = Math.Max(slain, victim.Fell + 1);
        }
        if (realm.IsFallen && slain > realm.Fell)
        {
            return;
        }
        int maturity = realm.Race.MaturityAge;
        Figure hero = state.AddPerson(realm.Race, slain - rng.Range(maturity + 2, maturity * 2 + 10), last.Site);
        hero.Traits["bravery"] = rng.Range(75, 100);
        hero.Traits["skill_war"] = rng.Range(60, 100);
        if (rng.ChancePermille(250))
        {
            state.Kill(hero, slain, "event.figure_slain", 55, rng, [("slayer", lair.Beast)], causes: [last.Event], site: lair.Site);
            return;
        }
        state.Kill(lair.Beast, slain, "event.beast_slain", 70, rng, [("hero", hero)], causes: [last.Event], site: lair.Site);
        lair.SlainYear = slain;
        lair.Site.State = "state.abandoned";
        int death = hero.BirthYear + rng.Range(realm.Race.Lifespan);
        if (death < 0)
        {
            state.Kill(hero, death, "event.figure_died", 20, rng, cause: "cause.old_age");
        }
    }
}
