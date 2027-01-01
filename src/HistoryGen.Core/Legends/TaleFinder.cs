namespace HistoryGen.Core.Legends;

/// <summary>
/// Finds the tales in a history. The chronicle is hundreds of events side by side. Here each person is
/// tried as the hero of one, and those whose lives hold the most drama are kept.
/// </summary>
internal sealed class TaleFinder
{
    private const int MostScenes = 18;
    private const int MostCast = 5;
    private const int LeastScenes = 4;
    private const int LeastScore = 30;

    /// <summary>Nothing changes a world as much as a mortal who takes the throne of a god.</summary>
    private const int NewGod = 15;

    /// <summary>What someone close did counts for the tale if it weighs as much as this.</summary>
    private const int Grave = 4;

    /// <summary>What happens long after the tale belongs to it from this weight on, and no more than so many events.</summary>
    private const int Closing = 5;
    private const int Passing = 4;
    private const int MostClosing = 3;
    private const int YearsLater = 2;

    /// <summary>What people in a tale may still do in the years after it. What binds two of them, or comes from the tale, weighs more.</summary>
    private static readonly Dictionary<string, int> LateWeights = new()
    {
        ["event.ascended"] = 9,
        ["event.canon_written"] = 5,
        ["event.deposed"] = 4,
        ["event.feast"] = 3,
        ["event.granary_opened"] = 5,
        ["event.granary_shut"] = 5,
        ["event.law_broken"] = 4,
        ["event.married"] = 3,
        ["event.murdered"] = 5,
        ["event.oath_broken"] = 6,
        ["event.oath_renewed"] = 6,
        ["event.regency_ended"] = Passing,
        ["event.regent_ousted"] = 5,
        ["event.school_founded"] = 5,
        ["event.seized_throne"] = 5,
        ["event.slain_in_duel"] = 4,
        ["event.succeeded"] = 5,
        ["event.tech_discovered"] = Passing,
        ["event.usurpation"] = 5,
        ["event.confessed"] = 6,
        ["event.name_cleared"] = 6,
        ["event.secret_told"] = 6,
        ["event.truth_told"] = 6,
        ["event.vow"] = 4,
        ["event.vow_kept"] = 6,
        ["event.vow_left"] = 6,
        ["event.vow_lost"] = 5,
    };

    /// <summary>Deeds that say something when a second person does what a first one did.</summary>
    private static readonly HashSet<string> Echoes = ["event.granary_shut", "event.guest_slain", "event.law_broken"];

    /// <summary>Years after the end of the hero in which others may still finish the tale.</summary>
    private const int Aftermath = 30;

