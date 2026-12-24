using System.Globalization;
using HistoryGen.Core.Definitions;
using HistoryGen.Core.History;
using HistoryGen.Core.Schema;

namespace HistoryGen.Core.Chronicles;

/// <summary>
/// The tensions of the world. Those the backstory left are settled by what happens
/// in the chronicle, or stay open. At the end the chronicle leaves new ones, which
/// a game can turn into quests.
/// </summary>
internal static class StorySeeds
{
    private const int MaxOfOneType = 2;

    /// <summary>A story seed that may be kept.</summary>
    private sealed record Candidate(
        string Type, int Importance, HistoryEvent? Cause, (string Role, Subject Subject)[] Parties,
        params (string Key, DbValue Value)[] Details);

    /// <summary>Settles the open seeds of the backstory that something has decided.</summary>
    /// <remarks>A religious split is settled where it happens, in <see cref="Religion"/>.</remarks>
    public static void Review(Chronicle story)
    {
        foreach (StorySeed seed in story.State.StorySeeds.Where(s => s.IsOpen && s.Era == Era.Backstory))
        {
            switch (seed.Type)
            {
                case "seed.rival_claimant":
                    ReviewClaimant(seed);
                    break;
                case "seed.border_dispute":
                    ReviewBorder(seed);
                    break;
                case "seed.stolen_relic" or "seed.lost_relic" or "seed.beast_hoard":
                    ReviewRelic(seed);
                    break;
                case "seed.blood_feud":
                    ReviewFeud(seed);
                    break;
                case "seed.beast_threat" when seed.Party<Figure>("beast") is { IsAlive: false } beast:
                    seed.Resolve(beast.DeathEvent, "outcome.beast_slain");
                    break;
                case "seed.beast_threat" or "seed.religious_split" when seed.Party<Realm>("civ") is { IsFallen: true } realm:
                    seed.Resolve(realm.EndedEvent, "outcome.realm_fell");
                    break;
            }
        }
    }

    /// <summary>Leaves the most important new tensions, but no more than two of a kind.</summary>
    public static void PlantNew(Chronicle story)
    {
        HistoryState state = story.State;
        HashSet<string> known = [.. state.StorySeeds.Where(s => s.IsOpen).Select(s => KeyOf(s.Type, s.Parties))];
        int left = state.Scale.StorySeeds.High + 1;
        var countOfType = new Dictionary<string, int>();
        foreach (Candidate c in FindTensions(story)
            .OrderByDescending(c => c.Importance).ThenBy(c => c.Cause?.Order ?? -1).ThenBy(c => c.Type, StringComparer.Ordinal)
            .ThenBy(c => TextOf(c.Parties), StringComparer.Ordinal))
        {
            if (left == 0)
            {
                break;
            }
            int count = countOfType.GetValueOrDefault(c.Type);
            if (count >= MaxOfOneType || !known.Add(KeyOf(c.Type, c.Parties)))
            {
                continue;
            }
            countOfType[c.Type] = count + 1;
            left--;
            state.StorySeeds.Add(new StorySeed(
                state.StorySeeds.Count + 1, c.Type, Math.Clamp(c.Importance, 0, 100), c.Cause, c.Parties, c.Details, Era.Chronicle));
        }
    }

    private static void ReviewClaimant(StorySeed seed)
    {
        var claimant = seed.Party<Figure>("claimant");
        var realm = seed.Party<Realm>("civ");
        if (!claimant.IsAlive)
        {
            seed.Resolve(claimant.DeathEvent, "outcome.claimant_died");
        }
        else if (claimant.CrownedEvent is not null)
        {
            seed.Resolve(claimant.CrownedEvent, "outcome.claimant_crowned");
        }
        else if (claimant.RenouncedEvent is not null)
        {
            seed.Resolve(claimant.RenouncedEvent, "outcome.claim_renounced");
        }
        else if (realm.IsFallen)
        {
            seed.Resolve(realm.EndedEvent, "outcome.realm_fell");
        }
        else
        {
            seed.SetParty("ruler", realm.Ruler);
        }
    }

