namespace HistoryGen.Core.Legends;

/// <summary>What the main conflict of a novel is about. The title names it.</summary>
public enum NovelTheme
{
    /// <summary>No conflict stands out. The novel is about those who live in it.</summary>
    People,
    Throne,

    /// <summary>A crime that someone hides, sells or tells.</summary>
    Secret,

    /// <summary>Someone was brought down by what was never true.</summary>
    Lie,

    /// <summary>A murder, done or tried.</summary>
    Blood,

    /// <summary>Two who fight each other in the open, often to the death.</summary>
    Duel,
    Oath,
    Law,
    Curse,
    Heaven,
    Relic,

    /// <summary>What someone became for the sake of power: mad, or a taker of blood.</summary>
    Power,

    /// <summary>A teaching that breaks a school or a faith apart.</summary>
    Heresy,
    Hunger,
}

/// <summary>Finds what a scene is about if everything runs towards it.</summary>
internal static class NovelThemes
{
    /// <summary>What stands behind a sentence of death or exile lies at most so many causes back.</summary>
    private const int Depth = 3;

    private static readonly Dictionary<string, NovelTheme> Themes = new()
    {
        ["event.artifact_recovered"] = NovelTheme.Relic,
        ["event.artifact_stolen"] = NovelTheme.Relic,
        ["event.ascended"] = NovelTheme.Heaven,
        ["event.assassinated"] = NovelTheme.Blood,
        ["event.blackmail"] = NovelTheme.Secret,
        ["event.blackmail_ended"] = NovelTheme.Secret,
        ["event.blood_cultivator_slain"] = NovelTheme.Power,
        ["event.blood_harvest"] = NovelTheme.Power,
        ["event.burial_quarrel"] = NovelTheme.Law,
        ["event.canon_found"] = NovelTheme.Heaven,
        ["event.canon_written"] = NovelTheme.Heaven,
        ["event.cast_down"] = NovelTheme.Heaven,
        ["event.civ_seceded"] = NovelTheme.Throne,
        ["event.confessed"] = NovelTheme.Secret,
        ["event.cultivator_mad"] = NovelTheme.Power,
        ["event.cultivator_rampage"] = NovelTheme.Power,
        ["event.curse_death"] = NovelTheme.Curse,
        ["event.curse_defied"] = NovelTheme.Curse,
        ["event.curse_hunger"] = NovelTheme.Curse,
        ["event.curse_returned"] = NovelTheme.Curse,
        ["event.curse_whisper"] = NovelTheme.Curse,
        ["event.deposed"] = NovelTheme.Throne,
        ["event.duel_fought"] = NovelTheme.Duel,
        ["event.embezzled"] = NovelTheme.Secret,
        ["event.embezzlement_discovered"] = NovelTheme.Secret,
        ["event.food_raid"] = NovelTheme.Hunger,
        ["event.god_remembers"] = NovelTheme.Heaven,
        ["event.grain_refused"] = NovelTheme.Hunger,
        ["event.granary_opened"] = NovelTheme.Hunger,
        ["event.granary_shut"] = NovelTheme.Hunger,
        ["event.guest_slain"] = NovelTheme.Law,
        ["event.heaven_challenged"] = NovelTheme.Heaven,
        ["event.hunger_oath"] = NovelTheme.Hunger,
        ["event.law_broken"] = NovelTheme.Law,
        ["event.law_enforced"] = NovelTheme.Law,
        ["event.law_pardoned"] = NovelTheme.Law,
        ["event.mad_cultivator_slain"] = NovelTheme.Power,
        ["event.martyred"] = NovelTheme.Heresy,
        ["event.murder_discovered"] = NovelTheme.Secret,
        ["event.murder_failed"] = NovelTheme.Blood,
        ["event.murdered"] = NovelTheme.Blood,
        ["event.name_cleared"] = NovelTheme.Lie,
        ["event.oath_broken"] = NovelTheme.Oath,
        ["event.oath_kept"] = NovelTheme.Oath,
        ["event.oath_renewed"] = NovelTheme.Oath,
        ["event.oath_spurned"] = NovelTheme.Oath,
        ["event.plot_discovered"] = NovelTheme.Throne,
        ["event.purge_repelled"] = NovelTheme.Heresy,
        ["event.rebellion"] = NovelTheme.Throne,
        ["event.regency_kept"] = NovelTheme.Throne,
        ["event.regent_ousted"] = NovelTheme.Throne,
        ["event.rite_defied"] = NovelTheme.Law,
        ["event.schism"] = NovelTheme.Heresy,
        ["event.school_split"] = NovelTheme.Heresy,
        ["event.secret_kept"] = NovelTheme.Secret,
        ["event.secret_told"] = NovelTheme.Secret,
        ["event.seized_throne"] = NovelTheme.Throne,
        ["event.silence_weighed"] = NovelTheme.Secret,
        ["event.slain_by_blood_cultivator"] = NovelTheme.Power,
        ["event.slain_by_mad_cultivator"] = NovelTheme.Power,
        ["event.slain_in_duel"] = NovelTheme.Duel,
        ["event.slain_in_feud"] = NovelTheme.Duel,
        ["event.slain_in_purge"] = NovelTheme.Heresy,
        ["event.slander_exposed"] = NovelTheme.Lie,
        ["event.slandered"] = NovelTheme.Lie,
        ["event.struck_from_heaven"] = NovelTheme.Heaven,
        ["event.theft_foiled"] = NovelTheme.Relic,
        ["event.tribulation_death"] = NovelTheme.Heaven,
        ["event.truth_told"] = NovelTheme.Secret,
        ["event.uprising"] = NovelTheme.Throne,
        ["event.usurpation"] = NovelTheme.Throne,
        ["event.vow"] = NovelTheme.Oath,
        ["event.vow_kept"] = NovelTheme.Oath,
        ["event.vow_left"] = NovelTheme.Oath,
        ["event.vow_lost"] = NovelTheme.Oath,
        ["event.vow_price"] = NovelTheme.Oath,
        ["event.vow_refused"] = NovelTheme.Oath,
        ["event.wrongly_blamed"] = NovelTheme.Lie,
    };

    /// <summary>
    /// A sentence of death is about the crime, and so is every event that says nothing by itself. A truth that comes
    /// out is about what was hidden: a deed, or a lie about someone who had done nothing. Whoever takes a throne for a
    /// starved child does it because of the hunger.
    /// </summary>
    public static NovelTheme Of(Fact scene, Facts facts)
    {
        NovelTheme theme = Themes.GetValueOrDefault(scene.Text("type"));
        if (theme == NovelTheme.Secret)
        {
            return CausesBehind(scene, facts).Any(c => c.Text("type") == "event.slandered") ? NovelTheme.Lie : theme;
        }
        if (theme == NovelTheme.Throne && CausesBehind(scene, facts).Any(c => c.Text("type") == "event.hunger_oath"))
        {
            return NovelTheme.Hunger;
        }
        return theme != NovelTheme.People ? theme
            : CausesBehind(scene, facts).Select(c => Themes.GetValueOrDefault(c.Text("type"))).FirstOrDefault(t => t != NovelTheme.People);
    }

    /// <summary>What led to a scene, the nearest first.</summary>
    private static IEnumerable<Fact> CausesBehind(Fact scene, Facts facts)
    {
        Fact[] step = [scene];
        for (int i = 0; i < Depth; i++)
        {
            step = [.. step.SelectMany(facts.CausesOf).Distinct()];
            foreach (Fact cause in step)
            {
                yield return cause;
            }
        }
    }
}
