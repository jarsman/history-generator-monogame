using HistoryGen.Core.Legends;

namespace Client;

/// <summary>The files that come with the game: definitions, texts and the font.</summary>
public sealed class GameFiles(string root)
{
    /// <summary>The definition files by name, as in a world package.</summary>
    public IReadOnlyDictionary<string, string> ReadDefinitions() =>
        Directory.EnumerateFiles(Path.Combine(root, "data", "defs"), "*.json")
            .ToDictionary(f => Path.GetFileNameWithoutExtension(f), File.ReadAllText);

    public Phrasebook ReadPhrases(string language) => Phrasebook.Parse(File.ReadAllText(Path.Combine(root, "locale", language + ".po")));

    public byte[] ReadFont() => File.ReadAllBytes(Path.Combine(root, "assets", "fonts", "NotoSansSC-Regular.ttf"));
}
