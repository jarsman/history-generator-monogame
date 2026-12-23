using Client.Maps;
using Client.Ui;
using HistoryGen.Core.Legends;
using HistoryGen.Core.Random;
using HistoryGen.Core.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Myra.Graphics2D.UI;

namespace Client.Screens;

/// <summary>Makes a world, shows its map and tells its history.</summary>
public sealed class WorldScreen : Screen
{
    private static readonly (string Key, int Cells)[] Sizes = [("ui.size_small", 129), ("ui.size_medium", 257), ("ui.size_large", 513)];
    private static readonly (string Key, int Degrees)[] Climates = [("ui.climate_cold", -8), ("ui.climate_temperate", 0), ("ui.climate_hot", 8)];
    private static readonly string[] LanguageNames = ["English", "简体中文", "Bahasa Indonesia"];
    private static readonly string[] NameStyles = ["ui.names_translated", "ui.names_native", "ui.names_both"];

    /// <summary>How near to a site a click must be, in cells.</summary>
    private const int Reach = 2;

    private readonly GameClient _game;
    private readonly IReadOnlyDictionary<string, string> _definitions;
    private readonly Label _title = new() { Font = Theme.Font(22), TextColor = Theme.Gold };
    private readonly Label _seedCaption = Theme.Caption();
    private readonly TextBox _seed = Theme.TextBox("12345");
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
        Root = Build();
        Generate();
    }

    public override Widget Root { get; }

    /// <summary>Whether a world is being made.</summary>
    public bool IsBusy => _making is not null;

    public override void Translate(Phrasebook phrases)
    {
        _title.Write(phrases["ui.title"]);
        _seedCaption.Write(phrases["ui.seed"]);
        _generateText.Write(phrases["ui.generate"]);
        _language.Fill(phrases["ui.language"], LanguageNames, Phrasebook.Languages.ToList().IndexOf(_game.Language));
        _size.Fill(phrases["ui.size"], Sizes.Select(s => phrases[s.Key]), _size.Index);
        _climate.Fill(phrases["ui.climate"], Climates.Select(c => phrases[c.Key]), _climate.Index);
        _view.Fill(phrases["ui.map_mode"], Enum.GetNames<MapView>().Select(v => phrases["map." + v.ToLowerInvariant()]), _view.Index);
        _names.Fill(phrases["ui.name_mode"], NameStyles.Select(n => phrases[n]), _names.Index);
        TellAnew();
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
        if (areKeysFree)
        {
            _map.UpdateKeys(Keyboard.GetState(), (float)time.ElapsedGameTime.TotalSeconds);
        }
    }

    private Grid Build()
    {
        var top = new VerticalStackPanel { Spacing = 8 };
        foreach (Widget widget in (Widget[])
            [_title, _language.Root, _seedCaption, _seed, _size.Root, _climate.Root, _generate, _view.Root, _names.Root])
        {
            top.Widgets.Add(widget);
        }
        var left = new Grid { RowSpacing = 12, Width = 310 }.AsPanel();
        left.RowsProportions.Add(new Proportion(ProportionType.Auto));
        left.RowsProportions.Add(new Proportion(ProportionType.Fill));
        left.Widgets.Add(top);
        left.Widgets.Add(_info);
        Grid.SetRow(_info, 1);

        var right = new Grid { RowSpacing = 10, Width = 400 }.AsPanel();
        right.RowsProportions.Add(new Proportion(ProportionType.Auto));
        right.RowsProportions.Add(new Proportion(ProportionType.Fill));
        right.Widgets.Add(_filter.Root);
        right.Widgets.Add(_legends);
        Grid.SetRow(_legends, 1);

        var root = new Grid();
        root.ColumnsProportions.Add(new Proportion(ProportionType.Auto));
        root.ColumnsProportions.Add(new Proportion(ProportionType.Fill));
        root.ColumnsProportions.Add(new Proportion(ProportionType.Auto));
        root.DefaultRowProportion = new Proportion(ProportionType.Fill);
        root.Widgets.Add(left);
        root.Widgets.Add(_map);
        root.Widgets.Add(right);
        Grid.SetColumn(_map, 1);
        Grid.SetColumn(right, 2);
        return root;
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
