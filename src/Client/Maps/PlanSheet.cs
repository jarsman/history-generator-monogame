using HistoryGen.Core.Cities;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Client.Maps;

/// <summary>The drawing of the plan of a city, with the same shapes and colours as <see cref="CityDrawing"/>.</summary>
public sealed class PlanSheet : IDisposable
{
    /// <summary>How large the badge of a number is, in pixels of the camera.</summary>
    public const float BadgeSize = 10f;

    /// <summary>Tenths of a metre for each cell of the camera.</summary>
    private const float Unit = 100f;

    private static readonly Color Ground = new(0xd3, 0xdc, 0xb4);
    private static readonly Color Street = new(0xf6, 0xef, 0xdc);
    private static readonly Color Water = MapPainter.Shallows;
    private static readonly Color Bank = new(0x4d, 0x7d, 0x92);
    private static readonly Color Accent = new(0x1f, 0x4e, 0x79);

    private readonly CityPlan _plan;
    private readonly Canvas _canvas;
    private readonly VertexBuffer? _shapes;
    private readonly MapPen _pen = new();
    private (Vector2 Center, float Zoom, Point Size)? _drawn;

    public PlanSheet(GraphicsDevice device, CityPlan plan)
    {
        _plan = plan;
        _canvas = new Canvas(device);
        Draw(plan, _pen);
        _shapes = _canvas.Store(_pen);
        _pen.Clear();
    }

    /// <summary>What the camera sees. Null as long as nothing was drawn.</summary>
    public Texture2D? Picture => _canvas.Picture;

    /// <summary>Where a spot of a plan is for a camera that shows as many cells as <see cref="SizeOf"/> says.</summary>
    public static Vector2 PlaceOf(CityPlan plan, Spot at) => new((at.X + plan.Half) / Unit, (at.Y + plan.Half) / Unit);

    public static int SizeOf(CityPlan plan) => (int)MathF.Ceiling(plan.Half * 2 / Unit);

    /// <summary>Draws the picture anew if the camera moved.</summary>
    /// <param name="size">The size of the picture in pixels of the screen.</param>
    /// <param name="scale">Pixels of the screen for each one of the camera.</param>
    /// <param name="badges">Where numbers will be written.</param>
    public void Draw(MapCamera camera, Point size, float scale, IReadOnlyList<Spot> badges)
    {
        if (_drawn == (camera.Center, camera.Zoom, size))
        {
            return;
        }
        _drawn = (camera.Center, camera.Zoom, size);
        _canvas.Begin(size, new Color(18, 15, 24));
        _canvas.Place(camera.ToView(Vector2.Zero) * scale, camera.Zoom * scale);
        _canvas.Draw(_shapes, 0, _shapes?.VertexCount ?? 0);
        _pen.Clear();
        foreach (Spot badge in badges)
        {
            Vector2 at = camera.ToView(PlaceOf(_plan, badge));
            _pen.Disc(at, BadgeSize, Accent, 24);
            _pen.Disc(at, BadgeSize - 1.5f, MapLook.Now.Paper, 24);
        }
        _canvas.Place(Vector2.Zero, scale);
        _canvas.Draw(_pen);
        _canvas.End();
    }

    public void Dispose()
    {
        _shapes?.Dispose();
        _canvas.Dispose();
    }

