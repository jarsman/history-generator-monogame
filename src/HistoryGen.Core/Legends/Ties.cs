using HistoryGen.Core.Chronicles;

namespace HistoryGen.Core.Legends;

public enum Tie
{
    None,
    Spouse,
    Parent,
    Child,
    Sibling,
    Master,
    Disciple,
    Friend,
    FormerFriend,
    Rival,
}

/// <summary>What people were to each other in a given year, and who ruled them.</summary>
internal sealed class Ties
{
    private static readonly (string Type, Tie Tie)[] Lasting =
        [("link.parent", Tie.Child), ("link.child", Tie.Parent)];

    private static readonly (string Type, Tie Tie)[] Passing =
        [("link.spouse", Tie.Spouse), ("link.master", Tie.Disciple), ("link.disciple", Tie.Master), ("link.friend", Tie.Friend)];

    private readonly ILookup<(int, int), Fact> _links;
    private readonly ILookup<int, int> _parents;
    private readonly ILookup<int, Fact> _reigns;

    public Ties(Facts facts)
    {
        _links = facts["figure_link"].ToLookup(l => (l.Number("figure_id"), l.Number("other_id")));
        _parents = facts["figure_link"].Where(l => l.Text("link_type") == "link.parent").ToLookup(l => l.Number("figure_id"), l => l.Number("other_id"));
        _reigns = facts["position_held"].Where(p => !Offices.IsBelowThrone(p.Text("position_key"))).ToLookup(p => p.Number("entity_id"));
    }

    /// <summary>What the first was to the second, blood and marriage before friendship.</summary>
    public Tie Between(int a, int b, int year)
    {
        Fact[] links = [.. _links[(a, b)]];
        foreach ((string type, Tie tie) in Lasting)
        {
            if (links.Any(l => l.Text("link_type") == type))
            {
                return tie;
            }
        }
        if (_parents[a].Intersect(_parents[b]).Any())
        {
            return Tie.Sibling;
        }
        foreach ((string type, Tie tie) in Passing)
        {
            if (links.Any(l => l.Text("link_type") == type && l.Number("start_year") <= year && (l.NumberOrNull("end_year") ?? year) >= year))
            {
                return tie;
            }
        }
        return links.Any(l => l.Text("link_type") == "link.friend" && l.Number("start_year") <= year) ? Tie.FormerFriend
            : RivalryOf(a, b, year) is not null ? Tie.Rival
            : Tie.None;
    }

    /// <summary>The row that says why and since when two people were enemies.</summary>
    public Fact? RivalryOf(int a, int b, int year) =>
        _links[(a, b)].FirstOrDefault(l => l.Text("link_type") == "link.rival" && l.Number("start_year") <= year && (l.NumberOrNull("end_year") ?? year) >= year);

    /// <summary>The times on the throne of a realm.</summary>
    public IEnumerable<Fact> ReignsOf(int realm) => _reigns[realm];

    /// <summary>Who ruled a realm in a year, unless the throne changed hands in it.</summary>
    public int? RulerOf(int realm, int year)
    {
        int[] rulers =
        [
            .. _reigns[realm].Where(p => p.Number("start_year") <= year && (p.NumberOrNull("end_year") ?? year) >= year)
                .Select(p => p.Number("figure_id")).Distinct(),
        ];
        return rulers is [var only] ? only : null;
    }
}
