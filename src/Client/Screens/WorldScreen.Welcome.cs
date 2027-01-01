using System.Globalization;
using Client.Ui;
using HistoryGen.Core.Legends;
using Myra.Graphics2D;
using Myra.Graphics2D.UI;

namespace Client.Screens;

/// <summary>What a new reader sees first: a few doors into the world, and no settings.</summary>
public sealed partial class WorldScreen
{
    private const int WelcomeWidth = 520;
    private const int LowWelcomeWidth = 420;

    /// <summary>The first page is on the screen by then, and what follows is done while it is read.</summary>
    private const int FramesBeforePreparing = 3;

    private readonly WrappedText _headline = new(26, Theme.Look.Title, isTitle: true);
    private readonly Button _watch;
    private readonly WrappedText _watchTitle;
    private readonly Button _meet;
    private readonly WrappedText _meetTitle;
    private readonly WrappedText _meetAbout;
    private readonly Button _wander;
    private readonly WrappedText _wanderTitle;
    private readonly Button _choose;
    private readonly Label _chooseText;
    private bool _isWelcoming;
    private Invitation? _invitation;
    private int _framesToPrepare;

    /// <summary>The doors, with the map beside or above them.</summary>
    private Grid BuildWelcome()
    {
        foreach (Button button in (Button[])[_choose, _back])
        {
            button.Height = _isPaged ? Theme.FingerSize : null;
        }
        Theme.MarkMain(_meet, _meetTitle, _meetAbout);
        _headline.Size = _isPaged ? 24 : 34;
        ProportionType[] Even(int count) => [.. Enumerable.Repeat(ProportionType.Part, count)];
        Widget[] ways = _game.OpensViewer ? [_choose] : [_choose, _back];
        VerticalStackPanel panel = Stack(_isPaged ? 8 : 16, _headline, _meet, Columns(Even(2), _watch, _wander), Columns(Even(ways.Length), ways)).AsPanel();
        if (_isPaged && !_isLow)
        {
            panel.Padding = new Thickness(20);
            return Rows([ProportionType.Fill, ProportionType.Auto], _map, panel);
        }
        panel.Padding = new Thickness(_isLow ? 14 : 28);
        panel.Width = _isLow ? LowWelcomeWidth : WelcomeWidth;
        return Columns([ProportionType.Auto, ProportionType.Fill], panel, _map);
    }

    private void TellWelcome()
    {
        if (!_isWelcoming)
        {
            return;
        }
        Phrasebook phrases = _game.Phrases;
        bool isReady = !IsBusy && _problem is null && _legends.Pages is not null;
        _framesToPrepare = isReady ? FramesBeforePreparing : 0;
        _invitation = isReady ? _legends.Pages!.FindFirstStory() : null;
        _headline.Text = isReady ? phrases.Fill("viewer.headline", ("years", _yearsMade)) : _problem ?? WorkingText;
        _watch.Visible = _wander.Visible = isReady;
        _meet.Visible = _invitation is not null;
        if (_invitation is { } first)
        {
            _meetTitle.Text = phrases.Fill("viewer.meet", ("name", first.Name));
            _meetAbout.Text = first.Title;
        }
        _watchTitle.Text = phrases.Fill("viewer.watch", ("years", _yearsMade));
        _wanderTitle.Text = phrases["viewer.wander"];
        _chooseText.Write(phrases["viewer.settings"]);
    }

    /// <summary>Leaves the first page for good.</summary>
    /// <param name="target">What to read, or null for the contents.</param>
    private void Enter(Tab tab, LegendRef? target = null)
    {
        _isWelcoming = false;
        _tab = tab;
        if (_world is not null && !IsBusy)
        {
            Remember();
        }
        Arrange(_isPaged, _isLow);
        if (target is { } first)
        {
            _legends.Open(first);
        }
    }

    /// <summary>Makes a world that nobody has seen yet, as large and as old as the last one.</summary>
    private void MakeAnother()
    {
        if (!IsBusy)
        {
            _seed.Text = Random.Shared.Next(1, 1_000_000).ToString(CultureInfo.InvariantCulture);
            Generate();
        }
    }

    /// <summary>Keeps what is picked, for the next visit.</summary>
    private void Remember() => _game.Saves.Write(ViewerSave.SaveName, (_made with { Names = _names.Index, HasEntered = !_isWelcoming }).ToText());
}
