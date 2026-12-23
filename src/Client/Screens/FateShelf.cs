using System.Text.Json;
using System.Text.Json.Nodes;
using Game.Fate;

namespace Client.Screens;

/// <param name="Save">Makes the world again, with its map and its chronicle.</param>
/// <param name="Ending">Kept apart, so that the shelf can be shown without making any world.</param>
public sealed record FinishedWorld(FateSave Save, Ending Ending);

/// <summary>The worlds that have ended. They take no save slot, and there may be any number of them.</summary>
public static class FateShelf
{
    private const string Name = "fate-shelf";

    /// <summary>The newest first. Entries that cannot be read are left out.</summary>
    public static IReadOnlyList<FinishedWorld> Read(ISaves saves)
    {
        var worlds = new List<FinishedWorld>();
        foreach (JsonNode? entry in ReadEntries(saves))
        {
            if (entry is JsonObject world
                && world["save"]?.ToString() is { } text && FateSave.Parse(text) is { } save
                && int.TryParse(world["destiny"]?.ToString(), out int destiny) && int.TryParse(world["year"]?.ToString(), out int year)
                && (destiny == -1 || Enum.IsDefined((Destiny)destiny)))
            {
                worlds.Add(new FinishedWorld(save, new Ending(destiny == -1 ? null : (Destiny)destiny, year)));
            }
        }
        worlds.Reverse();
        return worlds;
    }

    /// <summary>Puts a world on the shelf.</summary>
    /// <returns>False if it was not kept.</returns>
    public static bool Add(ISaves saves, FinishedWorld world)
    {
        // The old entries go back as they are, also those that only a later version of the game can read.
        JsonArray entries = ReadEntries(saves);
        entries.Add((JsonNode)new JsonObject
        {
            ["destiny"] = world.Ending.Destiny is { } destiny ? (int)destiny : -1,
            ["year"] = world.Ending.Year,
            ["save"] = world.Save.ToText(),
        });
        return saves.Write(Name, entries.ToJsonString());
    }

    private static JsonArray ReadEntries(ISaves saves)
    {
        try
        {
            return JsonNode.Parse(saves.Read(Name) ?? "[]") as JsonArray ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
