using CasaEngine.Framework.DebugTools;
using System.Diagnostics;
using CasaEngine.Core.Logging;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Rendering.Captures;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.FrozenFrames;
using CasaEngine.Framework.Rendering.PostProcess;
using CasaEngine.Framework.Rendering.ScreenFeedback;
using CasaEngine.Framework.Rendering.Shaders;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Rendering;

/// <summary>
/// Multi-view render pipeline. Iterates a list of <see cref="RenderView"/> instances
/// and for each enabled, visible, and due-to-render view:
/// <list type="number">
///   <item>Captures GPU state via <see cref="GraphicsStateGuard"/>.</item>
///   <item>Applies the surface (SetRenderTarget + Viewport).</item>
///   <item>Clears the surface.</item>
///   <item>Delegates to the view's <see cref="IViewRenderPipeline"/> (or <see cref="DefaultViewPipeline"/>).</item>
///   <item>Optionally calls the view's <see cref="IViewPresenter"/>.</item>
///   <item>Optionally draws <see cref="DebugOverlay"/> if requested.</item>
///   <item>Restores GPU state automatically when the guard is disposed.</item>
/// </list>
///
/// <b>UpdateMode support:</b>
/// <list type="bullet">
///   <item><see cref="ViewUpdateMode.RealTime"/>   — rendered every frame.</item>
///   <item><see cref="ViewUpdateMode.OnDemand"/>   — rendered only after <see cref="RenderView.Invalidate"/>.</item>
///   <item><see cref="ViewUpdateMode.Throttled"/>  — rendered at <see cref="RenderView.TargetFrameRate"/> fps.</item>
/// </list>
/// </summary>
public sealed class RenderPipeline : IDisposable
{
    private readonly GraphicsDevice                       _graphicsDevice;
    private readonly IReadOnlyList<IViewFlushableRenderer> _renderers;
    private readonly SpriteBatch                          _spriteBatch;
    // Each view is drawn under one state guard, never nested: the guard captures into this array instead of allocating one.
    private readonly RenderTargetBinding[] _viewGuardTarget = new RenderTargetBinding[1];

    // The settings a view is drawn with while the debug tools cut its shadows.
    private static readonly Shadows.ShadowSettings NoShadows = new() { Enabled = false };
    private readonly Texture2D                            _pixel;
    private readonly DefaultViewPipeline                  _defaultPipeline = DefaultViewPipeline.Instance;
    // Scene render target used when shadows are active on a back-buffer view.
    // Prevents D3D11 back-buffer discards caused by shadow-pass RT switches.
    // The scene target of the view being drawn, one of the targets below.
    private RenderTarget2D _sceneRt;

    // One scene target per view size, so that views of different sizes do not recreate it in turn (ADR-0105 eviction).
    private readonly Dictionary<(int Width, int Height), (RenderTarget2D Target, int LastUsedRender)> _sceneTargets = new();
    private readonly List<(int Width, int Height)> _staleSceneSizes = new();

    internal int SceneTargetCreationCount { get; private set; }

    internal int SceneTargetDisposalCount { get; private set; }

    // Tonemapping shader of the linear HDR colour pipeline (ADR-0105). Loaded by the game once its content root is set;
    // null until then (the editor, tests), which only matters for a view in LinearHdr.
    private ShaderWrapper _tonemapShader;

    // Bloom shader (ADR-0108), loaded with the tonemap shader; null until then, which only matters for a view with bloom.
    private ShaderWrapper _bloomShader;

    // FXAA shader (ADR-0114), loaded with the tonemap shader; null until then, which only matters for a view with FXAA.
    private ShaderWrapper _fxaaShader;

    // SSAO shader (ADR-0116), loaded with the tonemap shader; null until then, which only matters for a view with SSAO.
    private ShaderWrapper _ssaoShader;

    // Generator of the IBL cubes (ADR-0110), created when the game gives the pipeline the IblConvolution effect; null until then
    // (the editor, tests), in which case nothing is generated and the PBR ambient stays flat.
    private IblCubeGenerator _iblCubeGenerator;

    // Cache of the generated IBL textures and of the BRDF table (ADR-0110). Its requests run at the start of Render, before any view.
    private readonly IblCache _iblCache;

    private const string ReinhardTechniqueName = "Tonemap_Reinhard";
    private const string AcesApproxTechniqueName = "Tonemap_AcesApprox";

    // Format of the HDR scene target of the linear HDR colour pipeline; falls back once, logged, when the device refuses it.
    private SurfaceFormat _hdrFormat = SurfaceFormat.HalfVector4;
    private bool _tonemapMissingLogged;
    private int _renderIndex;
    private readonly HashSet<Type> _unadaptedPipelineWarnings = new();

    /// <summary>
    /// Number of HDR scene targets created since the start (a target is created once per view size and format, then
    /// reused from <see cref="RenderTargetPool"/>).
    /// </summary>
    internal int HdrTargetCreationCount { get; private set; }

    /// <summary>Number of HDR scene targets disposed because their size was no longer in use (see <see cref="HdrTargetEviction"/>).</summary>
    internal int HdrTargetDisposalCount { get; private set; }

    /// <summary>Number of bloom targets created since the start (see <see cref="BloomRenderer"/>).</summary>
    internal int BloomTargetCreationCount => _bloomRenderer.TargetCreationCount;

    /// <summary>Number of bloom targets disposed because their size was no longer in use (see <see cref="HdrTargetEviction"/>).</summary>
    internal int BloomTargetDisposalCount { get; private set; }

    /// <summary>Number of FXAA targets (the tonemapped colour read by the pass) created since the start.</summary>
    internal int FxaaTargetCreationCount { get; private set; }

    /// <summary>Number of FXAA targets disposed because their size was no longer in use (see <see cref="HdrTargetEviction"/>).</summary>
    internal int FxaaTargetDisposalCount { get; private set; }

    /// <summary>Number of FXAA draws since the start (see <see cref="FxaaRenderer"/>).</summary>
    internal int FxaaDrawCount => _fxaaRenderer.DrawCount;

    /// <summary>Number of scene depth pre-pass targets (view depth, 24-bit depth buffer) created since the start (ADR-0116).</summary>
    internal int SceneDepthTargetCreationCount { get; private set; }

    /// <summary>Number of scene depth pre-pass targets disposed because their size was no longer in use (see <see cref="HdrTargetEviction"/>).</summary>
    internal int SceneDepthTargetDisposalCount { get; private set; }

    /// <summary>Number of views rendered with their scene depth pre-pass active since the start.</summary>
    internal int SceneDepthPrepassCount { get; private set; }

    /// <summary>Number of SSAO targets (occlusion and blur, one channel, no depth buffer) created since the start (ADR-0116).</summary>
    internal int SsaoTargetCreationCount { get; private set; }

    /// <summary>Number of SSAO targets disposed because their size was no longer in use (see <see cref="HdrTargetEviction"/>).</summary>
    internal int SsaoTargetDisposalCount { get; private set; }

    /// <summary>Number of SSAO compositions since the start (see <see cref="SsaoRenderer"/>).</summary>
    internal int SsaoDrawCount => _ssaoRenderer.PassCount;

    // Render index of the last use of each tracked target key (width, height, format, depth format): the HDR scene targets
    // (with depth), the bloom targets (without depth), the FXAA targets (Color, without depth), the scene depth targets (Depth24) and the SSAO targets (Single or HalfSingle, without depth). Filled when a key is first seen, so no allocation at constant size; swept
    // once per Render.
    private readonly Dictionary<(int, int, SurfaceFormat, DepthFormat), long> _hdrLastUsedRender = new();
    private readonly List<(int, int, SurfaceFormat, DepthFormat)> _hdrStaleKeys = new();
    private readonly List<((int, int, SurfaceFormat, DepthFormat) Key, int Disposed)> _releasedTargets = new();

    private readonly BloomRenderer _bloomRenderer;
    private bool _bloomShaderMissingLogged;
    private readonly FxaaRenderer _fxaaRenderer;
    private bool _fxaaShaderMissingLogged;

    // Host of the scene depth pre-pass (ADR-0116), handed to the renderers through RenderFrame.SceneDepth. Its target is acquired per
    // view in RenderHdrView and released there. The format falls back once, logged (Single, HalfSingle, HalfVector4); when none can be
    // created the pre-pass is switched off for good with one warning.
    private readonly SceneDepthPrepass _sceneDepth = new();
    private SurfaceFormat _sceneDepthFormat = SurfaceFormat.Single;
    private bool _sceneDepthUnavailable;

    // Occlusion and blur targets of the SSAO (ADR-0116): Single, then HalfSingle, no depth buffer; never a HDR format. When neither
    // can be created SSAO is switched off for good with one warning.
    private readonly SsaoRenderer _ssaoRenderer;
    private SurfaceFormat _ssaoFormat = SurfaceFormat.Single;
    private bool _ssaoUnavailable;
    private bool _ssaoShaderMissingLogged;

    /// <summary>
    /// The frozen frame's GPU side (E19.TR-4a): keeps the last frame of the target view and copies it on request.
    /// Null (the editor, tests): the pipeline is exactly the one without it.
    /// </summary>
    internal FrameRetention Retention { get; set; }

    /// <summary>
    /// The screen feedback pass (ADR-0288): a full-screen effect of the game drawn at the end of the rendering of the target
    /// view. Null (the editor, tests), or while the game has not started the pass: the pipeline is exactly the one without it.
    /// </summary>
    internal ScreenFeedbackPass ScreenFeedback { get; set; }

    private readonly SceneCapturePass _sceneCapturePass;

    // The views drawn by the render in progress, in their order.
    private readonly List<RenderView> _redrawnViews = new();
    private readonly List<RenderView> _heldBackViews = new();