    /// <summary>All shapes of a plan, in cells of the camera.</summary>
    public static void Draw(CityPlan plan, MapPen pen)
    {
        Vector2 At(Spot spot) => PlaceOf(plan, spot);
        float size = plan.Half * 2 / Unit;

        void Shape(Spot[] shape, Color fill, float line = 0f, Color edge = default)
        {
            Vector2[] corners = [.. shape.Select(At)];
            if (fill.A > 0)
            {
                pen.Area(corners, fill);
            }
            if (line > 0f)
            {
                pen.Lines([.. corners, corners[0]], line / Unit, edge);
            }
        }
        void Sides(IEnumerable<(Spot From, Spot To)> sides, float width, Color color)
        {
            foreach ((Spot from, Spot to) in sides)
            {
                pen.Line(At(from), At(to), width / Unit, color);
                pen.Disc(At(from), width / Unit / 2f, color, 8);
                pen.Disc(At(to), width / Unit / 2f, color, 8);
            }
        }
        void Marks(MarkKind kind, Color fill, float line, Color edge, int corners)
        {
            foreach (Mark mark in plan.Marks.Where(m => m.Kind == kind))
            {
                pen.Disc(At(mark.Place), (mark.Radius + line / 2f) / Unit, edge, corners);
                pen.Disc(At(mark.Place), (mark.Radius - line / 2f) / Unit, fill, corners);
            }
        }
        void River()
        {
            Sides(plan.River, plan.RiverWidth + 34, Bank);
            Sides(plan.River, plan.RiverWidth, Water);
        }

        (Color ground, Color[] crops, Color tree) = plan.BiomeKey switch
        {
            "biome.desert" or "biome.savanna" => (new Color(0xe6, 0xdc, 0xb8),
                new Color[] { new(0xd8, 0xcb, 0x93), new(0xdf, 0xd3, 0xa0), new(0xcf, 0xc4, 0x8c), new(0xd6, 0xc2, 0x84) }, new Color(0x94, 0x97, 0x5a)),
            "biome.tundra" or "biome.glacier" or "biome.mountain" => (new Color(0xdf, 0xe2, 0xda),
                [new(0xcf, 0xd5, 0xc4), new(0xd5, 0xd9, 0xc8), new(0xc7, 0xd0, 0xbd), new(0xd9, 0xd8, 0xc4)], new Color(0x7d, 0x91, 0x7c)),
            _ => (Ground, [new(0xc1, 0xcf, 0x97), new(0xdc, 0xd8, 0x9f), new(0xb5, 0xc7, 0x8e), new(0xcd, 0xd6, 0xa4)], new Color(0x79, 0x96, 0x5e)),
        };
        ground = plan.Style == PlanStyle.Grove ? new Color(0xb9, 0xcb, 0x94) : ground;
        pen.Box(0f, 0f, size, size, plan.Style == PlanStyle.Hall ? new Color(0x6d, 0x67, 0x63) : ground);
        foreach (Spot[] open in plan.Open)
        {
            Shape(open, Color.Transparent, 70, new Color(0x4a, 0x45, 0x42));
        }
        foreach (Spot[] open in plan.Open)
        {
            Shape(open, ground, 6, ground);
        }
        foreach (Field field in plan.Fields)
        {
            Shape(field.Shape, crops[field.Tint], plan.Style == PlanStyle.Camp ? 16 : 0, new Color(0x6b, 0x4b, 0x32));
        }
        foreach (Spot at in plan.Trees)
        {
            float radius = (34 + (at.X & 15)) / Unit;
            pen.Disc(At(at), radius + 0.03f, new Color(0x57, 0x71, 0x4a), 9);
            pen.Disc(At(at), radius - 0.02f, tree, 9);
        }
        // Water covers half of each line along the shore, which leaves a dark edge on the land.
        Sides(plan.Shore, 60, Bank);
        foreach (Spot[] water in plan.Water)
        {
            Shape(water, Water, 6, Water);
        }
        River();
        foreach ((float width, Color color) in (ReadOnlySpan<(float, Color)>)[(112, new Color(0xa3, 0x9a, 0x80)), (84, Street)])
        {
            foreach (Road road in plan.Roads)
            {
                pen.Lines([.. road.Line.Select(At)], width / Unit, color);
            }
        }
        if (plan.Style == PlanStyle.Hall)
        {
            var rock = new Color(0x35, 0x30, 0x2e);
            Sides(plan.Paths, 62, rock);
            Sides(plan.Paths, 42, new Color(0xa9, 0x9d, 0x8b));
            foreach (Spot[] shape in plan.Wards)
            {
                Shape(shape, Color.Transparent, 30, rock);
            }
        }
        Marks(MarkKind.Ore, new Color(0xe2, 0xb8, 0x3c), 5, new Color(0x6e, 0x5b, 0x3a), 8);
        Color ward = plan.Style switch
        {
            PlanStyle.Hall => new Color(0xe4, 0xda, 0xc6),
            PlanStyle.Grove => new Color(0xdb, 0xe3, 0xb8),
            _ => new Color(0xf1, 0xe9, 0xd6),
        };
        foreach (Spot[] shape in plan.Wards)
        {
            Shape(shape, ward, plan.Style == PlanStyle.Hall ? 0 : 24, ward);
        }
        Marks(MarkKind.Canopy, new Color(0x6f, 0x9a, 0x5c), 10, new Color(0x45, 0x66, 0x40), 24);
        if (plan.Style == PlanStyle.Grove)
        {
            Sides(plan.Paths, 30, new Color(0x4a, 0x3a, 0x2b));
            Sides(plan.Paths, 18, new Color(0xd9, 0xb9, 0x8a));
        }
        Marks(MarkKind.Trunk, new Color(0x6b, 0x4b, 0x32), 8, new Color(0x3f, 0x2c, 0x1e), 10);
        River();
        foreach (Spot[] pier in plan.Piers)
        {
            Shape(pier, new Color(0x8a, 0x6b, 0x4a), 7, new Color(0x4a, 0x3a, 0x2b));
        }
        Color[] eras = [.. Enumerable.Range(0, plan.Eras.Count).Select(e => MapPainter.FromHex(plan.ColorOf(e)))];
        foreach (House house in plan.Houses.OrderBy(h => h.IsEmpty))
        {
            if (house.IsEmpty)
            {
                Shape(house.Shape, Color.Transparent, 7, new Color(0xa0, 0x8f, 0x7c));
            }
            else
            {
                Shape(house.Shape, eras[house.Era], 7, new Color(0x4a, 0x2f, 0x28));
            }
        }
        foreach ((Spot place, Spot way) in plan.Roads.SelectMany(r => r.Bridges).Distinct())
        {
            Shape(RectangleOf(place, way, plan.RiverWidth + 150, 120), Street, 14, MapSigns.Ink);
        }
        foreach (Wall wall in plan.Walls)
        {
            (int width, int tower) = wall.IsOutgrown ? (30, 54) : (52, 96);
            Color color = MapPainter.FromHex(plan.ColorOf(wall));
            Sides(wall.Sides, width, color);
            foreach (Spot at in wall.Towers)
            {
                pen.Disc(At(at), tower / 2f / Unit, color, 12);
            }
            foreach ((Spot place, Spot way) in wall.Gates)
            {
                pen.Disc(At(place), 62f / Unit, Street, 12);
                Spot aside = way.Turn().WithLength(95);
                Shape(RectangleOf(place + aside, way, tower + 24, tower), color);
                Shape(RectangleOf(place - aside, way, tower + 24, tower), color);
            }
        }
        foreach (Landmark landmark in plan.Landmarks)
        {
            (Color fill, Color line) = landmark.Kind switch
            {
                LandmarkKind.Market => (new Color(0xc9, 0xb4, 0x8a), new Color(0x6e, 0x5b, 0x3a)),
                LandmarkKind.PlagueField or LandmarkKind.Battlefield => (new Color(0xa9, 0xa5, 0x8a), new Color(0x6f, 0x6b, 0x55)),
                _ => (Accent, new Color(0x0f, 0x2c, 0x47)),
            };
            // First all edges and then all insides, so that shapes that touch are one building.
            foreach (Spot[] shape in landmark.Shapes)
            {
                Shape(shape, Color.Transparent, 14, line);
            }
            foreach (Spot[] shape in landmark.Shapes)
            {
                Shape(shape, fill);
            }
        }
        Marks(MarkKind.Fire, new Color(0xe8, 0x86, 0x3a), 9, new Color(0x8c, 0x3a, 0x1c), 12);
    }

    private static Spot[] RectangleOf(Spot middle, Spot way, int length, int width)
    {
        Spot along = way.WithLength(length / 2);
        Spot aside = way.Turn().WithLength(width / 2);
        return [middle - along - aside, middle + along - aside, middle + along + aside, middle - along + aside];
    }
}
