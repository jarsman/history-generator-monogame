using Client.Maps;
using Client.Ui;
using Game.Fate;
using HistoryGen.Core.Chronicles;
using HistoryGen.Core.Legends;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Microsoft.Xna.Framework.Input.Touch;
using Myra.Graphics2D;
using Myra.Graphics2D.UI;

namespace Client.Screens;

/// <summary>A world that runs by itself, and the crossroads at which the player may push it.</summary>
public sealed class FateScreen : Screen
{
    /// <summary>Real milliseconds for a month of the world. All but the first are for testing.</summary>
    private static readonly (string Key, int TimePerMonth)[] Paces =
        [("fate.pace_normal", WorldClock.NormalTimePerMonth), ("fate.pace_fast", 500), ("fate.pace_fastest", 160)];

    private static readonly Destiny[] Aims = Enum.GetValues<Destiny>();

    /// <summary>The least time between two readings of the world, in milliseconds, as each costs a little.</summary>
    private const int RefreshPause = 1000;

    /// <summary>How long the place of the newest event is shown.</summary>
    private const int HighlightTime = 5000;

    /// <summary>Months that were missed are shown one by one if they are at least so many, and took at least so long.</summary>
    private const int LeastMonthsAway = 12;
    private const int LeastTimeAway = 60_000;

    /// <summary>Milliseconds for each step of that, which makes 3 seconds a year.</summary>
    private const int StepTime = 250;

    /// <summary>The most steps, one minute. This is as far as a world goes that waits for the player.</summary>
    private const int MostSteps = 240;

    /// <summary>The least time between two saves that no choice made necessary.</summary>
    private const int SavePause = 5000;

    private const int UprightPageHeight = 296;

    private enum Page
    {
        Crossroads,
        Chronicle,
        Settings,
    }

    /// <summary>What the player sees of the time in which the game was closed.</summary>
    private enum Away
    {
        No,

        /// <summary>The years that were missed pass quickly.</summary>
        Replay,

        /// <summary>The greatest events of those years.</summary>
        Summary,
    }

    private readonly bool _isFromShelf;
    private readonly GameClient _game;
    private readonly FateStory _story;
    private readonly Layout _layout = new();
    private readonly Panel _root = new();
    private readonly Paragraph _status = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly Button _pause;
    private readonly Label _pauseText;
    private readonly DestinyBar[] _bars = [.. Aims.Select(_ => new DestinyBar())];
    private readonly MapPane _map;
    private readonly Paragraph _headline = new();
    private readonly (Button Button, Label Text)[] _tabs;
    private readonly ChoiceCard[] _cards;
    private readonly Button _letBe;
    private readonly Label _letBeText;
    private readonly Button _confirm;
    private readonly Label _confirmText;
    private readonly Paragraph _quiet = new();
    private readonly TextPane _chronicle = new();
    private readonly TextPane _ending = new();
    private readonly TextPane _away = new();
    private readonly Button _goOn;
    private readonly Label _goOnText;
    private readonly Paragraph _notSaved = new();
    private readonly Picker _pace;
    private readonly Picker _language;
    private readonly Button _decide;
    private readonly Label _decideText;
    private readonly Button _leave;
    private readonly Label _leaveText;

    private WorldClock _clock;
    private LegendBook _book;
    private IReadOnlyList<Nudge> _choices = [];
    private Page _page;
    private bool _isUpright;
    private bool _isPaused;
    private Away _awayState;
    private int _awaySince;
    private int _monthsPerStep;
    private long _nextStep;
    private long _savedAt;
    private bool _isSaved = true;
    private bool _isOnShelf;
    private bool _isStale;
    private int? _picked;
    private bool _isLetBePicked;
    private int _waiting;
    private int _yearShown;
    private long _refreshedAt;
    private long _highlightUntil;
    private bool _hasShownEnding;

