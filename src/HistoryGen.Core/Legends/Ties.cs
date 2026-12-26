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
    private readonly ILookup<int, Fact> _spouses;
    private readonly ILookup<(int, string), Fact> _offices;

    public Ties(Facts facts)
    {
        _links = facts["figure_link"].ToLookup(l => (l.Number("figure_id"), l.Number("other_figure_id")));
        _parents = facts["figure_link"].Where(l => l.Text("link_type") == "link.parent").ToLookup(l => l.Number("figure_id"), l => l.Number("other_figure_id"));
        _spouses = facts["figure_link"].Where(l => l.Text("link_type") == "link.spouse").ToLookup(l => l.Number("figure_id"));
        _offices = facts["position_held"].ToLookup(p => (p.Number("entity_id"), p.Text("position_key")));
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

    /// <summary>
    /// How marriage tied two people whom blood did not: who of the two married, whom they married, and what that
    /// one was to the other: a sibling, a child or a parent. It holds after a death too.
    /// </summary>
    public (int Married, int Kin, Tie Blood, int Other)? InLawsBetween(int a, int b, int year)
    {
        if (Between(a, b, year) is Tie.Parent or Tie.Child or Tie.Sibling || SpousesOf(a, year).Contains(b))
        {
            return null;
        }
        foreach ((int married, int other) in ((int, int)[])[(a, b), (b, a)])
        {
            foreach (int kin in SpousesOf(married, year))
            {
                Tie blood = Between(kin, other, year);
                if (blood is Tie.Parent or Tie.Child or Tie.Sibling)
                {
                    return (married, kin, blood, other);
                }
            }
        }
        return null;
    }

    /// <summary>Whom someone married up to a year, whether they still live or not.</summary>
    public IEnumerable<int> SpousesOf(int figure, int year) => _spouses[figure].Where(l => l.Number("start_year") <= year).Select(l => l.Number("other_figure_id"));

    /// <summary>Those who have a parent in common with someone.</summary>
    public IEnumerable<int> SiblingsOf(int figure) => _parents.Where(p => p.Key != figure && p.Intersect(_parents[figure]).Any()).Select(p => p.Key);

    /// <summary>A parent, spouse or sibling who held an office of a realm before a year, and what they were to this one.</summary>
    public (int Kin, Tie Tie)? HeldBefore(int figure, string position, int realm, int year) => _offices[(realm, position)]
        .Where(p => p.NumberOrNull("end_year") is { } end && end <= year && p.Number("figure_id") != figure)
        .OrderByDescending(p => p.Number("start_year")).Select(p => p.Number("figure_id"))
        .Select(k => (Kin: k, Tie: SpousesOf(figure, year).Contains(k) ? Tie.Spouse : Between(k, figure, year)))
        .Where(k => k.Tie is Tie.Spouse or Tie.Parent or Tie.Sibling).Select(k => ((int, Tie)?)k).FirstOrDefault();

    /// <summary>The row that says why and since when two people were enemies.</summary>
    public Fact? RivalryOf(int a, int b, int year) =>
        _links[(a, b)].FirstOrDefault(l => l.Text("link_type") == "link.rival" && l.Number("start_year") <= year && (l.NumberOrNull("end_year") ?? year) >= year);

    /// <summary>The friendship of two people in a year, if there was one.</summary>
    public Fact? FriendshipOf(int a, int b, int year) =>
        _links[(a, b)].FirstOrDefault(l => l.Text("link_type") == "link.friend" && l.Number("start_year") <= year && (l.NumberOrNull("end_year") ?? year) >= year);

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

    /// <summary>Who decided in a realm in a year: the regent of a child, or else the ruler. Null if that changed in the year.</summary>
    public int? VoiceOf(int realm, int year)
    {
        Fact[] regencies = [.. _offices[(realm, "position.regent")].Where(p => p.Number("start_year") <= year && (p.NumberOrNull("end_year") ?? year) >= year)];
        return regencies switch
        {
            [] => RulerOf(realm, year),
            [var only] when only.Number("start_year") < year && only.NumberOrNull("end_year") != year => only.Number("figure_id"),
            _ => null,
        };
    }
}
