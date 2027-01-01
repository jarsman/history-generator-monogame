using Client.Ui;
using Game.Fate;
using HistoryGen.Core.Legends;
using HistoryGen.Core.Random;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Microsoft.Xna.Framework.Input.Touch;
using Myra.Graphics2D;
using Myra.Graphics2D.UI;

namespace Client.Screens;

/// <summary>The first screen: the player picks a destiny to hope for and a seed, and the world begins.</summary>
public sealed class FateStartScreen : Screen
{
    private const int Width = 420;

    /// <summary>Frames to draw before the work begins. In a browser the picture stands still from then on, so it must already say why.</summary>
    private const int FramesToShowWait = 2;

    private static readonly Destiny[] Aims = Enum.GetValues<Destiny>();

    private readonly GameClient _game;
    private readonly Panel _root = new();
    private readonly Paragraph _title = new();
    private readonly ChoiceCard[] _aims;
    private readonly Label _seedCaption = Theme.Caption();
    private readonly TextBox _seed = Theme.TextBox($"{Random.Shared.Next(1, 100_000)}");
    private readonly Picker _language;
    private readonly Button _continue;
    private readonly Label _continueText;
    private readonly Button _begin;
    private readonly Label _beginText;
    private readonly int _finished;
    private readonly Button _shelf;
    private readonly Label _shelfText;
    private readonly Button _viewer;
    private readonly Label _viewerText;
    private readonly FateSave? _save;
    private readonly bool _isSaveTooOld;
    private Destiny _aim;
    private bool _isContinuing;
    private bool _isGivingUp;
    private Task<FateStory>? _making;
    private int? _framesToWait;
    private bool _hasFailed;

    public FateStartScreen(GameClient game)
    {
        _game = game;
        _aims = [.. Aims.Select(aim => new ChoiceCard(() => PickAim(aim)))];
        _language = new Picker(() => _game.Language = Phrasebook.Languages[_language!.Index]).AsTall();
        _save = game.Saves.Read(FateStory.SaveName) is { } text ? FateSave.Parse(text) : null;
        _isSaveTooOld = _save is not null && _save.Rules != FateStory.Rules;
        _continue = Theme.TallButton(Continue, out _continueText);
        _continue.Visible = CanContinue;
        _begin = Theme.TallButton(Begin, out _beginText);
        _viewer = Theme.TallButton(() => _game.Show(new WorldScreen(_game, _game.Definitions)), out _viewerText);
        _finished = FateShelf.Read(game.Saves).Count;
        _shelf = Theme.TallButton(() => _game.Show(new FateShelfScreen(_game)), out _shelfText);
        _seed.Height = Theme.FingerSize;
        _seed.Padding = new Thickness(8, 12);
        _seed.TouchDown += (_, _) => AskSeed();
        _seed.KeyDown += (_, e) =>
        {
            if (e.Data == Keys.Enter)
            {
                Begin();
            }
        };

        var layout = new Layout();
        VerticalStackPanel page = layout.Stack(10,
            [_title, _continue, .. _aims, layout.Even(8, layout.Stack(3, _seedCaption, _seed), _language.Root), _begin, _finished > 0 ? layout.Even(8, _shelf, _viewer) : _viewer]);
        page.Padding = new Thickness(12);
        page.MaxWidth = Width;
        page.HorizontalAlignment = HorizontalAlignment.Center;
        page.VerticalAlignment = VerticalAlignment.Center;
        _root.Widgets.Add(page);
        PickAim(_aim);
    }

    public override Widget Root => _root;

    private bool CanContinue => _save is not null && !_isSaveTooOld;

    private bool IsBusy => _framesToWait is not null || _making is not null;

    public override void Translate(Phrasebook phrases)
    {
        _title.Write(
            new TextPart(phrases["fate.title"], 26, Theme.Accent),
            new TextPart(
                phrases[_hasFailed ? "fate.failed" : _isSaveTooOld ? "fate.save_too_old" : "fate.intro"], 16, Theme.Text));
        for (int i = 0; i < Aims.Length; i++)
        {
            _aims[i].Write(
                new TextPart(FateTexts.NameOf(Aims[i], phrases), 18, Theme.Accent),
                new TextPart(FateTexts.RuleOf(Aims[i], phrases), 15, Theme.Text));
        }
        _seedCaption.Write(phrases["ui.seed"]);
        _language.Fill(phrases["ui.language"], Picker.LanguageNames, Phrasebook.Languages.ToList().IndexOf(_game.Language));
        if (_save is not null)
        {
            _continueText.Write(IsBusy && _isContinuing ? phrases["ui.working"] : phrases.Fill(
                _save.HasEnded ? "fate.see_ending" : "fate.continue",
                ("destiny", FateTexts.NameOf(_save.Aim, phrases)), ("year", 1 + (_save.HasEnded ? _save.Months - 1 : _save.Months) / 12)));
        }
        _beginText.Write(phrases[IsBusy && !_isContinuing ? "ui.working" : _isGivingUp ? "fate.give_up" : "fate.begin"]);
        Theme.MarkMain(CanContinue ? _continue : _begin, CanContinue ? _continueText : _beginText);
        _shelfText.Write(phrases.Fill("fate.shelf_count", ("count", _finished)));
        _viewerText.Write(phrases["fate.viewer"]);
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
            _making = _isContinuing
                ? FateStory.ContinueAsync(_save!, _game.Definitions)
                : FateStory.BeginAsync(SeedStreams.SeedFromText(_seed.Text ?? ""), _aim, _game.Definitions);
        }
        else if (_making is { IsCompleted: true } done)
        {
            _making = null;
            if (done.IsCompletedSuccessfully)
            {
                _game.Show(new FateScreen(_game, done.Result, _isContinuing ? _save : null));
                return;
            }
            _hasFailed = true;
            Enable(true);
        }
    }

    private void PickAim(Destiny aim)
    {
        if (IsBusy)
        {
            return;
        }
        _aim = aim;
        for (int i = 0; i < Aims.Length; i++)
        {
            _aims[i].IsPicked = Aims[i] == aim;
        }
    }

    private void Continue() => Start(isContinuing: true);

    /// <summary>There is one save, so a world that still runs is only given up at the second press.</summary>
    private void Begin()
    {
        if (CanContinue && !_save!.HasEnded && !_isGivingUp)
        {
            _isGivingUp = true;
            Translate(_game.Phrases);
            return;
        }
        Start(isContinuing: false);
    }

    private void Start(bool isContinuing)
    {
        if (!IsBusy)
        {
            _isContinuing = isContinuing;
            _isGivingUp = _hasFailed = false;
            _framesToWait = FramesToShowWait;
            Enable(false);
        }
    }

    private void Enable(bool isEnabled)
    {
        _continue.Enabled = _begin.Enabled = _shelf.Enabled = _viewer.Enabled = _seed.Enabled = isEnabled;
        Translate(_game.Phrases);
    }

    /// <summary>A finger on the seed opens the keyboard of the phone, which a text box of ours does not.</summary>
    private async void AskSeed()
    {
        if (IsBusy || TouchPanel.GetState().Count == 0 || KeyboardInput.IsVisible)
        {
            return;
        }
        if (await KeyboardInput.Show(_game.Phrases["ui.seed"], "", _seed.Text ?? "") is { } seed)
        {
            _seed.Text = seed.Trim();
        }
    }
}
