namespace HistoryGen.Core.Legends;

/// <summary>Finds the old oaths that mattered for generations.</summary>
internal sealed class OathFinder(Facts facts)
{
    /// <summary>A shorter one fits into a tale or a saga.</summary>
    private const int LeastYears = 100;

    /// <summary>How often it was kept, broken, or followed by a war.</summary>
    private const int LeastTurns = 3;

    /// <summary>What an oath grew from, if it was sworn a second time.</summary>
    private static readonly HashSet<string> Roots = ["event.old_oath", "event.oath_betrayed", "event.cursed"];

    /// <summary>Those with the most turns first. Short histories have none.</summary>
    public List<OathStory> Find() =>
    [
        .. facts["event"].Where(e => e.Text("type") is "event.old_oath" or "event.oath_renewed").Select(Write).OfType<OathStory>()
            .OrderByDescending(TurnsOf).ThenBy(s => s.Oath.Number("event_id")),
    ];

    private OathStory? Write(Fact oath)
    {
        Fact[] later = [.. facts.EffectsOf(oath)];
        Fact[] kept = [.. later.Where(IsKeeping)];
        Fact? broken = Array.Find(later, e => e.Text("type") == "event.oath_broken");
        if ((broken ?? kept.LastOrDefault()) is not { } last)
        {
            return null;
        }
        (int, int) realms = (EntityIn(last, "civ"), EntityIn(last, "to"));
        // The war that broke it comes before the breaking.
        Fact[] wars = broken is null ? [] : [.. WarsBetween(realms).Where(w => w.Number("event_id") > broken.Number("event_id") || facts.CausesOf(broken).Contains(w))];
        var story = new OathStory(oath, [.. RootsOf(oath).Distinct().OrderBy(e => e.Number("event_id")), oath], kept, broken, realms, wars);
        return TurnsOf(story) >= LeastTurns && story.Years.To - story.Years.From >= LeastYears ? story : null;
    }

    public IEnumerable<Fact> WarsBetween((int A, int B) realms) => facts["event"].Where(e => e.Text("type") == "event.war_declared"
        && (EntityIn(e, "attacker"), EntityIn(e, "defender")) is var (by, to) && ((by, to) == realms || (to, by) == realms));

    /// <summary>The realm in a role of an event, or 0.</summary>
    public int EntityIn(Fact e, string role) =>
        facts.ParticipantsOf(e).FirstOrDefault(p => p.Text("role") == role && p.Text("kind") == "entity")?.Number("ref_id") ?? 0;

    private static bool IsKeeping(Fact e) => e.Text("type") is "event.oath_kept" or "event.grain_given";

    private static int TurnsOf(OathStory story) => story.Kept.Count + (story.Broken is null ? 0 : 1) + story.Wars.Count;

    private IEnumerable<Fact> RootsOf(Fact e) => facts.CausesOf(e).Where(c => Roots.Contains(c.Text("type"))).SelectMany(c => RootsOf(c).Append(c));
}
