using System.Text.Json;
using HistoryGen.Core.Definitions;
using HistoryGen.Core.History;

namespace HistoryGen.Core.Legends;

/// <summary>The page of each kind of thing.</summary>
public sealed partial class LegendPages
{
    /// <summary>How far the page of an event follows what led to it, and what came of it.</summary>
    private const int LongestChain = 5;

    /// <summary>What can happen to a whole treasury at once.</summary>
    private static readonly string[] Passing = ["event.artifact_inherited", "event.artifact_stolen", "event.artifact_buried"];

    private static readonly string[] Skills = ["skill_war", "skill_rule", "skill_lore", "skill_craft"];

    private LegendPage TellWorld()
    {
        var page = new Page(Phrases, null);
        (string, Word) year = ("year", Facts.EndYear);
        page.Add(LineKind.Title, Phrases.Fill("legends.world_title", year));
        AddWelcome(page);
        page.Add(LineKind.Heading, Phrases["legends.contents"]);
        foreach (Chapter chapter in Enum.GetValues<Chapter>().Where(c => c != Chapter.World))
        {
            string name = CountOf(chapter) is { } count ? Phrases.Fill("legends.counted", ("chapter", NameOf(chapter)), ("count", Phrases.Number(count))) : NameOf(chapter);
            page.Add(LineKind.Row, $"{name}\n{Phrases[$"legends.{chapter.ToString().ToLowerInvariant()}_hint"]}", new LegendRef(chapter));
        }
        page.Add(LineKind.Heading, Phrases["ages.title"]);
        page.Add(LineKind.Body, _book.TellAges().First());
        foreach (Legends.Age age in Facts.Ages)
        {
            page.Add(LineKind.Row, $"{_plain.NameOf(age.Key)}\n{LegendBook.Capitalize(_plain.SpanOf(age))}", new LegendRef("age", (int)age.Key));
        }
        page.Add(LineKind.Heading, Phrases.Fill("ui.chronicle", ("year", Facts.EndYear)));
        page.Add(LineKind.Body, _book.TellChronicle());
        page.AddItems("ui.realms", _book.TellRealms());
        page.AddItems("ui.story_seeds", _book.TellOpenSeeds());
        page.Year = Facts.EndYear;
        return page.Finish();
    }

    /// <summary>What this world is, how to read about it, and a story, a person and a war to begin with.</summary>
    private void AddWelcome(Page page)
    {
        Fact[] living = [.. Facts.Realms.Where(r => !r.Has("ended_event_id")).OrderByDescending(r => PeopleOf(r.Number("entity_id")))];
        if (living.Length > 0)
        {
            page.Add(LineKind.Body, Phrases.Fill("legends.welcome", ("years", Phrases.Number(Facts.EndYear)),
                ("realms", Phrases.Join(living.Select(r => _book.Display("entity", r.Number("entity_id")))))));
        }
        page.Add(LineKind.Body, Phrases["legends.how_to_read"]);

        var rows = new List<(string Text, LegendRef Target)>();
        // To look for the novels of a long history takes a while, so there the reader has to ask for them.
        if (Facts.EndYear > MostYearsToSearch)
        {
            rows.Add(($"{Phrases["legends.first_story"]}\n{Phrases["legends.first_story_hint"]}", FirstTale));
        }
        else if (_plain.FindNovels() is [var novel, ..])
        {
            rows.Add(($"{_plain.TitleOf(novel)}\n{Phrases["legends.first_story"]}", new LegendRef("novel", novel.Strands[0].Hero)));
        }
        if (living.Select(r => _plain.Ties.RulerOf(r.Number("entity_id"), Facts.EndYear)).OfType<int>().FirstOrDefault() is > 0 and var ruler)
        {
            rows.Add(($"{_plain.Display("figure", ruler)}\n{Phrases["legends.first_person"]}", new LegendRef("figure", ruler)));
        }
        if (Facts["event_collection"].MaxBy(w => w.Number("start_year")) is { } war)
        {
            rows.Add(($"{LegendBook.Capitalize(_plain.Display("collection", war.Number("collection_id")))}\n{Phrases["legends.first_war"]}", new LegendRef("collection", war.Number("collection_id"))));
        }
        rows.Add(($"{Phrases["desk.title"]}\n{Phrases["desk.hint"]}", Desk));
        if (rows.Count > 0)
        {
            page.Add(LineKind.Heading, Phrases["legends.begin"]);
            foreach ((string text, LegendRef target) in rows)
            {
                page.Add(LineKind.Row, text, target);
            }
        }
    }

    /// <summary>
    /// How much a chapter lists, without writing the longest lists for it. Null for the tales: they are only sought
    /// when someone opens them, as that takes a while in a long history.
    /// </summary>
    private int? CountOf(Chapter chapter) => chapter switch
    {
        Chapter.Tales => null,
        Chapter.Timeline => Facts["event"].Count,
        Chapter.People => Facts["figure"].Count(f => !Facts.IsBeast(f)),
        _ => EntriesOf(chapter).Length,
    };

    /// <summary>What an age was, how long it lasted, and its major events.</summary>
    private LegendPage TellAge(LegendRef self)
    {
        Legends.Age age = Facts.Ages.First(a => (int)a.Key == self.Id);
        var page = new Page(Phrases, self);
        page.Begin(Chapter.Timeline, NameOf(Chapter.Timeline), _plain.NameOf(age.Key));
        page.Add(LineKind.Body, Phrases[$"age.{age.Key.ToString().ToLowerInvariant()}_about"]);
        page.AddField("legends.time", _plain.SpanOf(age));
        page.AddField("ages.at_end", Phrases.Number(Facts.YearsSinceFirstPair(age.End)));
        page.Add(LineKind.Heading, Phrases["legends.filter_major"]);
        page.Lines.AddRange(Facts["event"].Where(e => e.Number("importance") >= Major && Facts.AgeOf(e) == age).Select(e => LineOf(e, self)));
        return page.Finish();
    }

