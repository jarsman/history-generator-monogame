namespace HistoryGen.Core.Legends;

/// <summary>The stories of the ruling houses, one generation after another.</summary>
public sealed partial class LegendBook
{
    private SagaFinder? _sagas;

    /// <summary>The best stories of a house over generations, at most so many. Many worlds have none.</summary>
    public IReadOnlyList<Saga> FindSagas(int count) => (_sagas ??= new SagaFinder(Facts, Ties, Finder)).Find(count);

    public string TitleOf(Saga saga) => Sentence("saga.kind_" + NameOf(saga.Burden), ("dynasty", Display("dynasty", saga.House)), ("enemy", EnemyOf(saga)));

    /// <summary>Whom it is about and when, in one line.</summary>
    public string Summarize(Saga saga) => Sentence("saga.about", ("count", saga.Reigns.Count),
        ("civ", Display("entity", RealmOf(saga))), ("term", TermOf(saga.Reigns[0].Start, saga.Reigns[^1].End)));

    public TaleText Tell(Saga saga)
    {
        var parts = new List<TalePart>();
        List<(string, int?)> beginning = [.. saga.Origin.Select(e => (Tell(e), (int?)e.Number("event_id")))];
        if (LastBefore(saga) is { } last)
        {
            beginning.Add((Sentence("saga.before", ("name", Display("figure", saga.Reigns[0].Ruler)), ("dynasty", Display("dynasty", saga.House)),
                ("other", Display("figure", last))), null));
        }
        if (beginning.Count > 0)
        {
            parts.Add(new(Phrases["tale.beginning"], beginning));
        }
        for (int i = 0; i < saga.Reigns.Count; i++)
        {
            Reign reign = saga.Reigns[i];
            string name = Display("figure", reign.Ruler);
            string heading = Phrases.Fill("legends.with_note", ("name", WithMarks(false).Display("figure", reign.Ruler)), ("note", TermOf(reign.Start, reign.End)));
            string who = CharacterOf(Facts.Get("figure", reign.Ruler)) is { Length: > 0 } character
                ? Phrases.Fill("legends.with_note", ("name", name), ("note", character)) : name;
            List<(string, int?)> lines = [(Capitalize(i == 0 ? who : FollowOn(who, reign, saga.Reigns[i - 1])), null)];
            // A reign is told as a tale of its ruler.
            var tale = new Tale(reign.Ruler, TaleKind.Other, reign.Scenes, 0, reign.Scenes.Count - 1, reign.Scenes.Count, [], 0);
            lines.AddRange(TellScenes(tale).Select((t, s) => (t, (int?)reign.Scenes[s].Number("event_id"))));
            // There is no peace with a realm that is gone.
            bool isGone = reign.Part == BurdenPart.Free && saga.Enemy is { } enemy && Facts.Get("entity", enemy).NumberOrNull("ended_event_id") is { } fall
                && Facts.Get("event", fall).Number("year") <= reign.Start;
            lines.Add((Sentence(isGone ? "saga.feud_gone" : $"saga.{NameOf(saga.Burden)}_{reign.Part.ToString().ToLowerInvariant()}",
                ("name", name), ("dynasty", Display("dynasty", saga.House)), ("enemy", EnemyOf(saga))), null));
            parts.Add(new(Capitalize(heading), lines));
        }
        if (saga.Shadow is { } shadow)
        {
            parts.Add(TellShadow(shadow));
        }
        parts.Add(new(Phrases["saga.today"], [.. TellToday(saga)]));
        return new TaleText(TitleOf(saga), [Summarize(saga)], parts);
    }

    /// <summary>The last of the house on the throne before the story, which starts with the chronicle.</summary>
    private int? LastBefore(Saga saga) => Ties.ReignsOf(RealmOf(saga))
        .Where(r => r.NumberOrNull("end_year") <= saga.Reigns[0].Start && r.Number("figure_id") != saga.Reigns[0].Ruler
            && Facts.Get("figure", r.Number("figure_id")).NumberOrNull("dynasty_id") == saga.House)
        .MaxBy(r => r.Number("end_year"))?.Number("figure_id");

