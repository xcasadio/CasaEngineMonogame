using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Rendering.ScreenFeedback;

/// <summary>
/// GPU side of the screen feedback pass (ADR-0284): the history targets and the drawing of the game's effect.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="RenderPipeline"/> calls <see cref="Run"/> once the view is drawn into its scene target (or the retained
/// target of the frozen frame), before the copy to the back buffer. On a tour that applies a step, the effect draws
/// <c>SceneTexture</c> (the image of the view) and <c>HistoryTexture</c> (the previous output) into the other history
/// target, which becomes the output. On every tour with a decision, the output is copied back into the target the view
/// was drawn into, so what the rest of the pipeline copies to the back buffer, and what a frozen-frame capture keeps, is
/// the image shown.
/// </para>
/// <para>
/// The two history targets are <see cref="SurfaceFormat.Color"/>, at the size of the view, taken from the pool at the
/// first applied step and given back to it by <see cref="ReleaseTargets"/> (at <see cref="ScreenFeedbackService.Stop"/>,
/// or when the size of the view changes). The effect writes an opaque colour; the draw is opaque, with no depth and no
/// scissor, and the states it changes are put back.
/// </para>
/// </remarks>
internal sealed class ScreenFeedbackPass : IDisposable
{
    internal const string SceneTextureName = "SceneTexture";
    internal const string HistoryTextureName = "HistoryTexture";
    internal const string HistoryValidName = "HistoryValid";
    internal const string ViewSizeName = "ViewSize";
    internal const string TexelSizeName = "TexelSize";

    private RenderTarget2D _targetA;
    private RenderTarget2D _targetB;
    private RenderTarget2D _output;
    private RenderTargetPool _pool;
    private int _width;
    private int _height;

    // Parameters of the effect the pass bound last, looked up once per effect (a lookup by name per tour would do the same
    // work again for nothing); each is null when the effect does not declare it.
    private Effect _boundEffect;
    private EffectParameter _sceneTextureParameter;
    private EffectParameter _historyTextureParameter;
    private EffectParameter _historyValidParameter;
    private EffectParameter _viewSizeParameter;
    private EffectParameter _texelSizeParameter;

    internal ScreenFeedbackPass(ScreenFeedbackService service)
    {
        ArgumentNullException.ThrowIfNull(service);
        Service = service;
    }

    internal ScreenFeedbackService Service { get; }

    /// <summary>The view the pass targets (the active view), set by the host component.</summary>
    internal RenderView TargetView { get; set; }

    /// <summary>True while the history targets are held.</summary>
    internal bool HoldsTargets => _targetA != null;

    /// <summary>The target that holds the last output, or null when there is none.</summary>
    internal RenderTarget2D Output => _output;

    /// <summary>
    /// Runs the decision of one tour for a view already drawn into <paramref name="viewTarget"/> (the scene target, or the
    /// retained target): applies the effect when asked, then copies the last output back into <paramref name="viewTarget"/>.
    /// </summary>
    internal void Run(
        GraphicsDevice graphicsDevice,
        SpriteBatch spriteBatch,
        RenderTargetPool pool,
        in ScreenFeedbackDecision decision,
        RenderTarget2D viewTarget,
        int width,
        int height)
    {
        if (decision.Action == ScreenFeedbackAction.None)
        {
            return;
        }

        var previousBlend = graphicsDevice.BlendState;
        var previousDepth = graphicsDevice.DepthStencilState;
        var previousRasterizer = graphicsDevice.RasterizerState;
        var previousSampler0 = graphicsDevice.SamplerStates[0];
        var previousSampler1 = graphicsDevice.SamplerStates[1];

        try
        {
            if (decision.Action == ScreenFeedbackAction.Apply)
            {
                ApplyEffect(graphicsDevice, spriteBatch, pool, decision.HistoryValid, viewTarget, width, height);
            }

            CopyOutputTo(graphicsDevice, spriteBatch, viewTarget, width, height);
        }
        finally
        {
            graphicsDevice.BlendState = previousBlend;
            graphicsDevice.DepthStencilState = previousDepth;
            graphicsDevice.RasterizerState = previousRasterizer;
            graphicsDevice.SamplerStates[0] = previousSampler0;
            graphicsDevice.SamplerStates[1] = previousSampler1;
        }
    }