    /// <param name="save">What the story was made from, if it goes on.</param>
    /// <param name="isFromShelf">The world has ended before, and is only looked at.</param>
    public FateScreen(GameClient game, FateStory story, FateSave? save = null, bool isFromShelf = false)
    {
        _isFromShelf = isFromShelf;
        _game = game;
        _story = story;
        _book = OpenBook();
        _pause = Theme.TallButton(TogglePause, out _pauseText);
        _map = new MapPane(game.GraphicsDevice) { NameOf = NameOfSite };
        _map.Show(story.Map, MapView.Realms);
        _tabs = [.. Enum.GetValues<Page>().Select(p => (Theme.TallButton(() => Open(p), out Label text), text))];
        _cards = [.. Enumerable.Range(0, FateGame.CardsAtCrossroads).Select(i => new ChoiceCard(() => Pick(i)))];
        _letBe = Theme.TallButton(() => Pick(null), out _letBeText);
        _confirm = Theme.TallButton(Confirm, out _confirmText);
        _pace = new Picker(PickPace, index: save is null ? 1 : Math.Max(0, Array.FindIndex(Paces, p => p.TimePerMonth == save.TimePerMonth))).AsTall();
        _language = new Picker(() => _game.Language = Phrasebook.Languages[_language!.Index]).AsTall();
        _decide = Theme.TallButton(ToggleDecide, out _decideText);
        _leave = Theme.TallButton(Leave, out _leaveText);
        _goOn = Theme.TallButton(CloseSummary, out _goOnText);
        _isPaused = save?.IsPaused ?? false;
        _clock = NewClock(save?.PlayedUntil ?? Now);
        Save();
    }

    public override Widget Root => _root;

    public override void DrawAside() => _map.DrawAside();

    public override void Dispose()
    {
        _map.Dispose();
        base.Dispose();
    }

    private FateGame Game => _story.Game;

    /// <summary>The time of day, which goes on while the game is closed.</summary>
    private static long Now => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

    /// <summary>A clock that nobody can set back, for what happens on the screen.</summary>
    private static long Ticks => Environment.TickCount64;

    public override void Translate(Phrasebook phrases)
    {
        _book = OpenBook();
        _map.NameOf = NameOfSite;
        _letBeText.Write(phrases["fate.let_be"]);
        _confirmText.Write(phrases["fate.confirm"]);
        _pace.Fill(phrases["fate.pace"], Paces.Select(p => phrases[p.Key]), _pace.Index);
        _language.Fill(phrases["ui.language"], Picker.LanguageNames, Phrasebook.Languages.ToList().IndexOf(_game.Language));
        for (int i = 0; i < _bars.Length; i++)
        {
            _bars[i].Name = FateTexts.NameOf(Aims[i], phrases);
            _bars[i].IsAim = Aims[i] == Game.Aim;
        }
        WriteAll();
    }

    public override void Arrange(bool isUpright)
    {
        _isUpright = isUpright;
        if (!isUpright && _page == Page.Chronicle)
        {
            _page = Page.Crossroads; // the chronicle has a place of its own there
        }
        _layout.Clear();
        _root.Widgets.Clear();
        _root.Widgets.Add(isUpright ? BuildUpright() : BuildWide());
        WriteTabs();
    }

    public override void Update(GameTime time, bool areKeysFree)
    {
        if (!_isPaused && PassTime() > 0)
        {
            // The new year moves borders and bars. News cannot wait for it.
            _isStale |= _story.HasNews() | Game.Months / 12 != _yearShown | Game.HasEnded;
            WriteStatus();
            if (Ticks - _savedAt >= SavePause)
            {
                Save();
            }
        }
        if (Game.Waiting != _waiting || (Game.HasEnded && !_hasShownEnding))
        {
            MeetCrossroads();
        }
        else if (_isStale && Ticks - _refreshedAt >= RefreshPause)
        {
            Refresh();
        }
        if (Ticks > _highlightUntil && _picked is null)
        {
            _map.Highlights = [];
        }
        _map.UpdateFingers(TouchPanel.GetState());
        if (areKeysFree)
        {
            _map.UpdateKeys(Keyboard.GetState(), (float)time.ElapsedGameTime.TotalSeconds);
        }
    }

    // The layout.

    /// <summary>From top to bottom: how the world stands, the map, the news, and a page near the thumb.</summary>
    private Grid BuildUpright()
    {
        Grid page = BuildPage();
        page.Height = UprightPageHeight;
        VerticalStackPanel top = _layout.Stack(6, StatusRow(), _layout.Even(8, _bars));
        top.AsPanel().Padding = new Thickness(10, 6);
        return _layout.Rows(0,
            (ProportionType.Auto, top),
            (ProportionType.Fill, _map),
            (ProportionType.Auto, News()),
            (ProportionType.Auto, _layout.Even(0, [.. _tabs.Select(t => t.Button)])),
            (ProportionType.Auto, page));
    }

