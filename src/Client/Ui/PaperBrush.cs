using HistoryGen.Core.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Myra.Graphics2D;

namespace Client.Ui;

/// <summary>Old paper with stains, which goes on without an edge in every direction.</summary>
public sealed class PaperBrush : IBrush
{
    private const int Size = 128;

    /// <summary>How large a pixel of the picture is. The stains are soft, so a small picture is enough.</summary>
    private const int Scale = 3;

    private static readonly Color Stain = new(0x6b, 0x42, 0x17);

    private readonly Texture2D _paper;

    public PaperBrush(GraphicsDevice device, Color color)
    {
        _paper = new Texture2D(device, Size, Size);
        var pixels = new Color[Size * Size];
        for (int i = 0; i < pixels.Length; i++)
        {
            float cloud = 0f;
            float part = 0.5f;
            for (int waves = 8; waves <= 64; waves *= 2, part /= 2f)
            {
                cloud += part * Cloud(i % Size, i / Size, waves);
            }
            pixels[i] = Color.Lerp(color, Stain, Math.Clamp((cloud - 0.36f) * 0.36f, 0f, 0.2f));
        }
        _paper.SetData(pixels);
    }

    public void Draw(RenderContext context, Rectangle dest, Color color)
    {
        const int Step = Size * Scale;
        for (int y = dest.Y; y < dest.Bottom; y += Step)
        {
            for (int x = dest.X; x < dest.Right; x += Step)
            {
                // Whole pixels of the picture, so that the last ones are not pressed together.
                int width = Math.Min(Size, (dest.Right - x + Scale - 1) / Scale), height = Math.Min(Size, (dest.Bottom - y + Scale - 1) / Scale);
                context.Draw(_paper, new Vector2(x, y), new Rectangle(0, 0, width, height), color, 0f, new Vector2(Scale), 0f, TextureFiltering.Linear);
            }
        }
    }

    /// <summary>From 0 to 1, with so many hills and valleys from one edge to the other.</summary>
    private static float Cloud(int x, int y, int waves)
    {
        float place = (float)waves / Size;
        (int left, int top) = ((int)(x * place), (int)(y * place));
        (float across, float down) = (Ease(x * place - left), Ease(y * place - top));
        float At(int column, int row) => (IntNoise.Hash2(column % waves, row % waves, waves) & 0xFF) / 255f;
        return MathHelper.Lerp(
            MathHelper.Lerp(At(left, top), At(left + 1, top), across),
            MathHelper.Lerp(At(left, top + 1), At(left + 1, top + 1), across), down);

        static float Ease(float t) => t * t * (3f - 2f * t);
    }
}