    /// <param name="self">The id is that of the hero, or <see cref="FirstTale"/>.</param>
    private LegendPage TellTale(LegendRef self)
    {
        if (self == FirstTale)
        {
            if (_tales.Value is not [var first, ..])
            {
                return List(Chapter.Tales, new LegendFilter(FilterKind.All));
            }
            self = new LegendRef("tale", first.Hero);
        }
        Tale tale = _tales.Value.First(t => t.Hero == self.Id);
        // The story comes first here: a list of names says little before it. An outline to write from begins with them.
        TaleText text = _book.Tell(tale);
        text = text with { Parts = [.. text.Parts.OrderBy(p => p.Heading == Phrases["tale.cast"])] };
        return TellStory(self, _plain.TitleOf(tale), text, Facts.Get("figure", tale.Hero).NumberOrNull("home_site_id"));
    }

    /// <param name="self">The id is that of the house.</param>
    private LegendPage TellSaga(LegendRef self)
    {
        Saga saga = _sagas.Value.First(s => s.House == self.Id);
        int realm = Facts.Get("dynasty", saga.House).Number("entity_id");
        return TellStory(self, _plain.TitleOf(saga), _book.Tell(saga), Facts.Get("entity", realm).NumberOrNull("capital_site_id"));
    }

    private static LegendRef RefOf(OathStory story) => new("oath", story.Oath.Number("event_id"));

    /// <param name="self">The id is that of the event in which it was sworn.</param>
    private LegendPage TellOath(LegendRef self)
    {
        OathStory story = _oaths.Value.First(o => RefOf(o) == self);
        return TellStory(self, _plain.TitleOf(story), _book.Tell(story), Facts.Get("entity", story.Realms.Keeper).NumberOrNull("capital_site_id"));
    }

    /// <param name="self">The id is that of the main voice.</param>
    private LegendPage TellNovel(LegendRef self)
    {
        Novel novel = _plain.FindNovels().First(n => n.Strands[0].Hero == self.Id);
        LegendPage page = TellStory(self, _plain.TitleOf(novel), _book.Tell(novel), Facts.Get("figure", novel.Strands[0].Hero).NumberOrNull("home_site_id"));
        string[] headings = [.. page.Lines.Select(l => l.Kind is LineKind.Heading or LineKind.PartHeading ? l.Text.Text : "")];
        string HeadOf(int number) => Phrases["novel.chapter"].Split("{name}")[0].Replace("{number}", $"{number}", StringComparison.Ordinal);
        // The first part has two lines for each voice: who they are, and below it how to picture them.
        int voices = Array.FindIndex(headings, h => h != "") + 1;
        return page with
        {
            Lines = [.. page.Lines.Select((l, i) => i > voices && i <= voices + 2 * novel.Strands.Count && (i - voices) % 2 == 1 ? l with { Level = 1 } : l)],
            Chapters = [.. Enumerable.Range(1, novel.Chapters.Count()).Select(n => Array.FindIndex(headings, h => h.StartsWith(HeadOf(n), StringComparison.Ordinal))).Where(l => l >= 0)],
        };
    }

    private LegendPage TellStory(LegendRef self, string title, TaleText text, int? site)
    {
        var page = new Page(Phrases, self);
        page.Begin(Chapter.Tales, NameOf(Chapter.Tales), title);
        foreach (string line in text.About)
        {
            page.Add(LineKind.Body, line);
        }
        foreach (TalePart part in text.Parts)
        {
            page.Add(part.HoldsParts ? LineKind.PartHeading : LineKind.Heading, part.Heading);
            foreach ((string line, int? id) in part.Lines)
            {
                page.Add(part.HoldsParts ? LineKind.Body : LineKind.Item, line, id is { } scene ? new LegendRef("event", scene) : null);
            }
        }
        AddRoute(page, 0, title);
        page.Cell = site is { } home ? CellOf(Facts.Get("site", home)) : null;
        return page.Finish();
    }

