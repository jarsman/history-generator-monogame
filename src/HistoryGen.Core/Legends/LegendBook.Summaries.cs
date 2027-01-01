using System.Text.Json;
using HistoryGen.Core.Chronicles;
using HistoryGen.Core.Definitions;
using HistoryGen.Core.History;

namespace HistoryGen.Core.Legends;

/// <summary>One person: who they were, and what they did.</summary>
/// <param name="Lines">Age, offices, friends, rivals and what they still want.</param>
public sealed record Life(string Title, IReadOnlyList<string> Lines, IReadOnlyList<string> Deeds);

/// <summary>How the world stands at the end, a line for each thing.</summary>
public sealed partial class LegendBook
{
    private static readonly string[] Traits = ["ambition", "bravery", "cruelty", "greed", "piety"];

    /// <summary>How many years the world has seen since the first pair, and how many of them are in each age.</summary>
    public IEnumerable<string> TellAges() =>
    [
        Phrases.Fill("ages.total", ("years", Phrases.Number(Facts.YearsSinceFirstPair(Facts.EndYear)))),
        .. Facts.Ages.Select(a => Phrases.Fill("legends.field", ("label", NameOf(a.Key)), ("value", SpanOf(a)))),
    ];

    public string NameOf(AgeKey age) => Phrases["age." + age.ToString().ToLowerInvariant()];

    /// <summary>"347 years, about 350 years ago to 50 years ago".</summary>
    public string SpanOf(Age age)
    {
        string from = age.Key == AgeKey.Chronicles
            ? Phrases.Fill("legends.year", ("year", 1))
            : AgoOf(age.Start, HistoryEvent.PrecisionOf(age.Start));
        string to = age.End == Facts.EndYear ? Phrases["legends.now"] : AgoOf(age.End, HistoryEvent.PrecisionOf(age.End));
        return Phrases.Join([Phrases.Fill("ages.length", ("years", Phrases.Number(age.Years))), Phrases.Fill("legends.term", ("from", from), ("to", to))]);
    }

    private string Nobody => Phrases["ui.vacant"];

    /// <summary>Of a living realm its seat, ruler, house and size. Of a fallen one, when it fell.</summary>
    /// <param name="only">Only this realm.</param>
    public IEnumerable<string> TellRealms(int? only = null)
    {
        Dictionary<int, int> rulers = OpenPositions(p => !Offices.IsBelowThrone(p));
        Dictionary<int, int> houses = LastBy(Facts["dynasty"].Where(d => !d.Has("ended_year")), "entity_id", "dynasty_id");
        ILookup<int?, Fact> sites = Facts["site"].ToLookup(s => s.NumberOrNull("owner_entity_id"));
        foreach (Fact realm in Facts.Realms.Where(r => only is null || r.Number("entity_id") == only))
        {
            int id = realm.Number("entity_id");
            (string, Word) name = ("civ", Display("entity", id));
            (string, Word) race = ("race", Phrases[realm.Text("race_key")]);
            yield return realm.NumberOrNull("ended_event_id") is { } end
                ? Sentence("ui.fallen_summary", name, race, ("date", DateOf(Facts.Get("event", end))))
                : Sentence("ui.realm_summary", name, race,
                    ("site", Display("site", realm.Number("capital_site_id"))),
                    ("ruler", Display("figure", rulers.GetValueOrDefault(id))),
                    ("dynasty", Display("dynasty", houses.GetValueOrDefault(id))),
                    ("sites", sites[id].Count()),
                    ("population", Phrases.Number(sites[id].Sum(PeopleOf))));
        }
    }

    /// <summary>Who holds the offices of each living realm.</summary>
    public IEnumerable<string> TellCourts(int? only = null)
    {
        Dictionary<int, int> rulers = OpenPositions(p => !Offices.IsBelowThrone(p));
        (string Role, Dictionary<int, int> Holders)[] offices =
        [
            ("marshal", OpenPositions(p => p == Offices.Marshal)), ("priest", OpenPositions(p => p == Offices.HighPriest)),
            ("champion", OpenPositions(p => p == Offices.Champion)), ("steward", OpenPositions(p => p == Offices.Steward)),
        ];
        foreach (int id in LivingRealmIds(only))
        {
            yield return Sentence("ui.court_line",
            [
                ("civ", Display("entity", id)),
                ("ruler", Display("figure", rulers.GetValueOrDefault(id))),
                .. offices.Select(o => (o.Role,
                    (Word)(o.Holders.TryGetValue(id, out int holder) ? Display("figure", holder) : Nobody))),
            ]);
        }
    }

