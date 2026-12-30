using System.Globalization;
using Client.Maps;
using Client.Ui;
using HistoryGen.Core.Cities;
using HistoryGen.Core.Legends;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Myra.Graphics2D;
using Myra.Graphics2D.UI;

namespace Client.Screens;

/// <summary>
/// Reads the legends of a world page by page, as a web browser does: names lead to other pages,
/// and there is a way back. Each list can be searched and narrowed.
/// </summary>
public sealed class LegendBrowser : IDisposable
{
    /// <summary>Enough for "Copied" in every language.</summary>
    private const int CopyWidth = 92;

    /// <summary>The kind of page that shows the plan of a place.</summary>
    private const string PlanKind = "plan";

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

    /// <param name="copier">Puts a text on the clipboard, and says whether it did. Without it, stories cannot be copied.</param>
    public LegendBrowser(GraphicsDevice device, Func<string, Task<bool>>? copier)
    {
        _device = device;
        _plan = new PlanPane(device) { Visible = false, VerticalAlignment = VerticalAlignment.Top };
        _plan.NumberPicked += number => _text.ScrollTo(_entriesFrom + number);
        _copier = copier;
        _copy = Theme.TallButton(Copy, out _copyText);
        _copy.Width = CopyWidth;
        _copy.Visible = false;
        _back = Theme.TallButton(() => Travel(_past, _future), out _backText);
        _forward = Theme.TallButton(() => Travel(_future, _past), out _forwardText);
        Button contents = Theme.TallButton(() => Open(Start), out _contentsText);
        _backText.Font = _forwardText.Font = Theme.Font(26);
        _backText.Text = "«";
        _forwardText.Text = "»";
        _back.Width = _forward.Width = Theme.FingerSize;
        _filter = new Picker(PickFilter).AsTall();
        _search = Theme.TextBox("").WithPhoneKeyboard(() => _searchCaption.Text ?? "");
        _search.Height = Theme.FingerSize;
        _search.Padding = new Thickness(8, 12);
        _search.TextChanged += (_, _) => Search();
        _text.Picked += Open;

        var layout = new Layout();
        _tools = layout.Even(8, _filter.Root, layout.Stack(3, _searchCaption, _search));
        Root = layout.Rows(8,
            (ProportionType.Auto, layout.Columns(8, false, (ProportionType.Auto, _back), (ProportionType.Auto, _forward), (ProportionType.Fill, contents), (ProportionType.Auto, _copy))),
            (ProportionType.Auto, _tools),
            (ProportionType.Auto, _plan),
            (ProportionType.Fill, _text));
    }

    /// <summary>Another page is shown. The cell is where its subject is on the map, if it has one place.</summary>
    public event Action<Point?>? Opened;

    public Grid Root { get; }

    /// <summary>Finds the plan of a place, or null if it has none.</summary>
    public Func<int, CityPlan?> PlanOf { get; set; } = _ => null;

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
        _searchCaption.Write(book.Phrases["legends.search"]);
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
        if (_pages is null || target == _now.Target)
        {
            return;
        }
        _now.Scroll = _text.Scroll;
        _past.Push(_now);
        _future.Clear();
        _now = new Visit(target);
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
    }, line.Text.Text) { Links = line.Text.Links, Target = line.Target, Level = line.Level };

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
        if (!_isFilling)
        {
            _now.Search = _search.Text ?? "";
            _now.Scroll = 0f;
            ShowText();
        }
    }

    private void Show()
    {
        _back.Enabled = _past.Count > 0;
        _forward.Enabled = _future.Count > 0;
        _backText.TextColor = _back.Enabled ? Theme.Paper : Theme.Line;
        _forwardText.TextColor = _forward.Enabled ? Theme.Paper : Theme.Line;
        _tools.Visible = _now.Target.Chapter is not (null or Chapter.World);
        _copy.Visible = _copier is not null && _now.Target.IsStory;
        _copyText.Write(_pages!.Phrases["legends.copy"]);
        if (_tools.Visible)
        {
            _isFilling = true;
            _search.Text = _now.Search;
            _isFilling = false;
            _filter.Fill(_pages.Phrases["legends.filter"], _pages.FiltersOf(_now.Target.Chapter!.Value).Select(_pages.NameOf), _now.Filter);
        }
        Opened?.Invoke(ShowText());
    }

    private Point? ShowText()
    {
        LegendRef target = _now.Target;
        CityPlan? plan = target.Kind is PlanKind or "site" ? PlanOf(target.Id) : null;
        _plan.Visible = target.Kind == PlanKind;
        LegendPage page = _page = target.Chapter is { } chapter
            ? _pages!.List(chapter, _pages.FiltersOf(chapter)[_now.Filter], _now.Search)
            : _pages!.Open(target.Kind == PlanKind ? new LegendRef("site", target.Id) : target);
        _text.Show(target.Kind == PlanKind ? TellPlan(plan!) : [.. WithPlan(page.Lines.Select(BlockOf), plan)], scroll: _now.Scroll);
        return page.Cell is var (x, y) ? new Point(x, y) : null;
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
