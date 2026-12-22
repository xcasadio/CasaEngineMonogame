using System.Diagnostics;
using CasaEngine.Core.Logging;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Rendering.Environment;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Rendering;

/// <summary>
/// The view pipeline of <see cref="Configuration.Project.VirtualResolutionMode.LayeredIntegerFit"/> (ADR-0333): one view drawn in
/// two resolutions, with one <c>World.Draw</c>.
/// <list type="number">
///   <item>The 2D pass: the colour target of the virtual size of <see cref="VirtualResolutionPresenter.LayeredTargets"/> is bound
///   and cleared, the world is drawn with a frame on the virtual viewport (so the 2D sort keys and the direct draws of the world
///   are in virtual pixels, as in a target of the virtual size), then the 2D renderers are flushed with that frame:
///   <see cref="ViewBackgroundRendererComponent"/> and <see cref="SpriteRendererComponent"/> (D7).</item>
///   <item>The composition: the native target of the view is bound again and one quad over it copies the 2D colour, enlarged by
///   the whole factor with point sampling.</item>
///   <item>The 3D pass: every other renderer, in the order given, with the frame of the native viewport and the same projection
///   (a perspective projection depends only on the aspect ratio, which a whole factor keeps), through
///   <see cref="DefaultViewPipeline.FlushRenderers"/>, so the transparent queue of the meshes is unchanged.</item>
///   <item>The interface, composed in the native target as <see cref="DefaultViewPipeline"/> does.</item>
/// </list>
/// A view without layered targets (another presenter) is drawn by <see cref="DefaultViewPipeline"/>, reported once. One instance
/// per view; it holds no graphics resource of its own (the composition effect belongs to the content manager of the game).
/// </summary>
public sealed class LayeredViewPipeline : IViewRenderPipeline
{
    /// <summary>Content name of the effect that composes the 2D layers into the native target.</summary>
    internal const string CompositeContentName = "Shaders\\LayeredComposite";

    private const string ColourTechniqueName = "Colour";

    // The quad over the whole target, in clip space, texture coordinates (0, 0) at the top-left corner. Two triangles, no culling.
    private static readonly VertexPositionTexture[] FullTargetQuad =
    {
        new(new Vector3(-1f, 1f, 0f), new Vector2(0f, 0f)),
        new(new Vector3(1f, 1f, 0f), new Vector2(1f, 0f)),
        new(new Vector3(-1f, -1f, 0f), new Vector2(0f, 1f)),
        new(new Vector3(-1f, -1f, 0f), new Vector2(0f, 1f)),
        new(new Vector3(1f, 1f, 0f), new Vector2(1f, 0f)),
        new(new Vector3(1f, -1f, 0f), new Vector2(1f, 1f)),
    };

    // The renderers of the native pass, kept from one frame to the next: rebuilt only when the list of renderers changes.
    private readonly List<IViewFlushableRenderer> _nativeRenderers = new();
    private IReadOnlyList<IViewFlushableRenderer> _splitSource;
    private int _splitSourceCount = -1;
    private bool _missingTargetsReported;

    /// <summary>
    /// The composition effect. Loaded on the first frame from the content manager of the world's game when not set; the tests
    /// set it.
    /// </summary>
    internal Effect CompositeEffect { get; set; }

    /// <summary>True for the renderers drawn in the 2D pass, at the virtual size (ADR-0333 D7).</summary>
    internal static bool IsVirtualPassRenderer(IViewFlushableRenderer renderer)
        => renderer is ViewBackgroundRendererComponent or SpriteRendererComponent;

