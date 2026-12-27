using System.Diagnostics.CodeAnalysis;

namespace HistoryGen.Package;

/// <summary>
/// What a version number promises. Before 1.0 nothing: any new version may change the format or the histories.
/// From 1.0 on both stay the same until the next major version, and a minor version may only add to them.
/// </summary>
/// <remarks>
/// A version may carry a semver pre-release or build suffix ("1.0.0-rc.1"), which System.Version cannot parse;
/// <see cref="TryParse"/> drops the suffix first. Whether a release candidate's history really goes on is decided
/// by the event-prefix check in WorldBuilder.Continue, not by these numbers.
/// </remarks>
public static class WorldVersions
{
    /// <summary>Whether a program that knows one format can read a world in another.</summary>
    public static bool CanRead(string known, string found) =>
        TryParse(found, out Version? world) && Parse(known) is var mine && world.Major == mine.Major
            && (mine.Major == 0 ? world.Minor == mine.Minor : world.Minor <= mine.Minor);

    /// <summary>Whether a world in some format has what came with another.</summary>
    /// <param name="since">Null for what was there in 1.0.</param>
    public static bool Has(string format, string? since) => since is null || Parse(format) >= Parse(since);

    /// <summary>Whether a generator can go on with a world that another made. It cannot know what a newer one added.</summary>
    public static bool CanContinue(string generator, string maker) =>
        TryParse(maker, out Version? made) && Parse(generator) is var mine
            && HistoryOf(maker) == HistoryOf(generator) && made <= mine;

    /// <summary>The same for all generators that give the same histories: "0.32.0" before 1.0, and "1" for every 1.x.</summary>
    public static string HistoryOf(string generator) => Parse(generator) is { Major: > 0 and var major } ? $"{major}" : generator;

    private static Version Parse(string version) =>
        TryParse(version, out Version? parsed) ? parsed : throw new FormatException($"'{version}' is no version number.");

    private static bool TryParse(string version, [NotNullWhen(true)] out Version? parsed)
    {
        int cut = version.IndexOfAny(['-', '+']);
        return Version.TryParse(cut < 0 ? version : version[..cut], out parsed);
    }
}
