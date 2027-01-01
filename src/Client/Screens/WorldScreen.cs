using System.Diagnostics;
using Client.Maps;
using Client.Ui;
using HistoryGen.Core.Chronicles;
using HistoryGen.Core.Legends;
using HistoryGen.Core.Random;
using HistoryGen.Core.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Microsoft.Xna.Framework.Input.Touch;
using Myra.Graphics2D;
using Myra.Graphics2D.UI;

namespace Client.Screens;

/// <summary>Makes a world, shows its map and opens its legends.</summary>
public sealed partial class WorldScreen : Screen
{
    private static readonly (string Key, int Cells)[] Sizes = [("ui.size_small", 129), ("ui.size_medium", 257), ("ui.size_large", 513)];
    private static readonly (string Key, int Degrees)[] Climates = [("ui.climate_cold", -8), ("ui.climate_temperate", 0), ("ui.climate_hot", 8)];
    private static readonly int[] Lengths = [Chronicle.LeastYears, 100, 200, 300, 500, 750, Chronicle.MostYears];
    private static readonly string[] NameStyles = ["ui.names_natural", "ui.names_translated", "ui.names_native", "ui.names_both"];

    /// <summary>From here on, whoever waits is told that it takes a while.</summary>
    private const int LongYears = 300;

    private const int MapInfoHeight = 120;

    /// <summary>How near to a site a click must be, in cells.</summary>
    private const int Reach = 2;

    /// <summary>Frames to draw before the work begins. In a browser the picture stands still from then on, so it must already say why.</summary>
    private const int FramesToShowWait = 2;

    private readonly GameClient _game;
    private readonly IReadOnlyDictionary<string, string> _definitions;
    private readonly Label _seedCaption = Theme.Caption();
    private readonly TextBox _seed = Theme.TextBox("");
    private readonly Button _back;
    private readonly Label _backText;
    private readonly Button _base;
    private readonly Label _baseText;
    private readonly Button _generate;
    private readonly Label _generateText;
    private readonly Button _another;
    private readonly Label _anotherText;
    private readonly Button _settings;
    private readonly Label _settingsText;
    private readonly Picker _language;
    private readonly Picker _size;
    private readonly Picker _climate;
    private readonly Picker _years;
    private readonly Picker _view;
    private readonly Picker _names;
    private readonly TextPane _info = new();
    private Grid? _mapInfo;
    private readonly LegendBrowser _legends;
    private readonly MapPane _map;
    private readonly Panel _root = new();
    private readonly NameCards _cards = new();
    private readonly List<Container> _boxes = [];
    private readonly (Tab Tab, Button Button, Label Text)[] _tabs;
    private bool _isPaged;
    private bool _isLow;
    private bool _showsSettings;
    private KeyboardState _keys;
    private Tab _tab = Tab.Legends;
    private int? _framesToWait;
    private readonly Stopwatch _clock = new();
    private Task<WorldView>? _making;
    private int _yearsMade;
    private ViewerSave _made;
    private WorldView? _world;
    private LegendBook? _book;
    private string? _problem;

