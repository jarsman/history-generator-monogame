using System.Text.Json;
using HistoryGen.Core.Chronicles;

namespace HistoryGen.Core.Legends;

/// <summary>A tale in words.</summary>
/// <param name="About">Who the hero is, what they are like and what they want.</param>
public sealed record TaleText(string Title, IReadOnlyList<string> About, IReadOnlyList<TalePart> Parts);

/// <param name="Lines">Each with the event it tells, if it tells one.</param>
public sealed record TalePart(string Heading, IReadOnlyList<(string Text, int? Event)> Lines)
{
    /// <summary>Whether the parts after it belong to it, up to the next such part, as chapters do to a part of a novel.</summary>
    public bool HoldsParts { get; init; }
}

/// <summary>The stories that lie in the history, told from their beginning to what they left behind.</summary>
public sealed partial class LegendBook
{
    private const int MostOpenEnds = 5;

    /// <summary>What the reader of a tale can know of two people.</summary>
    private enum Known
    {
        Tie,
        InLaws,
        Enmity,
        Office,
    }

    /// <summary>What the reader knows by now.</summary>
    private sealed class Reader
    {
        /// <summary>Events that were told.</summary>
        public HashSet<int> Told { get; } = [];

        /// <summary>Ties and enmities, each pair with the lower id first.</summary>
        public HashSet<(int, int, Known)> Known { get; } = [];

        /// <summary>Looks, habits and the like that were told of someone.</summary>
        public HashSet<string> Traits { get; } = [];

        /// <summary>What came to whom, as <see cref="DeedOf"/> names it.</summary>
        public HashSet<string> Deeds { get; } = [];
    }

    /// <summary>
    /// What can come to the same people many times, and the roles that make it the same. The second time it is told in
    /// few words, by a text that begins with "again.". Without roles it is the same two people, whoever won.
    /// </summary>
    private static readonly Dictionary<string, string[]> Recurring = new()
    {
        ["event.blood_harvest"] = ["figure"],
        ["event.cultivator_rampage"] = ["figure"],
        ["event.curse_hunger"] = ["civ", "figure", "traitor"],
        ["event.duel_fought"] = [],
        ["event.famine"] = ["civ"],
        ["event.flock_gathered.crowd"] = ["figure"],
        ["event.flock_scattered"] = ["figure"],
        ["event.granary_shut"] = ["civ", "figure"],
    };

    /// <summary>Events whose own words say that two people became friends.</summary>
    private static readonly string[] TellsFriendship = ["event.befriended", "event.blackmail_ended", "event.feast"];

    private Ties? _ties;
    private TaleFinder? _finder;

    internal Ties Ties => _ties ??= new Ties(Facts);

    private TaleFinder Finder => _finder ??= new TaleFinder(Facts, Ties);

    /// <summary>The best tales of the chronicle, at most so many. A quiet world may have none.</summary>
    public IReadOnlyList<Tale> FindTales(int count) => Finder.Find(count);

    public string TitleOf(Tale tale) => Capitalize(Phrases.Fill("tale.kind_" + tale.Kind.ToString().ToLowerInvariant(), ("name", Display("figure", tale.Hero))));

    /// <summary>Who the hero is and what they want, in one line.</summary>
    public string Summarize(Tale tale)
    {
        string wants = WantsOf(tale);
        string who = TitleOf(Facts.Get("figure", tale.Hero));
        return wants == "" ? who : $"{who}\n{Phrases.Fill("legends.field", ("label", Phrases["legends.goal"]), ("value", wants))}";
    }