    /// <summary>The images of chosen entities (ADR-0568), taken at the start of <see cref="Render"/>, before any view.</summary>
    internal SceneCaptureService SceneCaptures { get; }

    /// <summary>
    /// Optional debug overlay drawn on views that have <see cref="RenderView.ShowDebugOverlay"/> = true.
    /// Assign from the game's Initialize method (requires a FontSystem).
    /// </summary>
    public DebugOverlay DebugOverlay { get; set; }

    /// <summary>
    /// Optional callback executed just before a view pipeline renders a view.
    /// Useful for view-scoped debug systems that must enqueue primitives into the
    /// same renderer flush as the owning view.
    /// </summary>
    public Action<RenderView> BeforeViewRender { get; set; }

    /// <summary>True while <see cref="DrawViewLabels"/> has something to write; the surfaces are bound again only then.</summary>
    internal Func<bool> HasViewLabels { get; set; }

    /// <summary>Writes over the picture of a view, once it is in its surface, with the frame it was drawn with.</summary>
    internal Action<RenderView, RenderFrame> DrawViewLabels { get; set; }

#if DEBUG
    /// <summary>
    /// When true (debug builds only), logs a warning if a renderer leaves the
    /// GraphicsDevice in a non-default blend/depth/rasterizer state after a flush.
    /// </summary>
    public bool ValidateStatePerView { get; set; }
#endif

    /// <param name="graphicsDevice">The graphics device to draw on.</param>
    /// <param name="renderers">
    /// Ordered list of renderer components to flush per view
    /// (e.g. StaticMesh → SkinnedMesh → Sprite → Line3d).
    /// </param>
    /// <param name="spriteBatch">
    /// Used to fill backbuffer viewport rectangles with the clear color.
    /// MonoGame's <see cref="GraphicsDevice.Clear"/> ignores the current viewport
    /// and always clears the full render target; using SpriteBatch is the correct
    /// way to scope a color fill to a sub-rectangle of the backbuffer.
    /// </param>
    public RenderPipeline(
        GraphicsDevice                        graphicsDevice,
        IReadOnlyList<IViewFlushableRenderer> renderers,
        SpriteBatch                           spriteBatch)
    {
        _graphicsDevice = graphicsDevice;
        _renderers      = renderers;
        _spriteBatch    = spriteBatch;
        _bloomRenderer  = new BloomRenderer(graphicsDevice, spriteBatch);
        _fxaaRenderer   = new FxaaRenderer(graphicsDevice, spriteBatch);
        _ssaoRenderer   = new SsaoRenderer(graphicsDevice, spriteBatch);
        _iblCache       = new IblCache(graphicsDevice);

        // 1×1 white pixel used to fill viewport areas with the clear color.
        _pixel = new Texture2D(graphicsDevice, 1, 1);
        _pixel.SetData([Color.White]);

        _sceneCapturePass = new SceneCapturePass(graphicsDevice, renderers, spriteBatch, _pixel);
        SceneCaptures = new SceneCaptureService(_sceneCapturePass);
    }

    /// <summary>
    /// Gives the pipeline the compiled <c>Tonemap</c> effect (<see cref="BuiltInShaderCatalog.TonemapContentName"/>) used
    /// to bring the HDR scene target to the display range. Called once by the game after its content root is set.
    /// </summary>
    public void SetTonemapEffect(Effect effect)
    {
        ArgumentNullException.ThrowIfNull(effect);

        if (_tonemapShader == null)
        {
            _tonemapShader = new ShaderWrapper(effect);
        }
        else
        {
            _tonemapShader.ReplaceEffect(effect);
        }
    }

    /// <summary>
    /// Gives the pipeline the compiled <c>Bloom</c> effect (<see cref="BuiltInShaderCatalog.BloomContentName"/>) used by the
    /// bloom of a view that asks for it (ADR-0108). Called once by the game after its content root is set.
    /// </summary>
    public void SetBloomEffect(Effect effect)
    {
        ArgumentNullException.ThrowIfNull(effect);

        if (_bloomShader == null)
        {
            _bloomShader = new ShaderWrapper(effect);
        }
        else
        {
            _bloomShader.ReplaceEffect(effect);
        }
    }

    /// <summary>
    /// Gives the pipeline the compiled <c>Fxaa</c> effect (<see cref="BuiltInShaderCatalog.FxaaContentName"/>) used by the
    /// anti-aliasing pass of a view that asks for it (ADR-0114). Called once by the game after its content root is set.
    /// </summary>
    public void SetFxaaEffect(Effect effect)
    {
        ArgumentNullException.ThrowIfNull(effect);

        if (_fxaaShader == null)
        {
            _fxaaShader = new ShaderWrapper(effect);
        }
        else
        {
            _fxaaShader.ReplaceEffect(effect);
        }
    }

    /// <summary>
    /// Gives the pipeline the compiled <c>Ssao</c> effect (<see cref="BuiltInShaderCatalog.SsaoContentName"/>) used by the
    /// ambient occlusion of a view that asks for it (ADR-0116). Called once by the game after its content root is set.
    /// </summary>
    public void SetSsaoEffect(Effect effect)
    {
        ArgumentNullException.ThrowIfNull(effect);

        if (_ssaoShader == null)
        {
            _ssaoShader = new ShaderWrapper(effect);
        }
        else
        {
            _ssaoShader.ReplaceEffect(effect);
        }
    }

    /// <summary>
    /// Gives the pipeline the compiled <c>IblConvolution</c> effect (<see cref="BuiltInShaderCatalog.IblConvolutionContentName"/>)
    /// and builds the generator of the IBL cubes from it (ADR-0110). Called once by the game after its content root is set; a
    /// hot reload replaces the generator. Without it <see cref="IblCubeGenerator"/> stays null and nothing is generated.
    /// </summary>
    public void SetIblConvolutionEffect(Effect effect)
    {
        ArgumentNullException.ThrowIfNull(effect);

        _iblCubeGenerator?.Dispose();
        _iblCubeGenerator = new IblCubeGenerator(_graphicsDevice, effect);
    }

    /// <summary>
    /// Gives the pipeline the compiled <c>CaptureCoverage</c> effect (<see cref="BuiltInShaderCatalog.CaptureCoverageContentName"/>)
    /// used by the scene captures with a transparent background (ADR-0568). Called once by the game after its content root is set.
    /// </summary>
    public void SetCaptureCoverageEffect(Effect effect)
    {
        ArgumentNullException.ThrowIfNull(effect);
        _sceneCapturePass.SetCoverageEffect(effect);
    }

    /// <summary>The generator of the IBL cubes, or null until <see cref="SetIblConvolutionEffect"/> has been called.</summary>
    public IblCubeGenerator IblCubeGenerator => _iblCubeGenerator;

    /// <summary>The cache of the IBL textures; the binders request through it and <see cref="Render"/> executes the requests (ADR-0110).</summary>
    public IblCache IblCache => _iblCache;

    /// <summary>Releases the captured images, the scene targets, the IBL textures, the BRDF table and the generator.</summary>
    public void Dispose()
    {
        SceneCaptures.Dispose();
        foreach (var entry in _sceneTargets.Values)
        {
            entry.Target.Dispose();
            SceneTargetDisposalCount++;
        }

        _sceneTargets.Clear();
        _sceneRt = null;
        _iblCache.Dispose();
        _iblCubeGenerator?.Dispose();
    }

    /// <summary>
    /// Hot reload of the tonemapping, bloom, FXAA, SSAO, IBL convolution and capture coverage shaders: takes <paramref name="effect"/> when <paramref name="contentName"/>
    /// names one of them.
    /// </summary>
    public bool TryReloadBuiltInShader(string contentName, Effect effect)
    {
        ArgumentNullException.ThrowIfNull(effect);

        string normalizedName = BuiltInShaderCatalog.NormalizeContentName(contentName);
        if (string.Equals(normalizedName, BuiltInShaderCatalog.TonemapContentName, StringComparison.OrdinalIgnoreCase))
        {
            SetTonemapEffect(effect);
            return true;
        }

        if (string.Equals(normalizedName, BuiltInShaderCatalog.BloomContentName, StringComparison.OrdinalIgnoreCase))
        {
            SetBloomEffect(effect);
            return true;
        }

        if (string.Equals(normalizedName, BuiltInShaderCatalog.FxaaContentName, StringComparison.OrdinalIgnoreCase))
        {
            SetFxaaEffect(effect);
            return true;
        }

        if (string.Equals(normalizedName, BuiltInShaderCatalog.SsaoContentName, StringComparison.OrdinalIgnoreCase))
        {
            SetSsaoEffect(effect);
            return true;
        }

        if (string.Equals(normalizedName, BuiltInShaderCatalog.IblConvolutionContentName, StringComparison.OrdinalIgnoreCase))
        {
            SetIblConvolutionEffect(effect);
            return true;
        }

        if (string.Equals(normalizedName, BuiltInShaderCatalog.CaptureCoverageContentName, StringComparison.OrdinalIgnoreCase))
        {
            SetCaptureCoverageEffect(effect);
            return true;
        }

        return false;
    }

