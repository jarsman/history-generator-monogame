using System.Runtime.InteropServices.JavaScript;
using Client;

/// <summary>Keeps texts in the storage of the browser. Some pages and private windows have none.</summary>
internal sealed partial class BrowserSaves : ISaves
{
    private const string Prefix = "history-generator.";

    public bool TryRead(string name, out string? text)
    {
        text = null;
        try
        {
            text = GetItem(Prefix + name);
            return true;
        }
        catch (JSException)
        {
            return false;
        }
    }

    public bool Write(string name, string text)
    {
        try
        {
            SetItem(Prefix + name, text);
            return true;
        }
        catch (JSException)
        {
            return false;
        }
    }

    [JSImport("globalThis.localStorage.getItem")]
    private static partial string? GetItem(string key);

    [JSImport("globalThis.localStorage.setItem")]
    private static partial void SetItem(string key, string value);
}