    public TaleText Tell(Tale tale)
    {
        Fact hero = Facts.Get("figure", tale.Hero);
        List<string> about = [TitleOf(hero)];
        void AddField(string label, string value)
        {
            if (value != "")
            {
                about.Add(Phrases.Fill("legends.field", ("label", Phrases[label]), ("value", value)));
            }
        }
        AddField("legends.raised_among", UpbringingOf(hero));
        AddField("legends.learned_work", WorkOf(hero));
        AddField("legends.character", CharacterOf(hero));
        AddField("legends.goal", WantsOf(tale));
        AddField("portrait.label", PortraitOf(hero));

        string[] scenes = TellScenes(tale);
        TalePart Part(string heading, int from, int to) =>
            new(Phrases[heading], [.. Enumerable.Range(from, Math.Max(0, to - from)).Select(i => (scenes[i], (int?)tale.Scenes[i].Number("event_id")))]);
        TalePart[] parts =
        [
            new(Phrases["tale.cast"], [.. tale.Cast.Select(c => (IntroduceTo(tale, c), (int?)null))]),
            Part("tale.beginning", 0, tale.Turn),
            Part("tale.turn", tale.Turn, tale.Turn + 1),
            Part("tale.consequences", tale.Turn + 1, tale.End + 1),
            Part(tale.Kind == TaleKind.Ascended ? "tale.on_throne" : "tale.aftermath", tale.End + 1, tale.Epilogue),
            Part("tale.epilogue", tale.Epilogue, tale.Scenes.Count),
            new(Phrases["tale.open"], [.. OpenEndsOf(tale).Distinct().Take(MostOpenEnds).Select(t => (t, (int?)null))]),
        ];
        return new TaleText(TitleOf(tale), about, [.. parts.Where(p => p.Lines.Count > 0)]);
    }

    /// <summary>How the people someone grew up with find their food, or "" if nobody knows.</summary>
    internal string UpbringingOf(Fact figure) => figure.TextOrNull("upbringing_key") is { } way
        ? Phrases[way.Replace("livelihood.", "upbringing.", StringComparison.Ordinal)] : "";

    /// <summary>What the hero set out for, in the order it came.</summary>
    private string WantsOf(Tale tale)
    {
        IEnumerable<string> wants = Facts.ChronicleOf(tale.Hero).Select(e => GoalIn(e, tale.Hero));
        string? last = Facts.Get("figure", tale.Hero).TextOrNull("goal_key");
        return Phrases.Join(wants.Append(last ?? "").Where(w => w != "").Distinct().Select(w => Phrases[w]));
    }

    /// <summary>What someone sets out for in an event, or "".</summary>
    private string GoalIn(Fact e, int figure) => WhoIs(e, "figure") != figure ? "" : e.Text("type") switch
    {
        "event.ambition" or "event.vow" => e.Json("params_json").GetProperty("goal_key").GetString()!,
        "event.plot_formed" or "event.rebellion" => "goal.rule",
        "event.oath_of_vengeance" => "goal.avenge",
        "event.path_taken" => "goal.ascend",
        _ => "",
    };

    /// <summary>"Starwind (spouse, rival; ambitious; died aged 40, year 5)".</summary>
    private string IntroduceTo(Tale tale, int other)
    {
        Fact figure = Facts.Get("figure", other);
        IEnumerable<string> ties = tale.Scenes.Select(s => Ties.Between(other, tale.Hero, s.Number("year")))
            .Where(t => t != Tie.None).Select(t => t == Tie.FormerFriend ? Tie.Rival : t).Distinct()
            .Select(t => Phrases["legends." + t.ToString().ToLowerInvariant()].ToLowerInvariant());
        if (Ties.InLawsBetween(other, tale.Hero, tale.Scenes[tale.End].Number("year")) is not null)
        {
            ties = ties.Prepend(Phrases["tale.inlaw"]);
        }
        string note = string.Join(Phrases["tale.note_sep"],
            ((string[])[Phrases.Join(ties), OfficeOf(other), WorkOf(figure), CharacterOf(figure), LifeOf(figure)]).Where(n => n != ""));
        return Capitalize(Phrases.Fill("legends.with_note", ("name", Display("figure", other)), ("note", note)));
    }

    /// <summary>The highest place someone held.</summary>
    private string OfficeOf(int figure) =>
        Facts["position_held"].Where(p => p.Number("figure_id") == figure).OrderBy(p => Offices.IsBelowThrone(p.Text("position_key"))).ThenBy(p => p.Text("position_key") != Offices.Regent)
            .ThenBy(p => p.Number("start_year")).FirstOrDefault() is { } office
            ? Phrases.Fill("legends.office", ("position", Phrases[office.Text("position_key")]), ("civ", Display("entity", office.Number("entity_id"))))
            : "";