    private LegendPage TellFigure(LegendRef self)
    {
        Fact figure = Facts.Get("figure", self.Id);
        bool isBeast = Facts.IsBeast(figure);
        var page = new Page(Phrases, self);
        page.Begin(isBeast ? Chapter.Monsters : Chapter.People, NameOf(isBeast ? Chapter.Monsters : Chapter.People), _plain.Display("figure", self.Id));
        page.Add(LineKind.Body, isBeast ? LegendBook.Capitalize(Phrases[figure.Text("race_key")]) : _book.TitleOf(figure));

        int born = figure.Number("birth_year");
        int? home = figure.NumberOrNull("home_site_id");
        page.AddField("legends.born", _plain.YearOf(born));
        page.AddField(isBeast ? "legends.lair" : "legends.home", home is { } site ? _book.Display("site", site) : "");
        if (figure.NumberOrNull("death_event_id") is { } death)
        {
            page.AddField(_plain.HasAscended(figure) ? "legends.left" : "legends.died", Phrases.Fill("legends.age_when",
                ("age", figure.Number("death_year") - born), ("when", _plain.YearOf(figure.Number("death_year")))));
            page.Lines.Add(LineOf(Facts.Get("event", death), self));
        }
        else
        {
            page.AddField("legends.now_label", _plain.LifeOf(figure));
        }
        if (Facts["entity"].FirstOrDefault(e => e.Text("type") == "entity.deity" && ValueOf(e, "mortal") == self.Id) is { } god)
        {
            page.AddField(god.Has("ended_event_id") ? "legends.throne_once" : "legends.throne", ThroneItem(god));
        }
        if (Facts["cultivator"].FirstOrDefault(c => c.Number("figure_id") == self.Id) is { } cultivator)
        {
            page.AddField("legends.way", LegendBook.Capitalize(Phrases.Join([WayLink(cultivator.Text("way_key")), StageLink(cultivator.Text("stage_key"))])));
            page.AddField("legends.climb", StagesOf(self.Id));
            page.AddField("legends.school", cultivator.NumberOrNull("school_entity_id") is { } school ? _book.Display("entity", school) : "");
            page.AddField("legends.canon", cultivator.NumberOrNull("canon_entity_id") is { } canon ? _book.Display("entity", canon) : "");
        }
        if (!isBeast)
        {
            page.AddField("legends.raised_among", _plain.UpbringingOf(figure));
            page.AddField("legends.learned_work", figure.TextOrNull("occupation_key") is { } learned
                ? LinkedText.Mark(_plain.WorkOf(figure), RefOf(_plain.Occupations.First(o => o.Key == learned))) : "");
            page.AddField("legends.character", _plain.CharacterOf(figure));
            page.AddField("legends.skills", _plain.IsSmallChild(figure) ? "" : SkillsOf(figure));
            page.AddField("portrait.label", _plain.PortraitOf(figure));
        }
        if (figure.TextOrNull("goal_key") is { } goal)
        {
            page.AddField("legends.goal", figure.TextOrNull("goal_ref_kind") is { } kind && figure.NumberOrNull("goal_ref_id") is { } id
                ? Phrases.Fill("legends.with_note", ("name", Phrases[goal]), ("note", _book.Display(kind, id)))
                : Phrases[goal]);
        }
        // To look for the tales of a long history takes a while, so a page does not wait for them.
        if ((_tales.IsValueCreated || Facts.EndYear <= MostYearsToSearch) && _tales.Value.FirstOrDefault(t => t.Hero == self.Id) is { } told)
        {
            page.AddField("legends.own_tale", LinkedText.Mark(_plain.TitleOf(told), new LegendRef("tale", self.Id)));
        }

        Fact[] links = [.. Facts["figure_link"].Where(l => l.Number("figure_id") == self.Id)];
        int[] ParentsOf(int id) => [.. Facts["figure_link"].Where(l => l.Number("figure_id") == id && l.Text("link_type") == "link.parent").Select(l => l.Number("other_figure_id"))];
        int[] parents = ParentsOf(self.Id);
        IEnumerable<int> siblings = Facts["figure_link"]
            .Where(l => l.Text("link_type") == "link.child" && parents.Contains(l.Number("figure_id")))
            .Select(l => l.Number("other_figure_id")).Distinct().Where(id => id != self.Id);
        (int, string, int, bool[]) Relative(string relation, int id, int level) =>
            (id, Phrases.Fill("legends.field", ("label", Phrases["legends." + relation]), ("value", NameAndYears(id))), level, []);
        (int, string, int, bool[])[] family =
        [
            .. parents.Select(id => Relative("parent", id, 0)),
            .. siblings.OrderBy(BirthOf).Select(id => Relative("sibling", id, 1)),
            .. links.Where(l => l.Text("link_type") == "link.spouse").OrderBy(l => l.Number("start_year")).Select(l => Relative("spouse", l.Number("other_figure_id"), 1)),
            .. links.Where(l => l.Text("link_type") == "link.child").Select(l => l.Number("other_figure_id")).OrderBy(BirthOf).Select(id => Relative("child", id, 2)),
        ];
        if (family.Length > 0)
        {
            int own = parents.Length;
            AddLives(page, "legends.family", [.. family[..own], (self.Id, NameAndYears(self.Id), 1, []), .. family[own..]]);
        }
        page.AddItems("legends.offices", Facts["position_held"].Where(p => p.Number("figure_id") == self.Id).OrderBy(p => p.Number("start_year"))
            .Select(p => Phrases.Fill("legends.with_note",
                ("name", Phrases.Fill("legends.office", ("position", Phrases[p.Text("position_key")]), ("civ", _book.Display("entity", p.Number("entity_id"))))),
                ("note", TermOf(p.Number("start_year"), p.NumberOrNull("end_year"))))).Select(LegendBook.Capitalize));
        page.AddItems("legends.bonds", ((string[])["friend", "rival", "master", "disciple"])
            .SelectMany(type => links.Where(l => l.Text("link_type") == "link." + type).OrderBy(l => l.Number("start_year"))
                .Select(l => Phrases.Fill("legends.field",
                    ("label", Phrases["legends." + type]),
                    ("value", Phrases.Fill("legends.with_note",
                        ("name", _book.Display("figure", l.Number("other_figure_id"))),
                        ("note", TermOf(l.Number("start_year"), l.NumberOrNull("end_year")))))))));
        page.AddItems("legends.relics",
        [
            .. TellRelics("legends.made", Facts["artifact"].Where(a => a.NumberOrNull("creator_figure_id") == self.Id)),
            .. TellRelics("legends.keeps", Facts["artifact"].Where(a => a.TextOrNull("holder_kind") == "figure" && a.NumberOrNull("holder_id") == self.Id)),
        ]);
        int story = page.Lines.Count;
        AddStory(page, Facts.EventsOf("figure", self.Id), self);
        AddRoute(page, story, _plain.Display("figure", self.Id));
        page.Cell = home is { } place ? CellOf(Facts.Get("site", place)) : null;
        return page.Finish();
    }

