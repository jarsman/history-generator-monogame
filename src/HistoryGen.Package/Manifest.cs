using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace HistoryGen.Package;

/// <summary>manifest.json. It holds no clock and no machine name, so it is the same on every run.</summary>
public sealed record Manifest
{
    public required CalendarInfo Calendar { get; init; }

    /// <summary>"sha256:" and the hash of the grid and every table.</summary>
    public required string ContentHash { get; init; }

    public required SortedDictionary<string, int> DefsVersions { get; init; }

    public required string FormatVersion { get; init; }

    public required string GeneratorVersion { get; init; }

    public required GridInfo Grid { get; init; }

    public required WorldParameters Parameters { get; init; }

    /// <summary>The world seed as text, because JSON readers may round large numbers.</summary>
    public required string Seed { get; init; }

    /// <summary>Width and height in cells.</summary>
    public required int[] WorldSize { get; init; }

    public required JsonObject WorldStats { get; init; }

    public static Manifest Parse(string json) =>
        JsonSerializer.Deserialize(json, ManifestJson.Default.Manifest)
        ?? throw new JsonException("The manifest is empty.");

    public string ToJson() => JsonSerializer.Serialize(this, ManifestJson.Readable.Manifest);
}

public sealed record CalendarInfo
{
    public required int BackstoryYears { get; init; }
    public required int ChronicleStartYear { get; init; }
    public required int ChronicleYears { get; init; }
    public required string Note { get; init; }
    public required int NowYear { get; init; }
    public required int SimulatedToYear { get; init; }
}

public sealed record WorldParameters
{
    public required int LandPercent { get; init; }
    public required int TempOffset { get; init; }
    public required int WorldSize { get; init; }
}

public sealed record GridInfo
{
    public required int CellBytes { get; init; }
    public required string Compression { get; init; }
    public required GridField[] Fields { get; init; }
    public required string File { get; init; }
    public required int HeaderBytes { get; init; }
    public required string Order { get; init; }
}

public sealed record GridField
{
    public required string Name { get; init; }
    public required int Offset { get; init; }
    public required string Type { get; init; }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower)]
[JsonSerializable(typeof(Manifest))]
internal sealed partial class ManifestJson : JsonSerializerContext
{
    /// <summary>The same settings, but indented and with readable non-English letters.</summary>
    public static ManifestJson Readable { get; } = new(new JsonSerializerOptions
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    });
}