    public WorldScreen(GameClient game, IReadOnlyDictionary<string, string> definitions)
    {
        _game = game;
        _definitions = definitions;
        ViewerSave last = _made = ViewerSave.Parse(game.Saves.Read(ViewerSave.SaveName));
        _isWelcoming = !last.HasEntered;
        _seed.Text = last.Seed;
        _back = Theme.Button(() => _game.Show(new FateStartScreen(_game)), out _backText);
        _base = Theme.Button(() =>
        {
            PickYear(_world!.Atlas!.EndYear); // a base is founded today
            _game.Show(new BaseScreen(_game, this, _world), keepsLast: true);
        }, out _baseText);
        _generate = Theme.Button(Generate, out _generateText);
        _language = new Picker(() => _game.Language = Phrasebook.Languages[_language!.Index]);
        _another = Theme.Button(MakeAnother, out _anotherText);
        _settings = Theme.Button(() => ShowSettings(!_showsSettings), out _settingsText);
        _meet = Theme.Door(() => Enter(Tab.Legends, _invitation!.Target), out _meetTitle, out _meetAbout);
        _wander = Theme.Door(() => Enter(Tab.Map), out _wanderTitle, out _);
        _choose = Theme.Button(() =>
        {
            _showsSettings = true;
            Enter(Tab.World);
        }, out _chooseText);
        _size = new Picker(() => { }, Within(last.Size, Sizes.Length));
        _climate = new Picker(() => { }, Within(last.Climate, Climates.Length));
        _years = new Picker(() => { }, Within(last.Years, Lengths.Length));
        _view = new Picker(() => _map!.SetView((MapView)_view!.Index));
        _names = new Picker(() =>
        {
            Translate(_game.Phrases);
            if (_world is not null && !IsBusy)
            {
                Remember();
            }
        }, Within(last.Names, NameStyles.Length));
        _map = new MapPane(game.GraphicsDevice);
        _legends = new LegendBrowser(game.GraphicsDevice, game.Copier, game.Writer);
        _map.CellPointed += _ => ShowInfo();
        _map.CellPicked += PickSite;
        _legends.Opened += Follow;
        _legends.RouteAsked += () => Open(Tab.Map);
        _legends.YearAsked += OpenYear;
        _legends.YearShown = () => _year;
        _cards.Introduce = target => _legends.Pages?.Introduce(target);
        _cards.Watch(_legends.Text);
        _cards.Watch(_news);
        _play = Theme.TallButton(PlayOrPause, out _);
        _play.Content = _playSign;
        _play.Width = Theme.FingerSize;
        _slider.Picked += PickYear;
        _yearBefore.Stepped += StepYear;
        _yearAfter.Stepped += StepYear;
        _news.Picked += OpenNews;
        _watch = Theme.Door(() =>
        {
            Enter(Tab.Map);
            Play(0);
        }, out _watchTitle, out _);
        _seed.KeyDown += (_, e) =>
        {
            if (e.Data == Keys.Enter)
            {
                Generate();
            }
        };
        _seed.WithPhoneKeyboard(() => _game.Phrases["ui.seed"]);
        _tabs = [.. Enum.GetValues<Tab>().Select(tab => (tab, Theme.TallButton(() => Open(tab), out Label text), text))];
        Generate();
    }

    /// <summary>A save of another version may point behind the end of a list.</summary>
    private static int Within(int index, int count) => Math.Clamp(index, 0, count - 1);

    /// <summary>The pages on a phone.</summary>
    private enum Tab
    {
        Legends,
        Map,
        World,
    }

    public override Widget Root => _root;

    public override void DrawAside()
    {
        _map.DrawAside();
        _legends.DrawAside();
        // Counted here, because after a long wait there are many updates before the next picture.
        if (_framesToPrepare > 0 && --_framesToPrepare == 0)
        {
            _legends.Pages?.PrepareStories();
        }
    }

    public override void Dispose()
    {
        KeepDraft(SecondsToKeep);
        _map.Dispose();
        _legends.Dispose();
        base.Dispose();
    }

    public override int UprightHeight => 560;

    public override bool HasLowLayout => true;

    /// <summary>Whether a world is being made.</summary>
    public bool IsBusy => _making is not null || _framesToWait is not null;

    public override void Translate(Phrasebook phrases)
    {
        _cards.Translate(phrases);
        _seedCaption.Write(phrases["ui.seed"]);
        foreach ((Tab tab, _, Label text) in _tabs)
        {
            text.Write(phrases[tab switch { Tab.Legends => "ui.legends", Tab.Map => "legends.map", _ => "ui.world" }]);
        }
        _backText.Write(phrases["ui.back"]);
        _baseText.Write(phrases["base.title"]);
        _generateText.Write(phrases["ui.generate"]);
        _anotherText.Write(phrases["viewer.another"]);
        _settingsText.Write(phrases["viewer.settings"]);
        _language.Fill(phrases["ui.language"], Picker.LanguageNames, Phrasebook.Languages.ToList().IndexOf(_game.Language));
        _size.Fill(phrases["ui.size"], Sizes.Select(s => phrases[s.Key]), _size.Index);
        _climate.Fill(phrases["ui.climate"], Climates.Select(c => phrases[c.Key]), _climate.Index);
        _years.Fill(phrases["ui.years"], Lengths.Select(y => phrases.Fill("ui.years_count", ("years", y))), _years.Index);
        _view.Fill(phrases["ui.map_mode"], Enum.GetNames<MapView>().Select(v => phrases["map." + v.ToLowerInvariant()]), _view.Index);
        _names.Fill(phrases["ui.name_mode"], NameStyles.Select(n => phrases[n]), _names.Index);
        TellAnew();
    }

    public override void Arrange(bool isUpright) => Arrange(isPaged: isUpright, isLow: false);

    public override void ArrangeLow() => Arrange(isPaged: true, isLow: true);