    /// <summary>The treasury of each living realm, what it has to spare and what it lacks.</summary>
    public IEnumerable<string> TellTreasuries(int? only = null)
    {
        Dictionary<int, Fact> books = LastYearOf("realm_economy");
        ILookup<int, Fact> markets = Facts["market"].ToLookup(m => m.Number("entity_id"));
        foreach (int id in LivingRealmIds(only).Where(books.ContainsKey))
        {
            (string Good, int Supply, int Demand)[] goods =
                [.. markets[id].Select(m => (m.Text("good_key"), m.Number("supply"), m.Number("demand"))).Where(m => m.Item3 > 0)];
            yield return Sentence("ui.economy_line",
                ("civ", Display("entity", id)),
                ("treasury", Phrases.Number(books[id].Number("treasury"))),
                ("income", Phrases.Number(books[id].Number("income"))),
                ("expenses", Phrases.Number(books[id].Number("expenses"))),
                ("spare", MostOf(goods.Where(g => g.Supply > g.Demand).Select(g => (g.Good, g.Supply - g.Demand)))),
                ("short", MostOf(goods.Where(g => g.Supply < g.Demand && g.Supply * 2 <= g.Demand).Select(g => (g.Good, g.Demand - g.Supply)))));
        }
    }

    /// <summary>The great beasts in their lairs, and the bands of monsters still at large.</summary>
    public IEnumerable<string> TellWild()
    {
        var lairs = new Dictionary<int, int>();
        foreach (Fact e in Facts["event"].Where(e => e.Text("type") is "event.beast_arrived" or "event.beast_awakened"))
        {
            foreach (Fact beast in Facts.ParticipantsOf(e).Where(p => p.Text("role") == "beast"))
            {
                lairs[beast.Number("ref_id")] = e.Number("site_id");
            }
        }
        foreach (Fact beast in Facts["figure"].Where(f => Facts.IsBeast(f) && !f.Has("death_year")))
        {
            int id = beast.Number("figure_id");
            if (lairs.TryGetValue(id, out int lair))
            {
                yield return Sentence("ui.wild_beast", ("beast", Display("figure", id)), ("site", Display("site", lair)));
            }
        }
        foreach (Fact band in Facts["entity"].Where(e => e.Text("type") == "entity.band" && !e.Has("ended_event_id")))
        {
            JsonElement values = band.Json("values_json");
            (string, Word) name = ("band", Display("entity", band.Number("entity_id")));
            (string, Word) strength = ("strength", values.GetProperty("strength").GetInt32());
            yield return values.GetProperty("site") is { ValueKind: JsonValueKind.Number } nest
                ? Sentence("ui.wild_band_nest", name, strength, ("site", Display("site", nest.GetInt32())))
                : Sentence("ui.wild_band", name, strength);
        }
    }

    /// <summary>The disasters and plagues of the chronicle, and those that the gods turned away.</summary>
    public IEnumerable<string> TellDisasters() => Facts.ChronicleEvents
        .Where(e => e.Text("type") is "event.disaster" or "event.plague" or "event.site_destroyed"
            || (e.Text("type") == "event.miracle" && e.Text("params_json").Contains("disaster_spared", StringComparison.Ordinal)))
        .Select(Tell);

    /// <summary>Each faith that a living realm keeps: its gods, its realms and its holy places.</summary>
    public IEnumerable<string> TellFaiths()
    {
        Dictionary<int, Fact> last = LastYearOf("realm_faith");
        ILookup<int, Fact> followers = Facts.LivingRealms.Select(r => last.GetValueOrDefault(r.Number("entity_id"))).OfType<Fact>()
            .ToLookup(f => f.Number("faith_entity_id"));
        ILookup<int, Fact> holySites = Facts["holy_site"].ToLookup(h => h.Number("faith_entity_id"));
        foreach (Fact faith in Facts["entity"].Where(e => e.Text("type") == "entity.religion"))
        {
            int id = faith.Number("entity_id");
            if (!followers.Contains(id))
            {
                continue;
            }
            IEnumerable<JsonElement> gods = faith.Json("values_json").TryGetProperty("gods", out JsonElement list) ? list.EnumerateArray() : [];
            yield return Sentence("ui.faith_line",
                ("faith", Display("entity", id)),
                ("gods", Phrases.Join(gods.Select(g => TellGod(g.GetInt32())))),
                ("realms", Phrases.Join(followers[id].Select(f => Phrases.Fill("ui.follower_item",
                    ("civ", Display("entity", f.Number("entity_id"))),
                    ("devotion", f.Number("devotion")), ("favour", f.Number("favour")))))),
                ("holy", Phrases.Join(holySites[id].Select(TellHolySite).DefaultIfEmpty(Nobody))));
        }
    }

