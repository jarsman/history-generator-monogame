namespace Client;

/// <summary>A place that keeps short texts after the game is closed. Each platform has its own.</summary>
/// <remarks>It may fail at any time, for example on a full disk. Then it throws nothing and tells so.</remarks>
public interface ISaves
{
    /// <param name="text">Null if there is none, or if it cannot be read.</param>
    /// <returns>False if it cannot be read. Then there may be one, so do not write another in its place.</returns>
    bool TryRead(string name, out string? text);

    /// <returns>False if it was not kept.</returns>
    bool Write(string name, string text);
}

public static class SavesExtensions
{
    /// <returns>Null if there is none, or if it cannot be read.</returns>
    public static string? Read(this ISaves saves, string name) => saves.TryRead(name, out string? text) ? text : null;
}

/// <summary>Keeps each text in a file of its own.</summary>
public sealed class FolderSaves(string folder) : ISaves
{
    public bool TryRead(string name, out string? text)
    {
        text = null;
        try
        {
            text = File.ReadAllText(PathOf(name));
            return true;
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
        {
            return true; // there is none
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    public bool Write(string name, string text)
    {
        try
        {
            Directory.CreateDirectory(folder);
            // If the computer stops halfway, the old file is still whole.
            string draft = PathOf(name) + ".new";
            File.WriteAllText(draft, text);
            File.Move(draft, PathOf(name), overwrite: true);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private string PathOf(string name) => Path.Combine(folder, name + ".json");
}