    /// <summary>Each scene with the time since the one before, and with what the people in it were to each other.</summary>
    /// <param name="reader">Someone who has read other parts of the same story before.</param>
    /// <param name="news">Scenes that are not part of the story but happen beside it.</param>
    private string[] TellScenes(Tale tale, Reader? reader = null, HashSet<Fact>? news = null)
    {
        reader ??= new Reader();
        var texts = new string[tale.Scenes.Count];
        (HashSet<int> told, HashSet<(int, int, Known)> known) = (reader.Told, reader.Known);
        for (int i = 0; i < texts.Length; i++)
        {
            Fact scene = tale.Scenes[i];
            bool isFirst = i == 0 || i == tale.Turn || i == tale.End + 1 || i == tale.Epilogue;
            told.Add(scene.Number("event_id"));
            string date = isFirst ? DateOf(scene) : TimeSince(tale.Scenes[i - 1], scene);
            if (news?.Contains(scene) == true && date == Phrases["tale.then"])
            {
                date = Phrases["tale.same_month"]; // it does not follow from the scene before
            }
            bool isRepeated = DeedOf(scene) is { } deed && !reader.Deeds.Add(deed);
            List<string> sentences = [IsAgain(tale.Scenes, i) ? TellAgain(scene, date) : Tell(scene, date, isRepeated)];
            sentences.AddRange(TellVow(scene));
            if (Finder.HarmIn(scene) is var (by, to))
            {
                if (scene.Text("type") is "event.executed" or "event.exiled")
                {
                    sentences.Add(Sentence("tale.by_order", ("name", Display("figure", by))));
                }
                sentences.AddRange(ExplainTie(scene, by, to, told, known));
            }
            if (scene.Text("type") == "event.murdered" && Facts.CausesOf(scene).Any(c => c.Text("type") is "event.blackmail_ended" or "event.secret_kept" or "event.silence_weighed"))
            {
                sentences.Add(Sentence("tale.knew_too_much", ("name", Display("figure", WhoIs(scene, "figure")!.Value))));
            }
            if (scene.Text("type") is "event.slain_in_duel" or "event.duel_fought" && OneHandedIn(scene) is { } maimed)
            {
                sentences.Add(Sentence("tale.one_hand", ("name", Display("figure", maimed))));
            }
            // Who got what someone lost, if that is not a scene of its own.
            if (scene.Text("type") == "event.dismissed" && Facts.EffectsOf(scene).FirstOrDefault(e => e.Text("type") == "event.appointed") is { } successor
                && !tale.Scenes.Contains(successor) && told.Add(successor.Number("event_id")))
            {
                sentences.Add(Sentence("tale.office_went_to", ("name", Display("figure", WhoIs(successor, "figure")!.Value))));
            }
            if (!IsAgain(tale.Scenes, i))
            {
                sentences.AddRange(TellRivalry(scene));
            }
            if (scene.Text("type") is "event.married" or "event.befriended")
            {
                int[] pair = [.. Facts.ParticipantsOf(scene).Where(p => p.Text("kind") == "figure").Select(p => p.Number("ref_id"))];
                known.Add((pair.Min(), pair.Max(), Known.Tie));
            }
            else if (scene.Text("type") == "event.figure_born" && WhoIs(scene, "figure") is { } child)
            {
                known.UnionWith(Finder.PeopleIn(scene).Where(p => p != child).Select(p => (Math.Min(p, child), Math.Max(p, child), Known.Tie)));
            }
            else if (scene.Text("type") == "event.feast")
            {
                sentences.AddRange(TellPeace(scene));
            }
            else if (scene.Text("type") == "event.quarrel")
            {
                sentences.AddRange(ExplainQuarrel(scene));
            }
            else if (scene.Text("type") == "event.beast_slain")
            {
                sentences.AddRange(TellTerror(scene));
            }
            if (Finder.EchoIn(tale.Scenes, i) is var (first, year))
            {
                int years = scene.Number("year") - year;
                sentences.Add(years < 2 ? Sentence("tale.echo_soon", ("name", Display("figure", first)))
                    : Sentence("tale.echo", ("name", Display("figure", first)), ("years", years)));
            }
            if (Array.FindIndex([.. tale.Cast], c => IsIn(scene, c)) is >= 0 and var index && !IsIn(scene, tale.Hero)
                && scene.Text("type") != "event.god_remembers") // which says so itself
            {
                sentences.AddRange(TellTie(scene, tale.Cast[index], tale.Hero, known));
            }
            sentences.AddRange(TellNewFriend(scene, tale.Hero));
            texts[i] = sentences.Aggregate((a, b) => Phrases.Fill("tale.two_sentences", ("a", a), ("b", b)));
        }
        return texts;
    }