    /// <summary>Those who walked the path of ascension, and how far they came.</summary>
    public IEnumerable<string> TellCultivators()
    {
        foreach (Fact cultivator in Facts["cultivator"])
        {
            int id = cultivator.Number("figure_id");
            var values = new List<(string, Word)>
            {
                ("figure", Display("figure", id)),
                ("year", cultivator.Number("since_year")),
                ("stage", Phrases[cultivator.Text("stage_key")]),
            };
            if (Facts.Get("figure", id).NumberOrNull("death_year") is { } death)
            {
                values.Add(("death", death));
            }
            if (cultivator.NumberOrNull("god_entity_id") is { } god)
            {
                values.Add(("domain", DomainOf(Facts.Get("entity", god))));
            }
            yield return Sentence(cultivator.Text("state_key").Replace("cultivation.", "ui.cultivator_"), [.. values]);
        }
    }

    /// <summary>What each living realm knows, and the age it has reached.</summary>
    public IEnumerable<string> TellKnowledge(int? only = null)
    {
        TechRules rules = _definitions.Chronicle.Tech;
        ILookup<int, Fact> known = Facts["realm_tech"].ToLookup(t => t.Number("entity_id"));
        foreach (int id in LivingRealmIds(only).Where(known.Contains))
        {
            Technology[] technologies =
            [
                .. known[id].Select(t => (Year: t.Number("year"), Index: Array.FindIndex(rules.Techs, x => x.Key == t.Text("tech_key"))))
                    .Order().Select(t => rules.Techs[t.Index]),
            ];
            yield return Sentence("ui.tech_line",
                ("civ", Display("entity", id)),
                ("age", Phrases[rules.Ages[rules.AgeOf(technologies) - 1].Key]),
                ("list", Phrases.Join(technologies.Select(t => Phrases[t.Key]))));
        }
    }

    /// <summary>What the people of each living realm do: how many win food, and who the others are.</summary>
    public IEnumerable<string> TellWork(int? only = null)
    {
        const int Listed = 6;
        Occupation[] all = _definitions.Chronicle.Occupations.Occupations;
        ILookup<int, Fact> work = Facts["realm_occupation"].ToLookup(w => w.Number("entity_id"));
        foreach (int id in LivingRealmIds(only).Where(work.Contains))
        {
            (Occupation Occupation, int Workers, int Since)[] done =
            [
                .. work[id].Where(w => w.Number("workers") > 0)
                    .Select(w => (Array.Find(all, o => o.Key == w.Text("occupation_key"))!, w.Number("workers"), w.Number("since_year"))).OrderByDescending(w => w.Item2),
            ];
            if (done.Length == 0)
            {
                continue;
            }
            int hands = done.Sum(w => w.Workers);
            var food = done.Where(w => w.Occupation.Livelihood is not null).ToArray();
            if (food.Length == done.Length)
            {
                yield return Sentence("ui.work_line_food", ("civ", Display("entity", id)), ("food", Phrases[food[0].Occupation.Key]));
                continue;
            }
            yield return Sentence("ui.work_line",
                ("civ", Display("entity", id)),
                ("share", (int)(food.Sum(w => (long)w.Workers) * 100 / hands)),
                ("food", food.Length == 0 ? Nobody : Phrases[food[0].Occupation.Key]),
                ("list", Phrases.Join(done.Where(w => w.Occupation.Livelihood is null).Take(Listed).Select(w => Phrases[w.Occupation.Key]).DefaultIfEmpty(Nobody))),
                ("newest", done.Where(w => w.Occupation.Livelihood is null).OrderByDescending(w => w.Since).ThenByDescending(w => w.Occupation.Era).Select(w => Phrases[w.Occupation.Key]).FirstOrDefault(Nobody)));
        }
    }

