using System.Globalization;
using Client.Maps;
using Client.Ui;
using HistoryGen.Core.Cities;
using HistoryGen.Core.Legends;
using Microsoft.Xna.Framework.Graphics;
using Myra.Graphics2D;
using Myra.Graphics2D.UI;

namespace Client.Screens;

/// <summary>
/// Reads the legends of a world page by page, as a web browser does: names lead to other pages,
/// and there is a way back. Everything can be searched from every page, and each list can be searched and narrowed.
/// </summary>
public sealed class LegendBrowser : IDisposable
{
    /// <summary>Enough for "Copied" in every language.</summary>
    private const int ToolWidth = 84;

    /// <summary>The kind of page that shows the plan of a place.</summary>
    private const string PlanKind = "plan";

    // What the links at the top of a page do, and an event with a box to tick.
    private static readonly LegendRef RouteLink = new("route", 0);
    private static readonly LegendRef KeepLink = new("keep", 0);
    private static readonly LegendRef PickingLink = new("picking", 0);
    private static readonly LegendRef PickAllLink = new("picking", 1);
    private const string MomentKind = "moment";
    private const string ChapterKind = "chapter_line";

    private const int NoteHeight = 110;
    private const int LowNoteHeight = 56;

    /// <summary>The most of the page that a plan takes, so that there is room to read about it.</summary>
    private const float PlanShare = 0.55f;

    private static readonly LegendRef Start = new(Chapter.World);

    private readonly Label _backText;
    private readonly Label _forwardText;
    private readonly Label _contentsText;
    private readonly Button _back;
    private readonly Button _forward;
    private readonly Label _searchText;
    private readonly Button _searchButton;
    private readonly Label _moreText;
    private readonly Button _more;
    private readonly Label _copyText;
    private readonly Button _copy;
    private bool _isSearching;
    private bool _showsMore;
    private readonly Func<string, Task<bool>>? _copier;
    private readonly Grid _tools;
    private readonly Label _searchCaption = Theme.Caption();
    private readonly TextBox _search;
    private readonly Picker _filter;
    private readonly TextPane _text = new();
    private readonly GraphicsDevice _device;
    private readonly PlanPane _plan;
    private PlanSheet? _smallPlan;
    private LegendBook? _book;
    private int _entriesFrom;
    private readonly Stack<Visit> _past = new();
    private readonly Stack<Visit> _future = new();
    private Visit _now = new(Start);
    private LegendPages? _pages;
    private LegendPage? _page;
    private bool _isFilling;
    private bool _isPicking;
    private readonly Func<string, string, string?>? _writer;
    private readonly Label _noteCaption = Theme.Caption();
    private readonly TextBox _note;
    private readonly Button _save;
    private readonly Label _saveText;
    private readonly VerticalStackPanel _desk;

    /// <param name="copier">Puts a text on the clipboard, and says whether it did. Without it, pages cannot be copied.</param>
    /// <param name="writer">Writes a file with this name and text, and says where it is. Without it, a story can only be copied.</param>
    public LegendBrowser(GraphicsDevice device, Func<string, Task<bool>>? copier, Func<string, string, string?>? writer)
    {
        _writer = writer;
        _note = Theme.TextBox("").WithPhoneKeyboard(() => _noteCaption.Text ?? "");
        _note.Multiline = _note.Wrap = true;
        _note.Height = NoteHeight;
        _note.TextChanged += (_, _) =>
        {
            if (!_isFilling)
            {
                Draft.Note = _note.Text ?? "";
            }
        };
        _save = Theme.TallButton(SaveDraft, out _saveText);
        _save.Visible = writer is not null;
        _device = device;
        _plan = new PlanPane(device) { Visible = false, VerticalAlignment = VerticalAlignment.Top };
        _plan.NumberPicked += number => _text.ScrollTo(_entriesFrom + number);
        _copier = copier;
        _copy = Theme.TallButton(Copy, out _copyText);
        _copy.Visible = false;
        _back = Theme.TallButton(GoBack, out _backText);
        _searchButton = Theme.TallButton(() =>
        {
            if (_isSearching)
            {
                EndSearch();
            }
            else
            {
                BeginSearch();
            }
        }, out _searchText);
        _more = Theme.TallButton(() =>
        {
            _showsMore = !_showsMore;
            ShowTools();
            Compose(_text.Scroll);
        }, out _moreText);
        _searchButton.Visible = _more.Visible = false;
        _searchButton.Width = _more.Width = ToolWidth;
        _forward = Theme.TallButton(() => Travel(_future, _past), out _forwardText);
        Button contents = Theme.TallButton(OpenContents, out _contentsText);
        _backText.Font = _forwardText.Font = Theme.Font(26);
        _backText.Text = "«";
        _forwardText.Text = "»";
        _back.Width = _forward.Width = Theme.FingerSize;
        _filter = new Picker(PickFilter).AsTall();
        _search = Theme.TextBox("").WithPhoneKeyboard(() => _searchCaption.Text ?? "");
        _search.Height = Theme.FingerSize;
        _search.Padding = new Thickness(8, 12);
        _search.TextChanged += (_, _) => Search();
        _text.Picked += Pick;

        var layout = new Layout();
        _tools = layout.Even(8, _filter.Root, layout.Stack(3, _searchCaption, _search));
        Root = layout.Rows(8,
            (ProportionType.Auto, layout.Columns(8, false, (ProportionType.Auto, _back), (ProportionType.Auto, _forward), (ProportionType.Fill, contents), (ProportionType.Auto, _searchButton), (ProportionType.Auto, _more))),
            (ProportionType.Auto, _copy),
            (ProportionType.Auto, _tools),
            (ProportionType.Auto, _plan),
            (ProportionType.Fill, _text),
            (ProportionType.Auto, _desk = layout.Stack(4, _noteCaption, _note, _save)));
        _desk.Visible = false;
    }

