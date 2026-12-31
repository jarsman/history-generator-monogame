using System.Text.Json;
using HistoryGen.Core.Definitions;

namespace HistoryGen.Core.Legends;

/// <summary>The lists of the chapters, each in the order that is most likely of use.</summary>
public sealed partial class LegendPages
{
    /// <summary>One line of a list, with what the filters need.</summary>
    /// <param name="Section">The heading it stands under, or "" in a list without them.</param>
    /// <param name="Theme">What a story is about.</param>
    private sealed record Entry(LegendLine Line, IReadOnlySet<int> Realms, FilterKind[] Kinds, int Age = 0, int Century = 0, string Section = "", NovelTheme? Theme = null);

    private static readonly IReadOnlySet<int> NoRealms = new HashSet<int>();

    private static bool IsIn(Entry entry, LegendFilter filter) => filter.Kind switch
    {
        FilterKind.All => true,
        FilterKind.Realm => entry.Realms.Contains(filter.Id),
        FilterKind.Age => entry.Age == filter.Id,
        FilterKind.Century => entry.Century == filter.Id,
        FilterKind.Theme => entry.Theme == (NovelTheme)filter.Id,
        _ => entry.Kinds.Contains(filter.Kind),
    };

    private Entry[] EntriesOf(Chapter chapter)
    {
        if (!_entries.TryGetValue(chapter, out Entry[]? entries))
        {
            IEnumerable<Entry> all = chapter switch
            {
                Chapter.Tales =>
                [
                    .. _plain.FindNovels().Select(n => TaleRow(new LegendRef("novel", n.Strands[0].Hero), _plain.TitleOf(n), _plain.Summarize(n), n.Theme)),
                    .. _sagas.Value.Select(s => TaleRow(new LegendRef("saga", s.House), _plain.TitleOf(s), _plain.Summarize(s), ThemeOf(s))),
                    .. _oaths.Value.Select(o => TaleRow(RefOf(o), _plain.TitleOf(o), _plain.Summarize(o), NovelTheme.Oath)),
                    .. _tales.Value.Select(t => TaleRow(new LegendRef("tale", t.Hero), _plain.TitleOf(t), _plain.Summarize(t), NovelThemes.Of(t.Scenes[t.Turn], Facts))),
                ],
                Chapter.Heaven => ListHeaven(),
                Chapter.Origins => ListOrigins(),
                Chapter.Timeline => ListEvents(),
                Chapter.People => ListPeople(),
                Chapter.Realms => Facts.Realms.OrderBy(r => r.Has("ended_event_id"))
                    .ThenByDescending(r => PeopleOf(r.Number("entity_id"))).Select(r => Row("entity", r.Number("entity_id"), AboutRealm(r))),
                Chapter.Places => Facts["site"].OrderByDescending(LegendBook.PeopleOf).ThenBy(s => s.Text("type"), StringComparer.Ordinal)
                    .Select(s => Row("site", s.Number("site_id"), AboutSite(s), RealmsOf(s))),
                Chapter.Houses => Facts["dynasty"].OrderBy(d => d.Has("ended_year")).ThenBy(d => d.Number("founded_year"))
                    .Select(d => Row("dynasty", d.Number("dynasty_id"), AboutHouse(d), new HashSet<int> { d.Number("entity_id") })),
                Chapter.Wars => Facts["event_collection"].OrderByDescending(w => w.Number("start_year"))
                    .Select(w => Row("collection", w.Number("collection_id"), AboutWar(w))),
                Chapter.Relics => Facts["artifact"].OrderByDescending(a => a.Number("quality"))
                    .Select(a => Row("artifact", a.Number("artifact_id"), AboutRelic(a))),
                Chapter.Faiths => ListFaiths(),
                Chapter.Occupations => ListOccupations(),
                Chapter.Schools => ListSchools(),
                Chapter.Monsters => ListMonsters(),
                _ => [],
            };
            _entries[chapter] = entries = [.. all];
        }
        return entries;
    }

    private static Entry TaleRow(LegendRef target, string title, string about, NovelTheme theme) =>
        new(new LegendLine(LineKind.Row, LinkedText.Parse($"{title}\n{about}"), target), NoRealms, [], Theme: theme);