    /// <summary>The work someone learned, or "" if they never did.</summary>
    internal string WorkOf(Fact figure) => figure.TextOrNull("occupation_key") is { } work ? Phrases[work.Replace("occupation.", "worker.", StringComparison.Ordinal)] : "";

    internal IReadOnlyList<Occupation> Occupations => _definitions.Chronicle.Occupations.Occupations;

    internal AscensionRules Ascension => _definitions.Chronicle.Ascension;

    /// <summary>The name of the age an occupation belongs to.</summary>
    internal string AgeOf(Occupation occupation) => Phrases[_definitions.Chronicle.Occupations.Ages[occupation.Era]];

    /// <summary>The trade routes of the chronicle, open and closed.</summary>
    public IEnumerable<string> TellTrade() => Facts["trade_route"].Select(r => Sentence(
        r.Has("end_year") ? "ui.trade_closed" : "ui.trade_open",
        ("good", Phrases[r.Text("good_key")]),
        ("from", Display("entity", r.Number("from_entity_id"))),
        ("civ", Display("entity", r.Number("to_entity_id"))),
        ("site", Display("site", r.Number("from_site_id"))),
        ("market", Display("site", r.Number("to_site_id"))),
        ("volume", r.Number("volume")),
        ("start", r.Number("start_year")),
        ("end", r.NumberOrNull("end_year") ?? 0)));

    /// <summary>The chronicle in one paragraph of numbers.</summary>
    public string TellChronicle()
    {
        Dictionary<string, int> counts = Facts.ChronicleEvents.CountBy(e => e.Text("type")).ToDictionary();
        int Count(params ReadOnlySpan<string> types)
        {
            int sum = 0;
            foreach (string type in types)
            {
                sum += counts.GetValueOrDefault("event." + type);
            }
            return sum;
        }
        // Only children of a ruling house are born in an event with a house.
        int births = Facts.ChronicleEvents.Where(e => e.Text("type") == "event.figure_born").SelectMany(Facts.ParticipantsOf)
            .Count(p => p.Text("role") == "figure" && Facts.Get("figure", p.Number("ref_id")).Has("dynasty_id"));
        Fact[] planted = [.. Facts["story_seed"].Where(s => s.Number("era") == 0)];
        return Phrases.Fill("ui.chronicle_summary",
            ("years", Facts.EndYear),
            ("wars", Count("war_declared")),
            ("rebellions", Count("rebellion")),
            ("battles", Count("battle", "rebel_victory", "rebel_defeat")),
            ("successions", Count("succeeded", "seized_throne", "dynasty_founded")),
            ("captured", Count("site_captured", "site_ceded", "site_sacked")),
            ("founded", Count("colony_founded", "site_resettled")),
            ("births", births),
            ("artifacts", Count("artifact_created")),
            ("resolved", planted.Count(IsResolved)),
            ("planted", planted.Length),
            ("new", Facts["story_seed"].Count - planted.Length));
    }

    /// <summary>The tensions the backstory left, each with what settled it.</summary>
    public IEnumerable<string> TellSeedOutcomes() => Facts["story_seed"].Where(s => s.Number("era") == 0).Select(seed =>
    {
        (string, Word) text = ("seed", TellSeed(seed));
        if (seed.NumberOrNull("resolved_event_id") is not { } id)
        {
            return Phrases.Fill("ui.seed_open", text, ("year", Facts.EndYear));
        }
        Fact e = Facts.Get("event", id);
        return Phrases.Fill("ui.seed_resolved", text, ("event", Tell(e)));
    });

    /// <summary>The tensions nobody has settled yet.</summary>
    public IEnumerable<string> TellOpenSeeds() => Facts["story_seed"].Where(s => !IsResolved(s)).Select(TellSeed);

    // People and places.

    /// <summary>The people who did the most in the chronicle, by the importance of their deeds and by their offices.</summary>
    public IEnumerable<int> NotableFigures(int count)
    {
        const int LeastDeeds = 4;
        const int OfficeScore = 40;
        ILookup<int, Fact> terms = Facts["position_held"].Where(IsInChronicle).ToLookup(p => p.Number("figure_id"));
        return Facts["figure"].Where(f => !Facts.IsBeast(f)).Select(f => f.Number("figure_id"))
            .Where(id => Facts.ChronicleOf(id).Count() >= LeastDeeds)
            .OrderByDescending(id => Facts.ChronicleOf(id).Sum(e => e.Number("importance")) + OfficeScore * terms[id].Count())
            .ThenBy(id => id).Take(count);
    }