    /// <summary>The life of the one beside the throne.</summary>
    private TalePart TellShadow(Shadow shadow)
    {
        Fact figure = Facts.Get("figure", shadow.Figure);
        string note = string.Join(Phrases["tale.note_sep"], ((string[])[OfficeOf(shadow.Figure), CharacterOf(figure), LifeOf(figure)]).Where(n => n != ""));
        var tale = new Tale(shadow.Figure, TaleKind.Other, shadow.Scenes, 0, shadow.Scenes.Count - 1, shadow.Scenes.Count, [], 0);
        string[] scenes = TellScenes(tale);
        List<(string, int?)> lines =
        [
            (Capitalize(Phrases.Fill("legends.with_note", ("name", Display("figure", shadow.Figure)), ("note", note))), null),
            (Sentence("saga.shadow_knew", ("name", Display("figure", shadow.Figure)), ("rulers", Phrases.Join(shadow.Rulers.Select(r => Display("figure", r))))), null),
            // A scene may say so itself.
            .. shadow.Rulers.SelectMany(r => TellTie(shadow.Figure, r).Where(t => !Array.Exists(scenes, s => s.Contains(t, StringComparison.Ordinal)))).Select(t => (t, (int?)null)),
            .. scenes.Select((t, i) => (t, (int?)shadow.Scenes[i].Number("event_id"))),
        ];
        return new(Phrases.Fill("saga.shadow", ("name", WithMarks(false).Display("figure", shadow.Figure))), lines);
    }

    /// <summary>The blood or marriage between two people, if there is any.</summary>
    private IEnumerable<string> TellTie(int a, int b)
    {
        Tie tie = Ties.Between(a, b, Facts.EndYear);
        if (tie is Tie.Child or Tie.Parent or Tie.Sibling)
        {
            yield return Sentence("tale.were_" + tie.ToString().ToLowerInvariant(), ("a", Display("figure", a)), ("b", Display("figure", b)));
        }
    }

    /// <summary>How the curse on a house was lifted or died out, or null if it is on the house today.</summary>
    internal Fact? EndOfCurse(int house) => Facts.EventsOf("dynasty", house)
        .LastOrDefault(e => e.Text("type") is "event.oath_renewed" or "event.curse_ended" or "event.curse_returned") is { } last
        && last.Text("type") != "event.curse_returned" ? last : null;

    /// <summary>Who a ruler was to the one before.</summary>
    private string FollowOn(string who, Reign reign, Reign before)
    {
        Tie tie = Ties.Between(reign.Ruler, before.Ruler, reign.Start);
        string key = tie is Tie.Child or Tie.Parent or Tie.Sibling or Tie.Spouse ? "saga.as_" + tie.ToString().ToLowerInvariant() : "saga.as_kin";
        return Phrases.Fill(key, ("name", who), ("other", Display("figure", before.Ruler)));
    }

    /// <summary>What became of the house, and whether the burden is still there.</summary>
    private IEnumerable<(string, int?)> TellToday(Saga saga)
    {
        Fact house = Facts.Get("dynasty", saga.House);
        (string, Word) dynasty = ("dynasty", Display("dynasty", saga.House));
        (string, Word) civ = ("civ", Display("entity", RealmOf(saga)));
        bool rules = saga.Reigns[^1].End is null;
        yield return (rules
            ? Sentence("saga.rules", dynasty, civ, ("name", Display("figure", saga.Reigns[^1].Ruler)))
            : Sentence("saga.lost", dynasty, civ, ("year", YearOf(house.NumberOrNull("ended_year") ?? saga.Reigns[^1].End!.Value))), null);
        if (!rules && Facts["dynasty"].FirstOrDefault(d => d.Number("entity_id") == RealmOf(saga) && d.Number("dynasty_id") != saga.House
            && d.Number("founded_year") == house.NumberOrNull("ended_year"))?.NumberOrNull("founded_event_id") is { } id)
        {
            yield return (Tell(Facts.Get("event", id)), id);
        }
        bool isOver = saga.Burden switch
        {
            Burden.Curse => EndOfCurse(saga.House) is not null,
            Burden.Feud => !rules || saga.Reigns.Any(r => r.Part == BurdenPart.Ended) || Facts.Get("entity", saga.Enemy!.Value).Has("ended_event_id"),
            _ => !rules || saga.Reigns[^1].Part == BurdenPart.Carried,
        };
        if (!isOver)
        {
            yield return (Sentence("saga.open_" + NameOf(saga.Burden), dynasty, ("enemy", EnemyOf(saga))), null);
        }
    }

    private int RealmOf(Saga saga) => Facts.Get("dynasty", saga.House).Number("entity_id");

    private string EnemyOf(Saga saga) => saga.Enemy is { } enemy ? Display("entity", enemy) : "";

    private static string NameOf(Burden burden) => burden.ToString().ToLowerInvariant();

    internal string TermOf(int from, int? to) =>
        Phrases.Fill("legends.term", ("from", YearOf(from)), ("to", to is { } end ? YearOf(end) : Phrases["legends.now"]));
}