    /// <summary>
    /// Renders all views that are enabled, visible, and due to render according
    /// to their <see cref="ViewUpdateMode"/>.
    ///
    /// RenderTarget views are processed before BackBuffer views so that transitions
    /// between RT and backbuffer surfaces are handled correctly.
    ///
    /// IMPORTANT — WPF editor compatibility:
    /// The D3D11Host sets a _cachedRenderTarget before calling Draw so that the
    /// scene is rendered into an off-screen texture shown in the WPF control.
    /// We must capture that initial render target and restore it whenever we need
    /// the "backbuffer" surface — not SetRenderTarget(null), which would lose the
    /// WPF texture. BackBufferSurface.Apply() therefore only touches the Viewport.
    /// </summary>
    /// <param name="views">The current list of views from <see cref="ViewManager"/>.</param>
    /// <param name="deltaSeconds">Elapsed time (seconds) since last frame, used for throttling.</param>
    public void Render(IReadOnlyList<RenderView> views, float deltaSeconds = 0f)
    {
        _renderIndex++;

        // Image-based lighting requests registered by the binders during the previous frame run here, before any view and
        // with no view target bound (decision P9): the generator restores the device state it touches.
        _iblCache.ViewLoopActive = false;
        _iblCache.Flush(_iblCubeGenerator);

        for (int i = 0; i < views.Count; i++)
        {
            if (!IsFirstViewOfItsWorld(views, i))
            {
                continue;
            }

            var world = views[i].World;
            world.DrawWorldUIToTextures();
            world.DrawTileMapSurfacesToTextures();
        }

        // The white textures the debug views asked for are made here, before any view is drawn (ADR-0509).
        for (int i = 0; i < views.Count; i++)
        {
            if (views[i].DebugState is { UsesWhiteTextures: true, ViewShader: { } viewShader } debugState)
            {
                debugState.WhiteCopies.Make(_graphicsDevice, viewShader, _renderIndex);
            }
        }

        // After the textures above, which the captured entities may show, and before the views, which may show the images.
        CollectRedrawnViews(views, deltaSeconds);
        SceneCaptures.Serve(views, _redrawnViews, _tonemapShader != null, _iblCache);

        // Capture the render target that is active when Render() is entered.
        // Standalone : null  (real backbuffer)
        // WPF editor : _cachedRenderTarget  (off-screen WPF texture)
        var initialTargets      = _graphicsDevice.GetRenderTargets();
        var initialRenderTarget = initialTargets.Length > 0
            ? initialTargets[0].RenderTarget as RenderTarget2D
            : null;

        _iblCache.ViewLoopActive = true;
        int viewCursor = 0;
        while (NextViewToRender(views, ref viewCursor) is { } view)
        {
            // Asked again right before the draw: the views drawn before may have disabled, removed or invalidated this one.
            if (!IsRedrawnNow(view, deltaSeconds))
            {
                continue;
            }

            if (!_redrawnViews.Contains(view))
            {
                SceneCaptures.TakeDue(view.World, views, _tonemapShader != null, _iblCache);
            }

            ApplyResolutionScale(view);
            PixelPerfectDiagnostics.WarnOnce(view);

            // Shadow settings are needed before surface setup to decide whether to redirect
            // scene rendering through an intermediate RenderTarget2D (sceneRt).
            // On D3D11 standalone builds, switching away from the swap-chain back buffer and
            // back (as the shadow pass does) discards its contents. Rendering to a
            // PreserveContents RenderTarget2D and blitting once at the end avoids this.
            // WPF editor views already use a non-null initialRenderTarget (the D3D11Host
            // texture), so that path is unaffected.
            // The debug tools cut effects for this draw only (ADR-0508): the shadows and the colour pipeline here, because they
            // decide how the targets are bound, the other effects on the resolved environment below.
            var debug = view.DebugState;
            var shadowSettings = debug is { HideShadows: true }
                ? NoShadows
                : (view.EnvironmentOverride ?? view.World.EnvironmentSettings).Shadows;
            var retention = Retention;
            var screenFeedback = ScreenFeedback;
            var viewRectangle = view.Surface.ViewportRect;
            var plan = FrameCapturePlanner.Plan(new FrameCaptureInputs(
                ShadowsEnabled: shadowSettings.Enabled,
                ClearColorBuffer: view.ClearColorBuffer,
                InitialTargetIsBackBuffer: initialRenderTarget == null,
                SurfaceIsBackBuffer: view.Surface.IsBackBuffer,
                ViewRectangleIsEmpty: viewRectangle.Width <= 0 || viewRectangle.Height <= 0,
                RetentionEnabled: retention is { Enabled: true },
                IsTargetView: retention != null && ReferenceEquals(view, retention.TargetView),
                CaptureRequested: retention != null && retention.Service.CaptureRequested,
                RetainedFrameValid: retention != null && retention.IsRetainedFrameValid(viewRectangle.Width, viewRectangle.Height),
                ScreenFeedbackActive: screenFeedback is { Service.IsActive: true },
                SurfaceHasRenderTarget: !view.Surface.IsBackBuffer && view.Surface.RenderTarget != null));
            bool useSceneRt = plan.UseSceneRt;

            // The screen feedback pass decides here, like the capture, because it needs the scene target bound before the view
            // is drawn. Without the pass active the decision is "nothing" and no further line below does anything.
            var feedbackIsTarget = screenFeedback != null && ReferenceEquals(view, screenFeedback.TargetView);

            // The window scope (ADR-0294) takes a view drawn into its own target and shown by a VirtualResolutionPresenter: the
            // pass then does not run here but at step 8, on the whole window as that presenter produces it. On any other view
            // the scope changes nothing.
            var feedbackOnWindow = feedbackIsTarget
                && plan.ScreenFeedbackOnSurface
                && screenFeedback.Service.Scope == ScreenFeedbackScope.Window
                && view.Presenter is VirtualResolutionPresenter { IsDisposed: false };
            var feedbackDecision = feedbackIsTarget && !feedbackOnWindow
                ? screenFeedback.Service.Decide(true, plan.ScreenFeedbackEligible, plan.RetainThisFrame, viewRectangle.Width, viewRectangle.Height)
                : default;
            if (feedbackDecision.WarnIneligible)
            {
                Logs.WriteWarning("[ScreenFeedback] The screen feedback pass is active but the target view cannot take it (it needs a colour clear and a non-empty rectangle, and either the back buffer as surface and as initial target, or a surface that is not the back buffer and has a render target): the live image is shown.");
            }

            // The colour pipeline is read ahead, like the shadow settings, because it decides how the view's target is
            // bound. Legacy (the default) never takes the HDR path: every line below behaves as before it existed.
            var colorMode = ResolveDrawnColorPipelineMode(view);
            var colorPlan = ColorPipelinePlanner.Plan(new ColorPipelineInputs(
                colorMode,
                view.ClearColorBuffer,
                viewRectangle.Width <= 0 || viewRectangle.Height <= 0,
                view.Surface.IsBackBuffer,
                plan));
            bool useHdr = colorPlan.UseHdrSceneTarget && HasTonemapShader();
            RenderTarget2D hdrTarget = null;

            using var guard = new GraphicsStateGuard(_graphicsDevice, _viewGuardTarget);

            // E19.TR-4a: the retained frame still holds the previous frame here, before the scene target is
            // bound and cleared; copy it to the captured image, or report the request unavailable (once).
            if (plan.CopyRetainedFrameToCapture)
            {
                retention.CopyRetainedToCaptured(_graphicsDevice, _spriteBatch, viewRectangle.Width, viewRectangle.Height);
            }
            else if (plan.CaptureUnavailable)
            {
                retention.Service.FailCapture();
            }

            if (useHdr)
            {
                // The scene goes into a pooled HDR target; the destination of the view is bound after the scene.
                hdrTarget = AcquireHdrTarget(viewRectangle.Width, viewRectangle.Height);
                _graphicsDevice.SetRenderTarget(hdrTarget);
                _graphicsDevice.Viewport = new Viewport(0, 0, viewRectangle.Width, viewRectangle.Height);
            }
            else if (useSceneRt)
            {
                var vp = view.Surface.ViewportRect;
                var sceneTarget = plan.RetainThisFrame
                    ? retention.EnsureRetained(_graphicsDevice, vp.Width, vp.Height)
                    : EnsureSceneRt(vp.Width, vp.Height);
                _graphicsDevice.SetRenderTarget(sceneTarget);
                _graphicsDevice.Viewport = new Viewport(0, 0, vp.Width, vp.Height);
            }
            else
            {
                // 1. Restore the initial target for BB views; RT views set their own.
                if (view.Surface.IsBackBuffer)
                {
                    _graphicsDevice.SetRenderTarget(initialRenderTarget);
                }

                // 2. Apply surface (SetRenderTarget for RT, or Viewport-only for BB)
                view.Surface.Apply(_graphicsDevice);
            }

            var resolvedEnvironment = EnvironmentResolver.Resolve(view);
            if (useHdr)
            {
                // The resolved value is cached per view and says only what the world asks for. The view really draws through the
                // HDR target in this frame only when the planner said so: that is what lets the binders decode display colours
                // (ADR-0106). Everything built from this copy (lights, frame, binders) sees the same decision.
                resolvedEnvironment = resolvedEnvironment with { LinearColorActive = true };
            }

            if (debug != null)
            {
                resolvedEnvironment = debug.Apply(in resolvedEnvironment);
            }

            WorldLightCollector.Collect(view.World, view.Lighting, in resolvedEnvironment, view.RenderEye);
            var resolvedClearColor = resolvedEnvironment.BackgroundMode == EnvironmentBackgroundMode.SolidColor
                ? resolvedEnvironment.BackgroundColor
                : view.ClearColor;

            // 3. Clear
            //
            // IMPORTANT: GraphicsDevice.Clear() always clears the FULL render target,
            // ignoring the current viewport. For split-screen BackBufferSurface views
            // this would wipe every previously rendered view.
            //
            // Solution for BackBuffer color clear: draw a viewport-sized quad via
            // SpriteBatch (which respects the current viewport) instead of calling
            // Clear(Target). Keep the existing full-surface depth/stencil clear policy.
            // The background mesh pass has a separate depth-only reset scoped to the view.
            //
            // For RenderTarget surfaces a full Clear(Target) is safe (they are
            // independent textures, not shared with other views).
            // Reset per-view counters before the clear and the renderer flushes add to them.
            view.RenderStats.Reset();

            FrameProfiler.Begin("clear");
            long clearStartTimestamp = Stopwatch.GetTimestamp();

            if (useHdr)
            {
                // The clear colour is a display colour: it is decoded to linear light in floating point (an 8-bit Color would
                // quantise dark backgrounds), because the HDR target is tonemapped and re-encoded afterwards.
                _graphicsDevice.Clear(
                    ClearOptions.Target | ClearOptions.DepthBuffer | ClearOptions.Stencil,
                    ColorSpace.Decode(resolvedClearColor), 1.0f, 0);
            }
            else if (useSceneRt)
            {
                // sceneRt is a dedicated surface; Device.Clear is safe (no viewport restriction issue).
                _graphicsDevice.Clear(
                    ClearOptions.Target | ClearOptions.DepthBuffer,
                    resolvedClearColor, 1.0f, 0);
            }
            else if (view.ClearColorBuffer && view.Surface.IsBackBuffer)
            {
                var vp = view.Surface.ViewportRect;
                _spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.Opaque,
                    null, DepthStencilState.None, RasterizerState.CullNone);
                _spriteBatch.Draw(_pixel, new Rectangle(0, 0, vp.Width, vp.Height), resolvedClearColor);
                _spriteBatch.End();

                var depthClear = BuildDepthClearOptions(view);
                if (depthClear != 0)
                {
                    _graphicsDevice.Clear(depthClear, resolvedClearColor, 1.0f, 0);
                }
            }
            else
            {
                var clearOptions = BuildDepthClearOptions(view);
                if (view.ClearColorBuffer)
                {
                    clearOptions |= ClearOptions.Target;
                }

                if (clearOptions != 0)
                {
                    _graphicsDevice.Clear(clearOptions, resolvedClearColor, 1.0f, 0);
                }
            }

            view.RenderStats.ClearCpuMilliseconds = GetElapsedMilliseconds(clearStartTimestamp);
            FrameProfiler.End();

            // 4. Build the camera frame for this view
            var frame = RenderFrameFactory.From(view.Camera, view.Surface.ViewportRect, in resolvedEnvironment, view.Lighting, shadowSettings) with
            {
                Ibl = _iblCache,
                SceneDepth = _sceneDepth,
                PreserveSceneDepth = !view.ClearDepthBuffer,
                ShowsParallaxLayersInPlace = view.ShowsParallaxLayersInPlace,
            };
            if (view.ViewpointOverride is { } viewpoint)
            {
                frame = viewpoint.ApplyTo(in frame);
            }

            if (debug != null)
            {
                frame = debug.Freeze(view, frame with { DebugState = debug });
                // The views of one render add up to one count.
                if (debug.SkippedRenderIndex != _renderIndex)
                {
                    debug.SkippedRenderIndex = _renderIndex;
                    debug.SkippedItems = 0;
                }
            }

            long viewStartTimestamp = Stopwatch.GetTimestamp();

            long beforeViewStartTimestamp = Stopwatch.GetTimestamp();
            BeforeViewRender?.Invoke(view);
            view.RenderStats.BeforeViewCpuMilliseconds = GetElapsedMilliseconds(beforeViewStartTimestamp);

            // 5. Delegate to the per-view pipeline (or the shared default)
            var pipeline = view.Pipeline ?? _defaultPipeline;
            long pipelineStartTimestamp = Stopwatch.GetTimestamp();
            if (useHdr)
            {
                RenderHdrView(view, pipeline, in frame, in colorPlan, in plan, hdrTarget, initialRenderTarget);
            }
            else
            {
                var rasterizerBeforeView = _graphicsDevice.RasterizerState;
                pipeline.RenderView(_graphicsDevice, view, in frame, _renderers);
                RestoreRasterizerAfterWireframe(in frame, rasterizerBeforeView);
            }
            view.RenderStats.RenderedThisFrame = true;
            view.RenderStats.TotalCpuMilliseconds += GetElapsedMilliseconds(pipelineStartTimestamp);

            // The screen feedback pass (ADR-0288) works on the image of the view once the interface, the overlays and the veil are
            // in it, and writes its output back into the target the view was drawn into: the copy to the back buffer below, and
            // the retention, stay as they were. The decision is not "nothing" only for an eligible view, which is drawn through
            // the scene target (or the retained target, the same expression as the copy below), or for a view drawn into the render
            // target of its own surface (ADR-0289), the target of that surface, which the presenter shows afterwards.
            if (feedbackDecision.Action != ScreenFeedbackAction.None)
            {
                var feedbackTarget = plan.ScreenFeedbackOnSurface
                    ? view.Surface.RenderTarget
                    : plan.RetainThisFrame ? retention.RetainedTarget : _sceneRt;
                screenFeedback.Run(_graphicsDevice, _spriteBatch, RenderTargetPool.Shared, in feedbackDecision, feedbackTarget,
                    viewRectangle.Width, viewRectangle.Height);
            }
            else if (feedbackIsTarget && !feedbackOnWindow && screenFeedback.HoldsTargets)
            {
                screenFeedback.ReleaseTargetsIfResized(viewRectangle.Width, viewRectangle.Height);
            }

            if (useSceneRt)
            {
                // Blit sceneRt to the swap-chain back buffer. This is the single write to the
                // DXGI surface; all shadow-pass RT switches happened between non-back-buffer
                // surfaces so no content was discarded.
                if (useHdr)
                {
                    BindInitialTargetKeepingBackBuffer(initialRenderTarget);
                }
                else
                {
                    _graphicsDevice.SetRenderTarget(initialRenderTarget);
                }
                view.Surface.Apply(_graphicsDevice);
                var vp = view.Surface.ViewportRect;
                _spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.Opaque,
                    null, DepthStencilState.None, RasterizerState.CullNone);
                _spriteBatch.Draw(plan.RetainThisFrame ? retention.RetainedTarget : _sceneRt,
                    new Rectangle(0, 0, vp.Width, vp.Height), Color.White);
                _spriteBatch.End();
            }

