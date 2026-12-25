using CasaEngine.Framework.DebugTools;
using CasaEngine.Framework.Rendering.Draw;
using CasaEngine.Framework.Rendering.Shaders;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Rendering;

/// <summary>
/// Default forward-lighting 3-D render pipeline.
/// Executes passes in order: Shadow → SceneDepth (only when a screen-space effect asked for it) → Sky → Opaque → Transparent.
///
/// To extend the pipeline (e.g. add a depth pre-pass, shadow pass or post-process pass)
/// insert additional <see cref="RenderPass"/> instances via <see cref="InsertPass"/> /
/// <see cref="AddPass"/>.
/// </summary>
public sealed class ForwardRenderPipeline : IRenderPipeline3D
{
    private readonly List<RenderPass> _passes = new();
    private readonly ShadowPass _shadowPass = new();
    private readonly SceneDepthPass _sceneDepthPass = new();
    private readonly SkyPass _skyPass = new();
    private readonly TransparentPass _transparentPass = new();

    // -----------------------------------------------------------------------
    //  Constructor
    // -----------------------------------------------------------------------

    public ForwardRenderPipeline()
    {
        _passes.Add(_shadowPass);
        _passes.Add(_sceneDepthPass);
        _passes.Add(_skyPass);
        _passes.Add(new OpaquePass());
        _passes.Add(_transparentPass);
    }

    public void SetShadowShader(ShaderWrapper shadowShader)
    {
        _shadowPass.ShadowShader = shadowShader;
    }

    /// <summary>Gives the scene depth pre-pass its effect (ADR-0116); the pass draws nothing until it has one.</summary>
    public void SetSceneDepthShader(ShaderWrapper sceneDepthShader)
    {
        _sceneDepthPass.SceneDepthShader = sceneDepthShader;
    }

    public void SetSkyRenderer(Environment.SkyCubemapRenderer skyRenderer)
    {
        _skyPass.Renderer = skyRenderer;
    }

    private static bool IsHidden(RenderPassType type, RenderDebugState debug)
        => type switch
        {
            RenderPassType.SkyPass => debug.HideSky,
            RenderPassType.SceneDepthPass or RenderPassType.OpaquePass => debug.HideOpaque,
            RenderPassType.TransparentPass => debug.HideTransparent,
            _ => false,
        };

    internal void DrawSky(in RenderContext context)
    {
        if (_passes.Contains(_skyPass))
        {
            _skyPass.Execute(context, null, null, null, null);
        }
    }

    // -----------------------------------------------------------------------
    //  Pass management
    // -----------------------------------------------------------------------

    /// <summary>Appends a pass to the end of the execution order.</summary>
    public void AddPass(RenderPass pass) => _passes.Add(pass);

    /// <summary>Inserts a pass before the first existing pass of the specified type.</summary>
    public void InsertPass(RenderPassType before, RenderPass pass)
    {
        int idx = _passes.FindIndex(p => p.Type == before);
        if (idx < 0)
        {
            _passes.Add(pass);
        }
        else
        {
            _passes.Insert(idx, pass);
        }
    }

    /// <summary>Removes all passes of the given type.</summary>
    public void RemovePass(RenderPassType type) =>
        _passes.RemoveAll(p => p.Type == type);

    // -----------------------------------------------------------------------
    //  IRenderPipeline3D
    // -----------------------------------------------------------------------

    /// <summary>
    /// Optional callback invoked immediately after the shadow pass completes and before
    /// any sky/opaque/transparent pass executes. Use this to inject additional shadow
    /// casters (e.g. from the skinned-mesh renderer) so that all shadow geometry is in
    /// the atlas before the opaque pass samples it.
    /// </summary>
    public Action<RenderContext>? PostShadowPassCallback { get; set; }

    /// <inheritdoc/>
    public void Initialize(GraphicsDevice device)
    {
        // Nothing to initialise for the basic forward pipeline.
        // Concrete passes can override this if they need GPU resources.
    }

    /// <inheritdoc/>
    public void Render(
        RenderContext context,
        IReadOnlyList<RenderItem> items,
        RenderStateCache stateCache,
        ShaderBindCache shaderCache,
        RenderShaderSelector shaderSelector)
        => Render(context, items, stateCache, shaderCache, shaderSelector, deferTransparency: false);

    internal void Render(
        RenderContext context,
        IReadOnlyList<RenderItem> items,
        RenderStateCache stateCache,
        ShaderBindCache shaderCache,
        RenderShaderSelector shaderSelector,
        bool deferTransparency)
    {
        foreach (var pass in _passes)
        {
            if (deferTransparency && ReferenceEquals(pass, _transparentPass))
            {
                continue;
            }

            // The families the debug tools hide (ADR-0508): their items stay listed, so the shadows are the same.
            if (context.Frame.DebugState is { } debug && IsHidden(pass.Type, debug))
            {
                continue;
            }

            bool isShadowPass = pass.Type == RenderPassType.ShadowPass;
            if (isShadowPass)
            {
                FrameProfiler.Begin("shadows");
            }

            pass.Execute(context, items, stateCache, shaderCache, shaderSelector);

            // After the shadow pass, let other renderers (e.g. skinned meshes) inject
            // their shadow casters into the atlas before the opaque pass samples it.
            if (isShadowPass)
            {
                PostShadowPassCallback?.Invoke(context);
                FrameProfiler.End();
            }
        }
    }
}
