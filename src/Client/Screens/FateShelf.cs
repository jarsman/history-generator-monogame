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

    /// <summary>Where a shelf goes that cannot be understood, with a number after it. Nothing reads it, but its worlds are not lost.</summary>
    private const string DamagedName = "fate-shelf-damaged-";

    /// <summary>The newest first. Entries that cannot be read are left out.</summary>
    public static IReadOnlyList<FinishedWorld> Read(ISaves saves)
    {
        var worlds = new List<FinishedWorld>();
        foreach (JsonNode? entry in Parse(saves.Read(Name)) ?? [])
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

    /// <summary>Puts a world on the shelf. The worlds that are there already are never lost by it.</summary>
    /// <returns>False if it was not kept.</returns>
    public static bool Add(ISaves saves, FinishedWorld world)
    {
        if (!saves.TryRead(Name, out string? old))
        {
            return false;
        }
        if (Parse(old) is not { } entries)
        {
            if (!SetAside(saves, old!))
            {
                return false;
            }
            entries = [];
        }
        // The old entries go back as they are, also those that only a later version of the game can read.
        entries.Add((JsonNode)new JsonObject
        {
            ["destiny"] = world.Ending.Destiny is { } destiny ? (int)destiny : -1,
            ["year"] = world.Ending.Year,
            ["save"] = world.Save.ToText(),
        });
        return saves.Write(Name, entries.ToJsonString());
    }

    /// <summary>Keeps a damaged shelf under the first name that is free.</summary>
    private static bool SetAside(ISaves saves, string text)
    {
        for (int number = 1; ; number++)
        {
            if (!saves.TryRead(DamagedName + number, out string? taken))
            {
                return false;
            }
            if (taken is null)
            {
                return saves.Write(DamagedName + number, text);
            }
        }
    }

    /// <returns>Null if the text is no shelf. No text at all is an empty one.</returns>
    private static JsonArray? Parse(string? text)
    {
        try
        {
            return string.IsNullOrWhiteSpace(text) ? [] : JsonNode.Parse(text) as JsonArray;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
