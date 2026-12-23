using HistoryGen.Core.History;

namespace HistoryGen.Core.Chronicles;

/// <summary>A war or a rebellion that goes on.</summary>
/// <param name="start">The month it began.</param>
internal abstract class Conflict(EventCollection collection, int start, HistoryEvent firstEvent)
{
    public EventCollection Collection { get; } = collection;

    public int Start { get; } = start;

    public int Battles { get; set; }

    /// <summary>Above zero the attacker, or the rebel, is winning.</summary>
    public int Score { get; set; }

    public HistoryEvent LastEvent { get; set; } = firstEvent;

    /// <summary>The realm fights in it as one of the two main sides.</summary>
    public abstract bool Involves(Realm realm);
}

internal sealed class OpenWar(Side attacker, Side defender, EventCollection collection, int start, HistoryEvent declaration, Site? prize)
    : Conflict(collection, start, declaration)
{
    public Side Attacker { get; } = attacker;

    public Side Defender { get; } = defender;

    public HistoryEvent Declaration { get; } = declaration;

    /// <summary>The site the war is about, if any.</summary>
    public Site? Prize { get; } = prize;

    public List<Site> Captured { get; } = [];

    public override bool Involves(Realm realm) => Attacker.Leader == realm || Defender.Leader == realm;
}

/// <summary>A realm and the allies that fight for it.</summary>
internal sealed class Side(Realm leader)
{
    public Realm Leader { get; } = leader;

    /// <summary>The leader is the first.</summary>
    public List<Realm> Realms { get; } = [leader];
}

/// <summary>Someone with a claim to the throne fights the ruler for it.</summary>
internal sealed class Rebellion(Realm realm, Figure rebel, EventCollection collection, int start, HistoryEvent uprising)
    : Conflict(collection, start, uprising)
{
    public Realm Realm { get; } = realm;

    public Figure Rebel { get; } = rebel;

    public override bool Involves(Realm realm) => Realm == realm;
}