    /// <summary>How much an event means to each who has a part in it. What is not here is no scene.</summary>
    private static readonly Dictionary<string, (string Role, int Weight)[]> Weights = new()
    {
        ["event.ambition"] = [("figure", 1)],
        ["event.appointed"] = [("figure", 1)],
        ["event.artifact_created"] = [("figure", 2)],
        ["event.artifact_found"] = [("figure", 3)],
        ["event.artifact_gifted"] = [("giver", 2), ("receiver", 2)],
        ["event.artifact_lost_battle"] = [("figure", 3)],
        ["event.artifact_recovered"] = [("figure", 5)],
        ["event.artifact_stolen"] = [("thief", 6), ("victim", 4)],
        ["event.ascended"] = [("figure", 10)],
        ["event.assassinated"] = [("figure", 6)],
        ["event.beast_slain"] = [("hero", 6)],
        ["event.befriended"] = [("figure", 1), ("other", 1)],
        ["event.blood_cultivator_slain"] = [("figure", 6), ("slayer", 6)],
        ["event.blood_harvest"] = [("figure", 4)],
        ["event.breakthrough"] = [("figure", 2)],
        ["event.canon_found"] = [("figure", 6)],
        ["event.canon_lost"] = [("figure", 4)],
        ["event.canon_taught"] = [("figure", 3)],
        ["event.canon_written"] = [("figure", 7)],
        ["event.burial_quarrel"] = [("figure", 6), ("other", 5)],
        ["event.cast_down"] = [("figure", 7)],
        ["event.civ_seceded"] = [("figure", 7)],
        ["event.civ_settled"] = [("figure", 4)],
        ["event.claim_renounced"] = [("figure", 4)],
        ["event.cultivator_mad"] = [("figure", 6)],
        ["event.cultivator_rampage"] = [("figure", 4)],
        ["event.deed_in_battle"] = [("figure", 2)],
        ["event.defected"] = [("figure", 6)],
        ["event.deposed"] = [("usurper", 7), ("figure", 7)],
        ["event.died_in_battle"] = [("figure", 5)],
        ["event.disciple_taken"] = [("figure", 5), ("master", 2)],
        ["event.curse_death"] = [("figure", 7)],
        ["event.curse_defied"] = [("figure", 6)],
        ["event.curse_hunger"] = [("figure", 5)],
        ["event.curse_returned"] = [("figure", 7)],
        ["event.curse_whisper"] = [("figure", 7), ("ruler", 5)],
        ["event.dismissed"] = [("figure", 3)],
        ["event.divine_wrath"] = [("figure", 7)],
        ["event.duel_fought"] = [("figure", 3), ("loser", 3)],
        ["event.dynasty_founded"] = [("figure", 4)],
        ["event.embezzled"] = [("figure", 2)],
        ["event.embezzlement_discovered"] = [("figure", 5), ("ruler", 2)],
        ["event.executed"] = [("figure", 6)],
        ["event.exiled"] = [("figure", 5)],
        ["event.feast"] = [("figure", 3), ("other", 3)],
        ["event.figure_slain"] = [("figure", 5)],
        ["event.figure_slain_by_band"] = [("figure", 5)],
        ["event.fled_to"] = [("figure", 4)],
        ["event.flock_gathered"] = [("figure", 3)],
        ["event.flock_scattered"] = [("figure", 5)],
        ["event.food_raid"] = [("figure", 6)],
        ["event.god_remembers"] = [("figure", 6)],
        ["event.grain_given"] = [("figure", 4), ("asker", 4)],
        ["event.grain_refused"] = [("figure", 6), ("asker", 5)],
        ["event.granary_opened"] = [("figure", 5)],
        ["event.granary_shut"] = [("figure", 6)],
        ["event.guest_slain"] = [("slayer", 8), ("figure", 6)],
        ["event.heaven_challenged"] = [("figure", 8)],
        ["event.first_worker"] = [("figure", 5)],
        ["event.guild_founded"] = [("figure", 4)],
        ["event.guild_passed"] = [("figure", 2)],
        ["event.guild_strike"] = [("figure", 7), ("ruler", 3)],
        ["event.hunger_oath"] = [("figure", 7), ("ruler", 5)],
        ["event.law_broken"] = [("figure", 6), ("victim", 4)],
        ["event.law_enforced"] = [("figure", 5)],
        ["event.law_pardoned"] = [("ruler", 3), ("figure", 4), ("victim", 5)],
        ["event.mad_cultivator_slain"] = [("figure", 6), ("slayer", 6)],
        ["event.married"] = [("figure", 2), ("spouse", 2)],
        ["event.martyred"] = [("figure", 6), ("ruler", 2)],
        ["event.murder_discovered"] = [("figure", 5)],
        ["event.murder_failed"] = [("figure", 6), ("target", 5)],
        ["event.murdered"] = [("murderer", 8), ("figure", 6)],
        ["event.oath_broken"] = [("figure", 8)],
        ["event.oath_kept"] = [("figure", 6), ("other", 3)],
        ["event.oath_of_vengeance"] = [("figure", 5)],
        ["event.oath_renewed"] = [("figure", 9), ("other", 5)],
        ["event.oath_spurned"] = [("figure", 6), ("other", 5)],
        ["event.path_taken"] = [("figure", 5)],
        ["event.plot_discovered"] = [("figure", 5), ("ruler", 3)],
        ["event.plot_formed"] = [("figure", 4), ("target", 3)],
        ["event.purge_repelled"] = [("figure", 5)],
        ["event.quarrel"] = [("figure", 2), ("other", 2)],
        ["event.quest_begun"] = [("figure", 2)],
        ["event.quest_failed"] = [("figure", 3)],
        ["event.rebellion"] = [("figure", 7), ("ruler", 4)],
        ["event.rebellion_crushed"] = [("figure", 4)],
        ["event.regency_ended"] = [("figure", 5), ("ruler", 4)],
        ["event.regency_kept"] = [("figure", 8), ("ruler", 6)],
        ["event.regent_named"] = [("figure", 4), ("ruler", 4)],
        ["event.regent_ousted"] = [("ruler", 7), ("figure", 7)],
        ["event.rite_banned"] = [("figure", 4)],
        ["event.rite_defied"] = [("figure", 7), ("ruler", 3)],
        ["event.saint_venerated"] = [("figure", 4)],
        ["event.schism"] = [("figure", 4)],
        ["event.school_clash"] = [("figure", 2), ("loser", 3)],
        ["event.school_ended"] = [("figure", 3)],
        ["event.school_founded"] = [("figure", 4)],
        ["event.school_passed"] = [("figure", 4), ("old_head", 3)],
        ["event.school_split"] = [("figure", 7), ("rival", 5)],
        ["event.seized_throne"] = [("figure", 6)],
        ["event.slain_by_mad_cultivator"] = [("figure", 6), ("slayer", 4)],
        ["event.slain_by_blood_cultivator"] = [("figure", 6), ("slayer", 4)],
        ["event.slain_in_feud"] = [("slayer", 5), ("figure", 6)],
        ["event.slain_in_purge"] = [("figure", 7)],
        ["event.slain_in_duel"] = [("slayer", 5), ("figure", 6)],
        ["event.slander_exposed"] = [("figure", 4), ("target", 2)],
        ["event.slandered"] = [("figure", 5), ("target", 4)],
        ["event.struck_from_heaven"] = [("figure", 8)],
        ["event.succeeded"] = [("figure", 4)],
        ["event.succession_disputed"] = [("figure", 3), ("rival", 4)],
        ["event.theft_foiled"] = [("figure", 5), ("victim", 2)],
        ["event.tribulation_death"] = [("figure", 7)],
        ["event.uprising"] = [("figure", 6)],
        ["event.uprising_crushed"] = [("figure", 4)],
        ["event.usurpation"] = [("usurper", 8), ("figure", 7)],
        ["event.vision"] = [("figure", 2)],
        ["event.blackmail"] = [("figure", 8), ("target", 7)],
        ["event.blackmail_ended"] = [("figure", 6), ("target", 6)],
        ["event.confessed"] = [("figure", 8)],
        ["event.name_cleared"] = [("figure", 7)],
        ["event.proof_sought"] = [("figure", 5)],
        ["event.silence_weighed"] = [("figure", 7)],
        ["event.wrongly_blamed"] = [("figure", 8)],
        ["event.secret_kept"] = [("figure", 7), ("other", 4)],
        ["event.secret_learned"] = [("figure", 5), ("other", 4)],
        ["event.secret_passed"] = [("figure", 6), ("other", 3)],
        ["event.secret_told"] = [("figure", 8), ("target", 7), ("victim", 5)],
        ["event.truth_told"] = [("figure", 7)],
        ["event.vow"] = [("figure", 7), ("target", 4)],
        ["event.vow_kept"] = [("figure", 9), ("ruler", 3)],
        ["event.vow_left"] = [("figure", 9), ("target", 5)],
        ["event.vow_lost"] = [("figure", 8)],
        ["event.vow_price"] = [("figure", 6), ("other", 4)],
        ["event.vow_refused"] = [("figure", 4), ("ruler", 2)],
        ["event.won_favour"] = [("figure", 1)],
    };

