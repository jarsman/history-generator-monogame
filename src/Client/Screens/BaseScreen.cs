using Client.Maps;
using Client.Ui;
using Game.Base;
using HistoryGen.Core.Legends;
using HistoryGen.Package;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Microsoft.Xna.Framework.Input.Touch;
using Myra.Graphics2D.UI;

namespace Client.Screens;

/// <summary>Picks a place for a base in a world, shows who lives around it, and lets five years pass at a time.</summary>
public sealed class BaseScreen : Screen
{
    /// <summary>Frames to draw before the work begins. In a browser the picture stands still from then on, so it must already say why.</summary>
    private const int FramesToShowWait = 2;

    private readonly GameClient _game;
    private readonly BaseGame _rules;
    private readonly IReadOnlyList<Spot> _spots;
    private readonly MapPane _map;
    private readonly TextPane _text = new();
    private readonly (Button Button, Label Text)[] _choices;
    private readonly Button _go;
    private readonly Label _goText;
    private readonly Button _back;
    private readonly Label _backText;
    private readonly Panel _root = new();
    private readonly Layout _layout = new();
    private WorldView _world;
    private Spot? _spot;
    private Game.Base.News? _news;
    private bool _isBadPick;
    private int? _framesToWait;
    private Task<WorldPackage>? _advancing;
    private string? _problem;
    private bool _isUpright;

    /// <param name="from">The screen to go back to.</param>
    public BaseScreen(GameClient game, Screen from, WorldView world)
    {
        _game = game;
        _world = world;
        _rules = new BaseGame(world.Package);
        _spots = _rules.FindSpots();
        _spot = _spots.Count > 0 ? _spots[0] : null;
        _choices = [.. _spots.Select(spot => (Theme.TallButton(() => Pick(spot), out Label text), text))];
        _go = Theme.TallButton(Go, out _goText);
        _back = Theme.TallButton(() => _game.Show(from), out _backText);
        _map = new MapPane(game.GraphicsDevice);
        _map.CellPicked += cell => Pick(new Spot(cell.X, cell.Y, SpotKind.Picked));
        _map.Show(world.Map, MapView.Realms);
        PointOut();
    }

    public override Widget Root => _root;

    public override void DrawAside() => _map.DrawAside();

    public override void Dispose()
    {
        _map.Dispose();
        base.Dispose();
    }

    private bool IsBusy => _framesToWait is not null || _advancing is not null;

    public override void Translate(Phrasebook phrases)
    {
        LegendBook book = OpenBook(phrases);
        _map.NameOf = site => book.NameOf(_world.Facts.Get("site", site).Text("name_slots"));
        _backText.Write(phrases["ui.back"]);
        for (int i = 0; i < _choices.Length; i++)
        {
            _choices[i].Text.Write(BaseTexts.NameOf(_spots[i].Kind, phrases));
            Theme.MarkPicked(_choices[i].Button, _choices[i].Text, _spots[i] == _spot);
        }
        _goText.Write(IsBusy ? phrases.Fill("base.advancing", ("years", BaseGame.YearsAtOnce))
            : _rules.Home is null ? phrases["base.settle"]
            : phrases.Fill("base.advance", ("years", BaseGame.YearsAtOnce)));
        _go.Enabled = !IsBusy && _spot is not null;
        _back.Enabled = !IsBusy;
        Theme.MarkMain(_go, _goText);
        _text.Show([.. TellAll(new BaseTexts(_rules, _world, book), phrases)]);
    }

    public override void Arrange(bool isUpright)
    {
        _isUpright = isUpright;
        _layout.Clear();
        _root.Widgets.Clear();
        List<(ProportionType, Widget)> rows = [(ProportionType.Fill, _text)];
        if (_rules.Home is null)
        {
            // Two in a row, so that a phone has room for their names.
            rows.InsertRange(0, _choices.Chunk(2).Select(pair => (ProportionType.Auto, (Widget)_layout.Even(8, [.. pair.Select(c => c.Button)]))));
        }
        rows.Add((ProportionType.Auto, _layout.Columns(8, false, (ProportionType.Auto, _back), (ProportionType.Fill, _go))));
        Grid panel = _layout.Rows(8, [.. rows]).AsPanel();
        panel.Width = isUpright ? null : 460;
        _root.Widgets.Add(isUpright
            ? _layout.Rows(0, (ProportionType.Part, _map), (ProportionType.Part, panel))
            : _layout.Columns(0, true, (ProportionType.Fill, _map), (ProportionType.Auto, panel)));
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
            WorldPackage now = _rules.World;
            _advancing = Task.Run(() => WorldBuilder.Continue(now, BaseGame.YearsAtOnce));
        }
        else if (_advancing is { IsCompleted: true } done)
        {
            _advancing = null;
            if (done.IsCompletedSuccessfully)
            {
                _news = _rules.Advance(done.Result);
                _world = new WorldView(done.Result);
                Vector2 middle = _map.Camera.ToCell(_map.ActualBounds.Size.ToVector2() / 2f);
                float zoom = _map.Camera.Zoom;
                _map.Show(_world.Map, MapView.Realms);
                _map.Camera.ZoomAt(_map.ActualBounds.Size.ToVector2() / 2f, zoom / _map.Camera.Zoom);
                _map.Camera.LookAt(middle);
                PointOut();
            }
            else
            {
                _problem = done.Exception!.GetBaseException().Message;
            }
            Translate(_game.Phrases);
        }
        _map.UpdateFingers(TouchPanel.GetState());
        if (areKeysFree)
        {
            _map.UpdateKeys(Keyboard.GetState(), (float)time.ElapsedGameTime.TotalSeconds);
        }
    }

    private LegendBook OpenBook(Phrasebook phrases) => new(_world.Facts, _world.History, phrases);

    private IEnumerable<TextBlock> TellAll(BaseTexts texts, Phrasebook phrases)
    {
        if (_problem is not null)
        {
            yield return new TextBlock(TextStyle.Body, _problem);
        }
        if (_spot is null)
        {
            yield return new TextBlock(TextStyle.Body, phrases["base.no_spot"]);
            yield break;
        }
        IEnumerable<TextBlock> head = _rules.Home is { } home ? texts.TellHome(home)
            : [new TextBlock(TextStyle.Body, phrases[_isBadPick ? "base.cannot" : "base.intro"])];
        foreach (TextBlock block in head.Concat(_news is { } news ? texts.Tell(news) : []).Concat(texts.TellPlace(_spot)))
        {
            yield return block;
        }
    }

    private void Pick(Spot spot)
    {
        if (IsBusy || _rules.Home is not null)
        {
            return;
        }
        _isBadPick = !_rules.CanSettle(spot.X, spot.Y);
        if (!_isBadPick)
        {
            _spot = spot;
            PointOut();
        }
        Translate(_game.Phrases);
    }

    private void Go()
    {
        if (IsBusy || _spot is null)
        {
            return;
        }
        if (_rules.Home is null)
        {
            _rules.Settle(_spot);
            Arrange(_isUpright);
        }
        else
        {
            _framesToWait = FramesToShowWait;
        }
        Translate(_game.Phrases);
    }

    private void PointOut() => _map.PointOut(_spot is { } spot ? new Point(spot.X, spot.Y) : null);
}
