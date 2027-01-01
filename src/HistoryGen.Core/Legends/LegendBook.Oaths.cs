namespace HistoryGen.Core.Legends;

/// <summary>The stories of old oaths, over centuries.</summary>
public sealed partial class LegendBook
{
    /// <summary>Whoever dies so soon after holding to an oath is followed to the end.</summary>
    private const int SoonAfter = 2;

    private OathFinder Oaths => _finders.Oaths;

    /// <summary>The oaths that mattered for a century or more. Short histories have none, and many long ones too.</summary>
    public IReadOnlyList<OathStory> FindOaths() => Oaths.Find();

    /// <summary>It is named after the two who swore it first. An oath sworn again may only name them when it is kept or broken.</summary>
    public string TitleOf(OathStory story)
    {
        Fact sworn = story.Origin.Concat(story.Kept).Append(story.Broken).OfType<Fact>()
            .FirstOrDefault(e => Facts.ParticipantsOf(e).Any(p => p.Text("role") == "first")) ?? story.Oath;
        return Sentence("oath.title", [.. Facts.ParticipantsOf(sworn).Where(p => p.Text("role") is "first" or "second").Select(p => (p.Text("role"), (Word)Display(p)))]);
    }

    /// <summary>Between whom it was and when, in one line.</summary>
    public string Summarize(OathStory story) => Sentence("oath.about", ("a", Display("entity", story.Realms.Keeper)),
        ("b", Display("entity", story.Realms.Other)), ("term", TermOf(story.Years.From, story.Years.To)));

    public TaleText Tell(OathStory story)
    {
        var parts = new List<TalePart> { new(Phrases["tale.beginning"], [.. story.Origin.Select(Line)]) };
        parts.AddRange(story.Kept.Select(k => new TalePart(HeadingOf("oath.kept", k), [.. WithReasons(k).Select(Line), .. DeathsAfter(k).Select(Line)])));
        if (story.Broken is { } broken)
        {
            parts.Add(new(HeadingOf("oath.broken", broken), [.. WithReasons(broken).Select(Line), .. TellBreaker(story, broken)]));
            (string, int?)[] after = [.. TellWars(story), .. TellHunger(story, broken), .. TellFalls(story)];
            if (after.Length > 0)
            {
                parts.Add(new(Phrases["oath.after"], after));
            }
        }
        parts.Add(new(Phrases["oath.today"], [(TellToday(story), null)]));
        return new TaleText(TitleOf(story), [Summarize(story)], parts);
    }

    private (string, int?) Line(Fact e) => (Tell(e), e.Number("event_id"));

    private string HeadingOf(string key, Fact e) => Sentence(key, ("year", YearOf(e.Number("year"))));

    /// <summary>What happened, after the hunger, the war or the refusal that led to it.</summary>
    private Fact[] WithReasons(Fact e) =>
        [.. Facts.CausesOf(e).SelectMany(c => c.Text("type") == "event.grain_refused" ? Facts.CausesOf(c).Append(c) : [c])
            .Where(c => c.Text("type") is "event.famine" or "event.grain_refused" or "event.war_declared").Distinct().OrderBy(c => c.Number("event_id")), e];

    private IEnumerable<Fact> DeathsAfter(Fact e) => Finder.PeopleIn(e).Select(p => Facts.Get("figure", p).NumberOrNull("death_event_id")).OfType<int>()
        .Where(id => id > e.Number("event_id")).Order().Select(id => Facts.Get("event", id)).Where(d => d.Number("year") - e.Number("year") <= SoonAfter);

    /// <summary>What makes the breaking worse: whom the oath had fed, who had held to it before, and that it had kept the peace.</summary>
    private IEnumerable<(string, int?)> TellBreaker(OathStory story, Fact broken)
    {
        int? breaker = WhoIs(broken, "figure");
        if (story.Kept.LastOrDefault(k => k.Text("type") == "event.grain_given" && WhoIs(k, "asker") == breaker) is { } fed)
        {
            yield return (Sentence("oath.was_fed", ("name", Display("figure", breaker!.Value)), ("year", YearOf(fed.Number("year")))), fed.Number("event_id"));
        }
        if (story.Kept.LastOrDefault(k => WhoIs(k, "figure") == breaker) is { } before)
        {
            yield return (Sentence("oath.was_keeper", ("name", Display("figure", breaker!.Value)), ("year", YearOf(before.Number("year")))), before.Number("event_id"));
        }
        if (story.Wars.Count > 0 && !Oaths.WarsBetween(story.Realms).Any(w => w.Number("event_id") < story.Wars[0].Number("event_id")))
        {
            yield return (Sentence("oath.no_war", ("a", Display("entity", story.Realms.Keeper)), ("b", Display("entity", story.Realms.Other))), null);
        }
    }