    /// <summary>How much an event weighs in the tale of a mortal who became the god in it.</summary>
    private static readonly Dictionary<string, int> DivineWeights = new()
    {
        ["event.ascended"] = 10,
        ["event.divine_wrath"] = 4,
        ["event.god_accepted"] = 2,
        ["event.god_fallen"] = 6,
        ["event.god_remembers"] = 9,
        ["event.god_welcomed"] = 3,
        ["event.heaven_challenged"] = 8,
        ["event.miracle"] = 2,
        ["event.old_rite"] = 6,
    };

    /// <summary>What the hero must have done to be remembered as each kind, the first that fits.</summary>
    private static readonly (TaleKind Kind, string Role, string[] Types)[] Kinds =
    [
        (TaleKind.Ascended, "figure", ["event.ascended"]),
        (TaleKind.Challenger, "figure", ["event.heaven_challenged"]),
        (TaleKind.CurseBreaker, "figure", ["event.oath_renewed"]),
        (TaleKind.OathBreaker, "figure", ["event.oath_broken"]),
        (TaleKind.Mad, "figure", ["event.cultivator_mad"]),
        (TaleKind.Author, "figure", ["event.canon_written"]),
        (TaleKind.Outcast, "figure", ["event.school_split"]),
        (TaleKind.Blood, "figure", ["event.blood_harvest"]),
        (TaleKind.Accuser, "figure", ["event.hunger_oath"]),
        (TaleKind.FalseRegent, "figure", ["event.regency_kept"]),
        (TaleKind.Reclaimer, "ruler", ["event.regent_ousted"]),
        (TaleKind.Usurper, "usurper", ["event.usurpation", "event.deposed"]),
        (TaleKind.Rebel, "figure", ["event.rebellion", "event.uprising", "event.civ_seceded"]),
        (TaleKind.Confessor, "figure", ["event.confessed"]),
        (TaleKind.Blamed, "figure", ["event.wrongly_blamed"]),
        (TaleKind.VowKept, "figure", ["event.vow_kept"]),
        (TaleKind.VowLeft, "figure", ["event.vow_left"]),
        (TaleKind.VowLost, "figure", ["event.vow_lost"]),
        (TaleKind.Murderer, "murderer", ["event.murdered"]),
        (TaleKind.Blackmailer, "figure", ["event.blackmail"]),
        (TaleKind.Traitor, "figure", ["event.defected"]),
        (TaleKind.Avenger, "figure", ["event.oath_of_vengeance"]),
        (TaleKind.Thief, "thief", ["event.artifact_stolen"]),
        (TaleKind.Thief, "figure", ["event.theft_foiled", "event.embezzlement_discovered"]),
        (TaleKind.Keeper, "figure", ["event.secret_kept", "event.secret_told", "event.truth_told"]),
        (TaleKind.Lawbreaker, "slayer", ["event.guest_slain"]),
        (TaleKind.Lawbreaker, "figure", ["event.law_broken"]),
        (TaleKind.Rites, "figure", ["event.rite_defied", "event.burial_quarrel"]),
        (TaleKind.Schemer, "figure", ["event.slandered", "event.slander_exposed", "event.murder_failed", "event.plot_formed"]),
        (TaleKind.Slayer, "hero", ["event.beast_slain"]),
        (TaleKind.Bane, "slayer", ["event.mad_cultivator_slain", "event.blood_cultivator_slain"]),
        (TaleKind.Cursed, "figure", ["event.curse_death", "event.curse_defied", "event.oath_spurned", "event.curse_hunger", "event.curse_whisper"]),
        (TaleKind.Martyr, "figure", ["event.martyred"]),
        (TaleKind.Hunger, "figure", ["event.granary_shut", "event.granary_opened", "event.grain_refused", "event.food_raid"]),
        (TaleKind.Hunger, "asker", ["event.grain_refused", "event.grain_given"]),
        (TaleKind.OathKeeper, "figure", ["event.oath_kept"]),
        (TaleKind.Regent, "figure", ["event.regency_ended"]),
        (TaleKind.Exile, "figure", ["event.exiled"]),
        (TaleKind.Hunter, "figure", ["event.figure_slain", "event.figure_slain_by_band"]),
        (TaleKind.Seeker, "figure", ["event.artifact_recovered", "event.artifact_found", "event.canon_found"]),
        (TaleKind.Master, "figure", ["event.school_founded", "event.school_passed"]),
        (TaleKind.Duellist, "slayer", ["event.slain_in_duel", "event.slain_in_feud"]),
    ];

