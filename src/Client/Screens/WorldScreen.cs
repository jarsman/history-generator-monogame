using Client.Maps;
using Client.Ui;
using HistoryGen.Core.Legends;
using HistoryGen.Core.Random;
using HistoryGen.Core.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Microsoft.Xna.Framework.Input.Touch;
using Myra.Graphics2D.UI;

namespace Client.Screens;

/// <summary>Makes a world, shows its map and tells its history.</summary>
public sealed class WorldScreen : Screen
{
    private static readonly (string Key, int Cells)[] Sizes = [("ui.size_small", 129), ("ui.size_medium", 257), ("ui.size_large", 513)];
    private static readonly (string Key, int Degrees)[] Climates = [("ui.climate_cold", -8), ("ui.climate_temperate", 0), ("ui.climate_hot", 8)];
    private static readonly string[] NameStyles = ["ui.names_translated", "ui.names_native", "ui.names_both"];

    /// <summary>How near to a site a click must be, in cells.</summary>
    private const int Reach = 2;

    private readonly GameClient _game;
    private readonly IReadOnlyDictionary<string, string> _definitions;
    private readonly Label _title = new() { Font = Theme.Font(22), TextColor = Theme.Gold };
    private readonly Label _seedCaption = Theme.Caption();
    private readonly TextBox _seed = Theme.TextBox("12345");
    private readonly Button _back;
    private readonly Label _backText;
    private readonly Button _generate;
    private readonly Label _generateText;
    private readonly Picker _language;
    private readonly Picker _size;
    private readonly Picker _climate;
    private readonly Picker _view;
    private readonly Picker _names;
    private readonly Picker _filter;
    private readonly TextPane _info = new();
    private readonly TextPane _legends = new();
    private readonly MapPane _map;
    private readonly Panel _root = new();
    private readonly List<Container> _boxes = [];
    private readonly Button _legendsTab;
    private readonly Label _legendsTabText;
    private readonly Button _worldTab;
    private readonly Label _worldTabText;
    private bool _isUpright;
    private bool _isOnLegends;
    private Task<WorldView>? _making;
    private WorldView? _world;
    private LegendBook? _book;
    private int[] _realms = [];
    private int? _site;
    private string? _problem;

    public WorldScreen(GameClient game, IReadOnlyDictionary<string, string> definitions)
    {
        _game = game;
        _definitions = definitions;
        _back = Theme.Button(() => _game.Show(new FateStartScreen(_game)), out _backText);
        _generate = Theme.Button(Generate, out _generateText);
        _language = new Picker(() => _game.Language = Phrasebook.Languages[_language!.Index]);
        _size = new Picker(() => { });
        _climate = new Picker(() => { }, index: 1); // temperate
        _view = new Picker(() => _map!.SetView((MapView)_view!.Index));
        _names = new Picker(() => Translate(_game.Phrases));
        _filter = new Picker(() =>
        {
            _site = null;
            ShowLegends();
        });
        _map = new MapPane(game.GraphicsDevice);
        _map.CellPointed += _ => ShowInfo();
        _map.CellPicked += PickSite;
        _seed.KeyDown += (_, e) =>
        {
            if (e.Data == Keys.Enter)
            {
                Generate();
            }
        };
        _seed.TouchDown += (_, _) => AskSeed();
        _legendsTab = Theme.Button(() => Open(legends: true), out _legendsTabText);
        _worldTab = Theme.Button(() => Open(legends: false), out _worldTabText);
        Generate();
    }

    public override Widget Root => _root;

    /// <summary>Whether a world is being made.</summary>
    public bool IsBusy => _making is not null;

