using HistoryGen.Core.History;

namespace HistoryGen.Core.Legends;

/// <summary>The parts of the legends. Each but the first is a list, and everything in it has its own page.</summary>
public enum Chapter
{
    /// <summary>The state of the world in short, and the way to the other chapters.</summary>
    World,

    /// <summary>The stories that lie in the history.</summary>
    Tales,

    /// <summary>The gods, the ways and stages to become one, and everyone who tried.</summary>
    Heaven,

    /// <summary>The first pair, and the tree of all that came from it.</summary>
    Origins,
    Timeline,
    People,
    Realms,
    Places,
    Houses,
    Wars,
    Relics,
    Faiths,

    /// <summary>What people do for a living, from the oldest work to the newest, and the guilds.</summary>
    Occupations,

    /// <summary>The schools of those who want to ascend, and their books.</summary>
    Schools,
    Monsters,
}

public enum FilterKind
{
    All,

    /// <summary>Only events that shaped the world.</summary>
    Major,

    /// <summary>Only events of one age.</summary>
    Age,

    /// <summary>A hundred years of a long chronicle. The id is 1 for the years 1 to 100.</summary>
    Century,

    /// <summary>Only people who are alive.</summary>
    Living,

    /// <summary>Only people who have ruled a realm.</summary>
    Rulers,

    /// <summary>Only gods.</summary>
    Gods,

    /// <summary>Only what belongs to one realm.</summary>
    Realm,

    /// <summary>Only stories about one theme. The id is a <see cref="NovelTheme"/>.</summary>
    Theme,
}

/// <param name="Id">Which realm or age, if the kind is one of these.</param>
public readonly record struct LegendFilter(FilterKind Kind, int Id = 0);

public enum LineKind
{
    Title,

    /// <summary>Stands above several headings.</summary>
    PartHeading,
    Heading,
    Body,

    /// <summary>One of a list of sentences.</summary>
    Item,

    /// <summary>One of a list of things to open. The first line is its name.</summary>
    Row,
}

/// <param name="Target">What to open when the line is picked and not a name in it.</param>
/// <param name="Level">How deep the line stands in a tree. 0 is the root.</param>
/// <param name="Stop">The number of its place on the route of the page, or 0.</param>
public sealed record LegendLine(LineKind Kind, LinkedText Text, LegendRef? Target = null, int Level = 0, int Stop = 0)
{
    /// <summary>The life of the person that the line names, to show beside it.</summary>
    public LegendLife? Life { get; init; }

    /// <summary>A picture to show above the line, which is about it.</summary>
    public LegendChart? Chart { get; init; }

    /// <summary>Whether the line is a key to a chart, and to which realm, as in <see cref="LegendSeries"/>.</summary>
    public (bool IsKey, int? Realm) Key { get; init; }
}

/// <param name="Cell">Where on the map it is, if it has one place.</param>
/// <param name="Year">When it was, if it belongs to one time. It may lie before the chronicle.</param>
/// <param name="Route">Where it took place, if that is more than one place.</param>
public sealed record LegendPage(IReadOnlyList<LegendLine> Lines, (int X, int Y)? Cell = null, int? Year = null, LegendRoute? Route = null)
{
    /// <summary>The line at which each chapter of a novel begins.</summary>
    public IReadOnlyList<int> Chapters { get; init; } = [];

    /// <summary>The page as plain text from its title on, to take elsewhere.</summary>
    public string Write() => string.Join('\n', Lines.SkipWhile(l => l.Kind != LineKind.Title).Where(l => l.Chart is null).Select(l => l.Kind switch
    {
        LineKind.PartHeading or LineKind.Heading => "\n" + l.Text.Text,
        LineKind.Item => new string(' ', 2 * l.Level) + "- " + l.Text.Text,
        _ => l.Text.Text,
    })) + "\n";
}

/// <summary>
/// The legends of a world as pages that point to one another: a page for each person, realm, house,
/// place, war, relic, faith, god, way to ascend and stage of it, occupation, guild, school, monster and event, and lists to find them in. In one language, as the book is.
/// </summary>
public sealed partial class LegendPages
{
    private const int MostTales = 40;
    private const int MostSagas = 3;

    /// <summary>In a history of up to so many years the first page can look for a novel without a wait.</summary>
    private const int MostYearsToSearch = 200;

    /// <summary>Events at least this important are major.</summary>
    private const int Major = 45;