    /// <summary>How the earlier fights of the two in a duel went, so that a fight is a step in a story and not just one more.</summary>
    private IEnumerable<string> TellRivalry(Fact scene)
    {
        if (FightersIn(scene) is not var (winner, loser))
        {
            yield break;
        }
        (int Winner, int Loser)[] before = [.. Facts.ChronicleOf(winner).Where(e => e.Number("event_id") < scene.Number("event_id")).Select(FightersIn).OfType<(int, int)>()];
        int won = before.Count(f => f.Loser == loser);
        int lost = before.Count(f => f.Winner == loser);
        if (won + lost > 0)
        {
            string how = lost == 0 ? won == 1 ? "once" : "always" : won == 0 ? "turned" : "both";
            yield return Sentence("tale.fought_" + how, ("a", Display("figure", winner)), ("b", Display("figure", loser)), ("won", won), ("fights", won + lost));
        }
    }

    /// <summary>Who won and who lost a single combat. Null if a scene is something else.</summary>
    private (int Winner, int Loser)? FightersIn(Fact scene) => scene.Text("type") switch
    {
        "event.duel_fought" when WhoIs(scene, "figure") is { } winner && WhoIs(scene, "loser") is { } loser => (winner, loser),
        "event.slain_in_duel" when WhoIs(scene, "slayer") is { } winner && WhoIs(scene, "figure") is { } loser => (winner, loser),
        _ => null,
    };

    /// <summary>
    /// What set two people of a court against each other. It is in their characters, because those are what makes
    /// them fall out.
    /// </summary>
    private IEnumerable<string> ExplainQuarrel(Fact scene)
    {
        const int Apart = 55;
        const int Ambitious = 60;
        if (WhoIs(scene, "figure") is not { } one || WhoIs(scene, "other") is not { } two)
        {
            yield break;
        }
        int TraitOf(int figure, string trait) => Facts.Get("figure", figure).Json("traits_json").GetProperty(trait).GetInt32();
        (int High, int Low, int Gap) Compare(string trait)
        {
            int gap = TraitOf(one, trait) - TraitOf(two, trait);
            return gap >= 0 ? (one, two, gap) : (two, one, -gap);
        }
        (int High, int Low, int Gap) faith = Compare("piety");
        (int High, int Low, int Gap) courage = Compare("bravery");
        (int High, int Low, int Gap) hunger = Compare("ambition");
        (string Why, int High, int Low)? reason = faith.Gap >= Apart && faith.Gap >= courage.Gap ? ("faith", faith.High, faith.Low)
            : courage.Gap >= Apart ? ("courage", courage.High, courage.Low)
            : TraitOf(hunger.Low, "ambition") >= Ambitious ? ("both", hunger.High, hunger.Low)
            : TraitOf(hunger.High, "ambition") >= Ambitious ? ("ambition", hunger.High, hunger.Low)
            : null;
        if (reason is var (why, high, low))
        {
            yield return Sentence("tale.quarrel_" + why, ("a", Display("figure", high)), ("b", Display("figure", low)));
        }
    }

    /// <summary>What a monster had done before someone came for it.</summary>
    private IEnumerable<string> TellTerror(Fact scene)
    {
        if (WhoIs(scene, "figure") is not { } beast)
        {
            yield break;
        }
        Fact[] before = [.. Facts.EventsOf("figure", beast).Where(e => e.Number("event_id") < scene.Number("event_id"))];
        int deaths = before.Where(e => e.Text("type") == "event.beast_attack").Sum(e => e.Json("params_json").GetProperty("deaths").GetInt32());
        if (before.FirstOrDefault(e => e.Text("type") is "event.beast_arrived" or "event.beast_awakened") is { } arrival
            && scene.Number("year") - arrival.Number("year") is >= 2 and var years)
        {
            yield return deaths > 0 ? Sentence("tale.beast_terror", ("name", Display("figure", beast)), ("years", years), ("deaths", deaths))
                : Sentence("tale.beast_quiet", ("name", Display("figure", beast)), ("years", years));
        }
    }

    /// <summary>A friendship of the hero that began with a scene, if the scene does not say so itself and shows the two together.</summary>
    private IEnumerable<string> TellNewFriend(Fact scene, int hero)
    {
        if (!TellsFriendship.Contains(scene.Text("type")) && Facts["figure_link"].FirstOrDefault(l => l.Text("link_type") == "link.friend" && l.Number("figure_id") == hero
            && l.NumberOrNull("cause_event_id") == scene.Number("event_id")) is { } link && IsIn(scene, link.Number("other_figure_id")))
        {
            yield return Sentence("tale.friends_since", ("a", Display("figure", hero)), ("b", Display("figure", link.Number("other_figure_id"))));
        }
    }