    public override void Translate(Phrasebook phrases)
    {
        _title.Write(phrases["ui.title"]);
        _seedCaption.Write(phrases["ui.seed"]);
        _legendsTabText.Write(phrases["ui.legends"]);
        _worldTabText.Write(phrases["ui.world"]);
        _backText.Write(phrases["ui.back"]);
        _generateText.Write(phrases["ui.generate"]);
        _language.Fill(phrases["ui.language"], Picker.LanguageNames, Phrasebook.Languages.ToList().IndexOf(_game.Language));
        _size.Fill(phrases["ui.size"], Sizes.Select(s => phrases[s.Key]), _size.Index);
        _climate.Fill(phrases["ui.climate"], Climates.Select(c => phrases[c.Key]), _climate.Index);
        _view.Fill(phrases["ui.map_mode"], Enum.GetNames<MapView>().Select(v => phrases["map." + v.ToLowerInvariant()]), _view.Index);
        _names.Fill(phrases["ui.name_mode"], NameStyles.Select(n => phrases[n]), _names.Index);
        TellAnew();
    }

    public override void Arrange(bool isUpright)
    {
        _isUpright = isUpright;
        foreach (Container box in _boxes)
        {
            box.Widgets.Clear();
        }
        _boxes.Clear();
        _root.Widgets.Clear();
        _root.Widgets.Add(isUpright ? BuildUpright() : BuildWide());
    }

    public override void Update(GameTime time, bool areKeysFree)
    {
        if (_making is { IsCompleted: true } done)
        {
            _making = null;
            _generate.Enabled = true;
            if (done.IsCompletedSuccessfully)
            {
                ShowWorld(done.Result);
            }
            else
            {
                _problem = done.Exception!.GetBaseException().Message;
                ShowInfo();
            }
        }
        _map.UpdateFingers(TouchPanel.GetState());
        if (areKeysFree)
        {
            _map.UpdateKeys(Keyboard.GetState(), (float)time.ElapsedGameTime.TotalSeconds);
        }
    }

    /// <summary>The map in the middle, with the controls on its left and the legends on its right.</summary>
    private Grid BuildWide()
    {
        Grid left = Rows([ProportionType.Auto, ProportionType.Fill],
            Stack(_title, _language.Root, SeedField(), _size.Root, _climate.Root, _generate, _view.Root, _names.Root, _back), _info).AsPanel();
        left.Width = 310;
        Grid right = Rows([ProportionType.Auto, ProportionType.Fill], _filter.Root, _legends).AsPanel();
        right.Width = 400;
        return Columns([ProportionType.Auto, ProportionType.Fill, ProportionType.Auto], left, _map, right);
    }

    /// <summary>The map above, and below it either the legends or the controls.</summary>
    private Grid BuildUpright()
    {
        ProportionType[] halves = [ProportionType.Part, ProportionType.Part];
        Grid tabs = Columns(halves, _legendsTab, _worldTab);
        Theme.MarkTab(_legendsTab, _legendsTabText, _isOnLegends);
        Theme.MarkTab(_worldTab, _worldTabText, !_isOnLegends);
        Grid page = _isOnLegends
            ? Rows([ProportionType.Auto, ProportionType.Fill], _filter.Root, _legends)
            : Rows([ProportionType.Auto, ProportionType.Fill],
                Stack(
                    Columns(halves, SeedField(), Bottom(_generate)),
                    Columns(halves, _size.Root, _climate.Root),
                    Columns(halves, _view.Root, _names.Root),
                    Columns(halves, _language.Root, Bottom(_back))),
                _info);
        page.AsPanel();
        return Rows([ProportionType.Part, ProportionType.Auto, ProportionType.Part], _map, tabs, page);
    }

    private VerticalStackPanel SeedField() => Stack(3, _seedCaption, _seed);

    private static Button Bottom(Button button)
    {
        button.VerticalAlignment = VerticalAlignment.Bottom;
        return button;
    }

    private VerticalStackPanel Stack(params Widget[] widgets) => Stack(8, widgets);

    private VerticalStackPanel Stack(int spacing, params Widget[] widgets) => Fill(new VerticalStackPanel { Spacing = spacing }, widgets);