    public Life TellLife(int id)
    {
        Fact figure = Facts.Get("figure", id);
        int born = figure.Number("birth_year");
        int? died = figure.NumberOrNull("death_year");
        var lines = new List<string>();
        if (died is null)
        {
            lines.Add(Phrases.Fill("ui.life_alive", ("year", Facts.EndYear), ("age", Facts.EndYear - born)));
        }
        else if (died >= 1)
        {
            // Who became a god is gone from the world, but not dead.
            bool ascended = Facts.Get("event", figure.Number("death_event_id")).Text("type") == "event.ascended";
            lines.Add(Phrases.Fill(ascended ? "ui.life_ascended" : "ui.life_dead", ("year", died.Value), ("age", died.Value - born)));
        }
        AddList(lines, "ui.life_offices", Facts["position_held"].Where(p => p.Number("figure_id") == id && IsInChronicle(p)).Select(p =>
            Phrases.Fill(p.Has("end_year") ? "ui.office_term" : "ui.office_term_open",
                ("position", Phrases[p.Text("position_key")]),
                ("civ", Display("entity", p.Number("entity_id"))),
                ("from", Math.Max(0, p.Number("start_year"))),
                ("to", p.NumberOrNull("end_year") ?? 0))));
        foreach ((string type, string heading) in (ReadOnlySpan<(string, string)>)
            [
                ("link.friend", "ui.life_friends"), ("link.rival", "ui.life_rivals"),
                ("link.master", "ui.life_master"), ("link.disciple", "ui.life_disciples"),
            ])
        {
            AddList(lines, heading, Facts["figure_link"].Where(l => l.Number("figure_id") == id && l.Text("link_type") == type).Select(l =>
                Phrases.Fill(l.Has("end_year") ? "ui.bond_item_ended" : "ui.bond_item",
                    ("name", Display("figure", l.Number("other_figure_id"))),
                    ("year", Math.Max(0, l.Number("start_year"))),
                    ("end", l.NumberOrNull("end_year") ?? 0))));
        }
        if (died is null && figure.TextOrNull("goal_key") is { } goal)
        {
            lines.Add(Phrases.Fill("ui.life_goal", ("year", Facts.EndYear), ("goal", Phrases[goal])));
        }
        return new Life(TitleOf(figure), lines, [.. Facts.ChronicleOf(id).Select(Tell)]);
    }

    /// <summary>A site in one line: what it is, who lives there and who owns it.</summary>
    public string TellSite(Fact site) => Sentence("ui.site_info",
        ("site", Display("site", site.Number("site_id"))),
        ("type", Phrases[site.Text("type")]),
        ("state", Phrases[site.Text("state")]),
        ("population", Phrases.Number(PeopleOf(site))),
        ("owner", site.NumberOrNull("owner_entity_id") is { } owner ? Display("entity", owner) : Phrases["ui.no_owner"]));

    private IEnumerable<int> LivingRealmIds(int? only) =>
        Facts.LivingRealms.Select(r => r.Number("entity_id")).Where(id => only is null || id == only);

    internal static int PeopleOf(Fact site) => site.Json("population_json").EnumerateObject().Sum(p => p.Value.GetInt32());

    internal static bool IsResolved(Fact seed) => seed.Text("status") == "seed_status.resolved";

    /// <summary>The office was still held when the chronicle began.</summary>
    private static bool IsInChronicle(Fact position) => position.NumberOrNull("end_year") is null or >= 1;

    private static Dictionary<int, int> LastBy(IEnumerable<Fact> rows, string key, string value)
    {
        var last = new Dictionary<int, int>();
        foreach (Fact row in rows)
        {
            last[row.Number(key)] = row.Number(value);
        }
        return last;
    }

    /// <summary>For each realm who holds a position today.</summary>
    private Dictionary<int, int> OpenPositions(Func<string, bool> isWanted) => LastBy(
        Facts["position_held"].Where(p => !p.Has("end_year") && isWanted(p.Text("position_key"))), "entity_id", "figure_id");

    /// <summary>For each realm its last row in a table of years.</summary>
    internal Dictionary<int, Fact> LastYearOf(string table) =>
        Facts[table].GroupBy(r => r.Number("entity_id")).ToDictionary(g => g.Key, g => g.MaxBy(r => r.Number("year"))!);

