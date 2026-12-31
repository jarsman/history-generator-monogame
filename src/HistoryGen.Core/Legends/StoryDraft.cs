using System.Text.Json;
using System.Text.Json.Nodes;

namespace HistoryGen.Core.Legends;

/// <summary>What a writer took from a world for a story of their own. It holds only what the world has, by its ids, and a note.</summary>
public sealed class StoryDraft
{
    private static readonly string[] Keepable = ["figure", "site", "entity", "dynasty", "artifact", "collection"];

    private readonly List<LegendRef> _kept = [];
    private readonly HashSet<int> _moments = [];

    /// <summary>Something was taken in or out, or the note changed.</summary>
    public event Action? Changed;

    /// <summary>People, places and other things with a name, in the order they were kept.</summary>
    public IReadOnlyList<LegendRef> Kept => _kept;

    /// <summary>The ids of events.</summary>
    public IReadOnlySet<int> Moments => _moments;

    public string Note
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                Changed?.Invoke();
            }
        }
    } = "";

    public bool IsEmpty => _kept.Count == 0 && _moments.Count == 0 && Note == "";

    /// <summary>Whether something with a page can be kept by its name.</summary>
    public static bool CanKeep(LegendRef target) => Keepable.Contains(target.Kind);

    public bool Has(LegendRef target) => target.Kind == "event" ? _moments.Contains(target.Id) : _kept.Contains(target);

    /// <summary>Takes something in, or out if it is there.</summary>
    public void Toggle(LegendRef target)
    {
        if (target.Kind == "event")
        {
            if (!_moments.Remove(target.Id))
            {
                _moments.Add(target.Id);
            }
        }
        else if (CanKeep(target))
        {
            if (!_kept.Remove(target))
            {
                _kept.Add(target);
            }
        }
        else
        {
            throw new ArgumentException($"A {target.Kind} cannot be kept.", nameof(target));
        }
        Changed?.Invoke();
    }

    /// <summary>Takes in all of some events, or out if every one is there.</summary>
    public void ToggleAll(IReadOnlyCollection<int> events)
    {
        if (events.All(_moments.Contains))
        {
            _moments.ExceptWith(events);
        }
        else
        {
            _moments.UnionWith(events);
        }
        Changed?.Invoke();
    }

    public string ToText() => new JsonObject
    {
        ["kept"] = new JsonArray([.. _kept.Select(k => new JsonObject { ["kind"] = k.Kind, ["id"] = k.Id })]),
        ["moments"] = new JsonArray([.. _moments.Order().Select(m => JsonValue.Create(m))]),
        ["note"] = Note,
    }.ToJsonString();

    /// <summary>Reads what <see cref="ToText"/> wrote. What the world does not have is left out.</summary>
    /// <returns>Null if it is something else.</returns>
    public static StoryDraft? Parse(string text, Facts facts)
    {
        try
        {
            JsonNode save = JsonNode.Parse(text)!;
            var draft = new StoryDraft { Note = save["note"]!.GetValue<string>() };
            draft._kept.AddRange(save["kept"]!.AsArray().Select(k => new LegendRef(k!["kind"]!.GetValue<string>(), k["id"]!.GetValue<int>()))
                .Where(k => CanKeep(k) && facts.Find(k.Kind, k.Id) is not null).Distinct());
            draft._moments.UnionWith(save["moments"]!.AsArray().Select(m => m!.GetValue<int>()).Where(m => facts.Find("event", m) is not null));
            return draft;
        }
        catch (Exception e) when (e is JsonException or NullReferenceException or InvalidOperationException or FormatException)
        {
            return null;
        }
    }
}