    /// <summary>The same person has broken the same law against the same victim before, for the same reason.</summary>
    private bool IsAgain(IReadOnlyList<Fact> scenes, int index)
    {
        Fact scene = scenes[index];
        return scene.Text("type") == "event.law_broken" && scenes.Take(index).Any(s => s.Text("type") == "event.law_broken" && s.Text("params_json") == scene.Text("params_json")
            && ((string[])["figure", "victim"]).All(r => WhoIs(s, r) == WhoIs(scene, r)));
    }

    /// <summary>What a scene has in common with others that are the same to a reader. Null if each of its kind is told in full.</summary>
    private string? DeedOf(Fact scene)
    {
        // Each kind of famine has words of its own, but it is the same hunger.
        string type = scene.Text("type") == "event.famine" ? "event.famine" : TemplateOf(scene);
        if (!Recurring.TryGetValue(type, out string[]? roles))
        {
            return null;
        }
        IEnumerable<int> who = Facts.ParticipantsOf(scene).Where(p => roles.Length == 0 || roles.Contains(p.Text("role"))).Select(p => p.Number("ref_id"));
        return $"{type} {string.Join(' ', who.Order())}";
    }

    private string TellAgain(Fact scene, string date) => Capitalize(Phrases.Fill("tale.law_again",
        ("date", date), ("figure", Display("figure", WhoIs(scene, "figure")!.Value)), ("victim", Display("figure", WhoIs(scene, "victim")!.Value))));

    private int? WhoIs(Fact e, string role) =>
        Facts.ParticipantsOf(e).FirstOrDefault(p => p.Text("role") == role && p.Text("kind") == "figure")?.Number("ref_id");

    /// <summary>How long a vow took, or that someone died with it.</summary>
    private IEnumerable<string> TellVow(Fact scene)
    {
        if (scene.Text("type") is "event.vow_kept" or "event.vow_left" or "event.vow_lost"
            && Facts.CausesOf(scene).FirstOrDefault(c => c.Text("type") == "event.vow") is { } oath && scene.Number("year") - oath.Number("year") is >= 3 and var years)
        {
            yield return Sentence("tale.vow_years", ("years", years));
        }
        else if (WhoIs(scene, "figure") is { } figure && Facts.Get("figure", figure).NumberOrNull("death_event_id") == scene.Number("event_id") && Finder.VowOf(figure) is not null)
        {
            yield return Sentence("tale.vow_unkept", ("name", Display("figure", figure)));
        }
    }

    /// <summary>The winner of a duel, if the law had taken a hand of theirs before.</summary>
    private int? OneHandedIn(Fact duel)
    {
        string role = duel.Text("type") == "event.slain_in_duel" ? "slayer" : "figure";
        int winner = Facts.ParticipantsOf(duel).First(p => p.Text("role") == role).Number("ref_id");
        return Facts.ChronicleOf(winner).Any(e => e.Text("type") == "event.law_enforced" && e.Number("event_id") < duel.Number("event_id")
            && Facts.ParticipantsOf(e).Any(p => p.Text("role") == "figure" && p.Number("ref_id") == winner)
            && e.Json("params_json").GetProperty("variant").GetString() is "hand" or "last_hand") ? winner : null;
    }

    /// <summary>For how long two people were enemies when a feast ended it.</summary>
    private IEnumerable<string> TellPeace(Fact feast)
    {
        int year = feast.Number("year");
        int[] pair = [.. Facts.ParticipantsOf(feast).Where(p => p.Text("kind") == "figure").Select(p => p.Number("ref_id"))];
        if (pair is [var a, var b] && Ties.RivalryOf(a, b, year) is { } enmity && enmity.NumberOrNull("end_year") == year && year - enmity.Number("start_year") is >= 2 and var years)
        {
            yield return Sentence("tale.enmity_lasted", ("years", years));
        }
    }