    private static void ReviewBorder(StorySeed seed)
    {
        var site = seed.Party<Site>("site");
        var claimant = seed.Party<Realm>("claimant");
        if (site.Owner == claimant)
        {
            seed.Resolve(site.ChangeEvent, "outcome.site_returned");
        }
        else if (site.IsRuined)
        {
            seed.Resolve(site.RuinedEvent, "outcome.site_lost");
        }
        else if (claimant.IsFallen)
        {
            seed.Resolve(claimant.EndedEvent, "outcome.realm_fell");
        }
        else if (site.Owner is { } holder)
        {
            seed.SetParty("holder", holder); // a third realm may have taken it
        }
    }

    private static void ReviewRelic(StorySeed seed)
    {
        var relic = seed.Party<Artifact>("artifact");
        if (relic.CustodyEvent is not { Era: Era.Chronicle } move)
        {
            if (seed.Type == "seed.stolen_relic" && seed.Party<Realm>("claimant") is { IsFallen: true } claimant)
            {
                seed.Resolve(claimant.EndedEvent, "outcome.realm_fell");
            }
            return;
        }
        string outcome = "outcome.relic_found";
        if (seed.Type == "seed.stolen_relic")
        {
            outcome = relic.HolderRealm == seed.Party<Realm>("claimant") ? "outcome.relic_returned" : "outcome.relic_moved";
        }
        seed.Resolve(move, outcome);
    }

    private static void ReviewFeud(StorySeed seed)
    {
        var avenger = seed.Party<Figure>("avenger");
        var enemy = seed.Party<Realm>("enemy");
        if (avenger.AvengedEvent is not null)
        {
            seed.Resolve(avenger.AvengedEvent, "outcome.feud_avenged");
        }
        else if (!avenger.IsAlive)
        {
            seed.Resolve(avenger.DeathEvent, "outcome.avenger_died");
        }
        else if (enemy.IsFallen)
        {
            seed.Resolve(enemy.EndedEvent, "outcome.realm_fell");
        }
    }

    // New tensions.

    private static IEnumerable<Candidate> FindTensions(Chronicle story) =>
        story.Living.Where(f => f.IsAlive && f.Goal is not null).Select(FromGoal).OfType<Candidate>()
            .Concat(story.State.Sites.Select(FromCapture).OfType<Candidate>())
            .Concat(story.State.Artifacts.Select(a => FromRelic(story.State, a)).OfType<Candidate>())
            .Concat(story.State.Lairs.Select(l => FromBeast(story, l)).OfType<Candidate>())
            .Concat(story.State.LivingRealms.Select(FromSect).OfType<Candidate>())
            .Concat(FromRivals(story))
            .Concat(story.Records.Cultivators.Select(c => FromCultivator(story, c)).OfType<Candidate>())
            .Concat(story.War.OpenWars.Select(w => new Candidate("seed.ongoing_war", 80, w.Declaration,
                [("attacker", w.Attacker.Leader), ("defender", w.Defender.Leader), ("war", w.Collection)])));

    private static Candidate? FromGoal(Figure figure) => figure.Goal switch
    {
        { Key: "goal.rule", Target: Realm { IsFallen: false, Ruler.IsAlive: true } realm } goal =>
            new Candidate("seed.rival_claimant", 65 + figure.Traits["ambition"] / 5, goal.PlotEvent ?? goal.Cause,
                [("claimant", figure), ("ruler", realm.Ruler), ("civ", realm)]),
        { Key: "goal.avenge", Target: Realm { IsFallen: false } enemy } goal =>
            new Candidate("seed.blood_feud", 60 + figure.Traits["bravery"] / 10, goal.Cause,
                [("avenger", figure), ("slain", goal.Slain!), ("enemy", enemy)]),
        _ => null,
    };

    /// <summary>A site taken in the chronicle from a realm that still stands.</summary>
    private static Candidate? FromCapture(Site site) =>
        site is { CapturedFrom: { IsFallen: false } loser, Owner: { } holder, ChangedYear: >= 1 and var year } && holder != loser
            ? new Candidate("seed.border_dispute", 60 + year / 3, site.ChangeEvent,
                [("claimant", loser), ("holder", holder), ("site", site)])
            : null;

