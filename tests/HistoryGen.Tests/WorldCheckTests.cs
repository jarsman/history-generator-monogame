using Game.Fate;
using HistoryGen.Core.Definitions;
using HistoryGen.Core.History;
using HistoryGen.Core.Schema;
using HistoryGen.Core.World;
using HistoryGen.Package;

namespace HistoryGen.Tests;

/// <summary>No history contradicts itself, whatever its seed, size and length, and whoever pushes it.</summary>
public class WorldCheckTests
{
    private static readonly IReadOnlyDictionary<string, string> Files = Reference.ReadDefinitions();

    [Theory]
    [InlineData(1, 40, 129, 50)]
    [InlineData(1001, 20, 65, 50)]
    [InlineData(2001, 3, 257, 50)]
    [InlineData(3001, 12, 129, 200)]
    [InlineData(4001, 4, 129, 500)]
    [InlineData(6001, 4, 129, 1000)]
    [InlineData(5001, 10, 129, 0)]
    public void Worlds_have_no_contradictions(int firstSeed, int worlds, int size, int years)
    {
        string[] broken = [.. Enumerable.Range(firstSeed, worlds).AsParallel().AsOrdered().SelectMany(seed =>
            WorldCheck.Find(WorldBuilder.Build(new WorldSettings(seed, size), Files, years).Tables).Select(c => $"Seed {seed}: {c}"))];
        Assert.Empty(broken);
    }

    [Fact]
    public void A_player_cannot_push_a_world_into_contradictions()
    {
        WorldDefinitions land = WorldDefinitions.Parse(Files);
        HistoryDefinitions history = HistoryDefinitions.Parse(Files);
        string[] broken = [.. Enumerable.Range(1, 12).AsParallel().AsOrdered().SelectMany(seed =>
        {
            var game = new FateGame(Backstory.Write(WorldGenerator.Generate(new WorldSettings(seed), land), history), Destiny.OneCrown);
            SimulatedPlayer.Play(game, PlayStyle.Random);
            game.World.Finish();
            return WorldCheck.Find(HistoryRows.Build(game.World.State)).Select(c => $"Seed {seed}: {c}");
        })];
        Assert.Empty(broken);
    }

    /// <summary>The check is only worth something if it sees what is wrong.</summary>
    [Fact]
    public void A_contradiction_is_found()
    {
        Dictionary<string, IReadOnlyList<DbValue[]>> tables = new(WorldPackageFolder.Read(Reference.World).Tables);
        Assert.Empty(WorldCheck.Find(tables));

        // The first ruler of a living realm dies before the story begins, and nobody notices.
        DbValue ruler = tables["position_held"].First(p => p[4].IsNull && p[2].Text == "position.monarch")[0];
        tables["figure"] = [.. tables["figure"].Select(f => f[0].Number == ruler.Number ? With(f, 4, 1) : f)];
        // A site belongs to a realm that does not exist.
        tables["site"] = [With(tables["site"][0], 1, 9999), .. tables["site"].Skip(1)];

        // Someone else is marshal at the same time.
        DbValue[] marshal = tables["position_held"].First(p => p[2].Text == "position.marshal" && (p[4].IsNull || p[4].Number > p[3].Number));
        DbValue other = tables["figure"].First(f => f[0].Number != marshal[0].Number)[0];
        tables["position_held"] = [.. tables["position_held"], With(marshal, 0, other)];

        string[] rules = [.. WorldCheck.Find(tables).Select(c => c.Rule)];
        Assert.Contains("The dead hold an office", rules);
        Assert.Contains("The death of a figure does not match its event", rules);
        Assert.Contains("A living realm has no seat of its own", rules);
        Assert.Contains("An office has two holders at once", rules);
        Assert.Contains("site.owner_entity_id points at nothing", rules);
    }

    private static DbValue[] With(DbValue[] row, int column, DbValue value)
    {
        DbValue[] changed = [.. row];
        changed[column] = value;
        return changed;
    }
}