    /// <inheritdoc/>
    public void RenderView(
        GraphicsDevice                        graphicsDevice,
        RenderView                            view,
        in RenderFrame                        frame,
        IReadOnlyList<IViewFlushableRenderer> renderers)
    {
        var targets = (view.Presenter as VirtualResolutionPresenter)?.LayeredTargets;
        var effect = targets == null || targets.IsDisposed ? null : ResolveCompositeEffect(view);
        if (effect == null)
        {
            if (!_missingTargetsReported)
            {
                _missingTargetsReported = true;
                Logs.WriteWarning($"[LayeredResolution] View '{view.Name}' has no layered targets or no composition effect: it is drawn in one resolution.");
            }

            DefaultViewPipeline.Instance.RenderView(graphicsDevice, view, in frame, renderers);
            return;
        }

        SplitRenderers(renderers);

        var virtualFrame = frame with { ViewportRect = new Rectangle(0, 0, targets.Width, targets.Height) };

        // 1. The 2D pass, into the colour target of the virtual size.
        graphicsDevice.SetRenderTarget(targets.Color);
        graphicsDevice.Viewport = new Viewport(0, 0, targets.Width, targets.Height);
        var clearOptions = ClearOptions.DepthBuffer;
        if (view.ClearColorBuffer)
        {
            clearOptions |= ClearOptions.Target;
        }

        graphicsDevice.Clear(clearOptions, ResolveClearColor(view, in frame), 1.0f, 0);

        long worldDrawStartTimestamp = Stopwatch.GetTimestamp();
        view.World.Draw(in virtualFrame);
        view.RenderStats.WorldDrawCpuMilliseconds += GetElapsedMilliseconds(worldDrawStartTimestamp);

        long rendererFlushStartTimestamp = Stopwatch.GetTimestamp();
        for (int i = 0; i < renderers.Count; i++)
        {
            if (IsVirtualPassRenderer(renderers[i]))
            {
                renderers[i].Flush(in virtualFrame, view.RenderStats);
            }
        }

        // 2. The composition, into the native target of the view.
        view.Surface.Apply(graphicsDevice);
        Compose(graphicsDevice, effect, targets);

        // 3. The 3D pass, at the native size.
        DefaultViewPipeline.FlushRenderers(graphicsDevice, view, in frame, _nativeRenderers);
        view.RenderStats.RendererFlushCpuMilliseconds += GetElapsedMilliseconds(rendererFlushStartTimestamp);

        // 4. The interface, above the 3D.
        long uiComposeStartTimestamp = Stopwatch.GetTimestamp();
        (view.UICompositionService ?? DefaultUICompositionService.Instance).Compose(graphicsDevice, view, in frame);
        view.RenderStats.UiComposeCpuMilliseconds += GetElapsedMilliseconds(uiComposeStartTimestamp);
    }

    private Effect ResolveCompositeEffect(RenderView view)
    {
        if (CompositeEffect == null && view.World?.Game?.Content != null)
        {
            CompositeEffect = view.World.Game.Content.Load<Effect>(CompositeContentName);
        }

        return CompositeEffect;
    }

    private void SplitRenderers(IReadOnlyList<IViewFlushableRenderer> renderers)
    {
        if (ReferenceEquals(renderers, _splitSource) && renderers.Count == _splitSourceCount)
        {
            return;
        }

        _splitSource = renderers;
        _splitSourceCount = renderers.Count;
        _nativeRenderers.Clear();
        for (int i = 0; i < renderers.Count; i++)
        {
            if (!IsVirtualPassRenderer(renderers[i]))
            {
                _nativeRenderers.Add(renderers[i]);
            }
        }
    }

    // Same rule as RenderPipeline: the solid colour of the environment, otherwise the clear colour of the view.
    private static Color ResolveClearColor(RenderView view, in RenderFrame frame)
        => frame.Environment.BackgroundMode == EnvironmentBackgroundMode.SolidColor ? frame.Environment.BackgroundColor : view.ClearColor;

    private static void Compose(GraphicsDevice graphicsDevice, Effect effect, LayeredViewTargets targets)
    {
        // Every state changed here is put back: the 3D pass starts from the state the pipeline set for the view.
        var previousBlend = graphicsDevice.BlendState;
        var previousDepthStencil = graphicsDevice.DepthStencilState;
        var previousRasterizer = graphicsDevice.RasterizerState;
        var previousSampler0 = graphicsDevice.SamplerStates[0];

        graphicsDevice.BlendState = BlendState.Opaque;
        graphicsDevice.DepthStencilState = DepthStencilState.None;
        graphicsDevice.RasterizerState = RasterizerState.CullNone;
        graphicsDevice.SamplerStates[0] = SamplerState.PointClamp;

        effect.CurrentTechnique = effect.Techniques[ColourTechniqueName];
        effect.Parameters["ColorTexture"].SetValue(targets.Color);
        for (int i = 0; i < effect.CurrentTechnique.Passes.Count; i++)
        {
            effect.CurrentTechnique.Passes[i].Apply();
            graphicsDevice.DrawUserPrimitives(PrimitiveType.TriangleList, FullTargetQuad, 0, 2);
        }

        // The colour target is read here only: unbind it, so the next pass may draw into it.
        graphicsDevice.Textures[0] = null;

        graphicsDevice.BlendState = previousBlend;
        graphicsDevice.DepthStencilState = previousDepthStencil;
        graphicsDevice.RasterizerState = previousRasterizer;
        graphicsDevice.SamplerStates[0] = previousSampler0;
    }

    private static double GetElapsedMilliseconds(long startTimestamp)
        => (Stopwatch.GetTimestamp() - startTimestamp) * 1000.0 / Stopwatch.Frequency;
}