    /// <summary>What two people were to each other, unless they were nothing or the reader knows.</summary>
    private IEnumerable<string> TellTie(Fact scene, int a, int b, HashSet<(int, int, Known)> known)
    {
        Tie tie = Ties.Between(a, b, scene.Number("year"));
        // An enmity can begin while the friendship is still on record. From then on it is over for the reader.
        if (tie == Tie.Friend && Ties.RivalryOf(a, b, scene.Number("year"))?.NumberOrNull("cause_event_id") is { } enmity
            && enmity < scene.Number("event_id") && enmity > (Ties.FriendshipOf(a, b, scene.Number("year"))?.NumberOrNull("cause_event_id") ?? 0))
        {
            tie = Tie.FormerFriend;
        }
        if (tie is not (Tie.None or Tie.Rival) && known.Add((Math.Min(a, b), Math.Max(a, b), Known.Tie)))
        {
            yield return Sentence("tale.were_" + tie.ToString().ToLowerInvariant(), ("a", Display("figure", a)), ("b", Display("figure", b)));
        }
        if (Ties.InLawsBetween(a, b, scene.Number("year")) is var (married, kin, blood, other) && known.Add((Math.Min(a, b), Math.Max(a, b), Known.InLaws)))
        {
            known.Add((Math.Min(kin, other), Math.Max(kin, other), Known.Tie));
            yield return Sentence("tale.inlaw_" + blood.ToString().ToLowerInvariant(),
                ("a", Display("figure", married)), ("kin", Display("figure", kin)), ("b", Display("figure", other)));
        }
    }

    /// <summary>What stood between two people when one did the other harm.</summary>
    private IEnumerable<string> ExplainTie(Fact scene, int by, int to, HashSet<int> told, HashSet<(int, int, Known)> known)
    {
        foreach (string tie in TellTie(scene, by, to, known))
        {
            yield return tie;
        }
        // Why they were enemies, unless the reader has just seen it. An office that someone got does not say who had hoped for it.
        if (Ties.RivalryOf(by, to, scene.Number("year"))?.NumberOrNull("cause_event_id") is not { } id
            || id >= scene.Number("event_id") || (!told.Add(id) && Facts.Get("event", id).Text("type") != "event.appointed") || !known.Add((Math.Min(by, to), Math.Max(by, to), Known.Enmity)))
        {
            yield break;
        }
        Fact cause = Facts.Get("event", id);
        if (cause.Number("year") == scene.Number("year") && cause.Number("month") == scene.Number("month"))
        {
            yield break; // part of the same quarrel, and no old story
        }
        if (cause.Text("type") == "event.appointed")
        {
            // Someone else had hoped for the office.
            int chosen = Facts.ParticipantsOf(cause).First(p => p.Text("role") == "figure").Number("ref_id");
            if (chosen == by || chosen == to)
            {
                int realm = Facts.ParticipantsOf(cause).First(p => p.Text("role") == "civ").Number("ref_id");
                if (Ties.RulerOf(realm, scene.Number("year")) == chosen)
                {
                    yield break; // Nobody grudges a ruler the office they had before.
                }
                int passedOver = chosen == by ? to : by;
                string position = cause.Json("params_json").GetProperty("position_key").GetString()!;
                yield return Sentence("tale.envy",
                    ("a", Display("figure", passedOver)), ("b", Display("figure", chosen)), ("position", Phrases[position]));
                if (Ties.HeldBefore(passedOver, position, realm, cause.Number("year")) is var (kin, tie) && kin != chosen
                    && known.Add((passedOver, kin, Known.Office)))
                {
                    yield return Sentence("tale.office_" + tie.ToString().ToLowerInvariant(), ("a", Display("figure", passedOver)), ("kin", Display("figure", kin)));
                }
                yield break;
            }
        }
        yield return Sentence(scene.Number("year") - cause.Number("year") < 3 ? "tale.new_enmity" : "tale.old_enmity", ("a", Display("figure", by)), ("b", Display("figure", to)));
        yield return Tell(cause);
    }

    private bool IsIn(Fact e, int figure) => Facts.ParticipantsOf(e).Any(p => p.Text("kind") == "figure" && p.Number("ref_id") == figure);

    /// <summary>"Three months later". Before the chronicle nobody counted the months.</summary>
    private string TimeSince(Fact before, Fact e)
    {
        if (before.Number("year") < 1)
        {
            return DateOf(e);
        }
        int months = ((e.Number("year") - before.Number("year")) * 12) + e.Number("month") - before.Number("month");
        return months switch
        {
            <= 0 => Phrases["tale.then"],
            1 => Phrases["tale.month_later"],
            < 12 => Phrases.Fill("tale.months_later", ("months", months)),
            < 18 => Phrases["tale.year_later"],
            < 24 => Phrases["tale.almost_two_years_later"],
            _ => Phrases.Fill("tale.years_later", ("years", months / 12)),
        };
    }

