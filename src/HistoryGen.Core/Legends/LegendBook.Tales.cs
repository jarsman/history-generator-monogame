using System.Text.Json;
using HistoryGen.Core.Chronicles;

namespace HistoryGen.Core.Legends;

/// <summary>A tale in words.</summary>
/// <param name="About">Who the hero is, what they are like and what they want.</param>
public sealed record TaleText(string Title, IReadOnlyList<string> About, IReadOnlyList<TalePart> Parts);

/// <param name="Lines">Each with the event it tells, if it tells one.</param>
public sealed record TalePart(string Heading, IReadOnlyList<(string Text, int? Event)> Lines);

/// <summary>The stories that lie in the history, told from their beginning to what they left behind.</summary>
public sealed partial class LegendBook
{
    private const int MostOpenEnds = 5;

    private Ties? _ties;
    private TaleFinder? _finder;

    private Ties Ties => _ties ??= new Ties(Facts);

    private TaleFinder Finder => _finder ??= new TaleFinder(Facts, Ties);

    /// <summary>The best tales of the chronicle, at most so many. A quiet world may have none.</summary>
    public IReadOnlyList<Tale> FindTales(int count) => Finder.Find(count);

    public string TitleOf(Tale tale) => Capitalize(Phrases.Fill("tale.kind_" + tale.Kind.ToString().ToLowerInvariant(), ("name", Display("figure", tale.Hero))));

    /// <summary>Who the hero is and what they want, in one line.</summary>
    public string Summarize(Tale tale)
    {
        string wants = WantsOf(tale);
        return Phrases.Join(((string[])[TitleOf(Facts.Get("figure", tale.Hero)), wants == "" ? "" : Phrases.Fill("legends.field", ("label", Phrases["legends.goal"]), ("value", wants))])
            .Where(t => t != ""));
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
        AddField("legends.character", CharacterOf(hero));
        AddField("legends.goal", WantsOf(tale));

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
        // In a plot or an ambition the figure is the one who has it.
        bool IsHero(Fact e) => Facts.ParticipantsOf(e).Any(p => p.Text("role") == "figure" && p.Text("kind") == "figure" && p.Number("ref_id") == tale.Hero);
        IEnumerable<string> wants = Facts.ChronicleOf(tale.Hero).Where(IsHero).Select(e => e.Text("type") switch
        {
            "event.ambition" => e.Json("params_json").GetProperty("goal_key").GetString()!,
            "event.plot_formed" or "event.rebellion" => "goal.rule",
            "event.oath_of_vengeance" => "goal.avenge",
            "event.path_taken" => "goal.ascend",
            _ => "",
        });
        string? last = Facts.Get("figure", tale.Hero).TextOrNull("goal_key");
        return Phrases.Join(wants.Append(last ?? "").Where(w => w != "").Distinct().Select(w => Phrases[w]));
    }

    /// <summary>"Starwind (spouse, rival; ambitious; died aged 40, year 5)".</summary>
    private string IntroduceTo(Tale tale, int other)
    {
        Fact figure = Facts.Get("figure", other);
        IEnumerable<string> ties = tale.Scenes.Select(s => Ties.Between(other, tale.Hero, s.Number("year")))
            .Where(t => t != Tie.None).Select(t => t == Tie.FormerFriend ? Tie.Rival : t).Distinct()
            .Select(t => Phrases["legends." + t.ToString().ToLowerInvariant()].ToLowerInvariant());
        string note = string.Join(Phrases["tale.note_sep"],
            ((string[])[Phrases.Join(ties), OfficeOf(other), CharacterOf(figure), LifeOf(figure)]).Where(n => n != ""));
        return Capitalize(Phrases.Fill("legends.with_note", ("name", Display("figure", other)), ("note", note)));
    }

    /// <summary>The highest place someone held.</summary>
    private string OfficeOf(int figure) =>
        Facts["position_held"].Where(p => p.Number("figure_id") == figure).OrderBy(p => Offices.IsBelowThrone(p.Text("position_key"))).ThenBy(p => p.Text("position_key") != Offices.Regent)
            .ThenBy(p => p.Number("start_year")).FirstOrDefault() is { } office
            ? Phrases.Fill("legends.office", ("position", Phrases[office.Text("position_key")]), ("civ", Display("entity", office.Number("entity_id"))))
            : "";