    private void Arrange(bool isPaged, bool isLow)
    {
        _isPaged = isPaged;
        _isLow = isLow;
        foreach (Container box in _boxes)
        {
            box.Widgets.Clear();
        }
        _boxes.Clear();
        _root.Widgets.Clear();
        foreach (Picker picker in (Picker[])[_language, _size, _climate, _years, _view, _names])
        {
            picker.AsTall(isPaged);
        }
        foreach (Button button in (Button[])[_generate, _another, _base, _back])
        {
            button.VerticalAlignment = isPaged ? VerticalAlignment.Bottom : VerticalAlignment.Stretch; // beside a picker, which has a caption above it
            button.Height = isPaged ? Theme.FingerSize : null;
        }
        _seed.Height = isPaged ? Theme.FingerSize : null;
        _seed.Padding = isPaged ? new Thickness(8, 12) : new Thickness(8, 6);
        _root.Widgets.Add(_isWelcoming ? BuildWelcome() : isPaged ? BuildPaged() : BuildWide());
        _root.Widgets.Add(_cards.Root);
        _cards.Hide();
        _legends.LeadsToMap = isPaged;
        _legends.IsLow = isLow;
        ShowInfo();
    }

    public override void Update(GameTime time, bool areKeysFree)
    {
        if (_framesToWait is > 0)
        {
            _framesToWait--;
        }
        else if (_framesToWait == 0)
        {
            _framesToWait = null;
            _yearsMade = Years;
            _made = new ViewerSave(_seed.Text ?? "", _size.Index, _climate.Index, _years.Index, _names.Index, !_isWelcoming);
            _clock.Restart();
            _making = WorldView.MakeAsync(Settings, _definitions, Years);
        }
        else if (_making is { IsCompleted: true } done)
        {
            _making = null;
            _generate.Enabled = _another.Enabled = _choose.Enabled = true;
            if (done.IsCompletedSuccessfully)
            {
                ShowWorld(done.Result);
                _base.Enabled = true;
            }
            else
            {
                _problem = done.Exception!.GetBaseException().Message;
                ShowInfo();
                _legends.Say(_problem);
                TellWelcome();
            }
        }
        _yearBefore.Update((float)time.ElapsedGameTime.TotalSeconds);
        _yearAfter.Update((float)time.ElapsedGameTime.TotalSeconds);
        PlayOn((float)time.ElapsedGameTime.TotalSeconds);
        _cards.Update((float)time.ElapsedGameTime.TotalSeconds);
        KeepDraft((float)time.ElapsedGameTime.TotalSeconds);
        TouchCollection touches = TouchPanel.GetState();
        _map.UpdateFingers(touches);
        _legends.OpenPlan?.UpdateFingers(touches);
        KeyboardState keys = Keyboard.GetState();
        if (areKeysFree)
        {
            _map.UpdateKeys(keys, (float)time.ElapsedGameTime.TotalSeconds);
            if (!_isWelcoming)
            {
                ReadKeys(keys);
            }
        }
        _keys = keys;
    }

    /// <summary>The keys for reading. Each counts once, when it goes down.</summary>
    private void ReadKeys(KeyboardState keys)
    {
        bool IsPressed(Keys key) => keys.IsKeyDown(key) && !_keys.IsKeyDown(key);
        if (IsPressed(Keys.Back))
        {
            _legends.GoBack();
        }
        else if (IsPressed(Keys.Space))
        {
            PlayOrPause();
        }
        else if (IsPressed(Keys.F) && (keys.IsKeyDown(Keys.LeftControl) || keys.IsKeyDown(Keys.RightControl)))
        {
            if (_isPaged && _tab != Tab.Legends)
            {
                Open(Tab.Legends);
            }
            _legends.BeginSearch();
        }
    }

    /// <summary>Whether a wide window has the controls beside the map. The viewer that stands alone shows them only when asked. In the other one, they hold the way back.</summary>
    private bool HasSidebar => _showsSettings || !_game.OpensViewer;

    /// <summary>The map with the legends on its right, and the controls on its left when they are wanted.</summary>
    private Grid BuildWide()
    {
        _info.Height = _info.Width = null;
        _legends.Root.AsPanel();
        _legends.Root.Width = 540;
        if (!HasSidebar)
        {
            return Columns([ProportionType.Fill, ProportionType.Auto], BuildMap(), _legends.Root);
        }
        Widget[] settings = _showsSettings ? [SeedField(), _size.Root, _climate.Root, _years.Root, _generate] : [];
        Theme.MarkPicked(_settings, _settingsText, _showsSettings);
        Grid left = Rows([ProportionType.Auto, ProportionType.Fill],
            Stack([_settings, .. settings, _another, _view.Root, _names.Root, _language.Root, Leave]), _info).AsPanel();
        left.Width = 280;
        return Columns([ProportionType.Auto, ProportionType.Fill, ProportionType.Auto], left, BuildMap(), _legends.Root);
    }