            // The retained frame is complete only now, after the copy to the back buffer. A target view drawn
            // without retention (option off, ineligible) leaves the retained frame stale.
            if (retention != null && ReferenceEquals(view, retention.TargetView))
            {
                if (plan.RetainThisFrame)
                {
                    retention.MarkRetainedValid();
                }
                else
                {
                    retention.InvalidateRetained();
                }
            }

            // 6. After an RT view, restore the initial render target so the next
            //    view (BB or another RT) starts from the expected surface.
            if (!view.Surface.IsBackBuffer)
            {
                _graphicsDevice.SetRenderTarget(initialRenderTarget);
            }

            if (HasViewLabels?.Invoke() == true)
            {
                if (view.Surface.IsBackBuffer)
                {
                    _graphicsDevice.SetRenderTarget(initialRenderTarget);
                }
                view.Surface.Apply(_graphicsDevice);
                DrawViewLabels?.Invoke(view, frame);

                if (!view.Surface.IsBackBuffer)
                {
                    _graphicsDevice.SetRenderTarget(initialRenderTarget);
                }
            }

            // 7. Optional debug overlay (drawn into the view's surface)
            if (view.ShowDebugOverlay && DebugOverlay != null)
            {
                long overlayStartTimestamp = Stopwatch.GetTimestamp();

                // Re-apply the surface so the overlay lands in the right target
                if (view.Surface.IsBackBuffer)
                {
                    _graphicsDevice.SetRenderTarget(initialRenderTarget);
                }
                view.Surface.Apply(_graphicsDevice);
                DebugOverlay.Draw(view, view.Surface.ViewportRect, deltaSeconds);

                if (!view.Surface.IsBackBuffer)
                {
                    _graphicsDevice.SetRenderTarget(initialRenderTarget);
                }

                view.RenderStats.OverlayCpuMilliseconds += GetElapsedMilliseconds(overlayStartTimestamp);
            }

            // 8. Optional presenter (blit RT → backbuffer, expose texture to UI, etc.)
            long presenterStartTimestamp = Stopwatch.GetTimestamp();
            bool isPresented = feedbackOnWindow || view.Presenter != null;
            if (isPresented)
            {
                FrameProfiler.Begin("present");
            }

            if (feedbackOnWindow)
            {
                PresentWithWindowFeedback(view, screenFeedback, (VirtualResolutionPresenter)view.Presenter, initialRenderTarget);
            }
            else
            {
                view.Presenter?.Present(_graphicsDevice, view);
            }

            if (isPresented)
            {
                FrameProfiler.End();
            }

            view.RenderStats.PresenterCpuMilliseconds += GetElapsedMilliseconds(presenterStartTimestamp);
            view.RenderStats.TotalCpuMilliseconds = GetElapsedMilliseconds(viewStartTimestamp);

