using HistoryGen.Core.Random;
using HistoryGen.Core.Schema;

namespace HistoryGen.Core.History;

/// <summary>
/// What the backstory leaves unsettled: story seeds such as a rival claimant or
/// a stolen relic, and how the living realms feel about each other.
/// </summary>
internal static class Tensions
{
    private const int MaxOfOneType = 2;

    /// <summary>A story seed that may be kept.</summary>
    private sealed record Candidate(
        string Type, int Importance, HistoryEvent Cause, (string Role, Subject Subject)[] Parties,
        params (string Key, DbValue Value)[] Details);

    /// <summary>Keeps the most important tensions, but no more than two of a kind.</summary>
    public static void PlantStorySeeds(HistoryState state)
    {
        Pcg32 rng = state.Stream("story_seeds");
        var candidates = new List<Candidate>();
        foreach (Realm realm in state.LivingRealms)
        {
            AddClaimant(candidates, realm);
            AddReligiousSplit(state, candidates, realm);
            AddBloodFeuds(state, candidates, realm);
        }
        AddBorderDisputes(state, candidates);
        AddRelics(state, candidates);
        AddBeastThreats(state, candidates);

        int want = rng.Range(state.Scale.StorySeeds);
        var countOfType = new Dictionary<string, int>();
        foreach (Candidate c in candidates
            .OrderByDescending(c => c.Importance).ThenBy(c => c.Cause.Order).ThenBy(c => c.Type, StringComparer.Ordinal))
        {
            if (state.StorySeeds.Count >= want)
            {
                break;
            }
            int count = countOfType.GetValueOrDefault(c.Type);
            if (count < MaxOfOneType)
            {
                countOfType[c.Type] = count + 1;
                state.StorySeeds.Add(new StorySeed(
                    state.StorySeeds.Count + 1, c.Type, Math.Clamp(c.Importance, 0, 100), c.Cause, c.Parties, c.Details, Era.Backstory));
            }
        }
    }

    /// <summary>How every pair of living realms stands, from race, faith, borders, wars, marriages and story seeds.</summary>
    public static void SetRelations(HistoryState state)
    {
        Dictionary<(int, int), int> borders = RealmPlacement.SharedBorders(state);
        for (int i = 0; i < state.LivingRealms.Count; i++)
        {
            for (int j = i + 1; j < state.LivingRealms.Count; j++)
            {
                Realm a = state.LivingRealms[i];
                Realm b = state.LivingRealms[j];
                bool neighbours = borders.GetValueOrDefault((a.Id, b.Id)) >= Wars.MinSharedBorder;
                state.Relations.Add(RelationBetween(state, a, b, neighbours));
            }
        }
    }

    internal static Relation RelationBetween(HistoryState state, Realm a, Realm b, bool neighbours)
    {
        int standing = a.Race == b.Race ? 20 : 0;
        int since = Math.Max(a.Founded, b.Founded);
        if (a.Faith == b.Faith)
        {
            standing += 15;
        }
        else if (a.Faith.Parent == b.Faith || b.Faith.Parent == a.Faith)
        {
            standing -= 20;
        }
        standing -= (a.Race.Aggression + b.Race.Aggression) / 6;
        standing -= neighbours ? 10 : 0;
        foreach (War war in state.Wars.Where(w => w.Involves(a) && w.Involves(b)))
        {
            // Old wars fade: full weight for 50 years, a fifth of it after 250.
            int age = -war.End;
            standing -= 35 * Math.Max(20, 100 - Math.Max(0, age - 50) * 80 / 200) / 100;
            since = Math.Max(since, war.End);
        }
        foreach ((Realm ally, int year) in a.Allies)
        {
            if (ally == b)
            {
                standing += 30;
                since = Math.Max(since, year);
            }
        }
        standing -= 15 * state.StorySeeds.Count(s =>
            Array.Exists(s.Parties, p => p.Subject == a) && Array.Exists(s.Parties, p => p.Subject == b));
        return new Relation(a, b, Math.Clamp(standing, -100, 100), since);
    }

    private static void AddClaimant(List<Candidate> candidates, Realm realm)
    {
        if (realm.Claimant is { Figure: { DeathYear: null } rival } claim)
        {
            candidates.Add(new Candidate("seed.rival_claimant", 70 + rival.Traits["ambition"] / 5, claim.Event,
                [("claimant", rival), ("ruler", realm.Ruler), ("civ", realm)]));
        }
    }

