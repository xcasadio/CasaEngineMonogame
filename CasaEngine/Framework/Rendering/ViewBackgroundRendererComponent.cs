using CasaEngine.Framework.Rendering.Shaders;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Rendering;

/// <summary>
/// Draws one picture (a world video, <c>placement</c> <c>view_background</c>) behind everything else of a view: it is the first
/// renderer flushed (<c>CasaEngineGame</c>), so the meshes, the sprites and the rest are drawn over it.
/// <para/>
/// <c>World.Draw</c> submits the picture once per view (<see cref="Submit"/>) and this renderer draws and forgets it at its
/// <see cref="Flush"/> of that view. A view of a world that submitted nothing therefore shows no background, and two views of a
/// same world show it both. One picture per view: a second submission replaces the first.
/// <para/>
/// The picture is fitted, without distortion, to the viewport of the device; the bars left by a different aspect ratio are black.
/// It is drawn without testing nor writing the depth, with an opaque blend. In the linear colour pipeline (ADR-0106) the sprite
/// shader decodes the display colours of the picture itself, as it does for a video drawn as a sprite.
/// </summary>
public sealed class ViewBackgroundRendererComponent : DrawableGameComponent, IViewFlushableRenderer
{
    private static readonly short[] Indices = { 0, 1, 2, 0, 2, 3, 4, 5, 6, 4, 6, 7 };

    // Two quads: the whole viewport (the bars), then the picture fitted in it.
    private readonly VertexPositionTexture[] _vertices = new VertexPositionTexture[8];

    private Effect _effect;
    private EffectParameter _viewProjectionParameter;
    private EffectParameter _worldParameter;
    private EffectParameter _textureParameter;
    private EffectParameter _colorParameter;
    private EffectParameter _linearParameter;
    private Texture2D _texture;
    private Color _color;

    public ViewBackgroundRendererComponent(Game game) : base(game)
    {
        ArgumentNullException.ThrowIfNull(game);
        game.Components.Add(this);
    }

    /// <summary>
    /// True when the last <see cref="Flush"/> drew a picture. The mesh renderer, flushed right after this one in the same view,
    /// reads it to leave the sky of the environment out: the sky would cover the picture.
    /// </summary>
    public bool DrewBackground { get; private set; }

    protected override void LoadContent()
    {
        UseEffect(Game.Content.Load<Effect>(BuiltInShaderCatalog.SpriteBatchContentName).Clone());
        base.LoadContent();
    }

    /// <summary>Takes the ownership of the effect that draws the picture (a copy of the sprite effect), and releases the previous one.</summary>
    internal void UseEffect(Effect effect)
    {
        ArgumentNullException.ThrowIfNull(effect);

        _effect?.Dispose();
        _effect = effect;
        _viewProjectionParameter = effect.Parameters["ViewProj"];
        _worldParameter = effect.Parameters["World"];
        _textureParameter = effect.Parameters["Texture"];
        _colorParameter = effect.Parameters["Color"];
        _linearParameter = effect.Parameters[ShaderParameterNames.ColorPipelineIsLinear];
        effect.Parameters["AlphaWindow"]?.SetValue(new Vector2(-1f, 2f));
        _worldParameter?.SetValue(Matrix.Identity);
        _viewProjectionParameter?.SetValue(Matrix.Identity);
    }

    /// <summary>Queues the picture to draw behind the view being drawn. <paramref name="color"/> tints it, white leaves it as it is.</summary>
    internal void Submit(Texture2D texture, Color color)
    {
        _texture = texture;
        _color = color;
    }

    internal void ClearSubmission()
    {
        _texture = null;
        DrewBackground = false;
    }

    /// <inheritdoc/>
    public void Flush(in RenderFrame frame, RenderStats stats = null)
    {
        var texture = _texture;
        var color = _color;
        _texture = null;
        DrewBackground = false;

        if (texture == null || texture.IsDisposed || _effect == null || frame.DebugState is { HideSky: true })
        {
            return;
        }

        var device = _effect.GraphicsDevice;
        var viewport = device.Viewport;
        if (viewport.Width <= 0 || viewport.Height <= 0 || texture.Width <= 0 || texture.Height <= 0)
        {
            return;
        }

        var viewportAspect = viewport.Width / (float)viewport.Height;
        var textureAspect = texture.Width / (float)texture.Height;
        var halfWidth = 1f;
        var halfHeight = 1f;
        if (viewportAspect > textureAspect)
        {
            halfWidth = textureAspect / viewportAspect;
        }
        else if (viewportAspect < textureAspect)
        {
            halfHeight = viewportAspect / textureAspect;
        }

        SetQuad(0, 1f, 1f);
        SetQuad(4, halfWidth, halfHeight);

        var previousBlendState = device.BlendState;
        var previousDepthStencilState = device.DepthStencilState;
        var previousRasterizerState = device.RasterizerState;
        var previousSamplerState = device.SamplerStates[0];

        try
        {
            device.BlendState = BlendState.Opaque;
            device.DepthStencilState = DepthStencilState.None;
            device.RasterizerState = RasterizerState.CullNone;
            device.SamplerStates[0] = SamplerState.LinearClamp;

            _textureParameter?.SetValue(texture);
            _linearParameter?.SetValue(frame.Environment.LinearColorActive ? 1f : 0f);

            // The bars are the picture tinted black: the same texture and effect, so no other resource is needed.
            var drawsBars = halfWidth < 1f || halfHeight < 1f;
            if (drawsBars)
            {
                _colorParameter?.SetValue(new Vector4(0f, 0f, 0f, 1f));
                DrawQuad(device, 0);
            }

            _colorParameter?.SetValue(color.ToVector4());
            DrawQuad(device, 4);
        }
        finally
        {
            device.BlendState = previousBlendState;
            device.DepthStencilState = previousDepthStencilState;
            device.RasterizerState = previousRasterizerState;
            device.SamplerStates[0] = previousSamplerState;
        }

        DrewBackground = true;
    }

    private void SetQuad(int first, float halfWidth, float halfHeight)
    {
        _vertices[first] = new VertexPositionTexture(new Vector3(-halfWidth, halfHeight, 0f), new Vector2(0f, 0f));
        _vertices[first + 1] = new VertexPositionTexture(new Vector3(halfWidth, halfHeight, 0f), new Vector2(1f, 0f));
        _vertices[first + 2] = new VertexPositionTexture(new Vector3(halfWidth, -halfHeight, 0f), new Vector2(1f, 1f));
        _vertices[first + 3] = new VertexPositionTexture(new Vector3(-halfWidth, -halfHeight, 0f), new Vector2(0f, 1f));
    }

    private void DrawQuad(GraphicsDevice device, int firstVertex)
    {
        var passes = _effect.CurrentTechnique.Passes;
        for (var i = 0; i < passes.Count; i++)
        {
            passes[i].Apply();
            device.DrawUserIndexedPrimitives(PrimitiveType.TriangleList, _vertices, 0, 8, Indices, firstVertex == 0 ? 0 : 6, 2);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _effect?.Dispose();
            _effect = null;
            _texture = null;
        }

        base.Dispose(disposing);
    }
}
