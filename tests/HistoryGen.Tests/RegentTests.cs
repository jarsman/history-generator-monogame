using HistoryGen.Core.Chronicles;
using HistoryGen.Core.Definitions;
using HistoryGen.Core.History;
using HistoryGen.Core.World;

namespace HistoryGen.Tests;

/// <summary>Who rules for a child, and how it ends.</summary>
public class RegentTests
{
    private static readonly WorldDefinitions World = WorldDefinitions.Parse(Reference.ReadDefinitions());
    private static readonly HistoryDefinitions History = HistoryDefinitions.Parse(Reference.ReadDefinitions());

    private static readonly HistoryState[] Worlds = MythTests.WriteAll(World, History);

    [Fact]
    public void Regencies_end_in_every_way()
    {
        HashSet<string> types = [.. Worlds.SelectMany(w => w.Events).Select(e => e.Type)];
        Assert.All(["event.regent_named", "event.regency_ended", "event.regency_kept", "event.regent_ousted"], type => Assert.Contains(type, types));
    }

    /// <summary>A child never rules alone, and a realm has one regent at most.</summary>
    [Fact]
    public void Every_child_on_a_throne_has_a_regent() => Assert.All(Worlds, world =>
    {
        foreach (Realm realm in world.LivingRealms.Where(r => r.Ruler.IsAlive))
        {
            PositionHeld[] regents = [.. world.Positions.Where(p => p.Realm == realm && p.Key == "position.regent" && p.EndYear is null)];
            Assert.True(regents.Length <= 1);
            bool isChild = Chronicle.DefaultYears - realm.Ruler.BirthYear < realm.Race.MaturityAge && realm.Ruler.RaceKey == realm.RaceKey;
            Assert.True(!isChild || regents.Length == 1);
            Assert.All(regents, r => Assert.True(r.Figure.IsAlive && r.Figure != realm.Ruler));
        }
    });

    [Fact]
    public void Only_the_grown_get_or_take_the_seal() => Assert.All(Worlds.SelectMany(w => w.Events), e =>
    {
        if (e.Type is "event.regent_named" or "event.regency_ended" or "event.regency_kept" or "event.regent_ousted")
        {
            var ruler = (Figure)e.Participants.First(p => p.Role == "ruler").Subject;
            int maturity = History.FindRace(ruler.RaceKey)!.MaturityAge;
            Assert.Equal(e.Type != "event.regent_named", e.Year - ruler.BirthYear >= maturity);
        }
    });
}