    private static void AddReligiousSplit(HistoryState state, List<Candidate> candidates, Realm realm)
    {
        if (realm.Schism is { Year: > -150 } schism)
        {
            bool othersKeepOldFaith = state.LivingRealms.Exists(r => r.Faith == schism.OldFaith);
            int importance = 55 + (othersKeepOldFaith ? 10 : 0) + (schism.Year + 150) / 10;
            candidates.Add(new Candidate("seed.religious_split", importance, schism.Event,
                [("faith", schism.NewFaith), ("old_faith", schism.OldFaith), ("civ", realm)]));
        }
    }

    /// <summary>A ruler killed by another realm in the last 80 years, with a living child to remember it.</summary>
    private static void AddBloodFeuds(HistoryState state, List<Candidate> candidates, Realm realm)
    {
        foreach (Figure ruler in realm.Rulers)
        {
            if (ruler.SlainBy is not { IsFallen: false } enemy || ruler.DeathYear < -80)
            {
                continue;
            }
            FigureLink? child = state.Links.FindLast(
                l => l.Figure == ruler && l.Type == "link.child" && l.Other.DeathYear is null);
            if (child is null)
            {
                continue;
            }
            int died = ruler.DeathYear!.Value;
            candidates.Add(new Candidate("seed.blood_feud", 60 + (died + 80) / 4, ruler.DeathEvent!,
                [("avenger", child.Other), ("slain", ruler), ("enemy", enemy)]));
            state.Links.Add(new FigureLink(child.Other, ruler, "link.avenging", died));
        }
    }

    /// <summary>Sites taken in a war between realms that both still stand.</summary>
    private static void AddBorderDisputes(HistoryState state, List<Candidate> candidates)
    {
        foreach (Site site in state.Sites)
        {
            if (site is { CapturedFrom: { } loser, Owner: { } holder, IsRuined: false })
            {
                candidates.Add(new Candidate("seed.border_dispute", 55 + (site.ChangedYear!.Value + 200) / 10,
                    site.CapturedEvent!, [("claimant", loser), ("holder", holder), ("site", site)]));
            }
        }
    }

    /// <summary>Relics in the wrong hands, in the hoard of a beast, or waiting to be found.</summary>
    private static void AddRelics(HistoryState state, List<Candidate> candidates)
    {
        foreach (Artifact artifact in state.Artifacts)
        {
            if (artifact.TakenFrom is { IsFallen: false } owner)
            {
                candidates.Add(new Candidate("seed.stolen_relic", 65 + artifact.Quality / 10, artifact.CreatedEvent,
                    [("artifact", artifact), ("claimant", owner), ("holder", artifact.Holder!)]));
            }
            else if (artifact.Holder is Figure keeper && state.Lairs.Find(l => l.Beast == keeper) is { } lair)
            {
                candidates.Add(new Candidate("seed.beast_hoard", 50 + artifact.Quality / 10, artifact.CreatedEvent,
                    [("artifact", artifact), ("site", lair.Site)]));
            }
            else if (artifact.IsUnclaimed)
            {
                candidates.Add(new Candidate("seed.lost_relic", 50 + artifact.Quality / 10, artifact.CreatedEvent,
                    [("artifact", artifact), ("site", state.SiteAt(artifact.LastSeen)!)],
                    ("cell_x", artifact.LastSeen.X), ("cell_y", artifact.LastSeen.Y)));
            }
        }
    }

    /// <summary>Living beasts that raided a living realm in the last 150 years.</summary>
    private static void AddBeastThreats(HistoryState state, List<Candidate> candidates)
    {
        foreach (Lair lair in state.Lairs.Where(l => l.SlainYear is null))
        {
            if (lair.Attacks.FindLast(a => a is { Owner.IsFallen: false, Year: > -150 }) is { Owner: { } victim } recent)
            {
                candidates.Add(new Candidate("seed.beast_threat", 55 + (recent.Year + 150) / 10, recent.Event,
                    [("beast", lair.Beast), ("site", lair.Site), ("civ", victim)]));
            }
        }
    }
}
