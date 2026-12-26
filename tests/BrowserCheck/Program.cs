// Makes some worlds of tests/reference/chronicles.json with the WebAssembly runtime that browsers use, and compares them:
//     dotnet publish tests/BrowserCheck -c Release -o out
//     node out/wwwroot/main.mjs
// It returns 1 if a world differs.
using System.Reflection;
using System.Text.Json;
using HistoryGen.Core.World;
using HistoryGen.Package;

string[] names =
[
    "12345_129_40_0_50", "9223372036854775807_129_40_0_50", "7_129_40_0_500", "21_129_30_-8_500", "12345_129_40_0_1000", "77_129_60_8_1000",
];
Assembly program = Assembly.GetExecutingAssembly();
Dictionary<string, string> definitions = program.GetManifestResourceNames().Where(n => n.StartsWith("defs/", StringComparison.Ordinal))
    .ToDictionary(n => n["defs/".Length..], Read);
JsonElement worlds = JsonDocument.Parse(Read("chronicles")).RootElement.GetProperty("worlds");
int different = 0;
foreach (string name in names)
{
    long[] parts = [.. name.Split('_').Select(long.Parse)];
    WorldPackage world = WorldBuilder.Build(new WorldSettings(parts[0], (int)parts[1], (int)parts[2], (int)parts[3]), definitions, (int)parts[4]);
    bool isSame = world.Manifest.ContentHash == ContentHash.Prefix + worlds.GetProperty(name).GetProperty("content_hash").GetString();
    Console.WriteLine($"{name} {(isSame ? "is the same" : "DIFFERS")}");
    different += isSame ? 0 : 1;
}
return different == 0 ? 0 : 1;

string Read(string resource)
{
    using var reader = new StreamReader(program.GetManifestResourceStream(resource)!);
    return reader.ReadToEnd();
}