    private LegendPage TellRealm(LegendRef self)
    {
        Fact realm = Facts.Get("entity", self.Id);
        var page = new Page(Phrases, self);
        page.Begin(Chapter.Realms, NameOf(Chapter.Realms), _plain.Display("entity", self.Id));
        foreach (string line in _book.TellRealms(self.Id))
        {
            page.Add(LineKind.Body, line);
        }
        AddPeopleOverTime(page, self.Id);
        page.Add(LineKind.Heading, Phrases["chart.about"]);
        foreach (string line in ((IEnumerable<string>)[.. _book.TellCourts(self.Id), .. _book.TellTreasuries(self.Id), .. _book.TellWork(self.Id), .. _book.TellKnowledge(self.Id)]))
        {
            page.Add(LineKind.Body, line);
        }
        page.AddField("legends.people_of", Facts["species"].FirstOrDefault(s => s.TextOrNull("race_key") == realm.Text("race_key")) is { } people
            ? _book.Display("species", people.Number("species_id")) : "");
        Dictionary<string, string> customs = Facts["realm_custom"].Where(c => c.Number("entity_id") == self.Id)
            .ToDictionary(c => c.Text("facet"), c => c.Text("custom_key"));
        page.AddField("legends.livelihood", customs.TryGetValue("facet.livelihood", out string? way) ? Phrases[way] : "");
        bool isLiving = !realm.Has("ended_event_id");
        if (isLiving && _plain.LastYearOf("realm_faith").GetValueOrDefault(self.Id) is { } faith)
        {
            page.AddField("legends.faith", _book.Display("entity", faith.Number("faith_entity_id")));
        }
        page.AddItems("legends.customs", ((string[])["facet.feast", "facet.burial", "facet.law"]).Where(customs.ContainsKey)
            .Select(f => Phrases.Fill("legends.field", ("label", Phrases[f]), ("value", Phrases[customs[f]]))));
        page.AddItems("legends.rulers", Facts["position_held"].Where(p => p.Number("entity_id") == self.Id && IsReign(p)).OrderBy(p => p.Number("start_year"))
            .Select(p => Phrases.Fill("legends.with_note",
                ("name", _book.Display("figure", p.Number("figure_id"))), ("note", TermOf(p.Number("start_year"), p.NumberOrNull("end_year"))))));
        page.AddItems("legends.houses", Facts["dynasty"].Where(d => d.Number("entity_id") == self.Id).OrderBy(d => d.Number("founded_year"))
            .Select(d => Phrases.Fill("legends.with_note",
                ("name", _book.Display("dynasty", d.Number("dynasty_id"))), ("note", TermOf(d.Number("founded_year"), d.NumberOrNull("ended_year"))))));
        if (isLiving)
        {
            page.AddItems("legends.neighbours", Facts["entity_relation"]
                .Where(r => r.Number("a_entity_id") == self.Id || r.Number("b_entity_id") == self.Id)
                .Select(r => (Other: r.Number(r.Number("a_entity_id") == self.Id ? "b_entity_id" : "a_entity_id"), Standing: r.Number("standing")))
                .Where(r => !Facts.Get("entity", r.Other).Has("ended_event_id")).OrderByDescending(r => r.Standing)
                .Select(r => Phrases.Fill("legends.with_note", ("name", _book.Display("entity", r.Other)), ("note", FeelingOf(r.Standing)))));
        }
        page.AddItems("legends.guilds", Facts["entity"].Where(g => IsGuild(g) && !g.Has("ended_event_id")
                && Facts.Get("site", ValueOf(g, "site")!.Value).NumberOrNull("owner_entity_id") == self.Id)
            .Select(TellGuildItem));
        page.AddItems("legends.wars", Facts["event_collection"].Where(w => SidesOf(w.Number("collection_id")).Contains(self.Id))
            .OrderBy(w => w.Number("start_year")).Select(TellWarItem));
        page.AddItems("legends.places", TownsOf(self.Id).OrderByDescending(LegendBook.PeopleOf)
            .Select(s => Phrases.Fill("legends.with_note",
                ("name", _book.Display("site", s.Number("site_id"))),
                ("note", Phrases.Fill("legends.people_count", ("population", Phrases.Number(LegendBook.PeopleOf(s))))))).Select(LegendBook.Capitalize));
        AddStory(page, Facts.Events(realm: self.Id), self);
        page.Cell = realm.NumberOrNull("capital_site_id") is { } seat ? CellOf(Facts.Get("site", seat)) : null;
        return page.Finish();
    }

    /// <summary>The curse a house bears or bore, and since when it is gone.</summary>
    private string CurseOf(int house)
    {
        Fact? Find(string type) => Facts.EventsOf("dynasty", house).FirstOrDefault(e => e.Text("type") == type);
        if (Find("event.curse_borne") is not { } borne)
        {
            return "";
        }
        string curse = Phrases[borne.Json("params_json").GetProperty("curse_key").GetString()!];
        return _book.EndOfCurse(house) is { } lifted && lifted.Text("type") == "event.oath_renewed"
            ? Phrases.Fill("legends.curse_lifted", ("curse", curse), ("year", _plain.YearOf(lifted.Number("year")))) : curse;
    }

    private LegendPage TellHouse(LegendRef self)
    {
        Fact house = Facts.Get("dynasty", self.Id);
        var page = new Page(Phrases, self);
        page.Begin(Chapter.Houses, NameOf(Chapter.Houses), _plain.Display("dynasty", self.Id));
        page.AddField("legends.realm", _book.Display("entity", house.Number("entity_id")));
        page.AddField("legends.founder", _book.Display("figure", house.Number("founder_figure_id")));
        page.AddField("legends.time", TermOf(house.Number("founded_year"), house.NumberOrNull("ended_year")));
        page.AddField("legends.curse", CurseOf(self.Id));
        page.AddField("legends.saga", _sagas.Value.FirstOrDefault(s => s.House == self.Id) is { } saga
            ? LinkedText.Mark(_plain.TitleOf(saga), new LegendRef("saga", self.Id)) : "");

        // The tree goes from each parent to the children of the same house. Who has no parent in it is a root.
        Dictionary<int, Fact> members = Facts["figure"].Where(f => f.NumberOrNull("dynasty_id") == self.Id).ToDictionary(f => f.Number("figure_id"));
        ILookup<int, int> children = Facts["figure_link"]
            .Where(l => l.Text("link_type") == "link.child" && members.ContainsKey(l.Number("figure_id")) && members.ContainsKey(l.Number("other_figure_id")))
            .ToLookup(l => l.Number("figure_id"), l => l.Number("other_figure_id"));
        HashSet<int> born = [.. children.SelectMany(c => c)];
        var told = new HashSet<int>();
        var tree = new List<(int, string, int, bool[])>();
        void AddBranch(int id, bool[] branches)
        {
            tree.Add((id, NameAndYears(id), branches.Length, branches));
            int[] heirs = [.. children[id].OrderBy(BirthOf).Where(told.Add)];
            for (int i = 0; i < heirs.Length; i++)
            {
                AddBranch(heirs[i], [.. branches, i < heirs.Length - 1]);
            }
        }
        foreach (int root in members.Keys.Where(id => !born.Contains(id)).OrderBy(BirthOf).Where(told.Add))
        {
            AddBranch(root, []);
        }
        if (tree.Count == 0)
        {
            // The founder lost the throne before there was a child, and founded another house later.
            AddBranch(house.Number("founder_figure_id"), []);
        }
        AddLives(page, "legends.family_tree", tree);
        AddStory(page, Facts.EventsOf("dynasty", self.Id), self);
        return page.Finish();
    }