    /// <summary>Who does harm to whom. The first role is the one who does it.</summary>
    private static readonly Dictionary<string, (string By, string To)> Harms = new()
    {
        ["event.artifact_stolen"] = ("thief", "victim"),
        ["event.blood_cultivator_slain"] = ("slayer", "figure"),
        ["event.blackmail"] = ("figure", "target"),
        ["event.burial_quarrel"] = ("figure", "other"),
        ["event.challenged"] = ("figure", "target"),
        ["event.curse_whisper"] = ("figure", "ruler"),
        ["event.deposed"] = ("usurper", "figure"),
        ["event.dismissed"] = ("ruler", "figure"),
        ["event.duel_fought"] = ("figure", "loser"),
        ["event.embezzlement_discovered"] = ("figure", "ruler"),
        ["event.grain_refused"] = ("figure", "asker"),
        ["event.guest_slain"] = ("slayer", "figure"),
        ["event.law_broken"] = ("figure", "victim"),
        ["event.law_pardoned"] = ("ruler", "victim"),
        ["event.mad_cultivator_slain"] = ("slayer", "figure"),
        ["event.oath_spurned"] = ("other", "figure"),
        ["event.martyred"] = ("ruler", "figure"),
        ["event.murder_failed"] = ("figure", "target"),
        ["event.murdered"] = ("murderer", "figure"),
        ["event.plot_formed"] = ("figure", "target"),
        ["event.quarrel"] = ("figure", "other"),
        ["event.rebellion"] = ("figure", "ruler"),
        ["event.regency_kept"] = ("figure", "ruler"),
        ["event.regent_ousted"] = ("ruler", "figure"),
        ["event.school_clash"] = ("figure", "loser"),
        ["event.school_split"] = ("figure", "rival"),
        ["event.slain_by_blood_cultivator"] = ("slayer", "figure"),
        ["event.slain_by_mad_cultivator"] = ("slayer", "figure"),
        ["event.slain_in_feud"] = ("slayer", "figure"),
        ["event.slain_in_duel"] = ("slayer", "figure"),
        ["event.secret_told"] = ("figure", "target"),
        ["event.slander_exposed"] = ("figure", "target"),
        ["event.slandered"] = ("figure", "target"),
        ["event.succession_disputed"] = ("rival", "figure"),
        ["event.theft_foiled"] = ("figure", "victim"),
        ["event.usurpation"] = ("usurper", "figure"),
    };

    /// <summary>What was done in secret, and how someone came to know.</summary>
    private static readonly string[] SecretPast =
        ["event.murdered", "event.embezzled", "event.slandered", "event.secret_learned", "event.secret_passed", "event.blackmail", "event.blackmail_ended", "event.wrongly_blamed", "event.silence_weighed"];

    private static readonly Dictionary<string, string[]> Premises = new()
    {
        ["event.blackmail"] = SecretPast,
        ["event.blackmail_ended"] = SecretPast,
        ["event.confessed"] = SecretPast,
        ["event.name_cleared"] = ["event.wrongly_blamed", "event.secret_told", "event.confessed", "event.truth_told"],
        ["event.proof_sought"] = SecretPast,
        ["event.silence_weighed"] = SecretPast,
        ["event.wrongly_blamed"] = SecretPast,
        ["event.secret_kept"] = SecretPast,
        ["event.secret_learned"] = SecretPast,
        ["event.secret_passed"] = SecretPast,
        ["event.secret_told"] = SecretPast,
        ["event.truth_told"] = SecretPast,
        ["event.duel_fought"] = ["event.vow"],
        ["event.executed"] = ["event.vow", "event.guild_strike"],
        ["event.law_enforced"] = ["event.law_broken", "event.guest_slain"],
        ["event.law_pardoned"] = ["event.law_broken", "event.guest_slain"],
        ["event.regency_ended"] = ["event.regent_named", "event.regency_kept"],
        ["event.regency_kept"] = ["event.regent_named", "event.regency_kept"],
        ["event.murdered"] = ["event.vow", "event.blackmail", "event.blackmail_ended", "event.secret_kept", "event.silence_weighed"],
        ["event.slain_in_duel"] = ["event.vow"],
        ["event.vow"] = ["event.exiled", "event.executed", "event.wrongly_blamed", "event.murder_discovered", "event.secret_told", "event.confessed"],
        ["event.vow_kept"] = ["event.vow", "event.executed", "event.murdered", "event.slain_in_duel"],
        ["event.vow_left"] = ["event.vow"],
        ["event.vow_lost"] = ["event.vow"],
        ["event.vow_price"] = ["event.vow"],
        ["event.vow_refused"] = ["event.vow"],
    };

