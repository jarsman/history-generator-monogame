using System.Reflection;
using System.Runtime.InteropServices;

namespace App.Desktop;

/// <summary>The clipboard of the computer, through the library that MonoGame opens the window with.</summary>
internal static partial class Clipboard
{
    private const string Library = "SDL2";

    static Clipboard() => NativeLibrary.SetDllImportResolver(Assembly.GetExecutingAssembly(), (name, assembly, path) => name != Library ? 0
        : NativeLibrary.Load(OperatingSystem.IsWindows() ? "SDL2.dll" : OperatingSystem.IsMacOS() ? "libSDL2-2.0.0.dylib" : "libSDL2-2.0.so.0", assembly, path));

    /// <summary>Says whether the text was copied.</summary>
    public static Task<bool> CopyAsync(string text)
    {
        try
        {
            return Task.FromResult(SetText(text) == 0);
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException)
        {
            return Task.FromResult(false);
        }
    }

    [LibraryImport(Library, EntryPoint = "SDL_SetClipboardText", StringMarshalling = StringMarshalling.Utf8)]
    private static partial int SetText(string text);
}