    private IEnumerable<(string, int?)> TellWars(OathStory story)
    {
        // The one that broke it has been told.
        if (story.Wars.FirstOrDefault(w => w.Number("event_id") > story.Broken!.Number("event_id")) is { } next)
        {
            yield return Line(next);
        }
        if (story.Wars.Count < 2)
        {
            yield break;
        }
        yield return (Sentence("oath.wars", ("a", Display("entity", story.Realms.Keeper)), ("b", Display("entity", story.Realms.Other)),
            ("count", story.Wars.Count), ("year", YearOf(story.Wars[^1].Number("year")))), story.Wars[^1].Number("event_id"));
        int[] wars = [.. story.Wars.Select(w => w.NumberOrNull("collection_id")).OfType<int>()];
        Fact[] battles = [.. Facts["event"].Where(e => e.Text("type") == "event.battle" && e.NumberOrNull("collection_id") is { } id && wars.Contains(id))];
        if (battles.Length > 1)
        {
            yield return (Sentence("oath.fallen", ("deaths", Phrases.Number(battles.Sum(b => NumberIn(b, "casualties"))))), null);
            yield return Line(battles.MaxBy(b => NumberIn(b, "casualties"))!);
        }
    }

    /// <summary>How often each of the two went hungry after that, and whether the other sent food.</summary>
    private IEnumerable<(string, int?)> TellHunger(OathStory story, Fact broken)
    {
        // Nobody can send food to a realm that is gone, or from one.
        int end = ((int[])[story.Realms.Keeper, story.Realms.Other]).Min(r => Facts.Get("entity", r).NumberOrNull("ended_event_id") ?? int.MaxValue);
        Fact[] later = [.. Facts.ChronicleEvents.Where(e => e.Number("event_id") > broken.Number("event_id") && e.Number("event_id") < end)];
        foreach ((int hungry, int other) in ((int, int)[])[(story.Realms.Keeper, story.Realms.Other), (story.Realms.Other, story.Realms.Keeper)])
        {
            Fact[] famines = [.. later.Where(e => e.Text("type") == "event.famine" && Oaths.EntityIn(e, "civ") == hungry)];
            if (famines.Length == 0)
            {
                continue;
            }
            Fact? gift = Array.Find(later, e => e.Text("type") == "event.grain_given" && Oaths.EntityIn(e, "civ") == other && Oaths.EntityIn(e, "to") == hungry);
            yield return (Sentence((famines.Length == 1 ? "oath.hunger_once" : "oath.hunger") + (gift is null ? "_alone" : ""),
                ("a", Display("entity", hungry)), ("b", Display("entity", other)), ("count", famines.Length), ("year", YearOf(famines[0].Number("year"))),
                ("deaths", Phrases.Number(famines.Sum(f => NumberIn(f, "deaths"))))), famines.Length == 1 ? famines[0].Number("event_id") : null);
            if (gift is not null)
            {
                yield return Line(gift);
            }
        }
    }

    private IEnumerable<(string, int?)> TellFalls(OathStory story) => ((int[])[story.Realms.Keeper, story.Realms.Other])
        .Select(r => Facts.Get("entity", r).NumberOrNull("ended_event_id")).OfType<int>().Distinct().Order().Select(id => Line(Facts.Get("event", id)));

    private string TellToday(OathStory story)
    {
        bool IsGone(int realm) => Facts.Get("entity", realm).Has("ended_event_id");
        (int keeper, int other) = story.Realms;
        string key = (IsGone(keeper), IsGone(other)) switch
        {
            (true, true) => "oath.both_gone",
            (true, false) or (false, true) => "oath.one_left",
            _ => story.Broken is null ? "oath.holds" : "oath.is_broken",
        };
        // If only one is left, it is told first.
        (int a, int b) = IsGone(keeper) ? (other, keeper) : (keeper, other);
        return Sentence(key, ("a", Display("entity", a)), ("b", Display("entity", b)));
    }

    private static int NumberIn(Fact e, string detail) => e.Json("params_json").TryGetProperty(detail, out System.Text.Json.JsonElement value) ? value.GetInt32() : 0;
}