    /// <summary>A relic in a hoard, lost, or in the wrong hands.</summary>
    private static Candidate? FromRelic(HistoryState state, Artifact relic)
    {
        HistoryEvent cause = relic.CustodyEvent ?? relic.CreatedEvent;
        if (relic.Holder is Figure { IsAlive: true } beast && state.Definitions.FindRace(beast.RaceKey) is null)
        {
            return state.Lairs.Find(l => l.Beast == beast) is { } lair
                ? new Candidate("seed.beast_hoard", 50 + relic.Quality / 10, cause, [("artifact", relic), ("site", lair.Site)])
                : null;
        }
        if (relic.IsUnclaimed)
        {
            Site? site = state.SiteAt(relic.LastSeen);
            return new Candidate("seed.lost_relic", 50 + relic.Quality / 10, cause,
                site is null ? [("artifact", relic)] : [("artifact", relic), ("site", site)],
                ("cell_x", relic.LastSeen.X), ("cell_y", relic.LastSeen.Y));
        }
        return relic is { TakenFrom: { IsFallen: false } owner, Holder: { } holder } && relic.HolderRealm != owner
            ? new Candidate("seed.stolen_relic", 60 + relic.Quality / 10, cause,
                [("artifact", relic), ("claimant", owner), ("holder", holder)])
            : null;
    }

    /// <summary>A beast that attacked in the last 15 years.</summary>
    private static Candidate? FromBeast(Chronicle story, Lair lair)
    {
        const int Recent = 15;
        BeastAttack? attack = lair.Beast.IsAlive
            ? lair.Attacks.FindLast(a => a.Year >= story.Year - Recent && Chronicle.IsLive(a.Owner))
            : null;
        return attack is null
            ? null
            : new Candidate("seed.beast_threat", 55 + attack.Year - story.Year + Recent, attack.Event,
                [("beast", lair.Beast), ("site", lair.Site), ("civ", attack.Owner!)]);
    }

    private static Candidate? FromSect(Realm realm) =>
        realm.NewSect is { } sect && realm.Faith == sect.Faith
            ? new Candidate("seed.religious_split", 55 + sect.Year / 5, sect.Event,
                [("faith", sect.Faith), ("old_faith", sect.OldFaith), ("civ", realm)])
            : null;

    private static IEnumerable<Candidate> FromRivals(Chronicle story) =>
        from figure in story.Living
        where figure.IsAlive
        from rival in Bonds.Of(figure, Bonds.Rival)
        let hate = Bonds.RivalryOf(figure, rival)
        where figure.Id <= rival.Id && hate >= 60
        select new Candidate("seed.personal_feud", 40 + hate / 4, story.Bonds.CauseOfRivalry(figure, rival),
            [("figure", figure), ("rival", rival)]);

    /// <summary>A mortal at the threshold of heaven, or one that the path drove mad.</summary>
    private static Candidate? FromCultivator(Chronicle story, Cultivator cultivator)
    {
        Figure figure = cultivator.Figure;
        if (!figure.IsAlive)
        {
            return null;
        }
        if (cultivator.State == CultivatorState.Mad)
        {
            return new Candidate("seed.mad_cultivator", 60 + cultivator.Stage * 4, cultivator.LastEvent,
                [("figure", figure), ("site", figure.Home!)]);
        }
        return cultivator.State == CultivatorState.Walking && story.Ascension.IsAtThreshold(cultivator)
            && story.Ascension.WeakestGod() is { } god
            ? new Candidate("seed.heaven_challenger", 85, cultivator.LastEvent, [("challenger", figure), ("god", god)])
            : null;
    }

    /// <summary>Two seeds are the same tension if they are of one type and about the same subjects. Only a border is about its site.</summary>
    private static string KeyOf(string type, (string Role, Subject Subject)[] parties) =>
        type + "|" + string.Join(',', parties
            .Where(p => p.Subject is not Site || type == "seed.border_dispute")
            .Select(p => $"{p.Role}:{p.Subject.Kind}:{p.Subject.Id}")
            .Order(StringComparer.Ordinal));

    /// <summary>The first version broke ties by the text of the parties, and saved worlds depend on it.</summary>
    private static string TextOf((string Role, Subject Subject)[] parties) =>
        "[" + string.Join(", ", parties.Select(p =>
            string.Create(CultureInfo.InvariantCulture, $"[\"{p.Role}\", \"{p.Subject.Kind}\", {p.Subject.Id}]"))) + "]";
}