    private static readonly HashSet<string> Rises =
        ["event.ascended", "event.beast_slain", "event.civ_seceded", "event.dynasty_founded", "event.seized_throne", "event.succeeded"];

    private static readonly HashSet<string> HungerChoices =
    [
        "event.food_raid", "event.grain_given", "event.grain_refused", "event.granary_opened", "event.granary_shut", "event.hunger_oath",
    ];

    private static readonly HashSet<string> RelicMoves =
        ["event.artifact_found", "event.artifact_lost_battle", "event.artifact_recovered", "event.artifact_stolen"];

    private readonly Facts _facts;
    private readonly Ties _ties;
    private readonly Dictionary<int, int> _godOf;
    private readonly Dictionary<Fact, (int Figure, int Weight)[]> _weights = [];
    private readonly Dictionary<Fact, int[]> _people = [];
    private readonly Dictionary<Fact, (int By, int To)?> _harms = [];
    private Tale[]? _all;

    public TaleFinder(Facts facts, Ties ties)
    {
        (_facts, _ties) = (facts, ties);
        _godOf = facts["entity"].Where(e => e.Text("type") == "entity.deity")
            .Select(e => (God: e.Number("entity_id"), Values: e.Json("values_json")))
            .Where(g => g.Values.TryGetProperty("mortal", out _))
            .ToDictionary(g => g.Values.GetProperty("mortal").GetInt32(), g => g.God);
    }

    /// <summary>The tale of everyone who has one, the best first. Some of them tell much the same.</summary>
    public IReadOnlyList<Tale> All => _all ??=
    [
        .. _facts["figure"].Where(f => !Facts.IsBeast(f)).Select(f => Write(f.Number("figure_id"))).OfType<Tale>()
            .Where(t => t.Score >= LeastScore).OrderByDescending(t => t.Score).ThenBy(t => t.Hero),
    ];

    /// <summary>The best tales first. Two tales do not share most of their scenes.</summary>
    public List<Tale> Find(int count)
    {
        var tales = new List<Tale>();
        foreach (Tale tale in All)
        {
            if (tales.Count == count)
            {
                break;
            }
            if (tales.TrueForAll(t => tale.Scenes.Count(t.Scenes.Contains) * 5 < tale.Scenes.Count * 2))
            {
                tales.Add(tale);
            }
        }
        return tales;
    }

    /// <summary>
    /// The one who does harm in an event and the one it is done to, if both are people.
    /// Behind a sentence of a realm stands its ruler, or the regent of a child.
    /// </summary>
    public (int By, int To)? HarmIn(Fact e)
    {
        if (!_harms.TryGetValue(e, out (int By, int To)? harm))
        {
            _harms[e] = harm = FindHarm(e);
        }
        return harm;
    }

    private (int By, int To)? FindHarm(Fact e)
    {
        string type = e.Text("type");
        (int? By, int? To) pair = type is "event.executed" or "event.exiled"
            ? (_facts.ParticipantsOf(e).FirstOrDefault(p => p.Text("role") == "civ") is { } realm ? _ties.VoiceOf(realm.Number("ref_id"), e.Number("year")) : null,
                PersonIn(e, "figure"))
            : Harms.TryGetValue(type, out (string By, string To) roles) ? (PersonIn(e, roles.By), PersonIn(e, roles.To)) : (null, null);
        return pair is ({ } by, { } to) && by != to ? (by, to) : null;
    }

