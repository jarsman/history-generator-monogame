using Client.Ui;
using HistoryGen.Core.Legends;
using Microsoft.Xna.Framework;
using Myra.Graphics2D;
using Myra.Graphics2D.UI;

namespace Client.Screens;

/// <summary>The worlds that have ended. Each can be opened again to look at its map and read its chronicle.</summary>
public sealed class FateShelfScreen : Screen
{
    private const int Width = 420;

    /// <summary>How many worlds fit on the lowest screen.</summary>
    private const int WorldsOnPage = 6;

    /// <summary>As on the start screen: in a browser the picture stands still while the world is made.</summary>
    private const int FramesToShowWait = 2;

    private readonly GameClient _game;
    private readonly IReadOnlyList<FinishedWorld> _worlds;
    private readonly Panel _root = new();
    private readonly Paragraph _title = new();
    private readonly ChoiceCard[] _cards;
    private readonly Button _newer;
    private readonly Label _newerText;
    private readonly Button _older;
    private readonly Label _olderText;
    private readonly Button _back;
    private readonly Label _backText;
    private int _page;
    private FinishedWorld? _opening;
    private int _framesToWait;
    private Task<FateStory>? _making;
    private bool _hasFailed;

    public FateShelfScreen(GameClient game)
    {
        _game = game;
        _worlds = FateShelf.Read(game.Saves);
        _cards = [.. Enumerable.Range(0, Math.Min(_worlds.Count, WorldsOnPage)).Select(i => new ChoiceCard(() => Open(i)))];
        _newer = Theme.TallButton(() => Turn(-1), out _newerText);
        _older = Theme.TallButton(() => Turn(1), out _olderText);
        _back = Theme.TallButton(() => _game.Show(new FateStartScreen(_game)), out _backText);

        var layout = new Layout();
        Grid pages = layout.Even(8, _newer, _older);
        pages.Visible = _worlds.Count > WorldsOnPage;
        VerticalStackPanel page = layout.Stack(8, [_title, .. _cards, pages, _back]);
        page.Padding = new Thickness(12);
        page.MaxWidth = Width;
        page.HorizontalAlignment = HorizontalAlignment.Center;
        page.VerticalAlignment = VerticalAlignment.Center;
        _root.Widgets.Add(page);
    }

    public override Widget Root => _root;

    private bool IsBusy => _opening is not null;

    public override void Translate(Phrasebook phrases)
    {
        _title.Write(
            new TextPart(phrases["fate.shelf"], 26, Theme.Accent),
            new TextPart(phrases[IsBusy ? "ui.working" : _hasFailed ? "fate.failed_open" : _worlds.Count == 0 ? "fate.shelf_empty" : "fate.shelf_intro"],
                16, Theme.Text));
        for (int i = 0; i < _cards.Length; i++)
        {
            FinishedWorld? world = _worlds.ElementAtOrDefault(_page * WorldsOnPage + i);
            _cards[i].Visible = world is not null;
            if (world is not null)
            {
                _cards[i].Enabled = !IsBusy && CanOpen(world);
                _cards[i].Write(FateTexts.OnShelf(world, CanOpen(world), phrases));
            }
        }
        _newerText.Write(phrases["fate.newer"]);
        _olderText.Write(phrases["fate.older"]);
        _newer.Enabled = !IsBusy && _page > 0;
        _older.Enabled = !IsBusy && (_page + 1) * WorldsOnPage < _worlds.Count;
        _backText.Write(phrases["ui.back"]);
        _back.Enabled = !IsBusy;
    }

    public override void Update(GameTime time, bool areKeysFree)
    {
        if (_opening is null)
        {
            return;
        }
        if (_making is null)
        {
            if (_framesToWait-- <= 0)
            {
                _making = FateStory.ContinueAsync(_opening.Save, _game.Definitions);
            }
        }
        else if (_making.IsCompletedSuccessfully)
        {
            _game.Show(new FateScreen(_game, _making.Result, _opening.Save, isFromShelf: true));
        }
        else if (_making.IsCompleted)
        {
            _making = null;
            _opening = null;
            _hasFailed = true;
            Translate(_game.Phrases);
        }
    }

    private static bool CanOpen(FinishedWorld world) => world.Save.Rules == FateStory.Rules;

    private void Open(int card)
    {
        if (!IsBusy && _worlds.ElementAtOrDefault(_page * WorldsOnPage + card) is { } world && CanOpen(world))
        {
            _opening = world;
            _framesToWait = FramesToShowWait;
            _hasFailed = false;
            Translate(_game.Phrases);
        }
    }

    private void Turn(int pages)
    {
        _page += pages;
        Translate(_game.Phrases);
    }
}
