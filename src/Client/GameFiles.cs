using Client.Ui;
using HistoryGen.Core.Legends;

namespace Client;

/// <summary>The files that come with the game: definitions, texts, fonts and looks.</summary>
public sealed class GameFiles(string root)
{
    /// <summary>The font that has the letters of every language of the game.</summary>
    public const string EveryLanguage = "NotoSansSC-Regular.ttf";

    /// <summary>The definition files by name, as in a world package.</summary>
    public IReadOnlyDictionary<string, string> ReadDefinitions() =>
        Directory.EnumerateFiles(Path.Combine(root, "data", "defs"), "*.json")
            .ToDictionary(f => Path.GetFileNameWithoutExtension(f), File.ReadAllText);

    public Phrasebook ReadPhrases(string language) => Phrasebook.Parse(File.ReadAllText(Path.Combine(root, "locale", language + ".po")));

    /// <param name="name">A file of assets/fonts.</param>
    public byte[] ReadFont(string name) => File.ReadAllBytes(Path.Combine(root, "assets", "fonts", name));

    /// <param name="name">A file of assets/themes, without its ending.</param>
    public Look ReadLook(string name) => Look.Parse(File.ReadAllText(Path.Combine(root, "assets", "themes", name + ".json")));
}
