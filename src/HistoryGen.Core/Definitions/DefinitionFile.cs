using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace HistoryGen.Core.Definitions;

/// <summary>A definition file that is missing or says something impossible.</summary>
public sealed class DefinitionException(string message, Exception? inner = null) : Exception(message, inner);

internal static class DefinitionFile
{
    public static T Parse<T>(IReadOnlyDictionary<string, string> files, string name, JsonTypeInfo<T> type)
    {
        if (!files.TryGetValue(name, out string? text))
        {
            throw new DefinitionException($"The definition file {name}.json is missing.");
        }
        try
        {
            return JsonSerializer.Deserialize(text, type) ?? throw new DefinitionException($"{name}.json is empty.");
        }
        catch (JsonException e)
        {
            throw new DefinitionException($"{name}.json: {e.Message}", e);
        }
    }
}
