using HistoryGen.Core.Chronicles;
using HistoryGen.Core.Definitions;
using HistoryGen.Core.History;
using HistoryGen.Core.World;

namespace HistoryGen.Tests;

/// <summary>How people find their food decides who they are, and hunger makes their rulers choose.</summary>
public class LivelihoodTests
{
    private static readonly WorldDefinitions World = WorldDefinitions.Parse(Reference.ReadDefinitions());
    private static readonly HistoryDefinitions History = HistoryDefinitions.Parse(Reference.ReadDefinitions());

    private static readonly HistoryState[] Worlds = WriteAll(World, History);

    [Fact]
    public void Every_living_place_and_realm_has_a_way_of_life()
    {
        Assert.All(Worlds.SelectMany(w => w.Sites).Where(s => !s.IsLair), s => Assert.Equal(s.IsRuined, s.Livelihood is null));
        Realm[] realms = [.. Worlds.SelectMany(w => w.LivingRealms)];
        Assert.All(realms, r => Assert.True(r is { Livelihood: not null, Customs: not null }));
        // The whole variety is there, and it is not the race alone that decides.
        Assert.Equal(6, realms.Select(r => r.Livelihood!.Key).Distinct().Count());
        Assert.True(realms.Where(r => r.RaceKey == "race.human").Select(r => r.Livelihood!.Key).Distinct().Count() >= 3);
    }

    [Fact]
    public void Everyone_with_a_home_grew_up_with_a_way_of_life()
    {
        // Those who lived when the chronicle began, and those who were born in it.
        Assert.All(Worlds.SelectMany(w => w.LivingRealms).Select(r => r.Ruler), r => Assert.NotNull(r.Upbringing));
    }

    [Fact]
    public void Fishers_live_by_the_water()
    {
        foreach (HistoryState world in Worlds)
        {
            WorldMap map = world.Map;
            foreach (Site site in world.Sites.Where(s => s.Livelihood?.Key == "livelihood.fishing"))
            {
                int reach = History.Chronicle.Economy.Reach;
                bool hasWater = Enumerable.Range(0, map.CellCount).Any(c => site.SquaredDistanceTo(c % map.Size, c / map.Size) <= reach * reach
                    && (map.Water[c] != Water.Land || map.RiverFlow[c] > 0 || map.Definitions.Biomes[map.Biome[c]].Key == "biome.swamp"));
                Assert.True(hasWater, $"{site.Id} in world {map.Settings.Seed}");
            }
        }
    }

    [Fact]
    public void A_people_keeps_the_customs_of_the_one_it_came_from()
    {
        Realm[] daughters = [.. Worlds.SelectMany(w => w.LivingRealms).Where(r => r.Parent is Realm { Customs: not null })];
        Assert.NotEmpty(daughters);
        Assert.All(daughters, r => Assert.Equal(((Realm)r.Parent!).Customs, r.Customs));
    }

    [Fact]
    public void Rulers_answer_hunger_in_every_way()
    {
        string[] answers = ["event.granary_opened", "event.granary_shut", "event.grain_given", "event.grain_refused", "event.food_raid"];
        HistoryEvent[] told = [.. Worlds.SelectMany(w => w.Events).Where(e => answers.Contains(e.Type))];
        Assert.Equal(answers.Order(), told.Select(e => e.Type).Distinct().Order());
        Assert.All(told, e => Assert.Contains(e.Causes, c => c.Type == "event.famine"));
        // Each famine has one answer at most: that of the ruler, or that of a god.
        Assert.All(Worlds.SelectMany(w => w.Events).Where(e => e.Type is "event.granary_shut" or "event.grain_refused" or "event.food_raid"),
            e => Assert.Single(told, t => t.Causes.Intersect(e.Causes).Any()));
    }

    [Fact]
    public void Hunger_brings_wars_and_rebels()
    {
        HistoryEvent[] all = [.. Worlds.SelectMany(w => w.Events)];
        Assert.Contains(all, e => e.Type == "event.war_declared" && e.Causes.Any(c => c.Type is "event.food_raid" or "event.grain_refused" or "event.livelihood_quarrel"));
        Assert.Contains(all, e => e.Type == "event.plot_formed" && e.Causes.Any(c => c.Type == "event.hunger_oath"));
    }

