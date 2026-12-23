using System.Reflection;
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

await BrowserGame.RunAsync(new GameClient(new GameFiles(Root), new BrowserSaves()));
