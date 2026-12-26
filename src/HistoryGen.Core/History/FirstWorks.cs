using HistoryGen.Core.Definitions;
using HistoryGen.Core.Random;

namespace HistoryGen.Core.History;

/// <summary>
/// How people first learned to work, long before the realms: the children of the first pair gathered, hunted
/// and kept a fire, the peoples learned to heal and to sing, and after the first heroes had given them fields and herds
/// came the potters, the weavers and the rest of a village.
/// </summary>
/// <remarks>Written after <see cref="Myths"/>, with a random stream of its own.</remarks>
internal static class FirstWorks
{
    private const int VillageEra = 1;

    /// <summary>By this year the peoples knew all that hunters and gatherers know.</summary>
    private const int EndOfForaging = -12_000;

    public static void Write(HistoryState state)
    {
        if (state.Species.Count == 0)
        {
            return;
        }
        Pcg32 rng = state.Stream("first_works");
        Occupation[] all = state.Definitions.Chronicle.Occupations.Occupations;
        Era era = state.Era;
        state.Era = Era.Origins;

        // The first species knew it before its children went their own ways, so all of them do.
        Species first = state.Species[0];
        Occupation[] dawn = [.. all.Where(o => o.Dawn && !IsGiftOfHero(state, o))];
        int step = (first.Children.Min(c => c.EmergedYear) - first.EmergedYear) / (dawn.Length + 1);
        for (int k = 0; k < dawn.Length; k++)
        {
            Tell(state, dawn[k], first, first.EmergedYear + step * (k + 1) - rng.Range(0, step / 2), 50);
        }

        Species[] peoples = [.. state.Species.Where(s => s.RaceKey is not null)];
        foreach (Occupation occupation in all.Where(o => o.Era < VillageEra && !o.Dawn))
        {
            Species people = rng.Pick(peoples);
            Tell(state, occupation, people, rng.Range(people.EmergedYear + 1000, EndOfForaging), 45);
        }

        HistoryEvent[] deeds = [.. state.Forebears.Where(f => f.FirstEvent.Type == "event.hero_deed").Select(f => f.FirstEvent)];
        if (deeds.Length > 0)
        {
            // Who wins the food in a new way learned it from a hero.
            Occupation[] village = [.. all.Where(o => o.Era == VillageEra && o.Livelihood is null)];
            int start = deeds.Max(d => d.Year);
            int gap = (state.Events.Where(e => e.Era == Era.Backstory).Min(e => e.Year) - start) / (village.Length + 1);
            for (int k = 0; k < village.Length; k++)
            {
                Tell(state, village[k], rng.Pick(peoples), start + gap * (k + 1) - rng.Range(0, gap / 2), 45);
            }
        }
        state.Era = era;
    }

    /// <summary>A people whose hero stole fire did not have it before.</summary>
    private static bool IsGiftOfHero(HistoryState state, Occupation occupation) => occupation.ShortKey == "fire_keeper"
        && state.Events.Exists(e => e.Type == "event.hero_deed" && Array.Exists(e.Details, d => d.Key == "variant" && d.Value.Text == "fire"));

    private static void Tell(HistoryState state, Occupation occupation, Species species, int year, int importance)
    {
        HistoryEvent? deed = occupation.Era < VillageEra ? null
            : state.Forebears.Find(f => f.Species == species && f.FirstEvent.Type == "event.hero_deed")?.FirstEvent;
        HistoryEvent? before = occupation.From is { } from ? state.FirstWorks.GetValueOrDefault(from) : null;
        state.FirstWorks[occupation.Key] = state.AddEvent("event.work_began", year, importance, [("species", species)],
            [("biome_key", species.BiomeKey), ("region_id", species.RegionId), ("variant", occupation.ShortKey), ("work_key", occupation.Key)],
            [before, deed, species.EmergedEvent], cell: (species.Cell % state.Map.Size, species.Cell / state.Map.Size));
    }
}
