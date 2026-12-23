using HistoryGen.Core.Random;

namespace HistoryGen.Core.History;

/// <summary>
/// The artifacts of the backstory: the treasures of realms, and masterworks from
/// their towns. Events tell who made, lost, buried or stole them. A lost one
/// remembers where it was last seen, which a game can turn into a quest.
/// </summary>
internal static class Relics
{
    public static void Make(HistoryState state)
    {
        Pcg32 rng = state.Stream("artifacts");
        int want = rng.Range(state.Scale.Artifacts);
        foreach (Realm realm in state.FallenRealms.Concat(state.LivingRealms))
        {
            if (state.Artifacts.Count >= want)
            {
                return;
            }
            if (realm.IsFallen)
            {
                MakeFallenTreasure(state, rng, realm);
            }
            else
            {
                MakeLivingTreasure(state, rng, realm);
            }
        }
        for (int attempt = 0; attempt < want * 4 && state.Artifacts.Count < want; attempt++)
        {
            MakeMasterwork(state, rng);
        }
    }

    /// <summary>Made by the first ruler, and lost, stolen or buried when the realm fell.</summary>
    private static void MakeFallenTreasure(HistoryState state, Pcg32 rng, Realm realm)
    {
        Figure maker = realm.House.Founder;
        Site capital = realm.Capital;
        int year = Math.Min(realm.Founded + rng.Range(1, 20), maker.DeathYear!.Value - 1);
        Artifact artifact = Make(state, rng, realm, maker, capital, year);
        if (realm.Conqueror is { } conqueror)
        {
            if (rng.ChancePermille(500))
            {
                Steal(state, rng, artifact, conqueror, realm, realm.Fell, 60, realm.EndedEvent, capital);
                artifact.GiveTo(conqueror, conqueror.Capital);
                artifact.TakenFrom = realm;
                return;
            }
            state.AddEvent("event.artifact_lost", realm.Fell, 65, [("artifact", artifact), ("site", capital)],
                causes: [realm.EndedEvent], site: capital, month: HistoryState.Month(rng));
            artifact.LoseAt(capital);
        }
        else if (realm.DestroyedBy is { } lair)
        {
            Steal(state, rng, artifact, lair.Beast, realm, realm.Fell, 65, realm.EndedEvent, capital);
            PutInHoard(artifact, lair, lair.SlainYear is not null);
        }
        else
        {
            Figure last = realm.Ruler;
            state.AddEvent("event.artifact_buried", last.DeathYear!.Value, 60,
                [("artifact", artifact), ("figure", last), ("site", capital)],
                causes: [last.DeathEvent], site: capital, month: HistoryState.Month(rng));
            artifact.LoseAt(capital);
        }
    }

    /// <summary>Made by a ruler and handed down, unless a later one fell in battle with it.</summary>
    private static void MakeLivingTreasure(HistoryState state, Pcg32 rng, Realm realm)
    {
        Figure maker = rng.Pick(realm.Rulers);
        int reign = state.Positions.Find(p => p.Figure == maker)?.StartYear ?? maker.BirthYear + 20;
        int year = Math.Min(reign + rng.Range(1, 12), (maker.DeathYear ?? 0) - 1);
        Artifact artifact = Make(state, rng, realm, maker, realm.Capital, year);
        foreach (Figure ruler in realm.Rulers.Where(r => r.BirthYear >= maker.BirthYear))
        {
            if (ruler.DeathEvent is not { Type: "event.died_in_battle", Site: { } battlefield } death
                || ruler.DeathYear <= year
                || !rng.ChancePermille(600))
            {
                continue;
            }
            if (rng.ChancePermille(500) && ruler.SlainBy is { } enemy)
            {
                Steal(state, rng, artifact, enemy, realm, ruler.DeathYear!.Value, 65, death, battlefield);
                artifact.GiveTo(enemy, enemy.Capital);
                artifact.TakenFrom = realm;
            }
            else
            {
                state.AddEvent("event.artifact_lost_battle", ruler.DeathYear!.Value, 65,
                    [("artifact", artifact), ("figure", ruler), ("site", battlefield)],
                    causes: [death], site: battlefield, month: HistoryState.Month(rng));
                artifact.LoseAt(battlefield);
            }
            return;
        }
        artifact.GiveTo(realm.Ruler, realm.Capital);
    }