    /// <summary>The map in the middle, with the choices on its left and the chronicle on its right.</summary>
    private Grid BuildWide()
    {
        Grid left = _layout.Rows(8,
            (ProportionType.Auto, StatusRow()),
            (ProportionType.Auto, _layout.Even(8, _bars)),
            (ProportionType.Auto, _layout.Even(0, _tabs[(int)Page.Crossroads].Button, _tabs[(int)Page.Settings].Button)),
            (ProportionType.Fill, BuildPage())).AsPanel();
        left.Width = 400;
        Grid right = _layout.Rows(8, (ProportionType.Fill, _chronicle)).AsPanel();
        right.Width = 360;
        return _layout.Columns(0, true,
            (ProportionType.Auto, left),
            (ProportionType.Fill, _layout.Rows(0, (ProportionType.Fill, _map), (ProportionType.Auto, News()))),
            (ProportionType.Auto, right));
    }

    private Grid StatusRow()
    {
        _pause.Width = 96;
        return _layout.Columns(8, false, (ProportionType.Fill, _status), (ProportionType.Auto, _pause));
    }

    private VerticalStackPanel News()
    {
        VerticalStackPanel box = _layout.Stack(0, _headline).AsPanel();
        box.Padding = new Thickness(10, 6);
        return box;
    }

    private Grid BuildPage()
    {
        Grid page = _page switch
        {
            Page.Chronicle => _layout.Rows(0, (ProportionType.Fill, _chronicle)),
            Page.Settings => _layout.Rows(0, (ProportionType.Auto, _layout.Stack(8, _pace.Root, _language.Root, _layout.Even(8, _decide, _leave), _notSaved))),
            _ when _awayState == Away.Replay => _layout.Rows(0, (ProportionType.Auto, _quiet)),
            _ when _awayState == Away.Summary => _layout.Rows(8, (ProportionType.Fill, _away), (ProportionType.Auto, _goOn)),
            _ when Game.HasEnded => _layout.Rows(8, (ProportionType.Fill, _ending), (ProportionType.Auto, _leave)),
            _ when _choices.Count == 0 => _layout.Rows(0, (ProportionType.Auto, _quiet)),
            _ => _layout.Rows(6,
                [.. _cards.Take(_choices.Count).Select(c => (ProportionType.Auto, (Widget)c)), (ProportionType.Auto, _layout.Even(8, _letBe, _confirm))]),
        };
        page.AsPanel().Padding = _isUpright ? new Thickness(10, 8) : new Thickness(0);
        return page;
    }

    // What happens.

    /// <returns>How many months passed.</returns>
    private int PassTime()
    {
        long behind = _clock.MonthsBehind(Now);
        if (_awayState != Away.Replay && behind >= LeastMonthsAway && behind * _clock.TimePerMonth >= LeastTimeAway)
        {
            _awaySince = Game.Months;
            _monthsPerStep = (int)Math.Min(FateGame.LastYear * 12, (behind + MostSteps - 1) / MostSteps);
            ShowAway(Away.Replay);
        }
        if (_awayState != Away.Replay)
        {
            return _clock.CatchUp(Now);
        }
        if (Ticks < _nextStep)
        {
            return 0;
        }
        _nextStep = Ticks + StepTime;
        int months = _clock.CatchUp(Now, _monthsPerStep);
        if (_clock.MonthsBehind(Now) == 0)
        {
            EndReplay();
        }
        return months;
    }

    private void EndReplay()
    {
        _clock.CatchUp(Now);
        Refresh();
        ShowAway(Away.Summary);
        Save();
    }

    private void CloseSummary() => ShowAway(Away.No);

    private void ShowAway(Away state)
    {
        _awayState = state;
        _page = Page.Crossroads;
        Unpick();
        Arrange(_isUpright);
        WriteAll();
    }

