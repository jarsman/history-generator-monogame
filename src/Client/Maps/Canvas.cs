using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Client.Maps;

/// <summary>A picture of triangles with smooth edges. It is drawn beside the screen, and shown there afterwards.</summary>
public sealed class Canvas(GraphicsDevice device) : IDisposable
{
    /// <summary>How often each pixel is looked at, for smooth edges. Fewer where the device cannot do as many.</summary>
    private const int Samples = 4;

    private readonly BasicEffect _effect = new(device) { VertexColorEnabled = true };
    private RenderTarget2D? _picture;

    /// <summary>Null as long as nothing was drawn.</summary>
    public Texture2D? Picture => _picture;

    /// <summary>Begins the picture anew. Do it before anything is on the screen, as some devices would lose that.</summary>
    /// <param name="size">In pixels of the screen.</param>
    public void Begin(Point size, Color ground)
    {
        if (_picture is null || _picture.Bounds.Size != size)
        {
            _picture?.Dispose();
            _picture = new RenderTarget2D(device, size.X, size.Y, false, SurfaceFormat.Color, DepthFormat.None, Samples, RenderTargetUsage.DiscardContents);
        }
        device.SetRenderTarget(_picture);
        device.Clear(ground);
        device.BlendState = BlendState.AlphaBlend;
        device.DepthStencilState = DepthStencilState.None;
        device.RasterizerState = RasterizerState.CullNone;
        _effect.Projection = Matrix.CreateOrthographicOffCenter(0f, size.X, size.Y, 0f, -1f, 1f);
        Place(Vector2.Zero, 1f);
    }

    /// <summary>Where the shapes drawn from now on have their origin, and how much larger they become.</summary>
    public void Place(Vector2 origin, float scale) =>
        _effect.World = Matrix.CreateScale(scale, scale, 1f) * Matrix.CreateTranslation(origin.X, origin.Y, 0f);

    public void Draw(VertexBuffer? shapes, int from, int count)
    {
        if (shapes is null || count < 3)
        {
            return;
        }
        device.SetVertexBuffer(shapes);
        foreach (EffectPass pass in _effect.CurrentTechnique.Passes)
        {
            pass.Apply();
            device.DrawPrimitives(PrimitiveType.TriangleList, from, count / 3);
        }
    }

    /// <summary>For shapes that are drawn only once.</summary>
    public void Draw(MapPen pen)
    {
        if (pen.Count == 0)
        {
            return;
        }
        foreach (EffectPass pass in _effect.CurrentTechnique.Passes)
        {
            pass.Apply();
            device.DrawUserPrimitives(PrimitiveType.TriangleList, pen.ToArray(), 0, pen.Count / 3);
        }
    }

    public void End() => device.SetRenderTarget(null);

    /// <summary>For shapes that are drawn often.</summary>
    public VertexBuffer? Store(MapPen pen)
    {
        if (pen.Count == 0)
        {
            return null;
        }
        var buffer = new VertexBuffer(device, VertexPositionColor.VertexDeclaration, pen.Count, BufferUsage.WriteOnly);
        buffer.SetData(pen.ToArray());
        return buffer;
    }

    public void Dispose()
    {
        _picture?.Dispose();
        _effect.Dispose();
    }
}
