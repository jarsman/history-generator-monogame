namespace Client;

/// <summary>A place that keeps short texts after the game is closed. Each platform has its own.</summary>
/// <remarks>It may fail at any time, for example on a full disk. Then it throws nothing and tells so.</remarks>
public interface ISaves
{
    /// <returns>Null if there is none, or if it cannot be read.</returns>
    string? Read(string name);

    /// <returns>False if it was not kept.</returns>
    bool Write(string name, string text);
}

/// <summary>Keeps each text in a file of its own.</summary>
public sealed class FolderSaves(string folder) : ISaves
{
    public string? Read(string name)
    {
        try
        {
            return File.Exists(PathOf(name)) ? File.ReadAllText(PathOf(name)) : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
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
