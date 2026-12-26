using HistoryGen.Core.History;

namespace HistoryGen.Core.Chronicles;

/// <summary>
/// Friendships and rivalries. They grow from what happens, such as a battle, a
/// plot or a slander, and fade with time.
/// </summary>
internal sealed class Bonds(Chronicle story) : Chapter(story)
{
    public const string Friend = "link.friend";
    public const string Rival = "link.rival";

    private readonly Dictionary<(Figure, Figure, string), FigureLink> _links = [];

    /// <summary>0 if they are not friends.</summary>
    public static int FriendshipOf(Figure a, Figure b) => StrengthOf(a, b, Friend);

    /// <summary>0 if they are not rivals.</summary>
    public static int RivalryOf(Figure a, Figure b) => StrengthOf(a, b, Rival);

    /// <summary>The living friends or rivals of a figure, the strongest bond first.</summary>
    public static Figure[] Of(Figure figure, string kind)
    {
        var others = new List<Figure>();
        foreach ((Figure other, Bond bond) in figure.Bonds)
        {
            if (bond.Kind == kind && other.IsAlive)
            {
                others.Add(other);
            }
        }
        others.Sort((a, b) => figure.Bonds[b].Strength.CompareTo(figure.Bonds[a].Strength) is not 0 and var order ? order : a.Id.CompareTo(b.Id));
        return [.. others];
    }

    public static Figure? BestFriendOf(Figure figure)
    {
        Figure? best = null;
        int strength = 0;
        foreach ((Figure other, Bond bond) in figure.Bonds)
        {
            if (bond.Kind == Friend && other.IsAlive
                && (best is null || bond.Strength > strength || (bond.Strength == strength && other.Id < best.Id)))
            {
                (best, strength) = (other, bond.Strength);
            }
        }
        return best;
    }

    /// <summary>Brothers who both wanted a throne in the backstory are still rivals.</summary>
    public void SetUp()
    {
        foreach (FigureLink link in State.Links)
        {
            _links[(link.Figure, link.Other, link.Type)] = link;
            if (link.Type == Rival && link.EndYear is null && link.Figure.IsAlive && link.Other.IsAlive)
            {
                link.Figure.Bonds[link.Other] = new Bond(Rival, 50);
                link.Strength = 50;
            }
        }
    }

    /// <summary>Why two figures became rivals.</summary>
    public HistoryEvent? CauseOfRivalry(Figure a, Figure b) => _links.GetValueOrDefault((a, b, Rival))?.Cause;

    /// <summary>
    /// Makes a bond or strengthens it, both ways. A rivalry ends a friendship, and
    /// the other way round. Beasts have no bonds.
    /// </summary>
    public void Strengthen(Figure a, Figure b, string kind, int amount, HistoryEvent? cause)
    {
        if (a == b || Story.RaceOf(a) is null || Story.RaceOf(b) is null)
        {
            return;
        }
        StrengthenOneWay(a, b, kind, amount, cause);
        StrengthenOneWay(b, a, kind, amount, cause);
    }

    /// <summary>A year goes by, and what nobody renews gets weaker.</summary>
    public void Fade()
    {
        foreach (Figure figure in Story.Living.Where(f => f.IsAlive))
        {
            foreach ((Figure other, Bond bond) in figure.Bonds.ToArray())
            {
                int strength = bond.Strength - (bond.Kind == Friend ? 3 : 2);
                if (!other.IsAlive || strength <= 0)
                {
                    End(figure, other);
                    continue;
                }
                figure.Bonds[other] = bond with { Strength = strength };
                _links[(figure, other, bond.Kind)].Strength = strength;
            }
        }
    }

    /// <summary>The bonds of the dead end. If someone killed them, their best friend will not forget it.</summary>
    public void OnDeath(Figure figure, HistoryEvent death)
    {
        Figure? killer = death.Participants
            .Where(p => p.Role is "slayer" or "usurper" or "murderer").Select(p => p.Subject).OfType<Figure>().LastOrDefault();
        if (killer is { IsAlive: true }
            && BestFriendOf(figure) is { } friend && friend != killer && FriendshipOf(figure, friend) is var friendship and >= 25)
        {
            Strengthen(friend, killer, Rival, friendship, death);
            if (friend.Goal is null && friend.Traits["bravery"] >= 50 && !IsRuler(friend))
            {
                Story.SetGoal(friend, new Goal("goal.glory") { Cause = death });
            }
        }
        foreach (Figure other in figure.Bonds.Keys.ToArray())
        {
            End(figure, other);
            End(other, figure);
        }
    }

    private static int StrengthOf(Figure a, Figure b, string kind) =>
        a.Bonds.GetValueOrDefault(b) is { } bond && bond.Kind == kind ? bond.Strength : 0;

    private void StrengthenOneWay(Figure figure, Figure other, string kind, int amount, HistoryEvent? cause)
    {
        Bond? bond = figure.Bonds.GetValueOrDefault(other);
        if (bond is not null && bond.Kind != kind)
        {
            End(figure, other);
            bond = null;
        }
        int strength = Math.Clamp((bond?.Strength ?? 0) + amount, 1, 100);
        figure.Bonds[other] = new Bond(kind, strength);

        if (!_links.TryGetValue((figure, other, kind), out FigureLink? link))
        {
            link = new FigureLink(figure, other, kind, Year) { Cause = cause };
            State.AddLink(link);
            _links[(figure, other, kind)] = link;
        }
        else if (link.EndYear is not null)
        {
            link.EndYear = null; // an old bond comes back, and keeps its first cause
        }
        else if (link.StartYear >= 1)
        {
            link.Cause ??= cause;
        }
        link.Strength = strength;
    }

    private void End(Figure figure, Figure other)
    {
        if (figure.Bonds.Remove(other, out Bond? bond))
        {
            _links[(figure, other, bond.Kind)].EndYear ??= Year;
        }
    }
}