    /// <summary>
    /// Gives the history targets back when the view is no longer of their size: the last output is gone with them.
    /// </summary>
    internal void ReleaseTargetsIfResized(int width, int height)
    {
        if (_targetA != null && (_width != width || _height != height))
        {
            ReleaseTargets();
        }
    }

    /// <summary>Gives the history targets back to the pool they came from; the last output is gone with them.</summary>
    internal void ReleaseTargets()
    {
        if (_targetA != null)
        {
            _pool.Release(_targetA);
            _pool.Release(_targetB);
        }

        _targetA = null;
        _targetB = null;
        _output = null;
        _pool = null;
        _width = 0;
        _height = 0;
    }

    public void Dispose() => ReleaseTargets();

    private void ApplyEffect(
        GraphicsDevice graphicsDevice,
        SpriteBatch spriteBatch,
        RenderTargetPool pool,
        bool historyValid,
        RenderTarget2D viewTarget,
        int width,
        int height)
    {
        var effect = Service.Effect;
        if (effect == null)
        {
            return;
        }

        EnsureTargets(pool, width, height);

        // The history is the last output; before the first step, and after a size change, the effect starts from the image
        // of the view, so that an effect that ignores HistoryValid still reads a sensible image.
        Texture2D history = historyValid && _output != null ? _output : viewTarget;
        var next = ReferenceEquals(_output, _targetA) ? _targetB : _targetA;

        BindInputs(effect, viewTarget, history, historyValid, width, height);

        graphicsDevice.SetRenderTarget(next);
        graphicsDevice.Viewport = new Viewport(0, 0, width, height);
        spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.Opaque,
            SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone, effect);
        spriteBatch.Draw(viewTarget, new Rectangle(0, 0, width, height), Color.White);
        spriteBatch.End();

        _output = next;
    }

    private void CopyOutputTo(GraphicsDevice graphicsDevice, SpriteBatch spriteBatch, RenderTarget2D viewTarget, int width, int height)
    {
        if (_output == null)
        {
            return;
        }

        graphicsDevice.SetRenderTarget(viewTarget);
        graphicsDevice.Viewport = new Viewport(0, 0, width, height);
        spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.Opaque,
            SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone);
        spriteBatch.Draw(_output, new Rectangle(0, 0, width, height), Color.White);
        spriteBatch.End();
    }

    private void EnsureTargets(RenderTargetPool pool, int width, int height)
    {
        if (_targetA != null && (_width != width || _height != height))
        {
            ReleaseTargets();
        }

        if (_targetA == null)
        {
            _pool = pool;
            _targetA = pool.Acquire(width, height, SurfaceFormat.Color, DepthFormat.None);
            _targetB = pool.Acquire(width, height, SurfaceFormat.Color, DepthFormat.None);
            _width = width;
            _height = height;
            _output = null;
        }
    }

    /// <summary>
    /// Sets the standard inputs on the effect, each only when the effect declares it:
    /// <c>SceneTexture</c>, <c>HistoryTexture</c>, <c>HistoryValid</c> (a bool, an int or a float), <c>ViewSize</c> and
    /// <c>TexelSize</c> (a float2 each).
    /// </summary>
    internal void BindInputs(Effect effect, Texture2D scene, Texture2D history, bool historyValid, int width, int height)
    {
        if (!ReferenceEquals(effect, _boundEffect))
        {
            var parameters = effect.Parameters;
            _sceneTextureParameter = parameters[SceneTextureName];
            _historyTextureParameter = parameters[HistoryTextureName];
            _historyValidParameter = parameters[HistoryValidName];
            _viewSizeParameter = parameters[ViewSizeName];
            _texelSizeParameter = parameters[TexelSizeName];
            _boundEffect = effect;
        }

        _sceneTextureParameter?.SetValue(scene);
        _historyTextureParameter?.SetValue(history);
        _viewSizeParameter?.SetValue(new Vector2(width, height));
        _texelSizeParameter?.SetValue(new Vector2(1.0f / width, 1.0f / height));

        if (_historyValidParameter != null)
        {
            switch (_historyValidParameter.ParameterType)
            {
                case EffectParameterType.Bool:
                    _historyValidParameter.SetValue(historyValid);
                    break;
                case EffectParameterType.Int32:
                    _historyValidParameter.SetValue(historyValid ? 1 : 0);
                    break;
                default:
                    _historyValidParameter.SetValue(historyValid ? 1.0f : 0.0f);
                    break;
            }
        }
    }
}