    [Fact]
    public void A_broken_law_is_the_law_of_that_realm_and_gets_a_judgement()
    {
        HistoryEvent[] all = [.. Worlds.SelectMany(w => w.Events)];
        HistoryEvent[] crimes = [.. all.Where(e => e.Type is "event.law_broken" or "event.guest_slain")];
        Assert.Contains(crimes, e => e.Type == "event.guest_slain");
        ILookup<HistoryEvent, HistoryEvent> after = all.SelectMany(e => e.Causes.Select(c => (Cause: c, Event: e))).ToLookup(p => p.Cause, p => p.Event);
        foreach (HistoryEvent crime in crimes)
        {
            var realm = (Realm)crime.Participants.Single(p => p.Role == "civ").Subject;
            Assert.Equal(realm.Customs!.Law.Key, crime.Details.Single(d => d.Key == "custom_key").Value.Text);
            Subject culprit = crime.Participants.Single(p => p.Role is "figure" or "slayer" && p.Subject != (crime.Type == "event.guest_slain" ? crime.Participants.Single(q => q.Role == "figure").Subject : null)).Subject;
            Assert.True(after[crime].Count(e => e.Type is "event.law_pardoned" or "event.law_enforced"
                || (e.Type is "event.executed" or "event.exiled" && e.Participants.Any(p => p.Subject == culprit))) <= 1);
        }
        // Each has a reason, and a reason that lies in the past names what happened.
        string[] reasons = [.. crimes.Select(e => e.Details.Single(d => d.Key == "why_key").Value.Text!)];
        Assert.True(reasons.Distinct().Count() >= 7);
        Assert.All(crimes.Where(e => e.Details.Any(d => d.Value.Text == "why.hunger")), e => Assert.Contains(e.Causes, c => c.Type == "event.famine"));
        Assert.All(crimes.Where(e => e.Details.Any(d => d.Value.Text == "why.starved_child")), e => Assert.Contains(e.Causes, c => c.Type == "event.starved"));
        Assert.Contains(all, e => e.Type == "event.war_declared" && e.Causes.Any(c => c.Type == "event.guest_slain"));
        Assert.Contains(all, e => e.Type == "event.plot_formed" && e.Causes.Any(c => c.Type is "event.law_pardoned" or "event.law_broken"));
    }

    [Fact]
    public void Peoples_who_bury_their_dead_in_other_ways_clash()
    {
        HistoryEvent[] all = [.. Worlds.SelectMany(w => w.Events)];
        Assert.Contains(all, e => e.Type == "event.burial_quarrel");
        HistoryEvent[] bans = [.. all.Where(e => e.Type == "event.rite_banned")];
        Assert.NotEmpty(bans);
        Assert.All(bans, e => Assert.NotEqual(
            ((Realm)e.Participants.Single(p => p.Role == "civ").Subject).Customs!.Burial,
            ((Realm)e.Participants.Single(p => p.Role == "old_civ").Subject).Customs!.Burial));
        Assert.All(all.Where(e => e.Type == "event.rite_defied"), e => Assert.Contains(e.Causes, bans.Contains));
    }

    [Fact]
    public void Every_kind_of_feast_and_law_has_its_own_event()
    {
        string[] told = [.. Worlds.SelectMany(w => w.Events).Where(e => e.Type == "event.feast")
            .Select(e => e.Details.Single(d => d.Key == "variant").Value.Text!).Distinct()];
        Assert.True(told.Length >= 10);
        foreach (string file in Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "locale"), "*.po"))
        {
            string text = File.ReadAllText(file);
            foreach (Livelihood livelihood in History.Chronicle.Livelihoods.Livelihoods)
            {
                Assert.All(livelihood.Feasts, f => Assert.Contains($"msgid \"{f.Key.Replace("custom.feast_", "event.feast.")}\"", text));
                Assert.All(livelihood.Laws, l => Assert.Contains(
                    l.IsAboutGuests ? "msgid \"event.guest_slain\"" : $"msgid \"{l.Key.Replace("custom.law_", "event.law_broken.")}\"", text));
            }
        }
    }

    /// <summary>The threads get the definitions as arguments: a static field would make them wait for this class for ever.</summary>
    private static HistoryState[] WriteAll(WorldDefinitions world, HistoryDefinitions history) =>
    [
        .. Enumerable.Range(1, 32).AsParallel().AsOrdered().Select(seed =>
        {
            HistoryState state = Backstory.Write(WorldGenerator.Generate(new WorldSettings(seed), world), history);
            Chronicle.Run(state, 100);
            return state;
        }),
    ];
}
