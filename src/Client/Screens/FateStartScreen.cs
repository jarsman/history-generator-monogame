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
    private readonly Button _begin;
    private readonly Label _beginText;
    private readonly Button _viewer;
    private readonly Label _viewerText;
    private Destiny _aim;
    private Task<FateStory>? _making;
    private int? _framesToWait;
    private string? _problem;

    public FateStartScreen(GameClient game)
    {
        _game = game;
        _aims = [.. Aims.Select(aim => new ChoiceCard(() => PickAim(aim)))];
        _language = new Picker(() => _game.Language = Phrasebook.Languages[_language!.Index]).AsTall();
        _begin = Theme.TallButton(Begin, out _beginText);
        _viewer = Theme.TallButton(() => _game.Show(new WorldScreen(_game, _game.Definitions)), out _viewerText);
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
            [_title, .. _aims, layout.Even(8, layout.Stack(3, _seedCaption, _seed), _language.Root), _begin, _viewer]);
        page.Padding = new Thickness(12);
        page.MaxWidth = Width;
        page.HorizontalAlignment = HorizontalAlignment.Center;
        page.VerticalAlignment = VerticalAlignment.Center;
        _root.Widgets.Add(page);
        PickAim(_aim);
    }

    public override Widget Root => _root;

    private bool IsBusy => _framesToWait is not null || _making is not null;

    public override void Translate(Phrasebook phrases)
    {
        _title.Write(
            new TextPart(phrases["fate.title"], 26, Theme.Gold),
            new TextPart(_problem ?? phrases["fate.intro"], 16, Theme.Paper));
        for (int i = 0; i < Aims.Length; i++)
        {
            _aims[i].Write(
                new TextPart(FateTexts.NameOf(Aims[i], phrases), 18, Theme.Gold),
                new TextPart(FateTexts.RuleOf(Aims[i], phrases), 15, Theme.Paper));
        }
        _seedCaption.Write(phrases["ui.seed"]);
        _language.Fill(phrases["ui.language"], Picker.LanguageNames, Phrasebook.Languages.ToList().IndexOf(_game.Language));
        _beginText.Write(phrases[IsBusy ? "ui.working" : "fate.begin"]);
        Theme.MarkMain(_begin, _beginText);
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
            _making = FateStory.BeginAsync(SeedStreams.SeedFromText(_seed.Text ?? ""), _aim, _game.Definitions);
        }
        else if (_making is { IsCompleted: true } done)
        {
            _making = null;
            if (done.IsCompletedSuccessfully)
            {
                _game.Show(new FateScreen(_game, done.Result));
                return;
            }
            _problem = done.Exception!.GetBaseException().Message;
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

    private void Begin()
    {
        if (!IsBusy)
        {
            _problem = null;
            _framesToWait = FramesToShowWait;
            Enable(false);
        }
    }

    private void Enable(bool isEnabled)
    {
        _begin.Enabled = _viewer.Enabled = _seed.Enabled = isEnabled;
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
