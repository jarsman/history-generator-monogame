namespace HistoryGen.Core.Legends;

/// <summary>The lists of the chapters, each in the order that is most likely of use.</summary>
public sealed partial class LegendPages
{
    /// <summary>One line of a list, with what the filters need.</summary>
    private sealed record Entry(LegendLine Line, IReadOnlySet<int> Realms, FilterKind[] Kinds);

    private static readonly IReadOnlySet<int> NoRealms = new HashSet<int>();

    private static bool IsIn(Entry entry, LegendFilter filter) => filter.Kind switch
    {
        FilterKind.All => true,
        FilterKind.Realm => entry.Realms.Contains(filter.Realm),
        _ => entry.Kinds.Contains(filter.Kind),
    };

    private Entry[] EntriesOf(Chapter chapter)
    {
        if (!_entries.TryGetValue(chapter, out Entry[]? entries))
        {
            IEnumerable<Entry> all = chapter switch
            {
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
                Chapter.Monsters => ListMonsters(),
                _ => [],
            };
            _entries[chapter] = entries = [.. all];
        }
        return entries;
    }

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

    /// <summary>The first pair, and below it the tree of the species.</summary>
    private IEnumerable<Entry> ListOrigins()
    {
        ILookup<int?, Fact> children = Facts["species"].ToLookup(s => s.NumberOrNull("parent_species_id"));
        IEnumerable<Entry> Branch(int? parent, int level) => children[parent].OrderBy(s => s.Number("emerged_year")).SelectMany(s =>
        {
            int id = s.Number("species_id");
            return Branch(id, level + 1).Prepend(Row("species", id, AboutSpecies(s), level, null, []));
        });
        return Facts["forebear"].Select(f => Row("forebear", f.Number("forebear_id"), AboutForebear(f))).Concat(Branch(null, 0));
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
            FilterKind era = e.Number("era") == 1 ? FilterKind.Chronicle : FilterKind.Backstory;
            return new Entry(LineOf(e), realms.GetValueOrDefault(id) ?? NoRealms, e.Number("importance") >= Major ? [era, FilterKind.Major] : [era]);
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
            .Select(f => Row("figure", f.Number("figure_id"), Phrases.Join([Phrases[f.Text("race_id")], LifeOf(f)]))),
        .. Facts["entity"].Where(e => e.Text("type") == "entity.band").OrderBy(b => b.Has("ended_event_id"))
            .Select(b => Row("entity", b.Number("entity_id"), AboutBand(b))),
    ];

    /// <summary>An event as one of a list. Picking it, and not a name in it, opens its own page.</summary>
    private LegendLine LineOf(Fact e, LegendRef? self = null, int level = 0) =>
        new(LineKind.Item, LinkedText.Parse(_book.Tell(e), self), new LegendRef("event", e.Number("event_id")), level);

    /// <summary>Whether it is still there, when it arose and where.</summary>
    private string AboutSpecies(Fact species) => Phrases.Join(
    [
        Phrases[species.Has("race_id") ? "legends.people_today" : HasChildren(species) ? "legends.ancestor" : "legends.lost_branch"],
        AgeOf(species, "emerged_event_id"),
        HomeOf(species),
    ]);

    private string AboutForebear(Fact forebear) => Phrases.Fill("legends.forebear_of", ("species", _plain.Display("species", forebear.Number("species_id"))));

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
        return Phrases.Join(((string[])[part, RaceOf(figure), LifeOf(figure)]).Where(p => p != ""));
    }

    private string AboutRealm(Fact realm)
    {
        int id = realm.Number("entity_id");
        return Phrases.Join(
        [
            Phrases[realm.Text("race_id")],
            realm.NumberOrNull("ended_event_id") is { } end
                ? Phrases.Fill("legends.fell", ("when", YearOf(Facts.Get("event", end).Number("year"))))
                : Phrases.Fill("legends.towns_people", ("sites", TownsOf(id).Count()), ("population", PeopleOf(id))),
        ]);
    }

    private string AboutSite(Fact site)
    {
        int people = LegendBook.PeopleOf(site);
        return Phrases.Join(((string[])
        [
            Phrases[site.Text("type")], Phrases[site.Text("state")],
            people > 0 ? Phrases.Fill("legends.people_count", ("population", people)) : "",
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

    private string AboutBand(Fact band) => band.NumberOrNull("ended_event_id") is { } end
        ? Phrases.Fill("legends.broken", ("when", YearOf(Facts.Get("event", end).Number("year"))))
        : Phrases.Fill("legends.strength", ("strength", band.Json("values_json").GetProperty("strength").GetInt32()));

    // What the lists and the pages both need.

    private static bool IsReign(Fact position) => !Chronicles.Offices.All.Contains(position.Text("position_key"));

    private int? RealmOf(Fact figure) => figure.NumberOrNull("entity_id")
        ?? (figure.NumberOrNull("dynasty_id") is { } house ? Facts.Get("dynasty", house).Number("entity_id") : null);

    private string RaceOf(Fact figure) => Phrases["legends." + figure.Text("race_id")];

    /// <summary>"Aged 34", or when and how old someone died.</summary>
    private string LifeOf(Fact figure)
    {
        int born = figure.Number("birth_year");
        return figure.NumberOrNull("death_year") is { } died
            ? Phrases.Fill(HasAscended(figure) ? "legends.ascended_at" : "legends.died_at", ("age", died - born), ("when", YearOf(died)))
            : Phrases.Fill("legends.aged", ("age", Facts.EndYear - born));
    }

    /// <summary>Who became a god is gone from the world, but not dead.</summary>
    private bool HasAscended(Fact figure) =>
        figure.NumberOrNull("death_event_id") is { } death && Facts.Get("event", death).Text("type") == "event.ascended";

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
            .Where(f => f.Number("faith_id") == faith);
    }

    private string MakeOf(Fact relic) => Phrases.Fill("legends.relic_make",
        ("type", Phrases[relic.Text("type")]),
        ("material", Phrases.Join(relic.Json("materials_json").EnumerateArray().Select(m => Phrases[m.GetString()!]))));

    private string HolderOf(Fact relic, LegendBook book) => relic.TextOrNull("holder_kind") is { } kind && relic.NumberOrNull("holder_id") is { } id
        ? Phrases.Fill(kind == "site" ? "legends.lies_at" : "legends.held_by", ("holder", book.Display(kind, id)))
        : Phrases["legends.lost"];
}
