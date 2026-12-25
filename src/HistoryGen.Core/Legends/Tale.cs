namespace HistoryGen.Core.Legends;

/// <summary>
/// A story that lies in the history: one person who wants something, those who help or stand in the
/// way, a turning point, and what came of it. It holds only events that did happen.
/// </summary>
/// <param name="Hero">The person it is about. No two tales of a world have the same.</param>
/// <param name="Scenes">What happens in it, in the order of reading.</param>
/// <param name="Turn">The place in the scenes of the one that changed the most.</param>
/// <param name="End">The place in the scenes of the last one in the life of the hero. What follows is the aftermath.</param>
/// <param name="Epilogue">The place in the scenes from where they tell what became of the others, years later. It is their number if there is nothing.</param>
/// <param name="Cast">The others who matter, those with the largest part first.</param>
public sealed record Tale(int Hero, TaleKind Kind, IReadOnlyList<Fact> Scenes, int Turn, int End, int Epilogue, IReadOnlyList<int> Cast, int Score);

/// <summary>What the hero is remembered as. If more than one fits, the first of them.</summary>
public enum TaleKind
{
    Ascended,
    Challenger,
    CurseBreaker,
    OathBreaker,
    Mad,
    Author,
    Outcast,
    Blood,
    FalseRegent,
    Reclaimer,
    Usurper,
    Rebel,
    Confessor,
    VowKept,
    VowLeft,
    VowLost,
    Murderer,
    Blackmailer,
    Blamed,
    Traitor,
    Avenger,
    Thief,
    Keeper,
    Lawbreaker,
    Rites,
    Schemer,
    Bane,
    Slayer,
    Cursed,
    Martyr,
    Accuser,
    Hunger,
    Exile,
    Hunter,
    Seeker,
    OathKeeper,
    Regent,
    Master,
    Duellist,
    Other,
}