    /// <summary>The best tale of the world. It is only sought when someone opens it.</summary>
    private static readonly LegendRef FirstTale = new("tale", 0);

    private readonly LegendBook _plain;
    private readonly LegendBook _book;
    private readonly Dictionary<Chapter, Entry[]> _entries = [];
    private readonly Lazy<IReadOnlyList<Tale>> _tales;
    private readonly Lazy<IReadOnlyList<Saga>> _sagas;
    private readonly Lazy<IReadOnlyList<OathStory>> _oaths;
    private Dictionary<int, Fact>? _faithNow;

    /// <param name="book">Tells the world. Whether it marks names makes no difference.</param>
    public LegendPages(LegendBook book)
    {
        _plain = book.WithMarks(false);
        _book = book.WithMarks(true);
        _tales = new(() => _plain.FindTales(MostTales));
        _sagas = new(() => _plain.FindSagas(MostSagas));
        _oaths = new(_plain.FindOaths);
    }

    private Facts Facts => _book.Facts;

    public Phrasebook Phrases => _book.Phrases;

    /// <summary>The ways to narrow a list. The first is the one to begin with.</summary>
    public IReadOnlyList<LegendFilter> FiltersOf(Chapter chapter)
    {
        FilterKind[] kinds = chapter switch
        {
            Chapter.Timeline => [FilterKind.Major, FilterKind.All],
            Chapter.Heaven => [FilterKind.All, FilterKind.Gods, FilterKind.Living],
            Chapter.People => [FilterKind.All, FilterKind.Living, FilterKind.Rulers],
            _ => [FilterKind.All],
        };
        bool hasRealms = chapter is Chapter.Timeline or Chapter.People or Chapter.Places or Chapter.Houses;
        return
        [
            .. kinds.Select(k => new LegendFilter(k)),
            .. chapter == Chapter.Timeline ? Facts.Ages.Select(a => new LegendFilter(FilterKind.Age, (int)a.Key)) : [],
            .. chapter == Chapter.Timeline && Facts.EndYear > 100 ? Enumerable.Range(1, (Facts.EndYear + 99) / 100).Select(c => new LegendFilter(FilterKind.Century, c)) : [],
            .. chapter == Chapter.Tales ? Themes.Select(t => t.Filter) : [],
            .. hasRealms ? Facts.Realms.Select(r => new LegendFilter(FilterKind.Realm, r.Number("entity_id"))) : [],
        ];
    }

    public string NameOf(LegendFilter filter) => filter.Kind switch
    {
        FilterKind.Realm => LegendBook.Capitalize(_plain.Display("entity", filter.Id)),
        FilterKind.Age => _plain.NameOf((AgeKey)filter.Id),
        FilterKind.Theme => Phrases["theme." + ((NovelTheme)filter.Id).ToString().ToLowerInvariant()],
        FilterKind.Century => LegendBook.Capitalize(TermOf((filter.Id * 100) - 99, Math.Min(filter.Id * 100, Facts.EndYear))),
        _ => Phrases["legends.filter_" + filter.Kind.ToString().ToLowerInvariant()],
    };

    public string NameOf(Chapter chapter) => Phrases["legends." + chapter.ToString().ToLowerInvariant()];