    private Tale? Write(int hero)
    {
        Fact[] own = [.. _facts.ChronicleOf(hero).Where(e => WeightOf(e, hero) > 0)];
        Dictionary<Fact, int> divine = _godOf.TryGetValue(hero, out int god)
            ? _facts.EventsOf("entity", god).Where(e => DivineWeights.ContainsKey(e.Text("type"))).ToDictionary(e => e, e => DivineWeights[e.Text("type")])
            : [];
        if (own.Length == 0 || own.Length + divine.Count < LeastScenes)
        {
            return null;
        }
        var weights = own.ToDictionary(e => e, e => WeightOf(e, hero));
        Fact? death = _facts.Get("figure", hero).NumberOrNull("death_event_id") is { } id ? _facts.Get("event", id) : null;
        if (death is { } last && last.Number("era") == 1)
        {
            weights.TryAdd(last, Grave);
        }
        // The ban that the hero defied.
        foreach (Fact ban in own.Where(e => e.Text("type") == "event.rite_defied").SelectMany(_facts.CausesOf))
        {
            weights.TryAdd(ban, Grave + 1);
        }
        // What made the hero break a law.
        foreach (Fact reason in own.Where(e => e.Text("type") is "event.law_broken" or "event.guest_slain" && HarmIn(e)?.By == hero).SelectMany(_facts.CausesOf)
            .Where(e => e.Number("era") == 1))
        {
            weights.TryAdd(reason, Grave + 1);
        }
        // What made the hero swear, and what was done to keep the vow.
        foreach (Fact reason in own.Where(e => e.Text("type") is "event.vow" or "event.vow_kept" or "event.vow_lost" && PersonIn(e, "figure") == hero)
            .SelectMany(_facts.CausesOf).Where(e => e.Number("era") == 1))
        {
            weights.TryAdd(reason, Grave + 2);
        }
        // The oath that the hero broke may be younger than that.
        foreach (Fact oath in own.Where(e => e.Text("type") == "event.oath_broken").SelectMany(_facts.CausesOf).Where(e => e.Number("era") == 1))
        {
            weights.TryAdd(oath, Grave + 1);
        }
        // The curse or the oath behind it is older than anyone, and the tale begins there.
        foreach (Fact old in own.SelectMany(AncientCausesOf))
        {
            weights.TryAdd(old, Grave + 1);
        }
        // The hunger that forced the hero to choose.
        foreach (Fact famine in own.Where(e => HungerChoices.Contains(e.Text("type"))).SelectMany(e => _facts.CausesOf(e).SelectMany(c => _facts.CausesOf(c).Prepend(c)))
            .Where(e => e.Text("type") is "event.famine" or "event.granary_shut"))
        {
            weights.TryAdd(famine, Grave + 1);
        }
        // Why the hero took the path is where the tale begins, and as a god they are still in it.
        foreach (Fact reason in own.Where(e => e.Text("type") is "event.path_taken" or "event.disciple_taken" && PersonIn(e, "figure") == hero)
            .SelectMany(_facts.CausesOf))
        {
            weights.TryAdd(reason, Grave + 1);
        }
        foreach ((Fact e, int weight) in divine)
        {
            weights.TryAdd(e, weight);
        }
        // The war of a realm that would not kneel.
        foreach (Fact holyWar in divine.Keys.Where(e => e.Text("type") == "event.old_rite").SelectMany(_facts.EffectsOf)
            .Where(e => e.Text("type") == "event.war_declared"))
        {
            weights.TryAdd(holyWar, Grave + 1);
        }
        int[] cast = FindCast(hero, weights);
        int first = IdOf(own[0]);
        int lastYear = (death?.Number("year") ?? _facts.EndYear) + Aftermath;

        // How the hero came to know them is part of the tale.
        foreach (Fact e in own.Where(e => e.Text("type") is "event.married" or "event.quarrel" or "event.befriended" && cast.Any(c => PartOf(e, c))))
        {
            weights[e] = Grave;
        }

        // Those close to the hero have grave moments of their own.
        foreach (int other in cast)
        {
            int met = weights.Keys.Where(e => PartOf(e, other)).Select(IdOf).DefaultIfEmpty(first).Min();
            foreach (Fact e in _facts.ChronicleOf(other)
                .Where(e => WeightOf(e, other) >= Grave && IdOf(e) > met && e.Number("year") <= lastYear && !weights.ContainsKey(e))
                .OrderByDescending(e => WeightOf(e, other)).ThenBy(IdOf).Take(2).ToArray())
            {
                weights[e] = WeightOf(e, other) - 1;
            }
        }
        // What the hero held goes on without them.
        foreach (int relic in weights.Keys.SelectMany(_facts.ParticipantsOf).Where(p => p.Text("kind") == "artifact").Select(p => p.Number("ref_id")).ToHashSet())
        {
            foreach (Fact e in _facts.EventsOf("artifact", relic)
                .Where(e => e.Number("era") == 1 && IdOf(e) > first && e.Number("year") <= lastYear && RelicMoves.Contains(e.Text("type"))).Take(2))
            {
                weights.TryAdd(e, 3);
            }
        }
        // The war that killed the hero has a beginning, and a death has heirs.
        if (death?.NumberOrNull("collection_id") is { } war && _facts.EventsOf("collection", war).FirstOrDefault() is { } outbreak && outbreak.Number("era") == 1)
        {
            weights.TryAdd(outbreak, Grave);
        }
        foreach (Fact e in death is null ? [] : _facts.EffectsOf(death).Where(e => Weights.ContainsKey(e.Text("type"))))
        {
            weights.TryAdd(e, 3);
        }

        HashSet<Fact> kept = [.. weights.OrderByDescending(w => w.Key == death).ThenByDescending(w => w.Value).ThenBy(w => IdOf(w.Key)).Take(MostScenes + (divine.Count > 0 ? 4 : 0)).Select(w => w.Key)];
        // The start of it stays, however small it was.
        kept.Add(own[0]);
        AddPremises(kept);
        // Who is blamed for the deed of another is cast out, and may be cleared one day.
        kept.UnionWith(kept.Where(e => e.Text("type") == "event.wrongly_blamed").SelectMany(_facts.EffectsOf)
            .Where(e => e.Text("type") is "event.exiled" or "event.name_cleared").ToArray());
        Fact[] scenes = [.. WithoutRepeats(kept.OrderBy(IdOf))];
        int end = death is not null && Array.IndexOf(scenes, death) is >= 0 and var place ? place : Array.FindLastIndex(scenes, e => PartOf(e, hero));
        TaleKind kind = KindOf(hero, own);
        int turn = Enumerable.Range(0, end + 1).Where(i => WeightOf(scenes[i], hero) > 0 && scenes[i] != death)
            // The title promises a confession.
            .OrderByDescending(i => kind == TaleKind.Confessor && scenes[i].Text("type") == "event.confessed")
            .ThenByDescending(i => WeightOf(scenes[i], hero)).ThenBy(i => i).FirstOrDefault();
        if (WeightOf(scenes[turn], hero) <= Grave)
        {
            return null; // a life without a turning point
        }
        int[] seen = [.. cast.Where(c => scenes.Any(s => PartOf(s, c)))];
        int score = ScoreOf(hero, scenes, death, seen) + (divine.Count > 0 ? NewGod : 0);
        return new Tale(hero, kind, [.. WithoutRepeats([.. scenes, .. EpilogueOf(scenes, [hero, .. seen])])], turn, end, scenes.Length, seen, score);
    }