    /// <summary>One page at a time, with the tabs where a thumb reaches them: below it, or on the left of a low window.</summary>
    private Grid BuildPaged()
    {
        ProportionType[] halves = [ProportionType.Part, ProportionType.Part];
        foreach ((Tab tab, Button button, Label text) in _tabs)
        {
            Theme.MarkTab(button, text, tab == _tab);
        }
        _legends.Root.Width = null;
        Widget page = _tab switch
        {
            Tab.Legends => _legends.Root,
            Tab.Map when _isLow => Columns([ProportionType.Fill, ProportionType.Auto], BuildMap(), MapInfo(width: 230)),
            Tab.Map => Rows([ProportionType.Fill, ProportionType.Auto], BuildMap(), MapInfo(width: null)),
            _ when _isLow => Rows([ProportionType.Auto, ProportionType.Fill],
                Stack(
                    Columns([.. halves, ProportionType.Part], SeedField(), _size.Root, _climate.Root),
                    Columns([.. halves, .. halves], _years.Root, _names.Root, _view.Root, _language.Root),
                    Columns([.. halves, ProportionType.Part], _generate, _another, Leave)),
                _info),
            _ => Rows([ProportionType.Auto, ProportionType.Fill],
                Stack(
                    Columns(halves, _size.Root, _climate.Root),
                    Columns(halves, SeedField(), _years.Root),
                    Columns(halves, _generate, _another),
                    Columns(halves, _names.Root, _language.Root),
                    Columns(halves, _view.Root, Leave)),
                _info),
        };
        if (_tab != Tab.Map)
        {
            page.AsPanel();
        }
        if (_isLow)
        {
            Grid side = Rows([.. _tabs.Select(_ => ProportionType.Auto)], [.. _tabs.Select(t => t.Button)]);
            side.Width = 96;
            return Columns([ProportionType.Auto, ProportionType.Fill], side, page);
        }
        return Rows([ProportionType.Fill, ProportionType.Auto], page,
            Columns([.. _tabs.Select(_ => ProportionType.Part)], [.. _tabs.Select(t => t.Button)]));
    }

    /// <summary>What was picked on the map. It takes no room before that.</summary>
    private Grid MapInfo(int? width)
    {
        _mapInfo = Rows([ProportionType.Fill], _info).AsPanel();
        _mapInfo.Width = width;
        _mapInfo.Height = width is null ? MapInfoHeight : null;
        return _mapInfo;
    }

    /// <summary>The ways to other screens. The viewer that stands alone has no idle game to go back to.</summary>
    private Widget Leave => _game.OpensViewer ? _base : Columns([ProportionType.Part, ProportionType.Part], _back, _base);

    private VerticalStackPanel SeedField() => Stack(3, _seedCaption, _seed);

    private VerticalStackPanel Stack(params Widget[] widgets) => Stack(8, widgets);

    private VerticalStackPanel Stack(int spacing, params Widget[] widgets)
    {
        foreach (Widget widget in widgets)
        {
            Grid.SetColumn(widget, 0); // a stack heeds it too, and in the last arrangement the widget may have stood in another column
        }
        return Fill(new VerticalStackPanel { Spacing = spacing }, widgets);
    }

    private Grid Rows(ProportionType[] heights, params Widget[] widgets)
    {
        var grid = new Grid { RowSpacing = widgets.Any(HoldsMap) ? 0 : 10 };
        for (int i = 0; i < widgets.Length; i++)
        {
            grid.RowsProportions.Add(new Proportion(heights[i]));
            Grid.SetRow(widgets[i], i);
            Grid.SetColumn(widgets[i], 0);
        }
        return Fill(grid, widgets);
    }

    private Grid Columns(ProportionType[] widths, params Widget[] widgets)
    {
        var grid = new Grid { ColumnSpacing = widgets.Any(HoldsMap) ? 0 : 8 };
        for (int i = 0; i < widgets.Length; i++)
        {
            grid.ColumnsProportions.Add(new Proportion(widths[i]));
            Grid.SetRow(widgets[i], 0);
            Grid.SetColumn(widgets[i], i);
        }
        if (widgets.Any(HoldsMap))
        {
            grid.DefaultRowProportion = new Proportion(ProportionType.Fill);
        }
        return Fill(grid, widgets);
    }

