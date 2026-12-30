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
    private const int CopyWidth = 92;

    /// <summary>The kind of page that shows the plan of a place.</summary>
    private const string PlanKind = "plan";

    /// <summary>The line on a page that leads to its route on the map.</summary>
    private static readonly LegendRef RouteRow = new("route", 0);

    /// <summary>The most of the page that a plan takes, so that there is room to read about it.</summary>
    private const float PlanShare = 0.55f;

    private static readonly LegendRef Start = new(Chapter.World);

    private readonly Label _backText;
    private readonly Label _forwardText;
    private readonly Label _contentsText;
    private readonly Button _back;
    private readonly Button _forward;
    private readonly Label _copyText;
    private readonly Button _copy;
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

    /// <param name="copier">Puts a text on the clipboard, and says whether it did. Without it, pages cannot be copied.</param>
    public LegendBrowser(GraphicsDevice device, Func<string, Task<bool>>? copier)
    {
        _device = device;
        _plan = new PlanPane(device) { Visible = false, VerticalAlignment = VerticalAlignment.Top };
        _plan.NumberPicked += number => _text.ScrollTo(_entriesFrom + number);
        _copier = copier;
        _copy = Theme.TallButton(Copy, out _copyText);
        _copy.Width = CopyWidth;
        _copy.Visible = false;
        _back = Theme.TallButton(GoBack, out _backText);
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
            (ProportionType.Auto, layout.Columns(8, false, (ProportionType.Auto, _back), (ProportionType.Auto, _forward), (ProportionType.Fill, contents), (ProportionType.Auto, _copy))),
            (ProportionType.Auto, _tools),
            (ProportionType.Auto, _plan),
            (ProportionType.Fill, _text));
    }

    /// <summary>Another page is shown.</summary>
    public event Action<LegendPage>? Opened;

    /// <summary>The reader wants to see the route of the page that is open.</summary>
    public event Action? RouteAsked;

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
        _smallPlan?.Dispose();
    }

    /// <summary>Opens the legends of another world from the start.</summary>
    public void Read(LegendBook book)
    {
        _past.Clear();
        _future.Clear();
        _now = new Visit(Start);
        ReadAnew(book);
    }

    /// <summary>Tells the open page in another language or with other names.</summary>
    public void ReadAnew(LegendBook book)
    {
        _now.Scroll = _text.Scroll;
        _pages = new LegendPages(book);
        _book = book;
        _contentsText.Write(book.Phrases["legends.contents"]);
        Show();
    }

    /// <summary>Shows a message in place of the legends, until there is a world to read about.</summary>
    public void Say(string text)
    {
        _pages = null;
        _copy.Visible = _plan.Visible = false;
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
        if (_tools.Visible && Root.Desktop is { } desktop)
        {
            desktop.FocusedKeyboardWidget = _search;
        }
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
        if (target == RouteRow)
        {
            RouteAsked?.Invoke();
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
        _now = visit;
        Show();
    }

    private static TextBlock BlockOf(LegendLine line) => new(line.Kind switch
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
        Sign = line.Stop > 0 ? line.Stop.ToString(CultureInfo.InvariantCulture) : null,
    };

    private void Travel(Stack<Visit> from, Stack<Visit> to)
    {
        if (_pages is not null && from.TryPop(out Visit? visit))
        {
            _now.Scroll = _text.Scroll;
            to.Push(_now);
            _now = visit;
            Show();
        }
    }

    private async void Copy()
    {
        LegendPage page = _page!;
        string done = _pages!.Phrases["legends.copied"];
        // The reader may have gone on by then.
        if (await _copier!(page.Write()) && page == _page)
        {
            _copyText.Write(done);
        }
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
        _backText.TextColor = _back.Enabled ? Theme.Paper : Theme.Line;
        _forwardText.TextColor = _forward.Enabled ? Theme.Paper : Theme.Line;
        _tools.Visible = true;
        _copy.Visible = _copier is not null && _now.Target.Kind != PlanKind;
        _copyText.Write(_pages!.Phrases["legends.copy"]);
        _isFilling = true;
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
        CityPlan? plan = target.Kind is PlanKind or "site" ? PlanOf(target.Id) : null;
        _plan.Visible = target.Kind == PlanKind;
        LegendPage page = _page = target.Chapter is { } chapter
            ? _pages!.List(chapter, _pages.FiltersOf(chapter)[_now.Filter], _now.Search)
            : _pages!.Open(target.Kind == PlanKind ? new LegendRef("site", target.Id) : target);
        _text.Show(target.Kind == PlanKind ? TellPlan(plan!) : [.. WithPlan(WithRoute(WithSearch(page.Lines.Select(BlockOf)), page.Route), plan)], scroll: _now.Scroll);
        return page;
    }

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

    /// <summary>Puts the way to the map below the first lines, if the page has a route.</summary>
    private IEnumerable<TextBlock> WithRoute(IEnumerable<TextBlock> page, LegendRoute? route)
    {
        if (route is null || !LeadsToMap)
        {
            return page;
        }
        TextBlock[] blocks = [.. page];
        int below = Array.FindIndex(blocks, b => b.Style == TextStyle.Title) + 2;
        return [.. blocks[..below], new(TextStyle.Row, _pages!.Phrases.Fill("legends.see_route", ("count", route.Stops.Count))) { Target = RouteRow }, .. blocks[below..]];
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