    /// <summary>A world that ended moves from the save slot to the shelf. If that fails, it stays in its slot.</summary>
    private void Save()
    {
        if (_isFromShelf || _isOnShelf)
        {
            return;
        }
        FateSave save = FateSave.Of(Game, _clock, _isPaused, FateStory.Rules);
        _isOnShelf = Game.Ending is { } ending && FateShelf.Add(_game.Saves, new FinishedWorld(save, ending));
        _isSaved = _game.Saves.Write(FateStory.SaveName, _isOnShelf ? "" : save.ToText()) || _isOnShelf;
        _savedAt = Ticks;
    }

    /// <summary>The world came to a crossroads, left one, or ended.</summary>
    private void MeetCrossroads()
    {
        bool isFirst = _choices.Count == 0;
        Refresh(); // a card that is picked stays so, unless there are other cards now
        if ((isFirst && _choices.Count > 0) || (Game.HasEnded && !_hasShownEnding))
        {
            _hasShownEnding = Game.HasEnded;
            if (Game.HasEnded)
            {
                Save();
            }
            _page = Page.Crossroads;
        }
        Arrange(_isUpright);
    }

    /// <summary>Reads the world anew and shows it.</summary>
    private void Refresh()
    {
        News? before = _story.News.Count > 0 ? _story.News[0] : null;
        string? headline = before is { } old ? FateTexts.Tell(old, _book) : null;
        IReadOnlyList<Nudge> choices = Game.LetsWorldDecide ? [] : Game.Cards();
        bool isSame = choices.SequenceEqual(_choices);
        _choices = choices;
        _waiting = Game.Waiting;
        _story.Refresh();
        _book = OpenBook();
        _isStale = false;
        _refreshedAt = Ticks;
        _yearShown = Game.Months / 12;
        _map.SetView(MapView.Realms);
        if (!isSame)
        {
            Unpick();
            Arrange(_isUpright);
        }
        WriteAll();
        if (_picked is null && _story.News.Count > 0 && FateTexts.Tell(_story.News[0], _book) != headline)
        {
            Highlight(_story.News[0].Event);
        }
    }

    private void Highlight(Fact e)
    {
        _map.Highlights = FateStory.PlaceOf(e) is { } place ? [place] : [];
        _highlightUntil = Ticks + HighlightTime;
    }

    /// <param name="card">Null for "let it be".</param>
    private void Pick(int? card)
    {
        _picked = card;
        _isLetBePicked = card is null;
        _map.Highlights = card is { } index ? FateStory.PlacesOf(_choices[index]) : [];
        WriteCards();
    }

    private void Unpick()
    {
        _picked = null;
        _isLetBePicked = false;
        _map.Highlights = [];
    }

    private void Confirm()
    {
        if (_picked is { } card)
        {
            // The world went on while the cards lay there. If one makes no sense any more, there are new ones to look at first.
            if (!Game.Cards().SequenceEqual(_choices))
            {
                Refresh();
                return;
            }
            Game.Choose(card);
        }
        else if (_isLetBePicked)
        {
            Game.LetItBe();
        }
        else
        {
            return;
        }
        Unpick();
        MeetCrossroads();
        Save();
    }

    /// <summary>While the years away are shown, the same button skips to their end.</summary>
    private void TogglePause()
    {
        if (_awayState == Away.Replay)
        {
            EndReplay();
            return;
        }
        _isPaused = !_isPaused;
        PickPace();
        WriteStatus();
    }

    private void PickPace()
    {
        _clock = NewClock(Now);
        Save();
    }

    private WorldClock NewClock(long playedUntil) => new(Game, playedUntil, Paces[_pace.Index].TimePerMonth);

    private void ToggleDecide()
    {
        Game.LetsWorldDecide = !Game.LetsWorldDecide;
        Unpick();
        Refresh();
        Save();
    }

    private void Leave()
    {
        Save();
        _game.Show(_isFromShelf ? new FateShelfScreen(_game) : new FateStartScreen(_game));
    }

    private void Open(Page page)
    {
        _page = page;
        Arrange(_isUpright);
        WriteAll();
    }

    // The texts.

    private LegendBook OpenBook() => new(_story.Facts, _story.History, _game.Phrases);

    private string NameOfSite(int site) => _book.NameOf(_story.Facts.Get("site", site).Text("name_slots"));