    /// <summary>The three goods with the largest amounts.</summary>
    private string MostOf(IEnumerable<(string Good, int Amount)> goods) => Phrases.Join(goods
        .OrderByDescending(g => g.Amount).ThenBy(g => g.Good, StringComparer.Ordinal).Take(3)
        .Select(g => Phrases[g.Good]).DefaultIfEmpty(Nobody));

    internal string DomainOf(Fact god) => Phrases[god.Json("values_json").GetProperty("domain").GetString()!];

    internal string TellGod(int id)
    {
        Fact god = Facts.Get("entity", id);
        bool wasMortal = god.Json("values_json").TryGetProperty("since", out JsonElement since);
        return Phrases.Fill(wasMortal ? "ui.god_item_ascended" : "ui.god_item",
            ("god", Display("entity", id)), ("domain", DomainOf(god)), ("year", wasMortal ? since.GetInt32() : 0));
    }

    internal string TellHolySite(Fact holy)
    {
        int year = holy.Number("since_year");
        return Phrases.Fill(year > 0 ? "ui.holy_item" : "ui.holy_item_old",
            ("site", Display("site", holy.Number("site_id"))), ("reason", Phrases[holy.Text("reason_key")]), ("year", year));
    }

    internal string TitleOf(Fact figure)
    {
        (string, Word) name = ("name", Display("figure", figure.Number("figure_id")));
        (string, Word) race = ("race", Phrases[figure.Text("race_key")]);
        int? house = figure.NumberOrNull("dynasty_id");
        int? realm = figure.NumberOrNull("entity_id") ?? (house is { } h ? Facts.Get("dynasty", h).Number("entity_id") : null);
        if (realm is null)
        {
            return Sentence("ui.life_title_free", name, race);
        }
        (string, Word) civ = ("civ", Display("entity", realm.Value));
        return house is null
            ? Sentence("ui.life_title", name, race, civ)
            : Sentence("ui.life_title_house", name, race, civ, ("house", Display("dynasty", house.Value)));
    }

    /// <summary>"Year 12", or "97 years ago" before the chronicle.</summary>
    internal string YearOf(int year) => year > 0
        ? Phrases.Fill("legends.year", ("year", year))
        : (Facts.EndYear - year) switch
        {
            0 => Phrases["date.this_year"],
            1 => Phrases["date.one_year_ago"],
            var ago => Phrases.Fill("date.years_ago", ("years", ago)),
        };

    /// <summary>"Aged 34", or when and how old someone died.</summary>
    internal string LifeOf(Fact figure)
    {
        int born = figure.Number("birth_year");
        return figure.NumberOrNull("death_year") is { } died
            ? Phrases.Fill(HasAscended(figure) ? "legends.ascended_at" : "legends.died_at", ("age", died - born), ("when", YearOf(died)))
            : Phrases.Fill("legends.aged", ("age", Facts.EndYear - born));
    }

    /// <summary>Who became a god is gone from the world, but not dead.</summary>
    internal bool HasAscended(Fact figure) =>
        figure.NumberOrNull("death_event_id") is { } death && Facts.Get("event", death).Text("type") == "event.ascended";

    /// <summary>
    /// Whether someone is still a small child, or never became more. The history draws character and skills at birth,
    /// but nobody is a cruel master with a blade at the age of five.
    /// </summary>
    internal bool IsSmallChild(Fact figure)
    {
        const int Grown = 10;
        return (figure.NumberOrNull("death_year") ?? Facts.EndYear) - figure.Number("birth_year") < Grown;
    }

    /// <summary>Only what sets someone apart. Most people are neither brave nor timid. Of a small child nothing is known yet.</summary>
    internal string CharacterOf(Fact figure)
    {
        if (IsSmallChild(figure))
        {
            return "";
        }
        const int High = 75;
        const int Low = 20;
        JsonElement traits = figure.Json("traits_json");
        return Phrases.Join(Traits.Select(t => (Name: t, Value: traits.GetProperty(t).GetInt32()))
            .Where(t => t.Value is >= High or <= Low)
            .Select(t => Phrases[$"legends.{t.Name}_{(t.Value >= High ? "high" : "low")}"]));
    }

    private void AddList(List<string> lines, string heading, IEnumerable<string> items)
    {
        string list = Phrases.Join(items);
        if (list != "")
        {
            lines.Add(Phrases.Fill(heading, ("list", list)));
        }
    }
}