    private LegendPage TellSite(LegendRef self)
    {
        Fact site = Facts.Get("site", self.Id);
        var page = new Page(Phrases, self);
        page.Begin(Chapter.Places, NameOf(Chapter.Places), _plain.Display("site", self.Id));
        page.Add(LineKind.Body, _book.TellSite(site));
        page.AddField("legends.livelihood", site.TextOrNull("livelihood_key") is { } way ? Phrases[way] : "");
        page.AddField("legends.work_here", Phrases.Join(Facts["site_occupation"].Where(w => w.Number("site_id") == self.Id).OrderByDescending(w => w.Number("workers"))
            .Select(w => Phrases.Fill("legends.with_note",
                ("name", LinkOf(_plain.Occupations.First(o => o.Key == w.Text("occupation_key")))), ("note", Phrases.Number(w.Number("workers")))))));
        page.AddItems("legends.guilds", Facts["entity"].Where(g => IsGuild(g) && ValueOf(g, "site") == self.Id).Select(TellGuildItem));
        page.AddItems("legends.holy", Facts["holy_site"].Where(h => h.Number("site_id") == self.Id).Select(h => Phrases.Fill("legends.with_note",
            ("name", _book.Display("entity", h.Number("faith_entity_id"))), ("note", Phrases[h.Text("reason_key")]))));
        page.AddItems("legends.relics", TellRelics("legends.keeps", Facts["artifact"]
            .Where(a => a.TextOrNull("holder_kind") == "site" && a.NumberOrNull("holder_id") == self.Id)));
        page.AddItems("legends.monsters", Facts["figure"].Where(f => Facts.IsBeast(f) && f.NumberOrNull("home_site_id") == self.Id)
            .Select(f => Phrases.Fill("legends.with_note", ("name", _book.Display("figure", f.Number("figure_id"))), ("note", _plain.LifeOf(f))))
            .Concat(Facts["entity"].Where(e => e.Text("type") == "entity.band" && !e.Has("ended_event_id") && ValueOf(e, "site") == self.Id)
                .Select(b => _book.Display("entity", b.Number("entity_id")))).Select(LegendBook.Capitalize));
        page.AddItems("legends.people", Facts["figure"].Where(f => !Facts.IsBeast(f) && f.NumberOrNull("home_site_id") == self.Id)
            .OrderByDescending(f => !f.Has("death_year")).ThenByDescending(f => f.Number("birth_year"))
            .Select(f => Phrases.Fill("legends.with_note", ("name", _book.Display("figure", f.Number("figure_id"))), ("note", AboutPerson(f)))));
        AddStory(page, Facts.EventsOf("site", self.Id), self);
        page.Cell = CellOf(site);
        return page.Finish();
    }

    private LegendPage TellRelic(LegendRef self)
    {
        Fact relic = Facts.Get("artifact", self.Id);
        var page = new Page(Phrases, self);
        page.Begin(Chapter.Relics, NameOf(Chapter.Relics), _plain.Display("artifact", self.Id));
        page.Add(LineKind.Body, LegendBook.Capitalize(MakeOf(relic)));
        page.AddField("legends.quality", Phrases.Fill("legends.of_hundred", ("value", relic.Number("quality"))));
        page.AddField("legends.maker", relic.NumberOrNull("creator_figure_id") is { } maker ? _book.Display("figure", maker) : "");
        page.AddField("legends.now_label", HolderOf(relic, _book));
        AddStory(page, Facts.EventsOf("artifact", self.Id), self);
        page.Cell = (relic.Number("last_cell_x"), relic.Number("last_cell_y"));
        return page.Finish();
    }

    private LegendPage TellWar(LegendRef self)
    {
        Fact war = Facts.Get("collection", self.Id);
        Fact[] events = [.. Facts.EventsOf("collection", self.Id)];
        var page = new Page(Phrases, self);
        page.Begin(Chapter.Wars, NameOf(Chapter.Wars), _plain.Display("collection", self.Id));
        page.Add(LineKind.Body, LegendBook.Capitalize(Phrases[war.Text("type")]));
        page.AddField("legends.sides", Phrases.Join(SidesOf(self.Id).Select(id => _book.Display("entity", id))));
        page.AddField("legends.time", TermOf(war.Number("start_year"), war.NumberOrNull("end_year")));
        page.AddField("legends.battles_won", Phrases.Join(events.Where(e => e.Text("type") == "event.battle")
            .Select(e => Facts.ParticipantsOf(e).First(p => p.Text("role") == "victor").Number("ref_id")).CountBy(id => id).OrderByDescending(v => v.Value)
            .Select(v => Phrases.Fill("legends.with_note", ("name", _book.Display("entity", v.Key)), ("note", v.Value)))));
        if (events.Length > 0)
        {
            AddChain(page, "legends.why", events[0], Facts.CausesOf, self);
        }
        int story = page.Lines.Count;
        AddStory(page, events, self);
        page.Year = war.Number("start_year");
        AddRoute(page, story, _plain.Display("collection", self.Id));
        page.Cell = events.Select(e => e.NumberOrNull("site_id")).OfType<int>().Select(id => ((int, int)?)CellOf(Facts.Get("site", id))).FirstOrDefault();
        return page.Finish();
    }

