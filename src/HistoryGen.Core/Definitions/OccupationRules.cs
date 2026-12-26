namespace HistoryGen.Core.Definitions;

/// <summary>The work people do, from the first gatherers on.</summary>
/// <param name="Ages">The key of the age of each era of an occupation. From the third on they are those of the technologies.</param>
/// <param name="FoodShare">How many of 100 hands win food where nothing helps them.</param>
/// <param name="FoodEase">How much of the food bonus of a realm sets hands free, in percent.</param>
/// <param name="RankEase">Hands set free for each rank of a site: the villages feed the towns.</param>
/// <param name="BeginPermille">That someone takes up a new occupation in a year, once it is possible.</param>
/// <param name="FadePermille">That the last ones give up an old one in a year.</param>
/// <param name="Training">What someone gets better at a trait by learning the work.</param>
public sealed record OccupationRules(
    string[] Ages, int FoodShare, int FoodEase, int RankEase, int LeastFoodShare, int BeginPermille, int FadePermille, int Training,
    GuildRules Guilds, Occupation[] Occupations)
{
    /// <summary>The eras that lie before the first one of the technologies.</summary>
    public const int ErasBeforeTech = 2;

    public int IndexOf(string key) => Array.FindIndex(Occupations, o => o.Key == key);

    internal void Check(TechRules tech, LivelihoodRules livelihoods)
    {
        if (!Ages.Skip(ErasBeforeTech).SequenceEqual(tech.Ages.Select(a => a.Key)))
        {
            throw new DefinitionException("The later ages of occupations.json are not those of tech.json.");
        }
        if (Occupations.Length > 64)
        {
            throw new DefinitionException("occupations.json can hold no more than 64.");
        }
        for (int i = 0; i < Occupations.Length; i++)
        {
            Occupation occupation = Occupations[i];
            if (occupation.From is { } from && !Occupations.Take(i).Any(o => o.Key == from))
            {
                throw new DefinitionException($"{occupation.Key} grew out of {from}, which is not listed before it.");
            }
            if (occupation.Until is { } until && IndexOf(until) < 0)
            {
                throw new DefinitionException($"There is no occupation {until}.");
            }
            if (occupation.Tech is { } key && Array.Find(tech.Techs, t => t.Key == key)?.Era != occupation.Era - ErasBeforeTech + 1)
            {
                throw new DefinitionException($"{occupation.Key} needs {key}, which is not a technology of its age.");
            }
        }
        if (livelihoods.Livelihoods.FirstOrDefault(l => Occupations.Count(o => o.Livelihood == l.Key) != 1) is { } unfed)
        {
            throw new DefinitionException($"{unfed.Key} needs one occupation that wins the food.");
        }
        if (tech.Techs.FirstOrDefault(t => t.PractisedBy.Length == 0 || t.PractisedBy.Any(k => IndexOf(k) < 0)) is { } idle)
        {
            throw new DefinitionException($"{idle.Key} is practised by nobody.");
        }
    }
}

/// <param name="Era">The index of its age.</param>
/// <param name="Field">The same as those of the technologies: war, craft, farm, trade, lore or build.</param>
/// <param name="From">The occupation it grew out of.</param>
/// <param name="Dawn">Already the children of the first pair did it.</param>
/// <param name="Tech">What a realm must know first.</param>
/// <param name="Goods">One of them must be there: in the market of the realm, or in the ground.</param>
/// <param name="Dig">The goods must lie in the ground around the site.</param>
/// <param name="Livelihood">It wins the food where people live in this way.</param>
/// <param name="LeastPeople">The smallest site that needs one.</param>
/// <param name="Water">Only at a river, a lake or the sea.</param>
/// <param name="Until">It dies out where this one has come.</param>
/// <param name="Weight">How many hands take it up, against the others. Not used for those who win food.</param>
/// <param name="Taste">The value of a realm that draws more hands to it.</param>
/// <param name="Trait">What those who learn it get better at.</param>
/// <param name="Guild">Whether they found guilds.</param>
public sealed record Occupation(
    string Key, int Era, string Field, string Trait, int Weight = 0, string? From = null, bool Dawn = false, string? Tech = null, string[]? Goods = null,
    bool Dig = false, string? Livelihood = null, int LeastPeople = 0, bool Water = false, string? Until = null, string? Taste = null, bool Guild = false)
{
    /// <summary>"occupation.potter" to "potter".</summary>
    public string ShortKey => Key[(Key.IndexOf('.') + 1)..];
}

/// <param name="FoundPermille">That those of one occupation found a guild in a year, in a realm that has room for one.</param>
/// <param name="LeastWorkers">How many of them must live in one town.</param>
/// <param name="Most">The guilds one realm can have.</param>
/// <param name="StrikePermille">That a guild lays down its tools when the taxes rise.</param>
/// <param name="Effects">Percent bonuses of a realm for each guild, by the field of its work.</param>
public sealed record GuildRules(int FoundPermille, int LeastWorkers, int Most, int StrikePermille, Dictionary<string, Dictionary<string, int>> Effects);
