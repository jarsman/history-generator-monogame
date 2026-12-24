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

await BrowserGame.RunAsync(new GameClient(new GameFiles(Root), new BrowserSaves(), opensViewer: Page.Opens == "viewer"));

/// <summary>What index.html asks for.</summary>
internal static partial class Page
{
    /// <summary>The screen to begin with. tools/make_web_page.py --viewer writes it.</summary>
    public static string? Opens => GetAttribute("data-opens");

    [JSImport("globalThis.document.documentElement.getAttribute")]
    private static partial string? GetAttribute(string name);
}