    private LegendPage TellEvent(LegendRef self)
    {
        Fact e = Facts.Get("event", self.Id);
        var page = new Page(Phrases, self);
        page.Begin(Chapter.Timeline, NameOf(Chapter.Timeline), LegendBook.Capitalize(_plain.DateOf(e)));
        page.Add(LineKind.Body, _book.Tell(e));
        Legends.Age age = Facts.AgeOf(e);
        page.AddField("ages.age", LinkedText.Mark(_plain.NameOf(age.Key), new LegendRef("age", (int)age.Key)));
        // Only a year that is known exactly can be counted.
        page.AddField("ages.since_first_pair",
            HistoryEvent.PrecisionOf(e.Number("year")) == DatePrecision.Exact ? Phrases.Number(Facts.YearsSinceFirstPair(e.Number("year"))) : "");
        page.AddField("legends.part_of", e.NumberOrNull("collection_id") is { } war ? _book.Display("collection", war) : "");
        AddChain(page, "legends.why", e, Facts.CausesOf, self);
        AddChain(page, "legends.effects", e, Facts.EffectsOf, self);
        page.Cell = PlaceOf(e);
        page.Year = e.Number("year");
        return page.Finish();
    }

    private LegendPage TellFaith(LegendRef self)
    {
        Fact faith = Facts.Get("entity", self.Id);
        var page = new Page(Phrases, self);
        page.Begin(Chapter.Faiths, NameOf(Chapter.Faiths), _plain.Display("entity", self.Id));
        page.AddField("legends.grew_from", faith.NumberOrNull("parent_entity_id") is { } old ? _book.Display("entity", old) : "");
        page.AddItems("legends.gods", GodsOf(faith).Select(_book.TellGod));
        page.AddItems("legends.followers", FollowersOf(self.Id).Select(TellFollower));
        page.AddItems("legends.holy_places", Facts["holy_site"].Where(h => h.Number("faith_entity_id") == self.Id).Select(_book.TellHolySite).Select(LegendBook.Capitalize));
        AddStory(page, Facts.EventsOf("entity", self.Id), self);
        return page.Finish();
    }

    private LegendPage TellSpecies(LegendRef self)
    {
        Fact species = Facts.Get("species", self.Id);
        var page = new Page(Phrases, self);
        page.Begin(Chapter.Origins, NameOf(Chapter.Origins), _plain.Display("species", self.Id));
        page.Add(LineKind.Body, LegendBook.Capitalize(AboutSpecies(species)));
        page.AddField("legends.descends_from", species.NumberOrNull("parent_species_id") is { } parent
            ? _book.Display("species", parent)
            : Phrases.Join(Facts["forebear"].Where(f => !IsHero(f)).Select(f => _book.Display("forebear", f.Number("forebear_id")))));
        page.AddField("legends.shaped_by", _book.TellGod(species.Number("shaper_entity_id")));
        page.AddField("legends.change", species.TextOrNull("change_key") is { } change ? Phrases[change] : "");
        page.AddField("legends.gone", AgeOf(species, "ended_event_id"));
        page.AddItems("legends.descendants", Facts["species"].Where(s => s.NumberOrNull("parent_species_id") == self.Id).OrderBy(s => s.Number("emerged_year"))
            .Select(s => Phrases.Fill("legends.with_note", ("name", _book.Display("species", s.Number("species_id"))), ("note", AboutSpecies(s)))).Select(LegendBook.Capitalize));
        if (species.TextOrNull("race_key") is { } race)
        {
            page.AddItems("legends.realms", Facts.Realms.Where(r => r.Text("race_key") == race).Select(r => _book.Display("entity", r.Number("entity_id"))).Select(LegendBook.Capitalize));
        }
        AddStory(page, Facts.EventsOf("species", self.Id), self);
        page.Cell = CellOf(species);
        return page.Finish();
    }

    private LegendPage TellForebear(LegendRef self)
    {
        Fact forebear = Facts.Get("forebear", self.Id);
        Fact species = Facts.Get("species", forebear.Number("species_id"));
        var page = new Page(Phrases, self);
        page.Begin(Chapter.Origins, NameOf(Chapter.Origins), _plain.Display("forebear", self.Id));
        page.Add(LineKind.Body, LegendBook.Capitalize(Phrases.Fill(IsHero(forebear) ? "legends.hero_of" : "legends.forebear_of", ("species", _book.Display("species", species.Number("species_id"))))));
        page.AddField("legends.sex", Phrases[forebear.Text("sex")]);
        page.AddField("legends.made_by", _book.TellGod(species.Number("shaper_entity_id")));
        page.AddItems("legends.peoples_today", Facts["species"].Where(s => s.Has("race_key") && !IsHero(forebear))
            .Select(s => _book.Display("species", s.Number("species_id"))).Select(LegendBook.Capitalize));
        page.AddItems("legends.oaths", _oaths.Value.Where(o => o.Origin.Any(e => Facts.ParticipantsOf(e).Any(p => p.Text("kind") == "forebear" && p.Number("ref_id") == self.Id)))
            .Select(o => LinkedText.Mark(_plain.TitleOf(o), RefOf(o))));
        AddStory(page, Facts.EventsOf("forebear", self.Id), self);
        page.Cell = CellOf(species);
        return page.Finish();
    }

    private string LinkOf(Occupation occupation) => LinkedText.Mark(Phrases[occupation.Key], RefOf(occupation));

    private string TellGuildItem(Fact guild) => LegendBook.Capitalize(Phrases.Fill("legends.with_note",
        ("name", _book.Display("entity", guild.Number("entity_id"))), ("note", AboutGuild(guild))));

