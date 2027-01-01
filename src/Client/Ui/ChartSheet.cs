using Client.Maps;
using FontStashSharp;
using HistoryGen.Core.Legends;
using Microsoft.Xna.Framework;
using Myra.Graphics2D;

namespace Client.Ui;

/// <summary>Draws how realms grew and shrank. The colours are those of the map.</summary>
/// <param name="yearShown">The year of the map, to mark it. Null if there is none.</param>
public sealed class ChartSheet(LegendChart chart, Phrasebook phrases, Func<int?> yearShown)
{
    /// <summary>A year that was picked in a chart.</summary>
    public const string YearKind = "year";

    public const int Height = 190;

    /// <summary>Room above for the greatest number, and below for wars and years.</summary>
    private const int Above = 24;
    private const int Below = 34;
    private const int WarHeight = 5;

    /// <summary>Columns overlap by this, or a scaled window shows gaps between them.</summary>
    private const int Seam = 1;

    private static readonly Color Others = new(0x8a, 0x86, 0x80);

    private readonly int[] _totals = [.. Enumerable.Range(0, chart.LastYear + 1).Select(y => chart.Series.Sum(s => s.Values[y]))];

    /// <summary>The colour of the realm on the map, where an inked map has only a thin wash of it.</summary>
    public static Color ColorOf(int? realm) => realm is not { } number ? Others
        : MapLook.Now.IsInked ? Color.Lerp(MapPainter.RealmColor(number), new(0xa8, 0x8a, 0x58), 0.5f) : MapPainter.RealmColor(number);

    public int YearAt(float x, int width) => Math.Clamp((int)Math.Round(x / Math.Max(1, width) * chart.LastYear), 0, chart.LastYear);

    /// <param name="pointed">How far from the left the mouse is, if it is on the chart.</param>
    public void Draw(RenderContext context, Rectangle area, float? pointed)
    {
        SpriteFontBase font = Theme.Font(14);
        int bottom = area.Bottom - Below;
        int height = bottom - area.Y - Above;
        int most = Math.Max(1, _totals.Max());
        float PlaceOf(float year) => area.X + year / chart.LastYear * area.Width;

        // Neighbouring columns of the same height are drawn as one, so that a long history is no slower than a short one.
        for (int x = 0; x < area.Width;)
        {
            int year = YearAt(x + 0.5f, area.Width);
            int end = x + 1;
            while (end < area.Width && YearAt(end + 0.5f, area.Width) is var next && (next == year || chart.Series.All(s => s.Values[next] == s.Values[year])))
            {
                end++;
            }
            float y = bottom;
            foreach (LegendSeries series in chart.Series.Where(s => s.Values[year] > 0))
            {
                float size = series.Values[year] * (float)height / most;
                context.FillRectangle(area.X + x, y - size, end - x + Seam, size, ColorOf(series.Realm));
                if (y < bottom && size > 3f)
                {
                    context.FillRectangle(area.X + x, y - 1, end - x + Seam, 1, Theme.Panel); // keeps two realms of like colours apart
                }
                y -= size;
            }
            x = end;
        }
        context.FillRectangle(area.X, bottom, area.Width, 1, Theme.Line);
        foreach ((int from, int to, _) in chart.Wars)
        {
            context.FillRectangle(PlaceOf(from), bottom + 4, Math.Max(2f, PlaceOf(to) - PlaceOf(from)), WarHeight, Theme.Accent);
        }

        if (yearShown() is { } shown)
        {
            context.FillRectangle(PlaceOf(Math.Clamp(shown, 0, chart.LastYear)) - 1, area.Y + Above, 2, height, Theme.Accent);
        }

        string first = phrases["viewer.year_zero"];
        string last = phrases.Fill("viewer.year", ("year", chart.LastYear));
        float textTop = area.Bottom - font.LineHeight - 2;
        context.DrawString(font, first, new Vector2(area.X, textTop), Theme.Faded, 0f);
        context.DrawString(font, last, new Vector2(area.Right - font.MeasureString(last).X, textTop), Theme.Faded, 0f);
        if (pointed is not { } mouse)
        {
            context.DrawString(font, chart.Top, new Vector2(area.X, area.Y), Theme.Faded, 0f);
            return;
        }
        int at = YearAt(mouse, area.Width);
        context.FillRectangle(PlaceOf(at), area.Y + Above, 1, height, Theme.Text);
        string told = phrases.Fill("viewer.year", ("year", at)) + ": " + phrases.Join(chart.Series.Where(s => s.Values[at] > 0 || chart.Series.Count == 1).OrderByDescending(s => s.Values[at]).Take(3)
            .Select(s => chart.Series.Count == 1 ? phrases.Number(s.Values[at]) : $"{s.Name} {phrases.Number(s.Values[at])}")
            .Concat(chart.Wars.Where(w => at >= w.From && at <= w.To).Select(w => w.Name)));
        context.DrawString(font, told, new Vector2(area.X, area.Y), Theme.Text, 0f);
    }
}
