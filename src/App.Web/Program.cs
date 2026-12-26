using System.Reflection;
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using Client;
using MonoGame.Runtime.Browser.WebGL2;

[assembly: SupportedOSPlatform("browser")]

const string Root = "/game";
Assembly program = Assembly.GetExecutingAssembly();
foreach (string name in program.GetManifestResourceNames().Where(n => n.Contains('/')))
{
    string path = Path.Combine(Root, name);
    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    using Stream from = program.GetManifestResourceStream(name)!;
    using FileStream to = File.Create(path);
    from.CopyTo(to);
}

await BrowserGame.RunAsync(new GameClient(new GameFiles(Root), new BrowserSaves(), opensViewer: Page.Opens == "viewer", Page.GetPixelDensity, Page.GetLanguage(), Page.CopyAsync));

/// <summary>What index.html asks for.</summary>
internal static partial class Page
{
    /// <summary>The screen to begin with. tools/make_web_page.py --viewer writes it.</summary>
    public static string? Opens => GetAttribute("data-opens");

    /// <summary>How many pixels of the screen stand for one of the page. index.html tells it.</summary>
    [JSImport("globalThis.getPixelDensity")]
    public static partial float GetPixelDensity();

    /// <summary>The language of the loading screen: the one picked last, or else the browser's.</summary>
    [JSImport("globalThis.getPageLanguage")]
    public static partial string GetLanguage();

    /// <summary>Copies a text, or shows it to the reader to copy by hand. Says whether it was copied.</summary>
    [JSImport("globalThis.copyText")]
    [return: JSMarshalAs<JSType.Promise<JSType.Boolean>>]
    public static partial Task<bool> CopyAsync(string text);

    [JSImport("globalThis.document.documentElement.getAttribute")]
    private static partial string? GetAttribute(string name);
}
