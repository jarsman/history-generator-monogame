namespace App.Desktop;

/// <summary>Texts that the player takes out of the game, in the folder for documents.</summary>
internal static class TextFiles
{
    /// <summary>Writes a new file. One that is there already stays, and the new one gets a number.</summary>
    /// <returns>Where it is, or null if it could not be written.</returns>
    public static string? Write(string name, string text)
    {
        try
        {
            string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            string folder = Path.Combine(documents == "" ? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) : documents, "History Generator");
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, name + ".txt");
            for (int i = 2; File.Exists(path); i++)
            {
                path = Path.Combine(folder, $"{name} {i}.txt");
            }
            File.WriteAllText(path, text);
            return path;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