    /// <summary>Each scene with the time since the one before, and with what the people in it were to each other.</summary>
    private string[] TellScenes(Tale tale)
    {
        var texts = new string[tale.Scenes.Count];
        var told = new HashSet<int>();
        // Ties and enmities the reader knows of, each pair with the lower id first.
        var known = new HashSet<(int, int, bool IsEnmity)>();
        for (int i = 0; i < texts.Length; i++)
        {
            Fact scene = tale.Scenes[i];
            bool isFirst = i == 0 || i == tale.Turn || i == tale.End + 1 || i == tale.Epilogue;
            told.Add(scene.Number("event_id"));
            List<string> sentences = [Tell(scene, isFirst ? DateOf(scene) : TimeSince(tale.Scenes[i - 1], scene))];
            if (Finder.HarmIn(scene) is var (by, to))
            {
                if (scene.Text("type") is "event.executed" or "event.exiled")
                {
                    sentences.Add(Sentence("tale.by_order", ("name", Display("figure", by))));
                }
                sentences.AddRange(ExplainTie(scene, by, to, told, known));
            }
            else if (scene.Text("type") is "event.married" or "event.befriended")
            {
                int[] pair = [.. Facts.ParticipantsOf(scene).Where(p => p.Text("kind") == "figure").Select(p => p.Number("ref_id"))];
                known.Add((pair.Min(), pair.Max(), false));
            }
            else if (scene.Text("type") == "event.feast")
            {
                sentences.AddRange(TellPeace(scene));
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
            texts[i] = sentences.Aggregate((a, b) => Phrases.Fill("tale.two_sentences", ("a", a), ("b", b)));
        }
        return texts;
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
    private IEnumerable<string> TellTie(Fact scene, int a, int b, HashSet<(int, int, bool IsEnmity)> known)
    {
        Tie tie = Ties.Between(a, b, scene.Number("year"));
        if (tie is not (Tie.None or Tie.Rival) && known.Add((Math.Min(a, b), Math.Max(a, b), false)))
        {
            yield return Sentence("tale.were_" + tie.ToString().ToLowerInvariant(), ("a", Display("figure", a)), ("b", Display("figure", b)));
        }
    }

    /// <summary>What stood between two people when one did the other harm.</summary>
    private IEnumerable<string> ExplainTie(Fact scene, int by, int to, HashSet<int> told, HashSet<(int, int, bool IsEnmity)> known)
    {
        foreach (string tie in TellTie(scene, by, to, known))
        {
            yield return tie;
        }
        // Why they were enemies, unless the reader has just seen it.
        if (Ties.RivalryOf(by, to, scene.Number("year"))?.NumberOrNull("cause_event_id") is not { } id
            || id >= scene.Number("event_id") || !told.Add(id) || !known.Add((Math.Min(by, to), Math.Max(by, to), true)))
        {
            yield break;
        }
        Fact cause = Facts.Get("event", id);
        if (cause.Text("type") == "event.appointed")
        {
            // Someone else had hoped for the office.
            int chosen = Facts.ParticipantsOf(cause).First(p => p.Text("role") == "figure").Number("ref_id");
            if (chosen == by || chosen == to)
            {
                yield return Sentence("tale.envy",
                    ("a", Display("figure", chosen == by ? to : by)), ("b", Display("figure", chosen)),
                    ("position", Phrases[cause.Json("params_json").GetProperty("position_key").GetString()!]));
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
            < 24 => Phrases["tale.year_later"],
            _ => Phrases.Fill("tale.years_later", ("years", months / 12)),
        };
    }

    /// <summary>Secrets, lost relics, living enemies and tensions: where a new story can begin.</summary>
    private IEnumerable<string> OpenEndsOf(Tale tale)
    {
        foreach (Fact murder in tale.Scenes.Where(s => s.Text("type") == "event.murdered"
            && !Facts.EffectsOf(s).Any(e => e.Text("type") == "event.murder_discovered")))
        {
            yield return Sentence("tale.secret_murder", ("name", Display(Facts.ParticipantsOf(murder).First(p => p.Text("role") == "figure"))));
        }
        HashSet<(string, int)> subjects = [("figure", tale.Hero), .. tale.Cast.Select(c => ("figure", c))];
        int[] relics = [.. tale.Scenes.SelectMany(Facts.ParticipantsOf).Where(p => p.Text("kind") == "artifact").Select(p => p.Number("ref_id")).Distinct()];
        subjects.UnionWith(relics.Select(r => ("artifact", r)));
        var toldRelics = new HashSet<int>();
        foreach (Fact seed in Facts["story_seed"].Where(s => !IsResolved(s)
            && Facts.PartiesOf(s).Any(p => subjects.Contains((p.Text("kind"), p.Number("ref_id"))))))
        {
            toldRelics.UnionWith(Facts.PartiesOf(seed).Where(p => p.Text("kind") == "artifact").Select(p => p.Number("ref_id")));
            yield return TellSeed(seed);
        }
        int[] living = [.. tale.Cast.Prepend(tale.Hero).Where(c => !Facts.Get("figure", c).Has("death_year"))];
        for (int i = 0; i < living.Length; i++)
        {
            foreach (int other in living.Skip(i + 1).Where(o => Ties.RivalryOf(living[i], o, Facts.EndYear) is { } r && !r.Has("end_year")))
            {
                yield return Sentence("tale.still_enemies", ("a", Display("figure", living[i])), ("b", Display("figure", other)));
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