    /// <summary>What an occupation is, where it came from, what came of it, and who does it.</summary>
    /// <param name="self">The id is the place in the definitions, from 1.</param>
    private LegendPage TellOccupation(LegendRef self)
    {
        Occupation occupation = _plain.Occupations[self.Id - 1];
        var page = new Page(Phrases, self);
        page.Begin(Chapter.Occupations, NameOf(Chapter.Occupations), Phrases[occupation.Key]);
        page.Add(LineKind.Body, Phrases[occupation.Key + "_about"]);
        page.AddField("legends.work_age", _plain.AgeOf(occupation));
        page.AddField("legends.work_from", occupation.From is { } from ? LinkOf(_plain.Occupations.First(o => o.Key == from)) : "");
        page.AddField("legends.work_tech", occupation.Tech is { } tech ? Phrases[tech] : "");
        page.AddItems("legends.work_led_to", _plain.Occupations.Where(o => o.From == occupation.Key).Select(LinkOf).Select(LegendBook.Capitalize));
        page.AddItems("legends.work_where", Facts["realm_occupation"].Where(w => w.Text("occupation_key") == occupation.Key && w.Number("workers") > 0)
            .OrderByDescending(w => w.Number("workers"))
            .Select(w => LegendBook.Capitalize(Phrases.Fill("legends.with_note", ("name", _book.Display("entity", w.Number("entity_id"))), ("note", CountOfWorkers(w.Number("workers")))))));
        page.AddItems("legends.guilds", Facts["entity"].Where(g => IsGuild(g) && g.Text("race_key") == occupation.Key).Select(TellGuildItem));
        AddStory(page, Facts["event"].Where(e => e.Text("type") is "event.work_began" or "event.first_worker" or "event.work_taken_up" or "event.work_given_up" or "event.tech_discovered"
            && e.Json("params_json").GetProperty("work_key").GetString() == occupation.Key), self);
        return page.Finish();
    }

    private LegendPage TellGuild(LegendRef self)
    {
        Fact guild = Facts.Get("entity", self.Id);
        Fact seat = Facts.Get("site", ValueOf(guild, "site")!.Value);
        var page = new Page(Phrases, self);
        page.Begin(Chapter.Occupations, NameOf(Chapter.Occupations), _plain.Display("entity", self.Id));
        page.Add(LineKind.Body, LegendBook.Capitalize(AboutGuild(guild)));
        page.AddField("legends.occupation", LinkOf(_plain.Occupations.First(o => o.Key == guild.Text("race_key"))));
        page.AddField("legends.home", _book.Display("site", seat.Number("site_id")));
        page.AddField("legends.founder", _book.Display("figure", ValueOf(guild, "founder")!.Value));
        page.AddField(guild.Has("ended_event_id") ? "legends.guild_last_master" : "legends.guild_master", _book.Display("figure", ValueOf(guild, "head")!.Value));
        AddStory(page, Facts.EventsOf("entity", self.Id), self);
        page.Cell = CellOf(seat);
        return page.Finish();
    }

    private LegendPage TellSchool(LegendRef self)
    {
        Fact school = Facts.Get("entity", self.Id);
        var page = new Page(Phrases, self);
        page.Begin(Chapter.Schools, NameOf(Chapter.Schools), _plain.Display("entity", self.Id));
        page.Add(LineKind.Body, LegendBook.Capitalize(AboutSchool(school)));
        page.Add(LineKind.Body, Phrases[school.Text("race_key") + "_about"]);
        page.AddField("legends.founder", _book.Display("figure", ValueOf(school, "founder")!.Value));
        page.AddField(school.Has("ended_event_id") ? "legends.last_head" : "legends.head", _book.Display("figure", ValueOf(school, "head")!.Value));
        page.AddField("legends.broke_from", school.NumberOrNull("parent_entity_id") is { } parent ? _book.Display("entity", parent) : "");
        page.AddField("legends.canon", ValueOf(school, "canon") is { } canon ? _book.Display("entity", canon) : "");
        page.AddItems("legends.branches", Facts["entity"].Where(e => e.Text("type") == "entity.school" && e.NumberOrNull("parent_entity_id") == self.Id)
            .Select(e => _book.Display("entity", e.Number("entity_id"))).Select(LegendBook.Capitalize));
        page.AddItems("legends.members", MembersOf(self.Id).Select(c => Phrases.Fill("legends.with_note",
            ("name", _book.Display("figure", c.Number("figure_id"))),
            ("note", Phrases.Join([Phrases[c.Text("stage_key")], _plain.LifeOf(Facts.Get("figure", c.Number("figure_id")))])))));
        AddStory(page, Facts.EventsOf("entity", self.Id), self);
        return page.Finish();
    }

    private LegendPage TellCanon(LegendRef self)
    {
        Fact canon = Facts.Get("entity", self.Id);
        var page = new Page(Phrases, self);
        page.Begin(Chapter.Schools, NameOf(Chapter.Schools), _plain.Display("entity", self.Id));
        page.Add(LineKind.Body, LegendBook.Capitalize(AboutCanon(canon)));
        page.AddField("legends.author", ValueOf(canon, "author") is { } author ? _book.Display("figure", author) : Phrases["legends.author_unknown"]);
        page.AddField("legends.learned_from", canon.NumberOrNull("parent_entity_id") is { } parent ? _book.Display("entity", parent) : "");
        page.AddField("legends.lost_near", ValueOf(canon, "site") is { } site ? _book.Display("site", site) : "");
        page.AddItems("legends.taught_at", Facts["entity"].Where(e => e.Text("type") == "entity.school" && ValueOf(e, "canon") == self.Id)
            .Select(e => _book.Display("entity", e.Number("entity_id"))).Select(LegendBook.Capitalize));
        // Who wrote a book from what they learned in this one has read it too.
        HashSet<int?> followers = [.. Facts["entity"].Where(e => e.Text("type") == "entity.canon" && e.NumberOrNull("parent_entity_id") == self.Id)
            .Select(e => ValueOf(e, "author"))];
        page.AddItems("legends.readers", Facts["cultivator"].Where(c => c.NumberOrNull("canon_entity_id") == self.Id || followers.Contains(c.Number("figure_id")))
            .Select(c => _book.Display("figure", c.Number("figure_id"))));
        AddStory(page, Facts.EventsOf("entity", self.Id), self);
        return page.Finish();
    }

