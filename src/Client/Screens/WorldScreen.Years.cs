using Client.Maps;
using Client.Ui;
using HistoryGen.Core.Legends;
using Microsoft.Xna.Framework;
using Myra.Graphics2D;
using Myra.Graphics2D.UI;

namespace Client.Screens;

/// <summary>The years under the map: it can show any of them, or play them all.</summary>
public sealed partial class WorldScreen
{
    /// <summary>The longest step of the clock that counts. After a slow frame the years do not jump.</summary>
    private const float LongestStep = 0.25f;

    /// <summary>When the reader goes to a year, the greatest event of so many years up to it is told.</summary>
    private const int YearsToLookBack = 5;

    private const int NewsHeight = 66;
    private const int LowNewsHeight = 44;

    private readonly YearSlider _slider = new();
    private readonly PlaySign _playSign = new();
    private readonly Button _play;
    private readonly StepButton _yearBefore = new(-1);
    private readonly StepButton _yearAfter = new(1);
    private readonly Label _yearText = new() { Font = Theme.Font(17), TextColor = Theme.Accent, Width = 104, TextAlign = FontStashSharp.RichText.TextHorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextPane _news = new();

    /// <summary>The place under the mouse, where nothing else tells about it.</summary>
    private readonly Label _pointed = Theme.Caption();
    private int _year;
    private YearTour? _tour;
    private bool _keepsYear;
    private LegendRoute? _route;

    private bool IsPlaying => _playSign.IsPlaying;

    /// <summary>The map with the years below it.</summary>
    private Grid BuildMap()
    {
        _news.Height = _isLow ? LowNewsHeight : NewsHeight;
        Widget[] settings = _isPaged || HasSidebar ? [] : [_settings];
        Grid year = Columns([ProportionType.Auto, ProportionType.Auto, ProportionType.Auto], _yearBefore, _yearText, _yearAfter);
        year.ColumnSpacing = 0;
        // On an upright phone the line of years has the whole width, as a finger has to find one of a thousand.
        Widget[] controls = _isPaged && !_isLow
            ? [_slider, Columns([ProportionType.Auto, ProportionType.Fill, ProportionType.Auto], _play, new Panel(), year)]
            : [Columns([ProportionType.Auto, ProportionType.Fill, ProportionType.Auto, .. settings.Select(_ => ProportionType.Auto)], [_play, _slider, year, .. settings])];
        VerticalStackPanel strip = Stack(4, [.. HasSidebar || _isPaged ? (Widget[])[] : [_pointed], _news, .. controls]).AsPanel();
        strip.Padding = new Thickness(14, 8);
        return Rows([ProportionType.Fill, ProportionType.Auto], _map, strip);
    }

    private void BeginYears(WorldView world)
    {
        _slider.Last = world.Atlas!.EndYear;
        _slider.Wars = [.. world.Facts["event_collection"].Select(w => (w.Number("start_year"), w.NumberOrNull("end_year") ?? world.Atlas.EndYear)).Where(w => w.Item2 >= 0)];
        _year = -1;
        ShowYear(world.Atlas.EndYear);
    }

    /// <summary>Shows the map of a year.</summary>
    private void ShowYear(int year)
    {
        if (_world is not { Atlas: { } atlas } world || year == _year)
        {
            return;
        }
        _year = _slider.Year = year;
        IReadOnlyList<MapMarker> before = world.Map.Markers;
        bool hasNewBorders = world.Map.Show(atlas, world.Facts, year);
        if (hasNewBorders || world.Map.Markers != before)
        {
            _map.Follow(hasNewBorders); // most years look like the one before, and a phone need not draw them again
        }
        WriteYear();
        if (_map.PointedCell is not null)
        {
            ShowInfo();
        }
    }

    private void WriteYear() => _yearText.Write(_year == 0 ? _game.Phrases["viewer.year_zero"] : _game.Phrases.Fill("viewer.year", ("year", _year)));

    private void PickYear(int year)
    {
        Pause();
        ShowYear(year);
        TellNews(_legends.Pages?.GreatestEvent(year - YearsToLookBack, year));
    }

    private void StepYear(int step)
    {
        if (_world?.Atlas is { } atlas && !IsBusy)
        {
            PickYear(Math.Clamp(_year + step, 0, atlas.EndYear));
        }
    }

    /// <summary>Shows the map of a year that was picked on a page.</summary>
    private void OpenYear(int year)
    {
        PickYear(year);
        if (_isPaged)
        {
            Open(Tab.Map);
        }
    }

    /// <summary>Goes to the year of a page that is opened, if it has one.</summary>
    private void Follow(LegendPage page)
    {
        if (page.Year is { } year && _world?.Atlas is { } atlas && !_keepsYear)
        {
            Pause();
            ShowYear(Math.Clamp(year, 0, atlas.EndYear));
        }
        _route = page.Route;
        if (_route is not null)
        {
            Pause();
        }
        if (!IsPlaying)
        {
            TellNews(null);
        }
        _map.ShowRoute(_route is null ? [] : [.. _route.Stops.Select(s => new Point(s.X, s.Y))]);
        _map.PointOut(_route is null && page.Cell is var (x, y) ? new Point(x, y) : null);
    }

    private void PlayOrPause()
    {
        if (IsPlaying)
        {
            Pause();
        }
        else if (_world?.Atlas is { } atlas && !IsBusy)
        {
            Play(_year >= atlas.EndYear ? 0 : _year);
        }
    }

    private void Play(int from)
    {
        ShowYear(from);
        _tour = new YearTour(from, _slider.Last, (after, upTo) => _legends.Pages?.GreatestEvent(after, upTo));
        _news.Show([]);
        _map.ShowRoute([]);
        _route = null;
        _map.Highlights = [];
        _playSign.IsPlaying = true;
    }

    private void Pause() => _playSign.IsPlaying = false;

    private void PlayOn(float seconds)
    {
        if (!IsPlaying || _tour is not { } tour)
        {
            return;
        }
        if (IsBusy || (_isPaged && _tab != Tab.Map))
        {
            Pause(); // nobody sees the map
            return;
        }
        LegendNews? before = tour.News;
        tour.Advance(Math.Min(seconds, LongestStep));
        ShowYear(tour.Year);
        if (tour.News is null && before is not null)
        {
            _news.Show([]);
            _map.Highlights = [];
        }
        else if (tour.News != before)
        {
            TellNews(tour.News);
        }
        if (tour.IsOver)
        {
            Pause();
            if (_legends.Pages?.FindFirstStory() is { } next)
            {
                // Whoever watched to the end has met many names, and is shown one to begin with.
                _news.Show([new TextBlock(TextStyle.Row, _game.Phrases.Fill("viewer.watched", ("name", next.Name), ("story", next.Title))) { Target = next.Target }]);
                _map.Highlights = [];
            }
        }
    }

    /// <summary>Tells an event below the map and marks where it was. Without one, tells the route of the page that is open, or what the years are for.</summary>
    private void TellNews(LegendNews? news)
    {
        _news.Show([news is null && _route is { } route
            ? new TextBlock(TextStyle.Body, route.Text.Text) { Links = route.Text.Links }
            : news is null
            ? new TextBlock(TextStyle.Body, _game.Phrases.Fill("viewer.years_hint", ("years", _slider.Last)))
            : new TextBlock(TextStyle.Body, news.Line.Text.Text) { Links = news.Line.Text.Links, Target = news.Line.Target }]);
        _map.Highlights = news?.Cell is var (x, y) ? [new Point(x, y)] : [];
    }

    private void OpenNews(LegendRef target)
    {
        Pause();
        _legends.Open(target);
        if (_isPaged)
        {
            Open(Tab.Legends);
        }
    }

    /// <summary>The site of the year that is shown nearest to a cell, if there is one that near.</summary>
    private MapMarker? MarkerNear(Point cell, int reach) => _map.MarkersShown
        .Where(m => Math.Abs(m.X - cell.X) <= reach && Math.Abs(m.Y - cell.Y) <= reach)
        .MinBy(m => (m.X - cell.X) * (m.X - cell.X) + (m.Y - cell.Y) * (m.Y - cell.Y));
}
