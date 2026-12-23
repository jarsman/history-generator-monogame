using System.Text.Json;
using System.Text.Json.Serialization;

namespace HistoryGen.Core.Random;

/// <summary>A lowest and highest value, both included. [low, high] in the definition files.</summary>
[JsonConverter(typeof(IntRangeConverter))]
public readonly record struct IntRange(int Low, int High);

internal sealed class IntRangeConverter : JsonConverter<IntRange>
{
    public override IntRange Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartArray)
        {
            throw new JsonException("Expected [low, high].");
        }
        int low = ReadNumber(ref reader);
        int high = ReadNumber(ref reader);
        if (!reader.Read() || reader.TokenType != JsonTokenType.EndArray || low > high)
        {
            throw new JsonException("Expected [low, high], with low first.");
        }
        return new IntRange(low, high);
    }

    public override void Write(Utf8JsonWriter writer, IntRange value, JsonSerializerOptions options)
    {
        writer.WriteStartArray();
        writer.WriteNumberValue(value.Low);
        writer.WriteNumberValue(value.High);
        writer.WriteEndArray();
    }

    private static int ReadNumber(ref Utf8JsonReader reader) =>
        reader.Read() && reader.TokenType == JsonTokenType.Number && reader.TryGetInt32(out int value)
            ? value
            : throw new JsonException("Expected two whole numbers.");
}