    /// <summary>What became of the people in the scenes after the last of them, so that a tale does not stop with a death.</summary>
    private Fact[] EpilogueOf(Fact[] scenes, HashSet<int> met)
    {
        HashSet<int> people = [.. scenes.SelectMany(PeopleIn)];
        HashSet<int> told = [.. scenes.Select(IdOf)];
        Fact last = scenes[^1];
        int LateWeightOf(Fact e)
        {
            int weight = LateWeights.GetValueOrDefault(e.Text("type"));
            weight += PeopleIn(e).Count(people.Contains) > 1 ? 4 : 0;
            return weight + (_facts.CausesOf(e).Any(c => told.Contains(IdOf(c))) ? 4 : 0);
        }
        // Someone who matters to the hero has to do it, not a stranger from one scene.
        bool IsTheirs(Fact e) => ((string[])["usurper", "slayer", "murderer", "figure"]).Select(r => PersonIn(e, r)).FirstOrDefault(p => p is not null) is { } doer && met.Contains(doer);
        (Fact Event, int Weight)[] late =
        [
            .. people.SelectMany(_facts.ChronicleOf).Distinct().Where(e => e.Number("year") >= last.Number("year") + YearsLater && LateWeights.ContainsKey(e.Text("type")) && IsTheirs(e))
                .Select(e => (Event: e, Weight: LateWeightOf(e))).Where(e => e.Weight >= Passing)
                .OrderByDescending(e => e.Weight).ThenByDescending(e => IdOf(e.Event))
                .DistinctBy(e => e.Event.Text("type")).Take(MostClosing),
        ];
        // A small deed alone closes nothing.
        return late.Length > 0 && late[0].Weight >= Closing ? [.. late.Select(e => e.Event).OrderBy(IdOf)] : [];
    }

    /// <summary>The one who did the same before in the tale, against the same law or people, if it was someone else.</summary>
    public (int By, int Year)? EchoIn(IReadOnlyList<Fact> scenes, int index)
    {
        Fact scene = scenes[index];
        if (!Echoes.Contains(scene.Text("type")) || DoerOf(scene) is not { } doer)
        {
            return null;
        }
        Fact? before = scenes.Take(index).LastOrDefault(s => s.Text("type") == scene.Text("type") && RealmIn(s) == RealmIn(scene) && DoerOf(s) is { } other && other != doer);
        return before is null ? null : (DoerOf(before)!.Value, before.Number("year"));
    }

    /// <summary>What happened in the age of heroes that led to an event, and how a curse came to the house.</summary>
    private IEnumerable<Fact> AncientCausesOf(Fact e) => _facts.CausesOf(e)
        .Where(c => c.Text("type") is "event.oath_betrayed" or "event.cursed" or "event.curse_borne"
            || (c.Text("type") == "event.old_oath" && e.Text("type") is "event.grain_given" or "event.oath_kept" or "event.oath_broken"))
        .SelectMany(c => AncientCausesOf(c).Prepend(c));

    private int? DoerOf(Fact e) => PersonIn(e, e.Text("type") == "event.guest_slain" ? "slayer" : "figure");

    private int? RealmIn(Fact e) => _facts.ParticipantsOf(e).FirstOrDefault(p => p.Text("role") == "civ")?.Number("ref_id");

    /// <summary>The same thing between the same people, twice in a row, is told once.</summary>
    public IEnumerable<Fact> WithoutRepeats(IEnumerable<Fact> scenes)
    {
        string before = "";
        foreach (Fact scene in scenes)
        {
            string what = string.Join(' ', _facts.ParticipantsOf(scene)
                .Select(p => $"{p.Text("role")} {p.Text("kind")} {p.Number("ref_id")}").Prepend(scene.Text("params_json")).Prepend(scene.Text("type")));
            if (what != before)
            {
                yield return scene;
            }
            before = what;
        }
    }