    private Grid Rows(ProportionType[] heights, params Widget[] widgets)
    {
        var grid = new Grid { RowSpacing = widgets.Contains(_map) ? 0 : 10 };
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
        var grid = new Grid { ColumnSpacing = widgets.Contains(_map) ? 0 : 8 };
        for (int i = 0; i < widgets.Length; i++)
        {
            grid.ColumnsProportions.Add(new Proportion(widths[i]));
            Grid.SetRow(widgets[i], 0);
            Grid.SetColumn(widgets[i], i);
        }
        if (widgets.Contains(_map))
        {
            grid.DefaultRowProportion = new Proportion(ProportionType.Fill);
        }
        return Fill(grid, widgets);
    }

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

    private void Open(bool legends)
    {
        _isOnLegends = legends;
        Arrange(_isUpright);
    }

    /// <summary>A finger on the seed opens the keyboard of the phone, which a text box of ours does not.</summary>
    private async void AskSeed()
    {
        if (TouchPanel.GetState().Count == 0 || KeyboardInput.IsVisible)
        {
            return;
        }
        string? seed = await KeyboardInput.Show(_game.Phrases["ui.seed"], "", _seed.Text ?? "");
        if (seed is not null)
        {
            _seed.Text = seed.Trim();
        }
    }

    private void Generate()
    {
        if (IsBusy)
        {
            return;
        }
        _problem = null;
        _generate.Enabled = false;
        var settings = new WorldSettings(
            SeedStreams.SeedFromText(_seed.Text ?? ""), Sizes[_size.Index].Cells, TempOffset: Climates[_climate.Index].Degrees);
        _making = WorldView.MakeAsync(settings, _definitions);
        ShowInfo();
    }

    private void ShowWorld(WorldView world)
    {
        _world = world;
        _site = null;
        _realms = [.. world.Facts.LivingRealms.Select(r => r.Number("entity_id"))];
        _map.Show(world.Map, (MapView)_view.Index);
        TellAnew();
    }

    /// <summary>Opens the book of the world in the language and the style of names that are picked now.</summary>
    private void TellAnew()
    {
        Phrasebook phrases = _game.Phrases;
        if (_world is not null)
        {
            _book = new LegendBook(_world.Facts, _world.History, phrases) { NameStyle = (NameStyle)_names.Index };
            _map.NameOf = site => _book.NameOf(_world.Facts.Get("site", site).Text("name_slots"));
        }
        string[] filters =
        [
            phrases["ui.filter_major"], phrases["ui.filter_all"], phrases["ui.filter_chronicle"], phrases["ui.filter_backstory"],
            .. _realms.Select(r => phrases.Fill("ui.filter_realm", ("civ", _book!.Display("entity", r)))),
        ];
        _filter.Fill(phrases["ui.legends"], filters, Math.Min(_filter.Index, filters.Length - 1));
        ShowInfo();
        ShowLegends();
    }

    private void PickSite(Point cell)
    {
        if (_world?.Facts.SiteNear(cell.X, cell.Y, Reach) is { } site)
        {
            _site = site.Number("site_id");
            ShowLegends();
            if (_isUpright && !_isOnLegends)
            {
                Open(legends: true);
            }
        }
    }

    private void ShowInfo()
    {
        Phrasebook phrases = _game.Phrases;
        string text = _problem
            ?? (IsBusy ? phrases["ui.working"]
            : _world is null || _book is null ? ""
            : _map.PointedCell is { } cell ? WorldTexts.Cell(_world, _book, cell)
            : $"{WorldTexts.Summary(_world, phrases)}\n\n{WorldTexts.Hint(phrases)}");
        _info.Show([new TextBlock(TextStyle.Body, text)]);
    }

    private void ShowLegends()
    {
        if (_book is null)
        {
            return;
        }
        int realm = _filter.Index - (int)LegendFilter.Realm;
        _legends.Show(realm >= 0
            ? WorldTexts.Legends(_book, LegendFilter.Realm, _realms[realm], _site)
            : WorldTexts.Legends(_book, (LegendFilter)_filter.Index, null, _site));
    }
}
