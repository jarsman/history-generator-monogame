using HistoryGen.Package;

namespace HistoryGen.Tests;

/// <summary>What the numbers of the format and the generator promise, before and after 1.0.</summary>
public class VersionTests
{
    [Theory]
    [InlineData("0.15.0", "0.15.2", true)]
    [InlineData("0.15.0", "0.14.0", false)]
    [InlineData("1.0.0", "0.15.0", false)]
    [InlineData("1.3.0", "1.0.0", true)]
    [InlineData("1.3.0", "1.4.0", false)]
    [InlineData("2.0.0", "1.3.0", false)]
    [InlineData("1.0.0", "one", false)]
    public void Older_formats_can_be_read_from_1_0_on(string known, string found, bool canRead) =>
        Assert.Equal(canRead, WorldVersions.CanRead(known, found));

    [Theory]
    [InlineData("0.31.0", "0.31.0", true)]
    [InlineData("0.31.1", "0.31.0", false)]
    [InlineData("1.2.0", "1.0.3", true)]
    [InlineData("1.2.0", "1.2.1", false)]
    [InlineData("2.0.0", "1.2.0", false)]
    [InlineData("1.0.0", "?", false)]
    public void Older_worlds_can_go_on_from_1_0_on(string generator, string maker, bool canContinue) =>
        Assert.Equal(canContinue, WorldVersions.CanContinue(generator, maker));
}