    /// <summary>Secrets, lost relics, living enemies and tensions: where a new story can begin.</summary>
    internal IEnumerable<string> OpenEndsOf(Tale tale)
    {
        foreach (Fact murder in tale.Scenes.Where(s => s.Text("type") == "event.murdered"))
        {
            // The death of someone who knew a secret also leads to news about that older secret, so the deed has to be the first cause.
            Fact[] later = [.. Facts.EffectsOf(murder).Where(e => Facts.CausesOf(e).Min(c => c.Number("event_id")) == murder.Number("event_id"))];
            if (later.Any(e => e.Text("type") is "event.murder_discovered" or "event.secret_told" or "event.confessed" or "event.truth_told"))
            {
                continue;
            }
            (string, Word) victim = ("name", Display("figure", WhoIs(murder, "figure")!.Value));
            int? knower = later.LastOrDefault(e => e.Text("type") is "event.secret_learned" or "event.secret_passed") is { } learned ? WhoIs(learned, "figure") : null;
            yield return knower is null ? Sentence("tale.secret_murder", victim)
                : Sentence(Facts.Get("figure", knower.Value).Has("death_year") ? "tale.secret_grave" : "tale.secret_known", victim, ("knower", Display("figure", knower.Value)));
        }
        foreach (Fact blame in tale.Scenes.Where(s => s.Text("type") == "event.wrongly_blamed" && !Facts.EffectsOf(s).Any(e => e.Text("type") == "event.name_cleared")))
        {
            yield return Sentence("tale.still_blamed", ("name", Display("figure", WhoIs(blame, "figure")!.Value)), ("victim", Display("figure", WhoIs(blame, "victim")!.Value)));
        }
        foreach (int sworn in tale.Cast.Prepend(tale.Hero).Where(c => !Facts.Get("figure", c).Has("death_year") && Finder.VowOf(c) is not null))
        {
            yield return Sentence("tale.vow_open", ("name", Display("figure", sworn)));
        }
        HashSet<(string, int)> subjects = [("figure", tale.Hero), .. tale.Cast.Select(c => ("figure", c))];
        int[] relics = [.. tale.Scenes.SelectMany(Facts.ParticipantsOf).Where(p => p.Text("kind") == "artifact").Select(p => p.Number("ref_id")).Distinct()];
        subjects.UnionWith(relics.Select(r => ("artifact", r)));
        var toldRelics = new HashSet<int>();
        List<int[]> toldPeople = [];
        foreach (Fact seed in Facts["story_seed"].Where(s => !IsResolved(s)
            && Facts.PartiesOf(s).Any(p => subjects.Contains((p.Text("kind"), p.Number("ref_id"))))))
        {
            toldRelics.UnionWith(Facts.PartiesOf(seed).Where(p => p.Text("kind") == "artifact").Select(p => p.Number("ref_id")));
            toldPeople.Add([.. Facts.PartiesOf(seed).Where(p => p.Text("kind") == "figure").Select(p => p.Number("ref_id"))]);
            yield return TellSeed(seed);
        }
        int[] living = [.. tale.Cast.Prepend(tale.Hero).Where(c => !Facts.Get("figure", c).Has("death_year"))];
        for (int i = 0; i < living.Length; i++)
        {
            foreach (int other in living.Skip(i + 1).Where(o => Ties.RivalryOf(living[i], o, Facts.EndYear) is { } r && !r.Has("end_year")
                && !toldPeople.Any(p => p.Contains(living[i]) && p.Contains(o))))
            {
                yield return Sentence("tale.still_enemies", ("a", Display("figure", Math.Min(living[i], other))), ("b", Display("figure", Math.Max(living[i], other))));
            }
        }
        foreach (Fact relic in relics.Except(toldRelics).Select(r => Facts.Get("artifact", r)))
        {
            (string, Word) name = ("artifact", Display("artifact", relic.Number("artifact_id")));
            yield return relic.TextOrNull("holder_kind") is { } kind && relic.NumberOrNull("holder_id") is { } holder
                ? Sentence(kind == "site" ? "tale.relic_lies" : "tale.relic_held", name, ("holder", Display(kind, holder)))
                : Sentence("tale.relic_lost", name);
        }
    }
}