    private static NovelTheme ThemeOf(Saga saga) => saga.Burden switch
    {
        Burden.Curse => NovelTheme.Curse,
        Burden.Blood => NovelTheme.Blood,
        _ => NovelTheme.Throne,
    };

    /// <summary>A name to open, with a line about it below.</summary>
    private Entry Row(string kind, int id, string about, IReadOnlySet<int>? realms = null, params FilterKind[] kinds) =>
        Row(kind, id, about, 0, realms, kinds);

    /// <param name="level">How deep it stands in a tree.</param>
    private Entry Row(string kind, int id, string about, int level, IReadOnlySet<int>? realms, FilterKind[] kinds)
    {
        var target = new LegendRef(kind, id);
        string name = LegendBook.Capitalize(_book.Display(kind, id));
        return new Entry(new LegendLine(LineKind.Row, LinkedText.Parse($"{name}\n{LegendBook.Capitalize(about)}"), target, level), realms ?? NoRealms, kinds);
    }

    /// <summary>The first pair, below it the tree of the species, and the first heroes.</summary>
    private IEnumerable<Entry> ListOrigins()
    {
        ILookup<int?, Fact> children = Facts["species"].ToLookup(s => s.NumberOrNull("parent_species_id"));
        IEnumerable<Entry> Branch(int? parent, int level) => children[parent].OrderBy(s => s.Number("emerged_year")).SelectMany(s =>
        {
            int id = s.Number("species_id");
            return Branch(id, level + 1).Prepend(Row("species", id, AboutSpecies(s), level, null, []));
        });
        IEnumerable<Entry> Forebears(bool heroes) => Facts["forebear"].Where(f => IsHero(f) == heroes).Select(f => Row("forebear", f.Number("forebear_id"), AboutForebear(f)));
        return [.. Forebears(false), .. Branch(null, 0), .. Forebears(true)];
    }

    private IEnumerable<Entry> ListEvents()
    {
        var realms = new Dictionary<int, HashSet<int>>();
        foreach (int realm in Facts.Realms.Select(r => r.Number("entity_id")))
        {
            foreach (int id in Facts.Events(realm: realm).Select(e => e.Number("event_id")))
            {
                (realms.TryGetValue(id, out HashSet<int>? those) ? those : realms[id] = []).Add(realm);
            }
        }
        return Facts["event"].Select(e =>
        {
            int id = e.Number("event_id");
            return new Entry(LineOf(e), realms.GetValueOrDefault(id) ?? NoRealms, e.Number("importance") >= Major ? [FilterKind.Major] : [], (int)Facts.AgeOf(e).Key,
                e.Number("era") == 1 ? (e.Number("year") + 99) / 100 : 0);
        });
    }

    /// <summary>Everyone who is not a beast. Those who did the most come first.</summary>
    private IEnumerable<Entry> ListPeople()
    {
        const int OfficeScore = 40;
        ILookup<int, Fact> terms = Facts["position_held"].ToLookup(p => p.Number("figure_id"));
        return Facts["figure"].Where(f => !Facts.IsBeast(f))
            .Select(f => (Figure: f, Id: f.Number("figure_id")))
            .OrderByDescending(f => Facts.EventsOf("figure", f.Id).Sum(e => e.Number("importance")) + OfficeScore * terms[f.Id].Count())
            .ThenBy(f => f.Id)
            .Select(f =>
            {
                HashSet<int> realms = [.. terms[f.Id].Select(p => p.Number("entity_id"))];
                if (RealmOf(f.Figure) is { } realm)
                {
                    realms.Add(realm);
                }
                List<FilterKind> kinds = [];
                if (!f.Figure.Has("death_year"))
                {
                    kinds.Add(FilterKind.Living);
                }
                if (terms[f.Id].Any(IsReign))
                {
                    kinds.Add(FilterKind.Rulers);
                }
                return Row("figure", f.Id, AboutPerson(f.Figure), realms, [.. kinds]);
            });
    }