    /// <summary>The work of a great smith or artist. Realms that love craft make more of them.</summary>
    private static void MakeMasterwork(HistoryState state, Pcg32 rng)
    {
        int roll = rng.Index(state.LivingRealms.Sum(r => r.Race.Values["craft"]));
        int pick = 0;
        while (roll >= state.LivingRealms[pick].Race.Values["craft"])
        {
            roll -= state.LivingRealms[pick].Race.Values["craft"];
            pick++;
        }
        Realm realm = state.LivingRealms[pick];
        Site[] sites = [.. state.SitesFoundedBy(realm).Where(s => !s.IsRuined && s.FoundedYear < -15)];
        if (sites.Length == 0)
        {
            return;
        }
        Site site = rng.Pick(sites);
        int year = rng.Range(site.FoundedYear + 5, -5);
        int maturity = realm.Race.MaturityAge;
        Figure maker = state.AddPerson(realm.Race, year - rng.Range(maturity + 10, maturity * 3), site);
        maker.Traits["skill_craft"] = rng.Range(85, 100);
        Artifact artifact = Make(state, rng, realm, maker, site, year);
        int death = maker.BirthYear + rng.Range(realm.Race.Lifespan);
        if (death < 0)
        {
            state.Kill(maker, Math.Max(death, year + 1), "event.figure_died", 20, rng, cause: "cause.old_age", site: site);
        }

        // A beast that raided the place later may have carried it off.
        foreach (Lair lair in state.Lairs)
        {
            foreach (BeastAttack attack in lair.Attacks.Where(a => a.Site == site && a.Year > year))
            {
                if (rng.ChancePermille(700))
                {
                    Steal(state, rng, artifact, lair.Beast, realm, attack.Year, 60, attack.Event, site);
                    PutInHoard(artifact, lair, lair.SlainYear > attack.Year);
                    artifact.TakenFrom = realm;
                    return;
                }
            }
        }
        if (rng.ChancePermille(350))
        {
            artifact.GiveTo(realm, realm.Capital);
        }
        else
        {
            artifact.GiveTo(site, site);
        }
    }

    private static Artifact Make(HistoryState state, Pcg32 rng, Realm realm, Figure maker, Site site, int year)
    {
        string type = rng.Pick(realm.Race.ArtifactTypes);
        string material = rng.Pick(state.Definitions.ArtifactMaterials[type]);
        int quality = rng.Range(60, 100);
        Name name = state.Names.Pick("artifact", rng, "artifact", realm.Race.Language);
        var artifact = new Artifact(state.Artifacts.Count + 1, type, material, quality, maker, name);
        state.Artifacts.Add(artifact);
        artifact.CreatedEvent = state.AddEvent("event.artifact_created", year, 55,
            [("artifact", artifact), ("figure", maker), ("site", site)],
            [("artifact_type_key", type), ("material_key", material)], site: site, month: HistoryState.Month(rng));
        return artifact;
    }

    private static void Steal(
        HistoryState state, Pcg32 rng, Artifact artifact, Subject thief, Realm victim, int year, int importance,
        HistoryEvent? cause, Site site)
    {
        state.AddEvent("event.artifact_stolen", year, importance, [("artifact", artifact), ("thief", thief), ("victim", victim)],
            causes: [cause], site: site, month: HistoryState.Month(rng));
    }

    /// <summary>The beast has it, or it lies in the empty lair if the beast is dead.</summary>
    private static void PutInHoard(Artifact artifact, Lair lair, bool beastIsDead) =>
        artifact.GiveTo(beastIsDead ? lair.Site : lair.Beast, lair.Site);
}
