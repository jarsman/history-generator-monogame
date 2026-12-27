using HistoryGen.Core.Schema;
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

    /// <summary>The reference world was made by the first release candidate. If this fails, the promise of 1.0 is broken.</summary>
    [Fact]
    public void The_world_of_1_0_opens_and_goes_on_in_every_1_x()
    {
        WorldPackage world = WorldPackageFolder.Read(Reference.World);
        Assert.Equal(("1.0.0", "1.0.0"), (world.Manifest.FormatVersion, world.Manifest.GeneratorVersion));

        WorldPackage later = WorldBuilder.Continue(world, 10);
        Assert.Equal(60, later.Manifest.Calendar.NowYear);
        Assert.Equal("sha256:7f7f769dd321fcbf0c9cddacbdd76ccd22c9a952794ae50c3056a105b2eb5e26", later.Manifest.ContentHash);
    }

    [Fact]
    public void What_a_later_version_adds_is_empty_in_an_older_world_and_leaves_its_hash_alone()
    {
        WorldPackage world = WorldPackageFolder.Read(Reference.World);
        Table dynasty = WorldSchema.Tables.Single(t => t.Name == "dynasty");
        Table longer = dynasty with { Columns = [.. dynasty.Columns, new Column("motto_key", ColumnType.Text, "1.1")] };
        Table added = WorldSchema.Define("omen", "omen_id", "omen_id sign_key:text", since: "1.1");
        Table[] later = [.. WorldSchema.Tables.Select(t => t == dynasty ? longer : t), added];

        string file = Path.Combine(Reference.World, "world.histdb");
        IReadOnlyDictionary<string, IReadOnlyList<DbValue[]>> tables = WorldDatabase.Read(file, "1.0.0", later);
        Assert.Empty(tables["omen"]);
        Assert.NotEmpty(tables["dynasty"]);
        Assert.All(tables["dynasty"], row => Assert.True(row.Length == longer.Columns.Count && row[^1].IsNull));
        Assert.Equal(world.Manifest.ContentHash, ContentHash.Compute(world.Cells, tables, later));

        // A world made by 1.1 itself has rows and values there.
        var filled = new Dictionary<string, IReadOnlyList<DbValue[]>>(tables)
        {
            ["omen"] = [[1, "omen.comet"]],
            ["dynasty"] = [.. tables["dynasty"].Select(row => (DbValue[])[.. row[..^1], "motto.iron"])],
        };
        Assert.Equal(world.Manifest.ContentHash, ContentHash.Compute(world.Cells, filled, later));

        // Such a world must have them.
        Assert.Throws<WorldPackageException>(() => WorldDatabase.Read(file, "1.1.0", later));
    }

    [Fact]
    public void New_columns_stand_after_the_original_ones() =>
        Assert.All(WorldSchema.Tables, t => Assert.All(t.Columns.Take(t.OriginalColumns), c => Assert.Null(c.Since)));

    [Theory]
    [InlineData("1.0.0", "1.0.0-rc.1", true)]
    [InlineData("1.2.0", "1.0.0-rc.1", true)]
    [InlineData("1.0.0", "1.0.1-rc.1", false)]
    [InlineData("1.0.0", "?", false)]
    public void Pre_release_versions_are_read_as_their_release(string generator, string maker, bool canContinue) =>
        Assert.Equal(canContinue, WorldVersions.CanContinue(generator, maker));

    [Fact]
    public void A_pre_release_suffix_does_not_change_the_history_family()
    {
        Assert.Equal("1", WorldVersions.HistoryOf("1.0.0-rc.1"));
        Assert.Equal(WorldVersions.HistoryOf("1.0.0"), WorldVersions.HistoryOf("1.0.0-rc.1"));
        Assert.True(WorldVersions.CanRead("1.0.0", "1.0.0-rc.1"));
        Assert.True(WorldVersions.Has("1.1.0", "1.0.0-rc.1"));
    }
}
