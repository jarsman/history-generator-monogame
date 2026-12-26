using HistoryGen.Core.Chronicles;
using HistoryGen.Core.Definitions;
using HistoryGen.Core.History;
using HistoryGen.Core.World;

namespace HistoryGen.Tests;

public class ChronicleTests
{
    private static readonly WorldDefinitions World = WorldDefinitions.Parse(Reference.ReadDefinitions());
    private static readonly HistoryDefinitions History = HistoryDefinitions.Parse(Reference.ReadDefinitions());

    /// <summary>Many seeds, sizes, land shares and climates, and histories of 0 to 1,000 years.</summary>
    [Fact]
    public void Chronicles_are_the_same_as_before() => Reference.AssertUnchanged(Reference.ChroniclesFile, 164, (name, known) =>
    {
        HistoryState state = Write(name);
        return Reference.HashesOf(state, HistoryRows.Build(state), known.ContainsKey("tables"));
    });

    [Fact]
    public void Causes_come_before_their_effects()
    {
        foreach (HistoryEvent e in Write("12345_129_40_0_50").Events)
        {
            Assert.All(e.Causes, c => Assert.True((c.Year, c.Month).CompareTo((e.Year, e.Month)) <= 0, $"{c.Type} causes {e.Type}"));
        }
    }

    /// <summary>A game can tell why a war broke out. Only realms that never had anything to do with each other have no reason.</summary>
    [Fact]
    public void Wars_have_a_cause()
    {
        HistoryEvent[] wars = [.. Enumerable.Range(1, 30).AsParallel().AsOrdered().SelectMany(seed =>
            Write($"{seed}_129_40_0_50").Events.Where(e => e is { Era: Era.Chronicle, Type: "event.war_declared" }))];
        Assert.True(wars.Length > 100);
        int unexplained = wars.Count(w => w.Causes.Count == 0);
        Assert.True(unexplained * 20 < wars.Length, $"{unexplained} of {wars.Length} wars have no cause");
    }

    /// <summary>Conquered towns rise when their realm is gone, and found it again or a new one.</summary>
    [Fact]
    public void Conquered_towns_found_realms()
    {
        HistoryState[] worlds = [.. Enumerable.Range(1, 16).AsParallel().AsOrdered().Select(seed => Write($"{seed}_129_40_0_300"))];
        (HistoryState World, Realm Realm)[] founded =
            [.. worlds.SelectMany(w => w.AllRealms.Where(r => r.FoundedEvent!.Type == "event.civ_seceded" && !BrokeAway(r)).Select(r => (w, r)))];
        Assert.Contains(founded, f => f.Realm.Name == ((Realm)f.Realm.Parent!).Name);
        Assert.Contains(founded, f => f.Realm.Name != ((Realm)f.Realm.Parent!).Name);
        Assert.All(founded, f =>
        {
            Assert.True(((Realm)f.Realm.Parent!).Fell < f.Realm.Founded);
            Assert.Equal("event.uprising", Assert.Single(f.Realm.FoundedEvent!.Causes).Type);
            Assert.All(f.World.LivingRealms.Where(o => o != f.Realm && !f.Realm.IsFallen), o =>
                Assert.Single(f.World.Relations, r => (r.A == o && r.B == f.Realm) || (r.A == f.Realm && r.B == o)));
        });
    }

    /// <summary>In a long chronicle the great realms lose far provinces, but never in the first century.</summary>
    [Fact]
    public void Provinces_break_away_in_later_centuries()
    {
        HistoryState[] worlds = [.. Enumerable.Range(1, 8).AsParallel().AsOrdered().Select(seed => Write($"{seed}_129_40_0_600"))];
        Realm[] founded = [.. worlds.SelectMany(w => w.AllRealms.Where(BrokeAway))];
        Assert.True(founded.Length >= 8, $"{founded.Length} provinces broke away");
        Assert.All(founded, r =>
        {
            Assert.True(r.Founded > 100);
            Assert.Equal((r.Race, r.House.Realm), (((Realm)r.Parent!).Race, r));
            Assert.False(r.Capital.IsRuined && !r.IsFallen);
        });
    }

    private static bool BrokeAway(Realm realm) => realm.FoundedEvent!.Details.Any(d => d is { Key: "variant", Value.Text: "province" });

    /// <summary>Pioneers found realms in the wild and in ruins, each with a town, a ruler and the realm they came from.</summary>
    [Fact]
    public void Pioneers_found_realms()
    {
        Realm[] founded = [.. Enumerable.Range(1, 24).AsParallel().AsOrdered().SelectMany(seed =>
            Write($"{seed}_129_40_0_300").AllRealms.Where(r => r.FoundedEvent!.Type == "event.civ_settled"))];
        string[] places = [.. founded.Select(r => r.FoundedEvent!.Details.First(d => d.Key == "variant").Value.Text!).Distinct().Order()];
        Assert.Equal(["ruin", "wild"], places);
        Assert.All(founded, r => Assert.Equal((r.Race, r.House.Realm), (((Realm)r.Parent!).Race, r)));
    }

    /// <summary>A game plays the months one by one, for longer than a generated world has.</summary>
    [Fact]
    public void A_game_can_play_on_after_fifty_years()
    {
        HistoryState state = WriteBackstory("5_129_40_0");
        var chronicle = new Chronicle(state);
        for (int month = 0; month < 60 * 12; month++)
        {
            chronicle.Advance();
        }
        Assert.Equal((60, 12), (chronicle.Year, chronicle.Month));
        Assert.Contains(state.Events, e => e.Year > Chronicle.DefaultYears);
    }

    /// <summary>In these two worlds the Godot version stops a plague halfway with an error, because a realm has no town.</summary>
    [Theory]
    [InlineData("107_129_40_0_200")]
    [InlineData("119_129_40_0_200")]
    public void A_living_realm_always_has_a_town(string name)
    {
        HistoryState state = Write(name);
        Assert.All(state.LivingRealms, r => Assert.Same(r, r.Capital.Owner));
    }

    [Fact]
    public void A_technology_that_requires_an_unknown_one_is_refused()
    {
        var files = new Dictionary<string, string>(Reference.ReadDefinitions());
        string known = History.Chronicle.Tech.Techs.First(t => t.Requires.Length > 0).Requires[0];
        files["tech"] = files["tech"].Replace($"\"requires\": [\"{known}\"", "\"requires\": [\"tech.nothing\"");
        Assert.Contains("tech.nothing", Assert.Throws<DefinitionException>(() => HistoryDefinitions.Parse(files)).Message);
    }

    private static HistoryState WriteBackstory(string name) =>
        Backstory.Write(WorldGenerator.Generate(Reference.SettingsOf(name), World), History);

    /// <summary>The last part of the name is the number of years.</summary>
    private static HistoryState Write(string name)
    {
        HistoryState state = WriteBackstory(name);
        Chronicle.Run(state, int.Parse(name.Split('_')[4]));
        return state;
    }
}
