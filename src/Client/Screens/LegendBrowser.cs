using Client.Ui;
using HistoryGen.Core.Legends;
using Microsoft.Xna.Framework;
using Myra.Graphics2D;
using Myra.Graphics2D.UI;

namespace Client.Screens;

/// <summary>
/// Reads the legends of a world page by page, as a web browser does: names lead to other pages,
/// and there is a way back. Each list can be searched and narrowed.
/// </summary>
public sealed class LegendBrowser
{
    /// <summary>Enough for "Copied" in every language.</summary>
    private const int CopyWidth = 92;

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
    private readonly Stack<Visit> _past = new();
    private readonly Stack<Visit> _future = new();
    private Visit _now = new(Start);
    private LegendPages? _pages;
    private LegendPage? _page;
    private bool _isFilling;

    /// <param name="copier">Puts a text on the clipboard, and says whether it did. Without it, stories cannot be copied.</param>
    public LegendBrowser(Func<string, Task<bool>>? copier)
    {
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
            (ProportionType.Fill, _text));
    }

    /// <summary>Another page is shown. The cell is where its subject is on the map, if it has one place.</summary>
    public event Action<Point?>? Opened;

    public Grid Root { get; }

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
        _contentsText.Write(book.Phrases["legends.contents"]);
        _searchCaption.Write(book.Phrases["legends.search"]);
        Show();
    }

    /// <summary>Shows a message in place of the legends, until there is a world to read about.</summary>
    public void Say(string text)
    {
        _pages = null;
        _copy.Visible = false;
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
        LegendPage page = _page = _now.Target.Chapter is { } chapter
            ? _pages!.List(chapter, _pages.FiltersOf(chapter)[_now.Filter], _now.Search)
            : _pages!.Open(_now.Target);
        _text.Show([.. page.Lines.Select(BlockOf)], scroll: _now.Scroll);
        return page.Cell is var (x, y) ? new Point(x, y) : null;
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
