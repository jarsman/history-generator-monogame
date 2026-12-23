using System.Diagnostics.CodeAnalysis;
using HistoryGen.Core.Definitions;
using HistoryGen.Core.History;
using HistoryGen.Core.Schema;

namespace HistoryGen.Core.Chronicles;

/// <summary>One part of the chronicle, such as war or trade.</summary>
internal abstract class Chapter(Chronicle story)
{
    protected Chronicle Story { get; } = story;

    protected HistoryState State => Story.State;

    protected ChronicleRecords Records => Story.Records;

    protected ChronicleDefinitions Rules => Story.State.Definitions.Chronicle;

    protected int Year => Story.Year;

    /// <inheritdoc cref="Chronicle.Tell"/>
    protected HistoryEvent Tell(
        string type,
        int importance,
        (string Role, Subject Subject)[] who,
        (string Key, DbValue Value)[]? details = null,
        HistoryEvent?[]? causes = null,
        Site? site = null,
        (int X, int Y)? cell = null,
        EventCollection? collection = null) =>
        Story.Tell(type, importance, who, details, causes, site, cell, collection);

    protected static bool IsLive([NotNullWhen(true)] Realm? realm) => Chronicle.IsLive(realm);

    /// <summary>Sits on the throne of a living realm.</summary>
    protected static bool IsRuler(Figure figure) => IsLive(figure.Realm) && figure.Realm.Ruler == figure;
}
