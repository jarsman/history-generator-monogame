using System.Globalization;
using Client.Maps;
using FontStashSharp;
using HistoryGen.Core.Cities;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Myra.Graphics2D;

namespace Client.Ui;

/// <summary>The plan of a city, with numbers on what history left there.</summary>
public sealed class PlanPane(GraphicsDevice device) : CameraPane
{
    /// <summary>How near to a number a finger must come.</summary>
    private const float Reach = 24f;

    private readonly SpriteFontBase _digits = Theme.Font(13);
    private readonly SpriteFontBase _names = Theme.Font(14);
    private CityPlan? _plan;
    private CityLegend? _legend;
    private Spot[] _badges = [];
    private PlanSheet? _sheet;

    /// <summary>A number was picked. It counts from 0 here.</summary>
    public event Action<int>? NumberPicked;

    protected override Texture2D? Picture => _sheet?.Picture;

    /// <summary>Shows a plan as a whole, or the one it shows already with other words.</summary>
    public void Show(CityPlan plan, CityLegend legend)
    {
        _legend = legend;
        _badges = [.. legend.Entries.Select(e => e.Place)];
        if (plan == _plan)
        {
            return;
        }
        _plan = plan;
        _sheet?.Dispose();
        _sheet = new PlanSheet(device, plan);
        Camera.Resize(ActualBounds.Size);
        Camera.Show(PlanSheet.SizeOf(plan));
    }

    public override void Dispose()
    {
        _sheet?.Dispose();
        _sheet = null;
    }

    protected override void DrawAside(MapCamera camera, Point size, float scale) => _sheet?.Draw(camera, size, scale, _badges);

    protected override void DrawOver(RenderContext context, Rectangle area)
    {
        Vector2 origin = area.Location.ToVector2();
        var taken = new List<Rectangle>();
        for (int i = 0; i < _badges.Length; i++)
        {
            Vector2 at = PlaceOf(_badges[i], Shown) + origin;
            string number = (i + 1).ToString(CultureInfo.InvariantCulture);
            context.DrawString(_digits, number, at - _digits.MeasureString(number) / 2f - new Vector2(0f, 1f), MapSigns.Ink, 0f);
            const int Half = (int)PlanSheet.BadgeSize + 1;
            taken.Add(new Rectangle((int)at.X - Half, (int)at.Y - Half, Half * 2, Half * 2));
        }
        foreach (CityLabel label in _legend!.Labels)
        {
            Write(context, _names, label.Text, PlaceOf(label.Place, Shown) + origin - new Vector2(0f, 9f), area, taken);
        }
    }

    protected override void PickedAt(Vector2 place)
    {
        float DistanceTo(int badge) => Vector2.Distance(PlaceOf(_badges[badge], Camera), place);
        int nearest = Enumerable.Range(0, _badges.Length).DefaultIfEmpty(-1).MinBy(i => i < 0 ? 0f : DistanceTo(i));
        if (nearest >= 0 && DistanceTo(nearest) <= Reach)
        {
            NumberPicked?.Invoke(nearest);
        }
    }

    private Vector2 PlaceOf(Spot at, MapCamera camera) => camera.ToView(PlanSheet.PlaceOf(_plan!, at));
}