    /// <summary>The list of a chapter. With a search, the first chapter lists what was found in all of them.</summary>
    /// <param name="search">Only what has all these words somewhere in its text.</param>
    public LegendPage List(Chapter chapter, LegendFilter filter, string search = "")
    {
        string[] words = WordsOf(search);
        if (chapter == Chapter.World)
        {
            return words.Length == 0 ? TellWorld() : Find(search, words);
        }
        Entry[] found =
        [
            .. EntriesOf(chapter).Where(e => IsIn(e, filter)
                && HasAll(e.Line.Text.Text, words)),
        ];
        var page = new Page(Phrases, null);
        page.Add(LineKind.Title, Phrases.Fill("legends.counted", ("chapter", NameOf(chapter)), ("count", Phrases.Number(found.Length))));
        if (found.Length == 0)
        {
            page.Add(LineKind.Body, Phrases["legends.nothing_found"]);
        }
        if (chapter == Chapter.Timeline)
        {
            foreach (IGrouping<int, Entry> age in found.GroupBy(e => e.Age))
            {
                page.Add(LineKind.Heading, LinkedText.Mark(_plain.NameOf((AgeKey)age.Key), new LegendRef("age", age.Key)));
                if (age.Key != (int)AgeKey.Chronicles)
                {
                    page.Lines.AddRange(age.Select(e => e.Line));
                    continue;
                }
                foreach (IGrouping<int, Entry> year in age.GroupBy(e => Facts.Get("event", e.Line.Target!.Value.Id).Number("year")))
                {
                    page.Add(LineKind.Heading, LegendBook.Capitalize(_plain.YearOf(year.Key)));
                    page.Lines.AddRange(year.Select(e => e.Line));
                }
            }
        }
        else
        {
            if (chapter == Chapter.Heaven && filter.Kind == FilterKind.All && words.Length == 0)
            {
                page.Add(LineKind.Body, Phrases["legends.heaven_about"]);
            }
            if (chapter == Chapter.Realms && filter.Kind == FilterKind.All && words.Length == 0)
            {
                AddRealmsOverTime(page);
                page.Add(LineKind.Heading, Phrases["chart.each"]);
            }
            foreach (IGrouping<string, Entry> section in found.GroupBy(e => e.Section))
            {
                if (section.Key != "")
                {
                    page.Add(LineKind.Heading, Phrases[section.Key]);
                }
                page.Lines.AddRange(section.Select(e => e.Line));
            }
        }
        return page.Finish();
    }

    /// <summary>The page of one thing.</summary>
    /// <exception cref="ArgumentException">The reference is to a chapter, which <see cref="List"/> shows.</exception>
    public LegendPage Open(LegendRef target) => target.Kind switch
    {
        "figure" => TellFigure(target),
        "site" => TellSite(target),
        "dynasty" => TellHouse(target),
        "artifact" => TellRelic(target),
        "collection" => TellWar(target),
        "event" => TellEvent(target),
        "desk" => TellDesk(),
        "themes" => FindThemes(),
        "age" => TellAge(target),
        "tale" => TellTale(target),
        "saga" => TellSaga(target),
        "oath" => TellOath(target),
        "novel" => TellNovel(target),
        "species" => TellSpecies(target),
        "forebear" => TellForebear(target),
        "occupation" => TellOccupation(target),
        "way" => TellWay(target),
        "stage" => TellStage(target),
        "entity" => Facts.Get("entity", target.Id).Text("type") switch
        {
            "entity.civilization" => TellRealm(target),
            "entity.religion" => TellFaith(target),
            "entity.deity" => TellGod(target),
            "entity.school" => TellSchool(target),
            "entity.canon" => TellCanon(target),
            "entity.guild" => TellGuild(target),
            _ => TellBand(target),
        },
        _ => throw new ArgumentException($"There is no page of a {target.Kind}.", nameof(target)),
    };

    private string TermOf(int from, int? to) => _plain.TermOf(from, to);

    /// <summary>A page while it is written.</summary>
    private sealed class Page(Phrasebook phrases, LegendRef? self)
    {
        public List<LegendLine> Lines { get; } = [];

        public (int X, int Y)? Cell { get; set; }

        public int? Year { get; set; }

        public LegendRoute? Route { get; set; }

        public void Add(LineKind kind, string marked, LegendRef? target = null, int level = 0) =>
            Lines.Add(new LegendLine(kind, LinkedText.Parse(marked, self), target, level));

        /// <summary>The chapter it is from, as the way back there, and its name.</summary>
        public void Begin(Chapter chapter, string chapterName, string title)
        {
            Add(LineKind.Body, LinkedText.Mark(chapterName, new LegendRef(chapter)));
            Add(LineKind.Title, LegendBook.Capitalize(title));
        }

        /// <summary>A line such as "Born: year 12".</summary>
        public void AddField(string label, string value)
        {
            if (value != "")
            {
                Add(LineKind.Body, phrases.Fill("legends.field", ("label", phrases[label]), ("value", value)));
            }
        }

        /// <summary>A part with a heading. Without items it is left out.</summary>
        public void AddItems(string heading, IEnumerable<string> items)
        {
            string[] all = [.. items];
            if (all.Length > 0)
            {
                Add(LineKind.Heading, phrases[heading]);
                foreach (string item in all)
                {
                    Add(LineKind.Item, item);
                }
            }
        }

        public LegendPage Finish() => new(Lines, Cell, Year, Route);
    }
}