    private bool HoldsMap(Widget widget) => widget == _map || (widget is Grid box && box.Widgets.Contains(_map));

    /// <summary>Puts widgets in a box, and remembers it, as a widget must leave its old box before it enters a new one.</summary>
    private T Fill<T>(T box, Widget[] widgets)
        where T : Container
    {
        foreach (Widget widget in widgets)
        {
            box.Widgets.Add(widget);
        }
        _boxes.Add(box);
        return box;
    }

    private void ShowSettings(bool shows)
    {
        _showsSettings = shows;
        Arrange(_isPaged, _isLow);
    }

    private void Open(Tab tab)
    {
        _tab = tab;
        Arrange(_isPaged, _isLow);
    }

    private WorldSettings Settings => new(
        SeedStreams.SeedFromText(_seed.Text ?? ""), Sizes[_size.Index].Cells, TempOffset: Climates[_climate.Index].Degrees);

    private int Years => Lengths[_years.Index];

    private string WorkingText => Years < LongYears ? _game.Phrases["ui.working"] : _game.Phrases.Fill("ui.working_long", ("years", Years));

    private void Generate()
    {
        if (IsBusy)
        {
            return;
        }
        KeepDraft(SecondsToKeep);
        _problem = null;
        _generate.Enabled = _another.Enabled = _choose.Enabled = _base.Enabled = false;
        _framesToWait = FramesToShowWait;
        _legends.Say(WorkingText);
        ShowInfo();
        TellWelcome();
        if (_isPaged && !_isWelcoming)
        {
            Open(Tab.Legends);
        }
    }

    private void ShowWorld(WorldView world)
    {
        _world = world;
        _map.Show(world.Map, (MapView)_view.Index);
        OpenBook();
        BeginYears(world);
        _legends.PlanOf = world.PlanOf;
        ReadDraft(world);
        _clock.Stop();
        Remember(); // only now, so that a world that is too much for the device is not made again at each start
        ShowInfo();
        TellWelcome();
    }

    /// <summary>Tells everything in the language and the style of names that are picked now.</summary>
    private void TellAnew()
    {
        if (_world is not null)
        {
            OpenBook();
        }
        if (IsBusy)
        {
            _legends.Say(WorkingText);
        }
        else if (_book is not null && _problem is null)
        {
            _keepsYear = true;
            _legends.ReadAnew(_book);
            _keepsYear = false;
            WriteYear();
            TellNews(null);
        }
        ShowInfo();
        TellWelcome();
    }

    private void OpenBook()
    {
        _book = new LegendBook(_world!.Facts, _world.History, _game.Phrases) { NameStyle = (NameStyle)_names.Index };
        _map.NameOf = site => _book.NameOf(_world.Facts.Get("site", site).Text("name_slots"));
        _legends.WorldName = _game.Phrases.Fill("desk.world", ("seed", _made.Seed), ("years", _yearsMade));
        _map.RealmNameOf = realm => _book.NameOf(_world.Facts.Get("entity", realm).Text("name_slots"));
    }

    private void PickSite(Point cell)
    {
        if (_world is not null && MarkerNear(cell, Reach) is { } site)
        {
            Pause();
            _legends.Open(new LegendRef("site", site.SiteId));
            if (_isPaged)
            {
                Open(Tab.Legends);
            }
        }
    }

    private void ShowInfo()
    {
        Phrasebook phrases = _game.Phrases;
        string text = _problem
            ?? (IsBusy ? WorkingText
            : _world is null || _book is null ? ""
            : _map.PointedCell is { } cell && !(_isPaged && _tab == Tab.World) ? WorldTexts.Cell(_world, _book, cell, MarkerNear(cell, 1)?.SiteId, _year == _world.Atlas!.EndYear)
            : _isPaged && _tab == Tab.Map ? ""
            : _isPaged ? $"{WorldTexts.MadeIn(_yearsMade, _clock.Elapsed, phrases)}\n\n{WorldTexts.Summary(_world, phrases)}"
            : $"{WorldTexts.MadeIn(_yearsMade, _clock.Elapsed, phrases)}\n\n{WorldTexts.Summary(_world, phrases)}\n\n{WorldTexts.Hint(phrases)}\n\n{phrases["viewer.keys"]}");
        _info.Show([new TextBlock(TextStyle.Body, text)]);
        _pointed.Write(_world is not null && _book is not null && _map.PointedCell is { } under ? WorldTexts.Line(_world, _book, under) : phrases["ui.cell_any"]);
        if (_mapInfo is not null)
        {
            _mapInfo.Visible = text != "";
        }
    }
}
