using System.Text.Json;
using System.Text.Json.Nodes;

namespace Client.Screens;

/// <summary>The world that a reader looked at last, as what they picked for it, and whether they have been past the first page.</summary>
/// <param name="Size">The place in the list of sizes, and so on for the next ones.</param>
public sealed record ViewerSave(string Seed, int Size, int Climate, int Years, int Names, bool HasEntered)
{
    public const string SaveName = "viewer";

    /// <summary>The world for a new reader: 300 years, with a story of a curse that is easy to follow.</summary>
    public static readonly ViewerSave First = new("7", Size: 0, Climate: 1, Years: 3, Names: 0, HasEntered: false);

    /// <summary>Reads what <see cref="ToText"/> wrote. Anything else gives the first world, as nothing is lost with it.</summary>
    public static ViewerSave Parse(string? text)
    {
        try
        {
            return text is not null && JsonNode.Parse(text) is JsonObject save
                ? new ViewerSave(save["seed"]!.GetValue<string>(), save["size"]!.GetValue<int>(), save["climate"]!.GetValue<int>(),
                    save["years"]!.GetValue<int>(), save["names"]!.GetValue<int>(), save["entered"]!.GetValue<bool>())
                : First;
        }
        catch (Exception e) when (e is JsonException or NullReferenceException or InvalidOperationException or FormatException)
        {
            return First;
        }
    }

    public string ToText() => new JsonObject
    {
        ["seed"] = Seed,
        ["size"] = Size,
        ["climate"] = Climate,
        ["years"] = Years,
        ["names"] = Names,
        ["entered"] = HasEntered,
    }.ToJsonString();
}