    /// <summary>Each faith with its gods below it.</summary>
    private IEnumerable<Entry> ListFaiths()
    {
        ILookup<int?, Fact> gods = Facts["entity"].Where(e => e.Text("type") == "entity.deity").ToLookup(g => g.NumberOrNull("parent_entity_id"));
        foreach (Fact faith in Facts["entity"].Where(e => e.Text("type") == "entity.religion").OrderByDescending(f => FollowersOf(f.Number("entity_id")).Count()))
        {
            int id = faith.Number("entity_id");
            string[] followers = [.. FollowersOf(id).Select(f => _plain.Display("entity", f.Number("entity_id")))];
            yield return Row("entity", id, followers.Length == 0
                ? Phrases["legends.no_followers"]
                : Phrases.Fill("legends.field", ("label", Phrases["legends.followers"]), ("value", Phrases.Join(followers))));
            foreach (Fact god in gods[id])
            {
                yield return Row("entity", god.Number("entity_id"), AboutGod(god));
            }
        }
    }

    private IEnumerable<Entry> ListMonsters() =>
    [
        .. Facts["figure"].Where(Facts.IsBeast).OrderBy(f => f.Has("death_year"))
            .Select(f => Row("figure", f.Number("figure_id"), Phrases.Join([Phrases[f.Text("race_key")], _plain.LifeOf(f)]))),
        .. Facts["entity"].Where(e => e.Text("type") == "entity.band").OrderBy(b => b.Has("ended_event_id"))
            .Select(b => Row("entity", b.Number("entity_id"), AboutBand(b))),
    ];

    /// <summary>An event as one of a list. Picking it, and not a name in it, opens its own page.</summary>
    private LegendLine LineOf(Fact e, LegendRef? self = null, int level = 0) =>
        new(LineKind.Item, LinkedText.Parse(_book.Tell(e), self), new LegendRef("event", e.Number("event_id")), level);

    /// <summary>Whether it is still there, when it arose and where.</summary>
    private string AboutSpecies(Fact species) => Phrases.Join(
    [
        Phrases[species.Has("race_key") ? "legends.people_today" : HasChildren(species) ? "legends.ancestor" : "legends.lost_branch"],
        AgeOf(species, "emerged_event_id"),
        HomeOf(species),
    ]);

    /// <summary>The first hero of a people, not one of the first pair.</summary>
    private bool IsHero(Fact forebear) => Facts.Get("species", forebear.Number("species_id")).Has("race_key");

    private string AboutForebear(Fact forebear) => Phrases.Fill(IsHero(forebear) ? "legends.hero_of" : "legends.forebear_of", ("species", _plain.Display("species", forebear.Number("species_id"))));

    private bool HasChildren(Fact species) => Facts["species"].Any(s => s.NumberOrNull("parent_species_id") == species.Number("species_id"));

    /// <summary>"About 210,000 years ago", from the column with the event.</summary>
    private string AgeOf(Fact species, string column) =>
        species.NumberOrNull(column) is { } id ? _plain.DateOf(Facts.Get("event", id)) : "";

    private string HomeOf(Fact species) => Phrases.Fill("legends.region",
        ("biome", Phrases[species.Text("biome_key")]),
        ("region", _plain.NameOf(Facts.Get("region", species.Number("region_id")).Text("name_slots"))));

    private string AboutPerson(Fact figure)
    {
        int id = figure.Number("figure_id");
        Fact[] terms = [.. Facts["position_held"].Where(p => p.Number("figure_id") == id)];
        string part = (terms.LastOrDefault(IsReign) ?? terms.MaxBy(p => p.Number("start_year"))) is { } office
            ? Phrases.Fill("legends.office", ("position", Phrases[office.Text("position_key")]), ("civ", _plain.Display("entity", office.Number("entity_id"))))
            : figure.NumberOrNull("dynasty_id") is { } house ? _plain.Display("dynasty", house)
            : RealmOf(figure) is { } realm ? _plain.Display("entity", realm)
            : "";
        return Phrases.Join(((string[])[part, RaceOf(figure), _plain.LifeOf(figure)]).Where(p => p != ""));
    }

    private string AboutRealm(Fact realm)
    {
        int id = realm.Number("entity_id");
        return Phrases.Join(
        [
            Phrases[realm.Text("race_key")],
            realm.NumberOrNull("ended_event_id") is { } end
                ? Phrases.Fill("legends.fell", ("when", _plain.YearOf(Facts.Get("event", end).Number("year"))))
                : Phrases.Fill(TownsOf(id).Count() == 1 ? "legends.town_people" : "legends.towns_people", ("sites", TownsOf(id).Count()), ("population", Phrases.Number(PeopleOf(id)))),
        ]);
    }