    /// <summary>Another page is shown.</summary>
    public event Action<LegendPage>? Opened;

    /// <summary>The reader wants to see the route of the page that is open.</summary>
    public event Action? RouteAsked;

    /// <summary>The year of the map, for the charts to mark.</summary>
    public Func<int?>? YearShown { get; set; }

    /// <summary>The reader wants to see the map of a year.</summary>
    public event Action<int>? YearAsked;

    /// <summary>Whether there is little height, as on a phone on its side. Then the desk has a small note and no search.</summary>
    public bool IsLow
    {
        get;
        set
        {
            field = value;
            _note.Height = value ? LowNoteHeight : NoteHeight;
            ShowTools();
        }
    }

    /// <summary>Whether the map is out of sight, so that a page has to lead there.</summary>
    public bool LeadsToMap
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                if (_page?.Route is not null && _pages is not null)
                {
                    _now.Scroll = _text.Scroll;
                    ShowText();
                }
            }
        }
    }

    /// <summary>What the writer takes from this world.</summary>
    public StoryDraft Draft { get; private set; } = new();

    /// <summary>The name of the world, for a story that is taken out of it.</summary>
    public string WorldName { get; set; } = "";

    /// <summary>The text of the page.</summary>
    public TextPane Text => _text;

    public Grid Root { get; }

    /// <summary>Finds the plan of a place, or null if it has none.</summary>
    public Func<int, CityPlan?> PlanOf { get; set; } = _ => null;

    /// <summary>The legends that are open, or null until there is a world.</summary>
    public LegendPages? Pages => _pages;

    /// <summary>The plan, while its page is open.</summary>
    public CameraPane? OpenPlan => _plan.Visible ? _plan : null;

    /// <summary>Draws the plans on the page. Call it before anything is drawn on the screen.</summary>
    public void DrawAside()
    {
        if (_plan.Visible)
        {
            int height = (int)Math.Min(Root.ActualBounds.Width, Root.ActualBounds.Height * PlanShare);
            if (_plan.Height != height)
            {
                _plan.Height = height;
            }
            _plan.DrawAside();
        }
        _text.DrawAside();
    }

    public void Dispose()
    {
        _plan.Dispose();
        _text.Dispose();
        _smallPlan?.Dispose();
    }

    /// <summary>Opens the legends of another world from the start.</summary>
    public void Read(LegendBook book, StoryDraft draft)
    {
        Draft = draft;
        _isPicking = false;
        _past.Clear();
        _future.Clear();
        _now = new Visit(Start);
        ReadAnew(book);
    }

    /// <summary>Tells the open page in another language or with other names.</summary>
    public void ReadAnew(LegendBook book)
    {
        _now.Scroll = _text.Scroll;
        _pages = new LegendPages(book) { Draft = Draft };
        _book = book;
        _contentsText.Write(book.Phrases["legends.contents"]);
        Show();
    }

    /// <summary>Shows a message in place of the legends, until there is a world to read about.</summary>
    public void Say(string text)
    {
        _pages = null;
        _copy.Visible = _plan.Visible = _desk.Visible = _searchButton.Visible = _more.Visible = false;
        _tools.Visible = false;
        _text.Show([new TextBlock(TextStyle.Body, text)]);
    }

    public void Open(LegendRef target)
    {
        if (target != _now.Target)
        {
            Go(new Visit(target));
        }
    }

    /// <summary>Goes to the page before this one, if there is one.</summary>
    public void GoBack() => Travel(_past, _future);

    /// <summary>Lets the reader write what to search for.</summary>
    public void BeginSearch()
    {
        if (_pages is null)
        {
            return;
        }
        _isSearching = true;
        ShowTools();
        if (Root.Desktop is { } desktop)
        {
            desktop.FocusedKeyboardWidget = _search;
        }
    }

    /// <summary>Puts the search away, and shows all again that it had left out.</summary>
    private void EndSearch()
    {
        _isSearching = false;
        if (_now.Search != "" || _now.Filter != 0)
        {
            (_now.Search, _now.Filter, _now.Scroll) = ("", 0, 0f);
            Show();
        }
        ShowTools();
    }

    private void OpenContents()
    {
        if (_now.Target != Start || _now.Search != "")
        {
            Go(new Visit(Start));
        }
    }

    /// <summary>Opens what was picked on the page. From one list to another, the search goes along.</summary>
    private void Pick(LegendRef target)
    {
        if (target == RouteLink)
        {
            RouteAsked?.Invoke();
            return;
        }
        if (target.Kind == ChartSheet.YearKind)
        {
            YearAsked?.Invoke(target.Id);
            return;
        }
        if (target == PickingLink)
        {
            _isPicking = !_isPicking;
            Compose(_text.Scroll);
            return;
        }
        if (target == PickAllLink)
        {
            Draft.ToggleAll(MomentsHere);
            Compose(_text.Scroll);
            return;
        }
        if (target.Kind == ChapterKind)
        {
            _text.ScrollTo(target.Id);
            return;
        }
        if (target == LegendPages.Themed)
        {
            _pages!.Open(target);
            Show();
            return;
        }
        if (target == KeepLink || target.Kind == MomentKind)
        {
            Draft.Toggle(target == KeepLink ? _now.Target : new LegendRef("event", target.Id));
            if (_now.Target == LegendPages.Desk)
            {
                _now.Scroll = _text.Scroll;
                Show(); // the outline is another one now
            }
            else
            {
                Compose(_text.Scroll);
            }
            return;
        }
        if (target.Kind == LegendPages.ThemeKind)
        {
            int filter = _pages!.FiltersOf(Chapter.Tales).TakeWhile(f => f != new LegendFilter(FilterKind.Theme, target.Id)).Count();
            Go(new Visit(new LegendRef(Chapter.Tales)) { Filter = filter });
            return;
        }
        if (_now.Search != "" && target.Chapter is { } chapter)
        {
            int all = _pages!.FiltersOf(chapter).TakeWhile(f => f.Kind != FilterKind.All).Count();
            Go(new Visit(target) { Search = _now.Search, Filter = all });
        }
        else
        {
            Open(target);
        }
    }

    private void Go(Visit visit)
    {
        if (_pages is null)
        {
            return;
        }
        _now.Scroll = _text.Scroll;
        _past.Push(_now);
        _future.Clear();
        _isSearching = false;
        _now = visit;
        Show();
    }

    private TextBlock BlockOf(LegendLine line, bool isNewPlace) => new(line.Kind switch
    {
        LineKind.Title => TextStyle.Title,
        LineKind.PartHeading => TextStyle.PartHeading,
        LineKind.Heading => TextStyle.Heading,
        LineKind.Item => TextStyle.Item,
        LineKind.Row => TextStyle.Row,
        _ => TextStyle.Body,
    }, line.Text.Text)
    {
        Links = line.Text.Links,
        Target = line.Target,
        Level = line.Level,
        Life = line.Life,
        Chart = line.Chart is { } chart ? new ChartSheet(chart, _pages!.Phrases, () => YearShown?.Invoke()) : null,
        Swatch = line.Key.IsKey ? ChartSheet.ColorOf(line.Key.Realm) : null,
        Sign = isNewPlace ? line.Stop.ToString(CultureInfo.InvariantCulture) : line.Kind == LineKind.Item && line.Life is null && _page?.Route is not null ? Theme.Look.Bullet : null, // all in one column
    };

    private void Travel(Stack<Visit> from, Stack<Visit> to)
    {
        if (_pages is not null && from.TryPop(out Visit? visit))
        {
            _now.Scroll = _text.Scroll;
            to.Push(_now);
            _isSearching = false;
            _now = visit;
            Show();
        }
    }

    private async void Copy()
    {
        LegendPage page = _page!;
        string done = _pages!.Phrases["legends.copied"];
        // The reader may have gone on by then.
        if (await _copier!(_now.Target == LegendPages.Desk ? _pages.WriteDraft(WorldName) : page.Write()) && page == _page)
        {
            _copyText.Write(done);
        }
    }

    /// <summary>The search and what can be done with the page take no room until they are asked for.</summary>
    private void ShowTools()
    {
        bool isDesk = _now.Target == LegendPages.Desk;
        _searchButton.Visible = _pages is not null && !(IsLow && isDesk);
        _more.Visible = _pages is not null && !isDesk && _now.Target.Kind != PlanKind;
        _tools.Visible = _searchButton.Visible && _isSearching;
        _copy.Visible = _copier is not null && _pages is not null && (isDesk || (_more.Visible && _showsMore));
        Theme.MarkPicked(_searchButton, _searchText, _isSearching);
        Theme.MarkPicked(_more, _moreText, _showsMore);
    }

    private void SaveDraft()
    {
        Phrasebook phrases = _pages!.Phrases;
        string? path = _writer!($"{phrases["desk.title"]}, {WorldName}", _pages.WriteDraft(WorldName));
        _saveText.Write(path is null ? phrases["desk.not_saved"] : phrases.Fill("desk.saved", ("path", path)));
    }

    private void PickFilter()
    {
        _now.Filter = _filter.Index;
        _now.Scroll = 0f;
        ShowText();
    }

    private void Search()
    {
        string search = _search.Text ?? "";
        if (_isFilling || _pages is null)
        {
            return;
        }
        if (_now.Target.Chapter is not null)
        {
            _now.Search = search;
            _now.Scroll = 0f;
            _copyText.Write(_pages.Phrases["legends.copy"]);
            ShowText();
        }
        else if (!string.IsNullOrWhiteSpace(search))
        {
            Go(new Visit(Start) { Search = search }); // a page of one thing has nothing to narrow
        }
    }

    private void Show()
    {
        _back.Enabled = _past.Count > 0;
        _forward.Enabled = _future.Count > 0;
        _backText.TextColor = _back.Enabled ? Theme.Text : Theme.Line;
        _forwardText.TextColor = _forward.Enabled ? Theme.Text : Theme.Line;
        _isSearching |= _now.Search != "" || _now.Filter != 0;
        ShowTools();
        _searchText.Write(_pages!.Phrases["viewer.search"]);
        _moreText.Write(_pages.Phrases["viewer.more"]);
        _forward.Visible = _forward.Enabled;
        _copyText.Write(_pages!.Phrases["legends.copy"]);
        _isFilling = true;
        _desk.Visible = _now.Target == LegendPages.Desk;
        _noteCaption.Write(_pages.Phrases["desk.note"]);
        _saveText.Write(_pages.Phrases["desk.save"]);
        if (_note.Text != Draft.Note)
        {
            _note.Text = Draft.Note;
        }
        _search.Text = _now.Search;
        _isFilling = false;
        IReadOnlyList<LegendFilter> filters = _now.Target.Chapter is { } chapter ? _pages.FiltersOf(chapter) : [];
        _filter.Root.Visible = filters.Count > 1;
        _tools.ColumnsProportions[0].Type = _filter.Root.Visible ? ProportionType.Part : ProportionType.Auto;
        _tools.ColumnSpacing = _filter.Root.Visible ? 8 : 0;
        _searchCaption.Write(_pages.Phrases[IsList ? "legends.search_list" : "legends.search_all"]);
        if (_filter.Root.Visible)
        {
            _filter.Fill(_pages.Phrases["legends.filter"], filters.Select(_pages.NameOf), _now.Filter);
        }
        Opened?.Invoke(ShowText());
    }

    /// <summary>Whether the search narrows the page that is open, and does not look through everything.</summary>
    private bool IsList => _now.Target.Chapter is not (null or Chapter.World);

    private LegendPage ShowText()
    {
        LegendRef target = _now.Target;
        _plan.Visible = target.Kind == PlanKind;
        LegendPage page = _page = target.Chapter is { } chapter
            ? _pages!.List(chapter, _pages.FiltersOf(chapter)[_now.Filter], _now.Search)
            : _pages!.Open(target.Kind == PlanKind ? new LegendRef("site", target.Id) : target);
        Compose(_now.Scroll);
        return page;
    }

    /// <summary>Writes the open page, with what the reader can do there.</summary>
    private void Compose(float scroll)
    {
        LegendRef target = _now.Target;
        int heading = _page!.Lines.TakeWhile(l => l.Kind is not (LineKind.Heading or LineKind.PartHeading)).Count();
        int beginning = heading + _page.Lines.Skip(heading).TakeWhile(l => l.Kind is not (LineKind.Item or LineKind.Body)).Count();
        CityPlan? plan = target.Kind is PlanKind or "site" ? PlanOf(target.Id) : null;
        _text.IsStory = target.IsStory;
        _text.Show(target.Kind == PlanKind ? TellPlan(plan!)
            : [.. WithPlan(WithChapters(WithActions(WithSearch(_page!.Lines.Select((l, i) => BlockOf(l, isNewPlace: l.Stop > 0 && l.Stop != LastStop(i)) with { IsBeginning = i == beginning })))), plan)], scroll: scroll);
    }

    /// <summary>The place of the last event with one before a line, under the same heading. A story that stays there need not repeat it.</summary>
    private int LastStop(int line) => _page!.Lines.Take(line).Reverse().TakeWhile(l => l.Kind == LineKind.Item).FirstOrDefault(l => l.Stop > 0)?.Stop ?? 0;

    /// <summary>The events that can be picked on the page.</summary>
    private int[] MomentsHere => [.. _page!.Lines.Where(l => l.Kind == LineKind.Item).Select(l => l.Target).OfType<LegendRef>().Where(t => t.Kind == "event").Select(t => t.Id).Distinct()];

    /// <summary>Puts a link to each chapter of a novel before its first part.</summary>
    private IEnumerable<TextBlock> WithChapters(IEnumerable<TextBlock> page)
    {
        TextBlock[] blocks = [.. page];
        if (_page!.Chapters.Count == 0)
        {
            return blocks;
        }
        // Between the lines of the page and these blocks there may be others above, but none below the first heading.
        int shift = blocks.Length - _page.Lines.Count + 1;
        string text = _pages!.Phrases["legends.to_chapter"] + ":";
        var links = new List<NameLink>();
        for (int i = 0; i < _page.Chapters.Count; i++)
        {
            string number = (i + 1).ToString(CultureInfo.InvariantCulture);
            text += "   ";
            links.Add(new NameLink(text.Length, number.Length, new LegendRef(ChapterKind, _page.Chapters[i] + shift)));
            text += number;
        }
        int first = Array.FindIndex(blocks, b => b.Style is TextStyle.Heading or TextStyle.PartHeading);
        return [.. blocks[..first], new(TextStyle.Actions, text) { Links = links }, .. blocks[first..]];
    }

    private TextBlock Tickable(TextBlock block) => block.Style == TextStyle.Item && block.Target is { Kind: "event" } target
        ? block with { Target = new LegendRef(MomentKind, target.Id), IsTicked = Draft.Has(target) } : block;

    /// <summary>In a list that is searched, puts the way to search everything below the title.</summary>
    private IEnumerable<TextBlock> WithSearch(IEnumerable<TextBlock> page)
    {
        foreach (TextBlock block in page)
        {
            yield return block;
            if (block.Style == TextStyle.Title && IsList && !string.IsNullOrWhiteSpace(_now.Search))
            {
                yield return new TextBlock(TextStyle.Row, _pages!.Phrases["legends.search_all"]) { Target = Start };
            }
        }
    }

    /// <summary>
    /// Puts below the title what a writer can take from the page, and the way to the map if there is a route.
    /// While moments are picked, each event has a box to tick.
    /// </summary>
    private IEnumerable<TextBlock> WithActions(IEnumerable<TextBlock> page)
    {
        TextBlock[] blocks = [.. page];
        Phrasebook phrases = _pages!.Phrases;
        bool isDesk = _now.Target == LegendPages.Desk;
        var actions = new List<(string Text, LegendRef Target)>();
        if (_page!.Route is { } route && LeadsToMap)
        {
            actions.Add((phrases.Fill("desk.on_map", ("count", route.Stops.Count)), RouteLink));
        }
        bool isWriting = _showsMore || _isPicking;
        if (isWriting && (_now.Target.Kind == "event" || StoryDraft.CanKeep(_now.Target)))
        {
            actions.Add((phrases[Draft.Has(_now.Target) ? "desk.unkeep" : "desk.keep"], KeepLink));
        }
        if (isWriting && !isDesk && blocks.Any(b => b.Style == TextStyle.Item && b.Target is { Kind: "event" }))
        {
            actions.Add((phrases[_isPicking ? "desk.picked" : "desk.pick"], PickingLink));
        }
        if (!isDesk && _isPicking && MomentsHere is { Length: > 1 } here)
        {
            actions.Add((phrases[here.All(Draft.Moments.Contains) ? "desk.unpick_all" : "desk.pick_all"], PickAllLink));
        }
        int taken = Draft.Kept.Count + Draft.Moments.Count;
        if (isWriting && !isDesk && actions.Count > 0 && taken > 0)
        {
            actions.Add((phrases.Fill("desk.open", ("count", taken)), LegendPages.Desk));
        }
        if (_isPicking || isDesk)
        {
            blocks = [.. blocks.Select(Tickable)];
        }
        if (actions.Count == 0)
        {
            return blocks;
        }
        const string Gap = "   |   ";
        var links = new List<NameLink>();
        string text = "";
        foreach ((string name, LegendRef target) in actions)
        {
            text += text == "" ? "" : Gap;
            links.Add(new NameLink(text.Length, name.Length, target));
            text += name;
        }
        int below = Array.FindIndex(blocks, b => b.Style == TextStyle.Title) + 1;
        return [.. blocks[..below], new(TextStyle.Actions, text) { Links = links }, .. blocks[below..]];
    }

    /// <summary>Puts a small plan below the first lines about a place. It opens the large one.</summary>
    private IEnumerable<TextBlock> WithPlan(IEnumerable<TextBlock> page, CityPlan? plan)
    {
        _smallPlan?.Dispose();
        _smallPlan = plan is null ? null : new PlanSheet(_device, plan);
        if (_smallPlan is null)
        {
            return page;
        }
        TextBlock[] blocks = [.. page];
        int below = Array.FindIndex(blocks, b => b.Style == TextStyle.Title) + 2;
        var target = new LegendRef(PlanKind, plan!.Story.Id);
        TextBlock[] small =
        [
            new(TextStyle.Row, "") { Plan = _smallPlan, PlanSize = PlanSheet.SizeOf(plan), Target = target },
            new(TextStyle.Row, _pages!.Phrases["city.plan"] + "\n" + _pages.Phrases["city.plan_about"]) { Target = target },
        ];
        return [.. blocks[..below], .. small, .. blocks[below..]];
    }

    /// <summary>What the numbers and the colours on a plan mean.</summary>
    private TextBlock[] TellPlan(CityPlan plan)
    {
        var legend = new CityLegend(plan, _book!, marksNames: true);
        _plan.Show(plan, legend);
        Phrasebook phrases = _pages!.Phrases;
        var place = new LegendRef("site", plan.Story.Id);
        string name = _book!.Display("site", plan.Story.Id);
        TextBlock[] head =
        [
            new(TextStyle.Title, LegendBook.Capitalize(name)),
            new(TextStyle.Row, phrases["city.history"]) { Target = place },
        ];
        _entriesFrom = head.Length;
        return
        [
            .. head,
            .. legend.Entries.Select((e, i) =>
            {
                LinkedText text = LinkedText.Parse(string.Join('\n', [e.Title, .. e.Lines]), place);
                return new TextBlock(TextStyle.Item, text.Text) { Links = text.Links, Sign = (i + 1).ToString(CultureInfo.InvariantCulture) };
            }),
            new(TextStyle.Heading, phrases["city.growth"]),
            .. plan.Eras.Select((_, era) => new TextBlock(TextStyle.Item, legend.NameOfEra(era)) { Swatch = MapPainter.FromHex(plan.ColorOf(era)) }),
            new(TextStyle.Body, legend.AboutColors),
        ];
    }

    /// <summary>A page that was opened, and how the reader left it.</summary>
    private sealed class Visit(LegendRef target)
    {
        public LegendRef Target => target;

        /// <summary>The place of the filter in the list of them.</summary>
        public int Filter { get; set; }

        public string Search { get; set; } = "";

        public float Scroll { get; set; }
    }
}