    private LegendPage TellBand(LegendRef self)
    {
        Fact band = Facts.Get("entity", self.Id);
        var page = new Page(Phrases, self);
        page.Begin(Chapter.Monsters, NameOf(Chapter.Monsters), _plain.Display("entity", self.Id));
        page.Add(LineKind.Body, LegendBook.Capitalize(AboutBand(band)));
        JsonElement values = band.Json("values_json");
        if (!band.Has("ended_event_id"))
        {
            page.AddField("legends.lair", ValueOf(band, "site") is { } nest ? _book.Display("site", nest) : "");
            page.Cell = (values.GetProperty("cell")[0].GetInt32(), values.GetProperty("cell")[1].GetInt32());
        }
        AddStory(page, Facts.EventsOf("entity", self.Id), self);
        return page.Finish();
    }

    // Parts of pages.

    private void AddStory(Page page, IEnumerable<Fact> events, LegendRef self)
    {
        LegendLine[] lines = [.. LinesOf(events, self)];
        if (lines.Length > 0)
        {
            page.Add(LineKind.Heading, Phrases["legends.story"]);
            page.Lines.AddRange(lines);
        }
    }

    /// <summary>One line for each event. When many relics pass on together, only the first is told in full.</summary>
    private IEnumerable<LegendLine> LinesOf(IEnumerable<Fact> events, LegendRef self)
    {
        Fact[] all = [.. events];
        for (int i = 0; i < all.Length;)
        {
            Fact first = all[i];
            int next = i + 1;
            if (Passing.Contains(first.Text("type")))
            {
                string deed = DeedOf(first);
                while (next < all.Length && DeedOf(all[next]) == deed)
                {
                    next++;
                }
            }
            LegendLine line = LineOf(first, self);
            string[] others = [.. all[(i + 1)..next].Select(RelicOf).Where(r => r != self.Id || self.Kind != "artifact").Select(r => _book.Display("artifact", r))];
            yield return others.Length == 0 ? line : line with
            {
                Text = LinkedText.Parse(Phrases.Fill("legends.and_more", ("told", _book.Tell(first)), ("count", others.Length), ("names", Phrases.Join(others))), self),
            };
            i = next;
        }

        int RelicOf(Fact e) => Facts.ParticipantsOf(e).First(p => p.Text("kind") == "artifact").Number("ref_id");
        // The same thing at the same time to the same people.
        string DeedOf(Fact e) => string.Join(' ', Facts.ParticipantsOf(e).Where(p => p.Text("kind") != "artifact").Select(p => $"{p.Text("kind")}{p.Number("ref_id")}")
            .Prepend($"{e.Text("type")} {e.Number("year")} {e.NumberOrNull("month")}"));
    }

    /// <summary>What led to an event or came of it, and what led to that, each a step deeper.</summary>
    private void AddChain(Page page, string heading, Fact e, Func<Fact, IEnumerable<Fact>> next, LegendRef self)
    {
        var told = new HashSet<Fact> { e };
        void AddNext(Fact from, int level)
        {
            foreach (Fact link in next(from).Where(told.Add))
            {
                page.Lines.Add(LineOf(link, self, level));
                if (level + 1 < LongestChain)
                {
                    AddNext(link, level + 1);
                }
            }
        }
        int place = page.Lines.Count;
        AddNext(e, 0);
        if (page.Lines.Count > place)
        {
            page.Lines.Insert(place, new LegendLine(LineKind.Heading, LinkedText.Parse(Phrases[heading])));
        }
    }

    /// <summary>All of them in one line, for a treasury can be large. Nothing if there are none.</summary>
    private IEnumerable<string> TellRelics(string label, IEnumerable<Fact> relics)
    {
        string names = Phrases.Join(relics.Select(r => Phrases.Fill("legends.with_note", ("name", _book.Display("artifact", r.Number("artifact_id"))), ("note", MakeOf(r)))));
        return names == "" ? [] : [Phrases.Fill("legends.field", ("label", Phrases[label]), ("value", names))];
    }

    private string TellWarItem(Fact war) => LegendBook.Capitalize(Phrases.Fill("legends.with_note",
        ("name", _book.Display("collection", war.Number("collection_id"))),
        ("note", TermOf(war.Number("start_year"), war.NumberOrNull("end_year")))));

    private string SkillsOf(Fact figure)
    {
        const int Least = 40;
        JsonElement traits = figure.Json("traits_json");
        return Phrases.Join(Skills.Select(s => (Name: s, Value: traits.GetProperty(s).GetInt32())).Where(s => s.Value >= Least)
            .OrderByDescending(s => s.Value).Select(s => $"{Phrases["legends." + s.Name]} {s.Value}"));
    }

    private string FeelingOf(int standing) => Phrases[standing switch
    {
        >= 50 => "legends.close",
        >= 15 => "legends.friendly",
        > -15 => "legends.cool",
        > -50 => "legends.unfriendly",
        _ => "legends.hostile",
    }];

    private int BirthOf(int figure) => Facts.Get("figure", figure).Number("birth_year");

    /// <summary>Where an event was, or null if nobody knows.</summary>
    private (int X, int Y)? PlaceOf(Fact e) =>
        e.NumberOrNull("cell_x") is { } x && e.NumberOrNull("cell_y") is { } y ? (x, y)
        : e.NumberOrNull("site_id") is { } site ? CellOf(Facts.Get("site", site))
        : null;

    private static (int X, int Y) CellOf(Fact site) => (site.Number("cell_x"), site.Number("cell_y"));

    /// <summary>A whole number among the values of an entity, if it has one by that name.</summary>
    private static int? ValueOf(Fact entity, string name) =>
        entity.Json("values_json").TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.Number ? value.GetInt32() : null;
}