    /// <summary>The people the hero shares the weightiest scenes with.</summary>
    private int[] FindCast(int hero, Dictionary<Fact, int> weights)
    {
        var shares = new Dictionary<int, int>();
        foreach ((Fact e, int weight) in weights)
        {
            foreach (int other in PeopleIn(e).Where(p => p != hero))
            {
                int kin = _ties.Between(hero, other, e.Number("year")) is Tie.None ? 0 : 1;
                shares[other] = shares.GetValueOrDefault(other) + weight + kin;
            }
        }
        return [.. shares.OrderByDescending(s => s.Value).ThenBy(s => s.Key).Take(MostCast).Select(s => s.Key)];
    }

    /// <summary>Drama counts, and the same thing again counts for less. Betrayal and a fall from a height count for more.</summary>
    private int ScoreOf(int hero, Fact[] scenes, Fact? death, int[] cast)
    {
        const int Betrayal = 8;
        const int Fall = 6;
        const int Echo = 6;
        int score = (cast.Length * 2) + (Echo * Enumerable.Range(0, scenes.Length).Count(i => EchoIn(scenes, i) is not null));
        foreach (IGrouping<string, Fact> same in scenes.GroupBy(e => e.Text("type")))
        {
            int share = 1;
            foreach (Fact e in same)
            {
                score += (WeightOf(e, hero) > 0 ? WeightOf(e, hero) : 2) / share++;
            }
        }
        score += Betrayal * scenes.Count(e => WeightOf(e, hero) > 0 && HarmIn(e) is { } harm
            && _ties.Between(harm.By, harm.To, e.Number("year")) is not (Tie.None or Tie.Rival));
        bool hasRisen = scenes.Any(e => Rises.Contains(e.Text("type")) && WeightOf(e, hero) > 0);
        return hasRisen && death is not null && WeightOf(death, hero) >= Grave ? score + Fall : score;
    }

    private TaleKind KindOf(int hero, Fact[] own)
    {
        foreach ((TaleKind kind, string role, string[] types) in Kinds)
        {
            if (own.Any(e => types.Contains(e.Text("type")) && PersonIn(e, role) == hero))
            {
                return kind;
            }
        }
        return VowOf(hero) is null ? TaleKind.Other : TaleKind.VowLost;
    }

    /// <summary>The vow of someone that has no end in the chronicle: they died with it, or still live with it.</summary>
    public Fact? VowOf(int figure) => _facts.ChronicleOf(figure).FirstOrDefault(e => e.Text("type") == "event.vow" && PersonIn(e, "figure") == figure
        && !_facts.EffectsOf(e).Any(x => x.Text("type") is "event.vow_kept" or "event.vow_left" or "event.vow_lost"));

    /// <summary>
    /// What a scene cannot be understood without: the crime behind a judgement, and how a regent came
    /// to rule. Empty if it stands by itself.
    /// </summary>
    public IEnumerable<Fact> PremisesOf(Fact e) => Premises.TryGetValue(e.Text("type"), out string[]? types) ? _facts.CausesOf(e).Where(c => types.Contains(c.Text("type"))) : [];

    /// <summary>Adds what the scenes cannot be understood without. That has premises too: a judgement rests on a truth, and the truth on a deed.</summary>
    public void AddPremises(HashSet<Fact> scenes)
    {
        int before;
        do
        {
            before = scenes.Count;
            scenes.UnionWith(scenes.SelectMany(PremisesOf).ToArray());
        }
        while (scenes.Count > before);
    }

    /// <summary>How much an event means to someone in it. 0 if it is no scene.</summary>
    public int WeightOf(Fact e, int figure)
    {
        foreach ((int person, int weight) in WeightsIn(e))
        {
            if (person == figure)
            {
                return weight;
            }
        }
        return 0;
    }

    /// <summary>Everyone to whom an event means something, and how much. The finders ask this again and again.</summary>
    public (int Figure, int Weight)[] WeightsIn(Fact e)
    {
        if (!_weights.TryGetValue(e, out (int, int)[]? weights))
        {
            _weights[e] = weights = Weights.TryGetValue(e.Text("type"), out (string Role, int Weight)[]? parts)
                ? [.. from p in _facts.ParticipantsOf(e) where p.Text("kind") == "figure"
                    from part in parts where part.Role == p.Text("role")
                    group part.Weight by p.Number("ref_id") into own select (own.Key, own.Max())]
                : [];
        }
        return weights;
    }

    private bool PartOf(Fact e, int figure) => _facts.ParticipantsOf(e).Any(p => IsPerson(p, figure));

    public IReadOnlyList<int> PeopleIn(Fact e)
    {
        if (!_people.TryGetValue(e, out int[]? people))
        {
            _people[e] = people = [.. _facts.ParticipantsOf(e)
                .Where(p => p.Text("kind") == "figure" && !Facts.IsBeast(_facts.Get("figure", p.Number("ref_id")))).Select(p => p.Number("ref_id")).Distinct()];
        }
        return people;
    }

    private int? PersonIn(Fact e, string role) => _facts.ParticipantsOf(e)
        .FirstOrDefault(p => p.Text("role") == role && p.Text("kind") == "figure" && !Facts.IsBeast(_facts.Get("figure", p.Number("ref_id"))))?.Number("ref_id");

    private static bool IsPerson(Fact participant, int figure) => participant.Text("kind") == "figure" && participant.Number("ref_id") == figure;

    private static int IdOf(Fact e) => e.Number("event_id");
}