    private string AboutSite(Fact site)
    {
        int people = LegendBook.PeopleOf(site);
        return Phrases.Join(((string[])
        [
            Phrases[site.Text("type")], Phrases[site.Text("state")],
            people > 0 ? Phrases.Fill("legends.people_count", ("population", Phrases.Number(people))) : "",
            site.NumberOrNull("owner_entity_id") is { } owner ? _plain.Display("entity", owner) : "",
        ]).Where(p => p != ""));
    }

    private string AboutHouse(Fact house) => Phrases.Join(
        [_plain.Display("entity", house.Number("entity_id")), TermOf(house.Number("founded_year"), house.NumberOrNull("ended_year"))]);

    private string AboutWar(Fact war)
    {
        string sides = Phrases.Join(SidesOf(war.Number("collection_id")).Select(id => _plain.Display("entity", id)));
        return Phrases.Join(((string[])[sides, TermOf(war.Number("start_year"), war.NumberOrNull("end_year"))]).Where(p => p != ""));
    }

    private string AboutRelic(Fact relic) => Phrases.Join([MakeOf(relic), HolderOf(relic, _plain)]);

    private string AboutGod(Fact god) => Phrases.Fill("legends.god_of", ("domain", _plain.DomainOf(god)));

    /// <summary>The oldest work first, below it what grew out of it, and then the guilds.</summary>
    private IEnumerable<Entry> ListOccupations()
    {
        IReadOnlyList<Occupation> all = _plain.Occupations;
        ILookup<string?, Occupation> children = all.ToLookup(o => o.From);
        IEnumerable<Entry> Branch(string? from, int level) => children[from].SelectMany(o =>
            Branch(o.Key, level + 1).Prepend(new Entry(new LegendLine(LineKind.Row,
                LinkedText.Parse($"{LegendBook.Capitalize(Phrases[o.Key])}\n{LegendBook.Capitalize(AboutOccupation(o))}"), RefOf(o), level), NoRealms, [])));
        return
        [
            .. Branch(null, 0),
            .. Facts["entity"].Where(IsGuild).OrderBy(g => g.Has("ended_event_id")).ThenBy(g => g.Number("entity_id"))
                .Select(g => Row("entity", g.Number("entity_id"), AboutGuild(g))),
        ];
    }

    private LegendRef RefOf(Occupation occupation) => new("occupation", 1 + _plain.Occupations.TakeWhile(o => o != occupation).Count());

    /// <summary>Its age, and how many do it.</summary>
    private string AboutOccupation(Occupation occupation)
    {
        int workers = Facts["realm_occupation"].Where(w => w.Text("occupation_key") == occupation.Key).Sum(w => w.Number("workers"));
        return Phrases.Join([_plain.AgeOf(occupation), workers == 0 ? Phrases["legends.work_none"] : CountOfWorkers(workers)]);
    }

    private string CountOfWorkers(int workers) => Phrases.Fill("legends.workers_count", ("count", Phrases.Number(workers)));

    private static bool IsGuild(Fact entity) => entity.Text("type") == "entity.guild";

    private string AboutGuild(Fact guild) => TermOf(YearOf(guild, "founded_event_id")!.Value, YearOf(guild, "ended_event_id"));

    private IEnumerable<Entry> ListSchools() =>
    [
        .. Facts["entity"].Where(e => e.Text("type") == "entity.school").OrderBy(s => s.Has("ended_event_id"))
            .ThenByDescending(s => MembersOf(s.Number("entity_id")).Count()).ThenBy(s => s.Number("entity_id"))
            .Select(s => Row("entity", s.Number("entity_id"), AboutSchool(s))),
        .. Facts["entity"].Where(e => e.Text("type") == "entity.canon").Select(c => Row("entity", c.Number("entity_id"), AboutCanon(c))),
    ];