            // Reset OnDemand dirty flag after successful render
            if (view.UpdateMode == ViewUpdateMode.OnDemand)
            {
                view.IsDirty = false;
            }

#if DEBUG
            if (ValidateStatePerView)
            {
                ValidateDeviceState(view);
            }
#endif
            // GraphicsStateGuard.Dispose() restores all state here (using block end).
        }

        _iblCache.ViewLoopActive = false;
        ReleaseUnusedHdrTargets();
        ReleaseUnusedSceneTargets();

        // After all views: restore initial target + full-screen viewport.
        _graphicsDevice.SetRenderTarget(initialRenderTarget);
        var pp = _graphicsDevice.PresentationParameters;
        _graphicsDevice.Viewport = new Viewport(0, 0, pp.BackBufferWidth, pp.BackBufferHeight);
    }

    /// <summary>
    /// Step 8 of a view in the window scope of the screen feedback pass (ADR-0294): the presenter draws into a target of the pool
    /// at the size of the back buffer, the pass runs on that image (the scaled picture and the bands around it), then the
    /// result is copied to the initial target, which is what the presenter would have drawn into. The states are put back.
    /// </summary>
    private void PresentWithWindowFeedback(
        RenderView view,
        ScreenFeedbackPass screenFeedback,
        VirtualResolutionPresenter presenter,
        RenderTarget2D initialRenderTarget)
    {
        var presentation = _graphicsDevice.PresentationParameters;
        var windowWidth = presentation.BackBufferWidth;
        var windowHeight = presentation.BackBufferHeight;

        var decision = screenFeedback.Service.Decide(true, true, false, windowWidth, windowHeight);
        if (decision.Action == ScreenFeedbackAction.None)
        {
            // Nothing to show of the pass yet (before the first step): the presenter alone, as without the pass.
            screenFeedback.ReleaseTargetsIfResized(windowWidth, windowHeight);
            presenter.Present(_graphicsDevice, view);
            return;
        }

        var previousViewport = _graphicsDevice.Viewport;
        var previousBlend = _graphicsDevice.BlendState;
        var previousDepth = _graphicsDevice.DepthStencilState;
        var previousRasterizer = _graphicsDevice.RasterizerState;
        var previousSampler = _graphicsDevice.SamplerStates[0];

        var pool = RenderTargetPool.Shared;
        var windowTarget = pool.Acquire(windowWidth, windowHeight, SurfaceFormat.Color, DepthFormat.None);
        try
        {
            _graphicsDevice.SetRenderTarget(windowTarget);
            presenter.Present(_graphicsDevice, view);
            screenFeedback.Run(_graphicsDevice, _spriteBatch, pool, in decision, windowTarget, windowWidth, windowHeight, presenter.PresentedRect);

            _graphicsDevice.SetRenderTarget(initialRenderTarget);
            _graphicsDevice.Viewport = new Viewport(0, 0, windowWidth, windowHeight);
            _spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.Opaque,
                SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone);
            _spriteBatch.Draw(windowTarget, new Rectangle(0, 0, windowWidth, windowHeight), Color.White);
            _spriteBatch.End();

            _graphicsDevice.Viewport = previousViewport;
            _graphicsDevice.BlendState = previousBlend;
            _graphicsDevice.DepthStencilState = previousDepth;
            _graphicsDevice.RasterizerState = previousRasterizer;
            _graphicsDevice.SamplerStates[0] = previousSampler;
        }
        finally
        {
            pool.Release(windowTarget);
        }
    }

    // ---- Linear HDR colour pipeline (ADR-0105) ----

    /// <summary>
    /// The colour pipeline a view is drawn with: the one it asks for, unless its debug tools cut it (ADR-0508, ADR-0509).
    /// </summary>
    internal static ColorPipelineMode ResolveDrawnColorPipelineMode(RenderView view)
        => view.DebugState is { HideTonemap: true } or { ReplacesShaders: true }
            ? ColorPipelineMode.Legacy
            : ResolveColorPipelineMode(view);

    /// <summary>
    /// The colour pipeline a view asks for, except for a view drawn in two resolutions (ADR-0333 D9): it renders with the legacy
    /// pipeline, and a <c>LinearHdr</c> request (an environment override at run time; the world itself is refused at load) is
    /// ignored, with one warning per view.
    /// </summary>
    internal static ColorPipelineMode ResolveColorPipelineMode(RenderView view)
    {
        var mode = (view.EnvironmentOverride ?? view.World.EnvironmentSettings).ColorPipeline.Mode;
        if (mode != ColorPipelineMode.LinearHdr
            || view.Presenter is not VirtualResolutionPresenter { Mode: Configuration.Project.VirtualResolutionMode.LayeredIntegerFit })
        {
            return mode;
        }

        if (!view.LayeredLinearHdrWarningLogged)
        {
            view.LayeredLinearHdrWarningLogged = true;
            Logs.WriteWarning($"[ColorPipeline] View '{view.Name}' is drawn in two resolutions (LayeredIntegerFit, ADR-0333), which uses the legacy colour pipeline only: its LinearHdr request is ignored.");
        }

        return ColorPipelineMode.Legacy;
    }

    private bool HasTonemapShader()
    {
        if (_tonemapShader != null)
        {
            return true;
        }

        if (!_tonemapMissingLogged)
        {
            _tonemapMissingLogged = true;
            Logs.WriteWarning("[ColorPipeline] The tonemap shader is not loaded: views in LinearHdr are drawn by the legacy path.");
        }

        return false;
    }

    // In wireframe the meshes leave a line state on the device: what is drawn after them gets the state of before.
    private void RestoreRasterizerAfterWireframe(in RenderFrame frame, RasterizerState before)
    {
        if (frame.DebugState is { Mode: DebugRenderMode.Wireframe })
        {
            _graphicsDevice.RasterizerState = before;
        }
    }

    private bool HasFxaaShader()
    {
        if (_fxaaShader != null)
        {
            return true;
        }

        if (!_fxaaShaderMissingLogged)
        {
            _fxaaShaderMissingLogged = true;
            Logs.WriteWarning("[Fxaa] The FXAA shader is not loaded: anti-aliasing is skipped.");
        }

        return false;
    }

    /// <summary>
    /// Takes the display-colour target of the FXAA pass (<see cref="SurfaceFormat.Color"/>, no depth, the size of the view) from
    /// <see cref="RenderTargetPool"/> and stamps its key so <see cref="ReleaseUnusedHdrTargets"/> frees it after a size change.
    /// A creation is counted in <see cref="FxaaTargetCreationCount"/> and logged at Debug level.
    /// </summary>
    private RenderTarget2D AcquireFxaaTarget(int width, int height)
    {
        var pool = RenderTargetPool.Shared;
        int countBefore = pool.TotalCount;

        var target = pool.Acquire(width, height, SurfaceFormat.Color, DepthFormat.None);
        _hdrLastUsedRender[(width, height, SurfaceFormat.Color, DepthFormat.None)] = _renderIndex;

        if (pool.TotalCount != countBefore)
        {
            FxaaTargetCreationCount++;
            Logs.WriteDebug($"[Fxaa] target created: {width}x{height} {target.Format}, render {_renderIndex}, total {FxaaTargetCreationCount}");
        }

        return target;
    }

    /// <summary>
    /// Takes the scene depth pre-pass target of a view from <see cref="RenderTargetPool"/> (the size of the view, a floating-point
    /// colour format, <see cref="DepthFormat.Depth24"/>) and stamps its key so <see cref="ReleaseUnusedHdrTargets"/> frees it after a
    /// size change. A format the device refuses falls back to the next one (Single, HalfSingle, HalfVector4), logged once; when none
    /// can be created the pre-pass is switched off with one warning and null is returned. A creation is counted in
    /// <see cref="SceneDepthTargetCreationCount"/>.
    /// </summary>
    private RenderTarget2D AcquireSceneDepthTarget(int width, int height)
    {
        if (_sceneDepthUnavailable)
        {
            return null;
        }

        var pool = RenderTargetPool.Shared;
        int countBefore = pool.TotalCount;

        RenderTarget2D target;
        while (true)
        {
            try
            {
                target = pool.Acquire(width, height, _sceneDepthFormat, DepthFormat.Depth24);
                break;
            }
            catch (Exception exception) when (_sceneDepthFormat != SurfaceFormat.HalfVector4)
            {
                var fallback = _sceneDepthFormat == SurfaceFormat.Single ? SurfaceFormat.HalfSingle : SurfaceFormat.HalfVector4;
                Logs.WriteWarning($"[SceneDepth] scene depth target format {_sceneDepthFormat} refused ({exception.Message}); falling back to {fallback}.");
                _sceneDepthFormat = fallback;
            }
            catch (Exception exception)
            {
                _sceneDepthUnavailable = true;
                Logs.WriteWarning($"[SceneDepth] no floating-point format can be created for the scene depth target ({exception.Message}): the scene depth pre-pass is switched off.");
                return null;
            }
        }

        _hdrLastUsedRender[(width, height, target.Format, DepthFormat.Depth24)] = _renderIndex;

        if (pool.TotalCount != countBefore)
        {
            SceneDepthTargetCreationCount++;
            Logs.WriteDebug($"[SceneDepth] target created: {width}x{height} {target.Format}, render {_renderIndex}, total {SceneDepthTargetCreationCount}");
        }

        return target;
    }

    private bool HasSsaoShader()
    {
        if (_ssaoShader != null)
        {
            return true;
        }

        if (!_ssaoShaderMissingLogged)
        {
            _ssaoShaderMissingLogged = true;
            Logs.WriteWarning("[Ssao] The SSAO shader is not loaded: ambient occlusion is skipped.");
        }

        return false;
    }

    /// <summary>
    /// Takes an occlusion or blur target of the SSAO (the size of the view, <see cref="SurfaceFormat.Single"/> then
    /// <see cref="SurfaceFormat.HalfSingle"/>, <see cref="DepthFormat.None"/>) from <see cref="RenderTargetPool"/> and stamps its key
    /// so <see cref="ReleaseUnusedHdrTargets"/> frees it after a size change. Never a HDR format: when neither one-channel format
    /// can be created, SSAO is switched off with one warning and null is returned. A creation is counted in
    /// <see cref="SsaoTargetCreationCount"/>.
    /// </summary>
    private RenderTarget2D AcquireSsaoTarget(int width, int height)
    {
        if (_ssaoUnavailable)
        {
            return null;
        }

        var pool = RenderTargetPool.Shared;
        int countBefore = pool.TotalCount;

        RenderTarget2D target;
        while (true)
        {
            try
            {
                target = pool.Acquire(width, height, _ssaoFormat, DepthFormat.None);
                break;
            }
            catch (Exception exception) when (_ssaoFormat == SurfaceFormat.Single)
            {
                Logs.WriteWarning($"[Ssao] occlusion target format {_ssaoFormat} refused ({exception.Message}); falling back to {SurfaceFormat.HalfSingle}.");
                _ssaoFormat = SurfaceFormat.HalfSingle;
            }
            catch (Exception exception)
            {
                _ssaoUnavailable = true;
                Logs.WriteWarning($"[Ssao] no one-channel floating-point format can be created for the occlusion targets ({exception.Message}): ambient occlusion is switched off.");
                return null;
            }
        }

        _hdrLastUsedRender[(width, height, target.Format, DepthFormat.None)] = _renderIndex;

        if (pool.TotalCount != countBefore)
        {
            SsaoTargetCreationCount++;
            Logs.WriteDebug($"[Ssao] target created: {width}x{height} {target.Format}, render {_renderIndex}, total {SsaoTargetCreationCount}");
        }

        return target;
    }

    /// <summary>
    /// Multiplies the HDR scene target of the view by its ambient occlusion (ADR-0116), between the scene and the bloom. Called only
    /// for a view whose scene depth pre-pass is active (its four conditions, see <see cref="RenderHdrView"/>), so a view that renders
    /// scene and interface in one go is never darkened. Skipped, with one warning, when the SSAO shader is not loaded, and when the
    /// intensity is not positive (the multiplication would be by 1).
    /// </summary>
    private void ApplySsao(RenderTarget2D hdrTarget, in RenderFrame frame, Rectangle viewRectangle, RenderStats stats)
    {
        if (!HasSsaoShader() || frame.Environment.SsaoIntensity <= 0.0f)
        {
            return;
        }

        var depthTarget = _sceneDepth.Target;
        if (depthTarget == null)
        {
            return;
        }

        var occlusion = AcquireSsaoTarget(viewRectangle.Width, viewRectangle.Height);
        if (occlusion == null)
        {
            return;
        }

        RenderTarget2D partner = null;
        try
        {
            partner = AcquireSsaoTarget(viewRectangle.Width, viewRectangle.Height);
            if (partner == null)
            {
                return;
            }

            _ssaoRenderer.Render(
                hdrTarget,
                depthTarget,
                occlusion,
                partner,
                _ssaoShader,
                1.0f / frame.Projection.M11,
                1.0f / frame.Projection.M22,
                frame.Environment.SsaoRadius,
                frame.Environment.SsaoBias,
                frame.Environment.SsaoIntensity);
            stats.SsaoPasses++;
        }
        finally
        {
            RenderTargetPool.Shared.Release(occlusion);
            if (partner != null)
            {
                RenderTargetPool.Shared.Release(partner);
            }
        }
    }

    /// <summary>
    /// Activates the scene depth pre-pass for the view being rendered: acquires its target, clears it to the background depth and
    /// binds the scene target again. Called by <see cref="RenderHdrView"/> before the scene, once its four conditions hold. Returns
    /// false, with nothing acquired, when the target cannot be created.
    /// </summary>
    private bool BeginSceneDepth(Rectangle viewRectangle)
    {
        var target = AcquireSceneDepthTarget(viewRectangle.Width, viewRectangle.Height);
        if (target == null)
        {
            return false;
        }

        if (!_sceneDepth.Activate(_graphicsDevice, target))
        {
            RenderTargetPool.Shared.Release(target);
            return false;
        }

        SceneDepthPrepassCount++;
        return true;
    }

    /// <summary>
    /// Disposes the free HDR scene targets of the sizes no view has rendered with for <see cref="HdrTargetEviction.MaxIdleRenders"/>
    /// renders, so GPU memory follows the sizes in use (a window resize leaves no target behind). Once per Render, after the
    /// views have released their targets; only the HDR keys tracked here are touched, never the other users of the shared pool.
    /// </summary>
    private void ReleaseUnusedHdrTargets()
    {
        if (_hdrLastUsedRender.Count == 0)
        {
            return;
        }

        _releasedTargets.Clear();
        HdrTargetEviction.Sweep(_hdrLastUsedRender, _renderIndex, _hdrStaleKeys, _releasedTargets, RenderTargetPool.Shared);

        for (int i = 0; i < _releasedTargets.Count; i++)
        {
            var (key, disposed) = _releasedTargets[i];
            if (key.Item4 == DepthFormat.Depth24)
            {
                // The scene depth pre-pass is the only tracked target with a Depth24 buffer (the HDR scene target always has
                // Depth24Stencil8, the bloom and FXAA targets none). The shadow atlas has the same key (Single, Depth24) when its
                // resolution equals the view size; it is acquired, not free, while in use, so the sweep does not touch it, but a freed
                // atlas of that size would be counted here.
                SceneDepthTargetDisposalCount += disposed;
                Logs.WriteDebug($"[SceneDepth] target released: {key.Item1}x{key.Item2} {key.Item3}, render {_renderIndex}, disposed {SceneDepthTargetDisposalCount}, alive {SceneDepthTargetCreationCount - SceneDepthTargetDisposalCount}");
            }
            else if (key.Item4 == DepthFormat.None && (key.Item3 == SurfaceFormat.Single || key.Item3 == SurfaceFormat.HalfSingle))
            {
                // The SSAO occlusion and blur targets: one channel, no depth. Placed before the bloom branch, which takes every other
                // key without depth; the bloom targets have the format of the HDR scene target (never a one-channel format) and the
                // FXAA ones are Color.
                SsaoTargetDisposalCount += disposed;
                Logs.WriteDebug($"[Ssao] target released: {key.Item1}x{key.Item2} {key.Item3}, render {_renderIndex}, disposed {SsaoTargetDisposalCount}, alive {SsaoTargetCreationCount - SsaoTargetDisposalCount}");
            }
            else if (key.Item4 == DepthFormat.None && key.Item3 == SurfaceFormat.Color)
            {
                // The bloom has the format of the HDR target and skips a Color one, so a Color target without depth is the FXAA one.
                FxaaTargetDisposalCount += disposed;
                Logs.WriteDebug($"[Fxaa] target released: {key.Item1}x{key.Item2} {key.Item3}, render {_renderIndex}, disposed {FxaaTargetDisposalCount}, alive {FxaaTargetCreationCount - FxaaTargetDisposalCount}");
            }
            else if (key.Item4 == DepthFormat.None)
            {
                BloomTargetDisposalCount += disposed;
                Logs.WriteDebug($"[Bloom] target released: {key.Item1}x{key.Item2} {key.Item3}, render {_renderIndex}, disposed {BloomTargetDisposalCount}, alive {BloomTargetCreationCount - BloomTargetDisposalCount}");
            }
            else
            {
                HdrTargetDisposalCount += disposed;
                Logs.WriteDebug($"[ColorPipeline] HDR scene target released: {key.Item1}x{key.Item2} {key.Item3}, render {_renderIndex}, disposed {HdrTargetDisposalCount}, alive {HdrTargetCreationCount - HdrTargetDisposalCount}");
            }
        }
    }

    /// <summary>
    /// Takes the HDR scene target of a view from <see cref="RenderTargetPool"/>. The key of the pool holds the format, so a
    /// target is created once per view size; creation is logged. A format the device refuses falls back to the next one
    /// (HalfVector4, HdrBlendable, Color), logged once.
    /// </summary>
    private RenderTarget2D AcquireHdrTarget(int width, int height)
    {
        var pool = RenderTargetPool.Shared;
        int countBefore = pool.TotalCount;

        RenderTarget2D target;
        while (true)
        {
            try
            {
                target = pool.Acquire(width, height, _hdrFormat, DepthFormat.Depth24Stencil8);
                break;
            }
            catch (Exception exception) when (_hdrFormat != SurfaceFormat.Color)
            {
                var fallback = _hdrFormat == SurfaceFormat.HalfVector4 ? SurfaceFormat.HdrBlendable : SurfaceFormat.Color;
                Logs.WriteWarning($"[ColorPipeline] HDR scene target format {_hdrFormat} refused ({exception.Message}); falling back to {fallback}.");
                _hdrFormat = fallback;
            }
        }

        _hdrLastUsedRender[(width, height, target.Format, DepthFormat.Depth24Stencil8)] = _renderIndex;

        if (pool.TotalCount != countBefore)
        {
            HdrTargetCreationCount++;
            Logs.WriteDebug($"[ColorPipeline] HDR scene target created: {width}x{height} {target.Format}, render {_renderIndex}, total {HdrTargetCreationCount}");
        }

        return target;
    }

    /// <summary>
    /// Renders the scene of a view into <paramref name="hdrTarget"/> (already bound and cleared), then tonemaps it into the
    /// destination the legacy path would have drawn to, then composes the interface on top of the tonemapped image.
    /// </summary>
    private void RenderHdrView(
        RenderView view,
        IViewRenderPipeline pipeline,
        in RenderFrame frame,
        in ColorPipelinePlan colorPlan,
        in FrameCapturePlan capturePlan,
        RenderTarget2D hdrTarget,
        RenderTarget2D initialRenderTarget)
    {
        bool sceneDepthActive = false;
        try
        {
            var scenePipeline = pipeline as IScenePhaseViewPipeline;
            bool composeInterfaceAfter = scenePipeline != null && scenePipeline.SupportsScenePhase;

            // The scene depth pre-pass (ADR-0116) is active for the view only when all four conditions hold, evaluated here, before the
            // scene is rendered: SSAO is on, the view renders through the HDR target (this method), its projection is perspective
            // (M44 is exactly 0; the depth written is the clip-space w) and its pipeline separates the scene from the interface
            // (composeInterfaceAfter, the condition of the FXAA pass). A view that renders everything in one go, the editor views
            // (OverlayViewPipeline), has the grid, the handles and the interface in the HDR target: an effect that multiplies that
            // target would darken them, so such a view has no pre-pass (a written limit, like FXAA's).
            if (frame.Environment.SsaoEnabled && composeInterfaceAfter && frame.Projection.M44 == 0.0f)
            {
                sceneDepthActive = BeginSceneDepth(view.Surface.ViewportRect);
            }

            var rasterizerBeforeScene = _graphicsDevice.RasterizerState;

            if (composeInterfaceAfter)
            {
                scenePipeline.RenderScene(_graphicsDevice, view, in frame, _renderers);
            }
            else
            {
                if (_unadaptedPipelineWarnings.Add(pipeline.GetType()))
                {
                    Logs.WriteWarning(
                        $"[ColorPipeline] View pipeline {pipeline.GetType().Name} does not implement IScenePhaseViewPipeline: its interface is rendered into the HDR target and tonemapped with the scene.");
                }

                pipeline.RenderView(_graphicsDevice, view, in frame, _renderers);
            }

            RestoreRasterizerAfterWireframe(in frame, rasterizerBeforeScene);

            var viewRectangle = view.Surface.ViewportRect;

            // SSAO (ADR-0116) multiplies the scene target by the occlusion, between the scene and the bloom. It runs only when the
            // scene depth pre-pass is active for this view, hence only when composeInterfaceAfter holds: the interface is not in
            // the HDR target yet and is never darkened.
            if (sceneDepthActive)
            {
                FrameProfiler.Begin("ssao");
                ApplySsao(hdrTarget, in frame, viewRectangle, view.RenderStats);
                FrameProfiler.End();
            }

            if (frame.Environment.BloomEnabled)
            {
                FrameProfiler.Begin("bloom");
                ApplyBloom(hdrTarget, in frame);
                FrameProfiler.End();
            }

            // FXAA (ADR-0114) filters the scene only when the interface is composed afterwards, so the interface is never
            // filtered: a view whose pipeline renders everything in one go (composeInterfaceAfter false) is not anti-aliased.
            if (composeInterfaceAfter && frame.Environment.AntiAliasing == AntiAliasingMode.Fxaa && HasFxaaShader())
            {
                // The tonemapping goes into a pooled display-colour target, then the FXAA pass writes the destination.
                var displayTarget = AcquireFxaaTarget(viewRectangle.Width, viewRectangle.Height);
                try
                {
                    _graphicsDevice.SetRenderTarget(displayTarget);
                    _graphicsDevice.Viewport = new Viewport(0, 0, viewRectangle.Width, viewRectangle.Height);
                    FrameProfiler.Begin("tonemap");
                    DrawTonemap(hdrTarget, viewRectangle.Width, viewRectangle.Height, frame.Environment.Tonemapper, frame.Environment.Exposure,
                        frame.Environment.Brightness, frame.Environment.Contrast, frame.Environment.ColorOffset);
                    FrameProfiler.End();

                    BindHdrDestination(view, colorPlan.Destination, in capturePlan, initialRenderTarget, viewRectangle);
                    FrameProfiler.Begin("fxaa");
                    _fxaaRenderer.Draw(_fxaaShader, displayTarget, viewRectangle.Width, viewRectangle.Height);
                    FrameProfiler.End();
                    view.RenderStats.FxaaPasses++;
                }
                finally
                {
                    RenderTargetPool.Shared.Release(displayTarget);
                }
            }
            else
            {
                BindHdrDestination(view, colorPlan.Destination, in capturePlan, initialRenderTarget, viewRectangle);
                FrameProfiler.Begin("tonemap");
                DrawTonemap(hdrTarget, viewRectangle.Width, viewRectangle.Height, frame.Environment.Tonemapper, frame.Environment.Exposure,
                    frame.Environment.Brightness, frame.Environment.Contrast, frame.Environment.ColorOffset);
                FrameProfiler.End();
            }

            if (composeInterfaceAfter)
            {
                FlushPostTonemapRenderers(view, in frame);

                long uiComposeStartTimestamp = Stopwatch.GetTimestamp();

                // Display colours, no scene depth: the screen-space layers know it from the frame (ADR-0391).
                var composeFrame = frame with { ComposedAfterTonemap = true };
                FrameProfiler.Begin("ui");
                (view.UICompositionService ?? DefaultUICompositionService.Instance)
                    .Compose(_graphicsDevice, view, in composeFrame);
                FrameProfiler.End();

                view.RenderStats.UiComposeCpuMilliseconds += GetElapsedMilliseconds(uiComposeStartTimestamp);
            }
        }
        finally
        {
            if (sceneDepthActive)
            {
                var sceneDepthTarget = _sceneDepth.Deactivate();
                if (sceneDepthTarget != null)
                {
                    RenderTargetPool.Shared.Release(sceneDepthTarget);
                }
            }

            RenderTargetPool.Shared.Release(hdrTarget);
        }
    }

    /// <summary>
    /// Adds the bloom of the view to its HDR scene target (ADR-0108), after the scene and before the tonemapping, so the
    /// interface composed afterwards is never touched. Skipped, with one warning, when the bloom shader is not loaded.
    /// </summary>
    private void ApplyBloom(RenderTarget2D hdrTarget, in RenderFrame frame)
    {
        if (_bloomShader == null)
        {
            if (!_bloomShaderMissingLogged)
            {
                _bloomShaderMissingLogged = true;
                Logs.WriteWarning("[Bloom] The bloom shader is not loaded: bloom is skipped.");
            }

            return;
        }

        _bloomRenderer.Render(
            hdrTarget,
            _bloomShader,
            frame.Environment.BloomThreshold,
            frame.Environment.BloomIntensity,
            frame.Environment.BloomRadius,
            _hdrLastUsedRender,
            _renderIndex);
    }

    /// <summary>
    /// Flushes the renderers that draw display-ready colours (<see cref="IPostTonemapRenderer"/>, the lens flares; the screen sprites and text are a screen-space layer, ADR-0391)
    /// on the tonemapped destination, before the interface (ADR-0107). The depth of the scene lives in the HDR target, so the
    /// depth test is off for these flushes.
    /// </summary>
    private void FlushPostTonemapRenderers(RenderView view, in RenderFrame frame)
    {
        long flushStartTimestamp = Stopwatch.GetTimestamp();

        _graphicsDevice.DepthStencilState = DepthStencilState.None;
        for (int index = 0; index < _renderers.Count; index++)
        {
            if (_renderers[index] is IPostTonemapRenderer postTonemapRenderer)
            {
                postTonemapRenderer.FlushPostTonemap(in frame, view.RenderStats);
            }
        }

        view.RenderStats.RendererFlushCpuMilliseconds += GetElapsedMilliseconds(flushStartTimestamp);
    }

    /// <summary>
    /// Binds what the legacy path would have bound to draw the view (target, surface, viewport) and clears its depth the
    /// way the legacy path does, so the interface composed after the tonemapping meets the state it always met.
    /// </summary>
    private void BindHdrDestination(
        RenderView view,
        ColorPipelineDestination destination,
        in FrameCapturePlan capturePlan,
        RenderTarget2D initialRenderTarget,
        Rectangle viewRectangle)
    {
        switch (destination)
        {
            case ColorPipelineDestination.SceneRt:
            case ColorPipelineDestination.RetainedTarget:
                var sceneTarget = capturePlan.RetainThisFrame
                    ? Retention.EnsureRetained(_graphicsDevice, viewRectangle.Width, viewRectangle.Height)
                    : EnsureSceneRt(viewRectangle.Width, viewRectangle.Height);
                _graphicsDevice.SetRenderTarget(sceneTarget);
                _graphicsDevice.Viewport = new Viewport(0, 0, viewRectangle.Width, viewRectangle.Height);
                _graphicsDevice.Clear(ClearOptions.DepthBuffer, Color.Black, 1.0f, 0);
                break;

            case ColorPipelineDestination.InitialTarget:
                BindInitialTargetKeepingBackBuffer(initialRenderTarget);
                view.Surface.Apply(_graphicsDevice);
                ClearDestinationDepth(view);
                break;

            case ColorPipelineDestination.ViewSurface:
                view.Surface.Apply(_graphicsDevice);
                ClearDestinationDepth(view);
                break;

            default:
                throw new InvalidOperationException($"No destination to tonemap into: {destination}.");
        }
    }

    /// <summary>
    /// Binds the initial target after the scene (or the HDR target) was drawn elsewhere. Binding the back buffer from a
    /// render target clears it when its <see cref="RenderTargetUsage"/> is <c>DiscardContents</c> (the default of the
    /// presentation parameters; the clear happens at the binding, see ADR-0086), which would erase the views already drawn
    /// to the same back buffer (split-screen). The usage is read at each binding, so it is set to
    /// <c>PreserveContents</c> for this binding only and put back at once; the legacy path never calls this.
    /// </summary>
    private void BindInitialTargetKeepingBackBuffer(RenderTarget2D initialRenderTarget)
    {
        var presentationParameters = _graphicsDevice.PresentationParameters;
        var previousUsage = presentationParameters.RenderTargetUsage;
        presentationParameters.RenderTargetUsage = RenderTargetUsage.PreserveContents;
        try
        {
            _graphicsDevice.SetRenderTarget(initialRenderTarget);
        }
        finally
        {
            presentationParameters.RenderTargetUsage = previousUsage;
        }
    }

    private void ClearDestinationDepth(RenderView view)
    {
        var depthClear = BuildDepthClearOptions(view);
        if (depthClear != 0)
        {
            _graphicsDevice.Clear(depthClear, Color.Black, 1.0f, 0);
        }
    }

    /// <summary>
    /// Draws the HDR target 1:1 into the current viewport through the tonemap effect: opaque, no depth, every texel
    /// replaced by its tonemapped and display-encoded colour.
    /// </summary>
    private void DrawTonemap(RenderTarget2D hdrTarget, int width, int height, TonemapOperator tonemapper, float exposure,
        float brightness, float contrast, Vector3 colorOffset)
    {
        _tonemapShader.SelectTechnique(tonemapper == TonemapOperator.Reinhard ? ReinhardTechniqueName : AcesApproxTechniqueName);
        _tonemapShader.SetParameter(ShaderParameterNames.Exposure, exposure);
        _tonemapShader.SetParameter(ShaderParameterNames.ColorAdjustmentActive, IsColorAdjustmentActive(brightness, contrast, colorOffset) ? 1.0f : 0.0f);
        _tonemapShader.SetParameter(ShaderParameterNames.ColorOffset, colorOffset);
        _tonemapShader.SetParameter(ShaderParameterNames.Brightness, brightness);
        _tonemapShader.SetParameter(ShaderParameterNames.Contrast, contrast);

        _spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.Opaque,
            SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone, _tonemapShader.Effect);
        _spriteBatch.Draw(hdrTarget, new Rectangle(0, 0, width, height), Color.White);
        _spriteBatch.End();
    }

    /// <summary>
    /// True when at least one of the colour settings applied to the display image (ADR-0156) differs from its neutral
    /// value. The tonemap shader skips the adjustment when this is false.
    /// </summary>
    internal static bool IsColorAdjustmentActive(float brightness, float contrast, Vector3 colorOffset)
    {
        return brightness != ColorPipelineSettings.DefaultBrightness
            || contrast != ColorPipelineSettings.DefaultContrast
            || colorOffset != Vector3.Zero;
    }

    // ---- Throttle / update mode ----

    /// <summary>
    /// Decides once per render which views are drawn: <see cref="ShouldRenderThisFrame"/> moves the clock of a throttled view, and the
    /// scene captures need the answer before the views (ADR-0568).
    /// Their order is the one of <see cref="NextViewToRender"/>.
    /// </summary>
    private void CollectRedrawnViews(IReadOnlyList<RenderView> views, float deltaSeconds)
    {
        _redrawnViews.Clear();
        _heldBackViews.Clear();
        int cursor = 0;
        while (NextViewToRender(views, ref cursor) is { } view)
        {
            if (ShouldRenderThisFrame(view, deltaSeconds))
            {
                _redrawnViews.Add(view);
            }
            else if (view.UpdateMode == ViewUpdateMode.Throttled)
            {
                _heldBackViews.Add(view);
            }
        }
    }

    // The clock of a throttled view moved when the views were collected: it is not asked twice in a render.
    private bool IsRedrawnNow(RenderView view, float deltaSeconds)
    {
        if (view.UpdateMode == ViewUpdateMode.Throttled)
        {
            if (_redrawnViews.Contains(view))
            {
                return true;
            }

            if (_heldBackViews.Contains(view))
            {
                return false;
            }
        }

        return ShouldRenderThisFrame(view, deltaSeconds);
    }

    /// <summary>
    /// Takes the images drawn once that wait for the state <paramref name="world"/> is in now (ADR-0568). A caller that makes several steps
    /// of a world before the next render, such as a preview that seeks, asks for it before each step. The world is not drawn, only the
    /// entities of the images; nothing happens when none is due. Not called while the views are drawn.
    /// </summary>
    internal void TakeDueSceneCaptures(IReadOnlyList<RenderView> views, Scene.World.World world)
    {
        if (!SceneCaptures.HasDue(world, views))
        {
            return;
        }

        // As at the start of a render: what the images may show is made first.
        _iblCache.ViewLoopActive = false;
        _iblCache.Flush(_iblCubeGenerator);
        world.DrawWorldUIToTextures();
        world.DrawTileMapSurfacesToTextures();
        SceneCaptures.TakeDue(world, views, _tonemapShader != null, _iblCache);
    }

    private static bool ShouldRenderThisFrame(RenderView view, float deltaSeconds)
    {
        switch (view.UpdateMode)
        {
            case ViewUpdateMode.RealTime:
                return true;

            case ViewUpdateMode.OnDemand:
                return view.IsDirty;

            case ViewUpdateMode.Throttled:
                view.ThrottleAccumulator += deltaSeconds;
                var interval = view.TargetFrameRate > 0f ? 1f / view.TargetFrameRate : 0f;
                if (view.ThrottleAccumulator >= interval)
                {
                    view.ThrottleAccumulator = 0f;
                    return true;
                }
                return false;

            default:
                return true;
        }
    }

    private static ClearOptions BuildDepthClearOptions(RenderView view)
    {
        if (!view.ClearDepthBuffer)
        {
            return 0;
        }

        return ClearOptions.DepthBuffer | ClearOptions.Stencil;
    }

    internal static void ApplyResolutionScale(RenderView view)
    {
        if (view.Surface is not RenderTargetSurface renderTargetSurface)
        {
            return;
        }

        int baseWidth;
        int baseHeight;

        if (view.Host != null)
        {
            baseWidth = Math.Max(1, view.Host.Width);
            baseHeight = Math.Max(1, view.Host.Height);
        }
        else
        {
            baseWidth = Math.Max(1, renderTargetSurface.RequestedWidth);
            baseHeight = Math.Max(1, renderTargetSurface.RequestedHeight);
        }

        var scaledWidth = Math.Max(1, (int)Math.Round(baseWidth * view.ResolutionScale));
        var scaledHeight = Math.Max(1, (int)Math.Round(baseHeight * view.ResolutionScale));
        renderTargetSurface.ResizeTargetForScale(scaledWidth, scaledHeight);
    }

    /// <summary>
    /// The enabled, presented views one after the other: those drawn into a render target first, then those drawn into the back
    /// buffer. <paramref name="cursor"/> starts at 0. Nothing is allocated.
    /// </summary>
    internal static RenderView NextViewToRender(IReadOnlyList<RenderView> views, ref int cursor)
    {
        // Two walks of the list: the first half of the cursor keeps the target views, the second the back buffer ones.
        while (cursor < views.Count * 2)
        {
            bool backBuffer = cursor >= views.Count;
            var view = views[cursor % views.Count];
            cursor++;
            if (view.Enabled && IsViewPresented(view) && view.Surface.IsBackBuffer == backBuffer)
            {
                return view;
            }
        }

        return null;
    }

    /// <summary>True when no earlier view of the list looks at the world of the view at <paramref name="index"/>.</summary>
    internal static bool IsFirstViewOfItsWorld(IReadOnlyList<RenderView> views, int index)
    {
        var world = views[index].World;
        for (int i = 0; i < index; i++)
        {
            if (ReferenceEquals(views[i].World, world))
            {
                return false;
            }
        }

        return true;
    }

    internal static bool IsViewPresented(RenderView view)
    {
        return view.Host?.IsVisible ?? view.IsVisible;
    }

    private static double GetElapsedMilliseconds(long startTimestamp)
    {
        return (Stopwatch.GetTimestamp() - startTimestamp) * 1000.0 / Stopwatch.Frequency;
    }

    /// <summary>
    /// The scene target of <paramref name="width"/>×<paramref name="height"/>, created at the first view of this size and kept
    /// while views use it. Uses <see cref="RenderTargetUsage.PreserveContents"/> so that switching to the shadow-map
    /// atlas and back does not discard the scene content.
    /// </summary>
    private RenderTarget2D EnsureSceneRt(int width, int height)
    {
        var size = (width, height);
        RenderTarget2D target = _sceneTargets.TryGetValue(size, out var entry) && !entry.Target.IsDisposed ? entry.Target : null;
        if (target is null)
        {
            target = new RenderTarget2D(
                _graphicsDevice,
                width,
                height,
                false,
                SurfaceFormat.Color,
                DepthFormat.Depth24Stencil8,
                0,
                RenderTargetUsage.PreserveContents);
            SceneTargetCreationCount++;
        }

        _sceneTargets[size] = (target, _renderIndex);
        _sceneRt = target;
        return target;
    }

    // Once per Render: a size that no view has drawn for a few renders is released, so a window resize leaves nothing behind.
    private void ReleaseUnusedSceneTargets()
    {
        _staleSceneSizes.Clear();
        foreach (var entry in _sceneTargets)
        {
            if (HdrTargetEviction.IsStale(entry.Value.LastUsedRender, _renderIndex))
            {
                _staleSceneSizes.Add(entry.Key);
            }
        }

        for (int i = 0; i < _staleSceneSizes.Count; i++)
        {
            var target = _sceneTargets[_staleSceneSizes[i]].Target;
            if (ReferenceEquals(target, _sceneRt))
            {
                _sceneRt = null;
            }

            target.Dispose();
            _sceneTargets.Remove(_staleSceneSizes[i]);
            SceneTargetDisposalCount++;
        }
    }

#if DEBUG
    private void ValidateDeviceState(RenderView view)
    {
        // Log warnings if the pipeline left the device in a unexpected state.
        // (Blend/Depth/Rasterizer should be back to defaults after the guard restores them,
        //  but this check runs BEFORE the guard disposes, to catch renderer bugs.)
        if (_graphicsDevice.BlendState != BlendState.Opaque &&
            _graphicsDevice.BlendState != BlendState.AlphaBlend &&
            _graphicsDevice.BlendState != BlendState.NonPremultiplied)
        {
            System.Diagnostics.Debug.WriteLine(
                $"[RenderPipeline] View '{view.Name}': BlendState left dirty after flush.");
        }
    }
#endif
}