    private void WriteAll()
    {
        WriteStatus();
        WriteTabs();
        WriteCards();
        WriteSettings();
        _headline.Write(_story.News.Count > 0
            ? new TextPart(FateTexts.Tell(_story.News[0], _book), 15, _story.News[0].IsByPlayer ? Theme.Accent : Theme.Text)
            : new TextPart(_game.Phrases["fate.no_news"], 15, Theme.Faded));
        if (!_isUpright || _page == Page.Chronicle)
        {
            _chronicle.Show(FateTexts.Chronicle(_story, _book), keepsPlace: true);
        }
        if (Game.HasEnded)
        {
            _ending.Show(FateTexts.EndingOf(_story, _book));
        }
        if (_awayState == Away.Summary)
        {
            _away.Show(FateTexts.Away(_story, _book, _awaySince));
        }
    }

    private void WriteStatus()
    {
        Phrasebook phrases = _game.Phrases;
        (string year, string state) = FateTexts.Status(Game, _isPaused, phrases);
        _status.Write(
            new TextPart(year, 18, Theme.Accent),
            new TextPart(state, 14, Game.IsHeld || _isPaused ? Theme.Accent : Theme.Text));
        bool isReplay = _awayState == Away.Replay;
        _pauseText.Write(phrases[isReplay ? "fate.skip" : _isPaused ? "fate.resume" : "fate.pause"]);
        _pause.Enabled = !Game.HasEnded;
        var notSaved = new TextPart(_isSaved ? "" : phrases["fate.not_saved"], 14, Theme.Accent);
        _notSaved.Write(notSaved);
        _quiet.Write(new TextPart(isReplay ? phrases["fate.away_replay"] : FateTexts.Quiet(Game, phrases), 16, Theme.Text), notSaved);
    }

    private void WriteTabs()
    {
        Phrasebook phrases = _game.Phrases;
        string[] names =
        [
            _awayState != Away.No ? phrases["fate.away"]
                : Game.HasEnded ? phrases["fate.ending"]
                : _choices.Count > 0 ? phrases.Fill("fate.crossroads_waiting", ("count", Game.Waiting))
                : phrases["fate.crossroads"],
            phrases["fate.chronicle"],
            phrases["fate.settings"],
        ];
        for (int i = 0; i < _tabs.Length; i++)
        {
            _tabs[i].Text.Write(names[i]);
            Theme.MarkTab(_tabs[i].Button, _tabs[i].Text, (int)_page == i);
        }
    }

    private void WriteCards()
    {
        Phrasebook phrases = _game.Phrases;
        for (int i = 0; i < _choices.Count; i++)
        {
            Nudge push = _choices[i];
            bool isPicked = _picked == i;
            _cards[i].IsPicked = isPicked;
            TextPart[] parts =
            [
                new TextPart(FateTexts.TitleOf(push.Kind, phrases), 16, Theme.Accent, FateTexts.PushOf(push.Kind, phrases)),
                new TextPart(FateTexts.EffectOf(push, _book), 14, Theme.Text),
            ];
            _cards[i].Write(isPicked ? [.. parts, new TextPart(FateTexts.PriceOf(push.Kind, phrases), 14, Theme.Text)] : parts);
        }
        Theme.MarkPicked(_letBe, _letBeText, _isLetBePicked);
        _confirm.Enabled = _picked is not null || _isLetBePicked;
        Theme.MarkMain(_confirm, _confirmText);
        for (int i = 0; i < _bars.Length; i++)
        {
            _bars[i].Permille = Destinies.ProgressOf(Aims[i], Game.World);
            _bars[i].Push = _picked is { } card && card < _choices.Count
                ? Destinies.EffectOf(_choices[card].Kind, Aims[i])
                : 0;
        }
    }

    private void WriteSettings()
    {
        Phrasebook phrases = _game.Phrases;
        _decideText.Write(phrases[Game.LetsWorldDecide ? "fate.decide_on" : "fate.decide_off"]);
        _leaveText.Write(phrases[_isFromShelf ? "ui.back" : Game.HasEnded ? "fate.leave" : "fate.menu"]);
        _goOnText.Write(phrases["fate.resume"]);
    }
}