    /// <summary>The way or ways it teaches, what it is good for, and whether it is lost.</summary>
    private string AboutCanon(Fact canon)
    {
        JsonElement values = canon.Json("values_json");
        string? second = values.GetProperty("second").GetString();
        return Phrases.Join(((string[])
        [
            Phrases[canon.Text("race_key")], second is null ? "" : Phrases[second],
            Phrases[values.GetProperty("gift").GetString()!], ValueOf(canon, "site") is null ? "" : Phrases["legends.lost_book"],
        ]).Where(p => p != ""));
    }

    private string AboutSchool(Fact school) => Phrases.Join(
        [Phrases[school.Text("race_key")], TermOf(YearOf(school, "founded_event_id")!.Value, YearOf(school, "ended_event_id"))]);

    /// <summary>The year of the event in the column.</summary>
    private int? YearOf(Fact entity, string column) =>
        entity.NumberOrNull(column) is { } id ? Facts.Get("event", id).Number("year") : null;

    /// <summary>Everyone who belonged to a school until the end, the one who came furthest first.</summary>
    private IEnumerable<Fact> MembersOf(int school) =>
        Facts["cultivator"].Where(c => c.NumberOrNull("school_entity_id") == school).OrderByDescending(c => c.Number("stage"));

    private string AboutBand(Fact band) => band.NumberOrNull("ended_event_id") is { } end
        ? Phrases.Fill("legends.broken", ("when", _plain.YearOf(Facts.Get("event", end).Number("year"))))
        : Phrases.Fill("legends.strength", ("strength", band.Json("values_json").GetProperty("strength").GetInt32()));

    // What the lists and the pages both need.

    private static bool IsReign(Fact position) => !Chronicles.Offices.IsBelowThrone(position.Text("position_key"));

    private int? RealmOf(Fact figure) => figure.NumberOrNull("entity_id")
        ?? (figure.NumberOrNull("dynasty_id") is { } house ? Facts.Get("dynasty", house).Number("entity_id") : null);

    private string RaceOf(Fact figure) => Phrases["legends." + figure.Text("race_key")];

    private IEnumerable<Fact> TownsOf(int realm) => Facts["site"].Where(s => s.NumberOrNull("owner_entity_id") == realm);

    private int PeopleOf(int realm) => TownsOf(realm).Sum(LegendBook.PeopleOf);

    /// <summary>The realms that founded a site or hold it now.</summary>
    private HashSet<int> RealmsOf(Fact site)
    {
        HashSet<int> realms = site.NumberOrNull("owner_entity_id") is { } owner ? [owner] : [];
        if (site.NumberOrNull("founded_event_id") is { } founding)
        {
            realms.UnionWith(Facts.ParticipantsOf(Facts.Get("event", founding))
                .Where(p => p.Text("kind") == "entity").Select(p => p.Number("ref_id")));
        }
        return realms;
    }

    /// <summary>The realms that fought in a war. Who began it comes first.</summary>
    private IEnumerable<int> SidesOf(int war) => Facts.EventsOf("collection", war)
        .SelectMany(Facts.ParticipantsOf)
        .Where(p => p.Text("kind") == "entity").Select(p => p.Number("ref_id")).Distinct()
        .Where(id => Facts.Get("entity", id).Text("type") == "entity.civilization");

    /// <summary>The living realms that keep a faith now, as rows of realm_faith.</summary>
    private IEnumerable<Fact> FollowersOf(int faith)
    {
        _faithNow ??= _plain.LastYearOf("realm_faith");
        return Facts.LivingRealms.Select(r => _faithNow.GetValueOrDefault(r.Number("entity_id"))).OfType<Fact>()
            .Where(f => f.Number("faith_entity_id") == faith);
    }

    private string MakeOf(Fact relic) => Phrases.Fill("legends.relic_make",
        ("type", Phrases[relic.Text("type")]),
        ("material", Phrases.Join(relic.Json("materials_json").EnumerateArray().Select(m => Phrases[m.GetString()!]))));

    private string HolderOf(Fact relic, LegendBook book) => relic.TextOrNull("holder_kind") is { } kind && relic.NumberOrNull("holder_id") is { } id
        ? Phrases.Fill(kind == "site" ? "legends.lies_at" : "legends.held_by", ("holder", book.Display(kind, id)))
        : Phrases["legends.lost"];
}
