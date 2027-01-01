using CasaEngine.Core.Logging;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Rendering.Draw;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.UI;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Rendering;

/// <summary>
/// Describes a render view: a combination of world, camera and output surface.
///
/// Extended in v2 with:
/// <list type="bullet">
///   <item>A <see cref="ViewId"/> for stable reference via <see cref="ViewManager"/>.</item>
///   <item><see cref="UpdateMode"/> / <see cref="TargetFrameRate"/> / throttle state.</item>
///   <item><see cref="ResolutionScale"/> for quality reduction on secondary views.</item>
///   <item><see cref="IsVisible"/> / <see cref="IsActive"/> lifecycle flags.</item>
///   <item>Optional <see cref="Pipeline"/>, <see cref="Presenter"/>, <see cref="Host"/> hooks.</item>
///   <item><see cref="ShowDebugOverlay"/> toggle.</item>
/// </list>
/// </summary>
public sealed class RenderView
{
    // ---- Identity ----

    /// <summary>Unique identifier assigned by <see cref="ViewManager"/>.</summary>
    public ViewId Id { get; internal set; } = ViewId.Empty;

    // ---- Core rendering inputs ----

    /// <summary>World to render in this view.</summary>
    public Scene.World.World World { get; set; }

    /// <summary>Camera used to compute View/Projection matrices.</summary>
    public CameraComponent Camera { get; set; }

    /// <summary>
    /// Draws this view from another viewpoint than <see cref="Camera"/>, which the game keeps reading (the free camera of the
    /// debug tools). Null: the camera of the view. On demand views also need <see cref="Invalidate"/> when it changes.
    /// </summary>
    internal ViewpointOverride? ViewpointOverride { get; set; }

#if CASAENGINE_DEBUG_TOOLS
    /// <summary>What the debug tools change in the drawing of this view (ADR-0508). Null while they change nothing.</summary>
    internal RenderDebugState DebugState { get; set; }
#else
    internal RenderDebugState DebugState => null;
#endif

    /// <summary>The eye of the drawn picture: the one of <see cref="ViewpointOverride"/>, else of <see cref="Camera"/>.</summary>
    internal Vector3 RenderEye => ViewpointOverride?.Eye ?? Camera.EyePosition;

    /// <summary>
    /// Shows the parallax layers at the place of their sprite, as if their share of the movement of the view were 1 (ADR-0612): an
    /// edit view, where a layer must not slide away from what is being placed. False by default: the layers move.
    /// </summary>
    internal bool ShowsParallaxLayersInPlace { get; set; }

    /// <summary>Output surface (backbuffer or RenderTarget).</summary>
    public IRenderSurface Surface { get; set; }

    /// <summary>
    /// Optional environment override applied only to this view.
    /// Null falls back to the owning world's <see cref="Scene.World.World.EnvironmentSettings"/>.
    /// </summary>
    public WorldEnvironmentSettings EnvironmentOverride { get; set; }

    internal LightingContext Lighting { get; } = new();
    internal ResolvedEnvironmentCache EnvironmentCache { get; } = new();
    internal ViewTransparentQueue TransparentQueue { get; } = new();
    internal int LightingCacheVersion { get; set; } = -1;

    // ---- Clear options ----

    /// <summary>Clear color. Default: CornflowerBlue.</summary>
    public Color ClearColor { get; set; } = Color.CornflowerBlue;

    /// <summary>If true, clears the color buffer before rendering. Default: true.</summary>
    public bool ClearColorBuffer { get; set; } = true;

    /// <summary>If true, clears the depth/stencil buffer before rendering. Default: true.</summary>
    public bool ClearDepthBuffer { get; set; } = true;

    // ---- Lifecycle ----

    /// <summary>
    /// If false, the view is completely skipped (no render, no update). Default: true.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// If false, the view exists logically but is not rendered (e.g. hidden tab).
    /// The last rendered frame is preserved in the RT. Default: true.
    /// </summary>
    public bool IsVisible { get; set; } = true;

    /// <summary>
    /// When true, this view receives input events (mouse, keyboard).
    /// Only one view should be active at a time; managed by <see cref="ViewManager"/>.
    /// Default: false (set to true by ViewManager on Add when no active view exists).
    /// </summary>
    public bool IsActive { get; set; }

    // ---- Update mode / throttle ----

    /// <summary>
    /// Controls how often this view is re-rendered. Default: <see cref="ViewUpdateMode.RealTime"/>.
    /// </summary>
    public ViewUpdateMode UpdateMode { get; set; } = ViewUpdateMode.RealTime;

    /// <summary>
    /// Target frame-rate for <see cref="ViewUpdateMode.Throttled"/> mode. Default: 10 fps.
    /// </summary>
    public float TargetFrameRate { get; set; } = 10f;

    /// <summary>Accumulated time since the last render (internal, used by throttle).</summary>
    internal float ThrottleAccumulator { get; set; }

    /// <summary>
    /// Dirty flag used for <see cref="ViewUpdateMode.OnDemand"/> mode.
    /// Set by <see cref="Invalidate"/>; reset to false after rendering.
    /// The setter is internal — use <see cref="Invalidate"/> to set it.
    /// </summary>
    public bool IsDirty { get; internal set; } = true;

    /// <summary>
    /// Marks this view as needing a re-render on the next frame.
    /// Only relevant when <see cref="UpdateMode"/> is <see cref="ViewUpdateMode.OnDemand"/>.
    /// </summary>
    public void Invalidate()
    {
        IsDirty = true;
        Invalidated?.Invoke(this);
    }

    // ---- Resolution scale ----

    /// <summary>
    /// Render resolution multiplier (0.25..2.0, default 1.0).
    /// The presenter upscales to the destination size.
    /// </summary>
    public float ResolutionScale
    {
        get => _resolutionScale;
        set => _resolutionScale = Math.Clamp(value, 0.25f, 2.0f);
    }
    private float _resolutionScale = 1.0f;

    /// <summary>Per-view UI scaling service used to derive scale and safe area.</summary>
    public UIScaler UIScaler { get; set; } = new(new Point(1920, 1080));

    /// <summary>Relative safe-area inset used by <see cref="UIScaler"/> for this view.</summary>
    public float UISafeAreaInset
    {
        get => _uiSafeAreaInset;
        set => _uiSafeAreaInset = Math.Clamp(value, 0.0f, 0.45f);
    }
    private float _uiSafeAreaInset = 0.05f;

    // ---- Extended hooks ----

    /// <summary>Optional custom render pipeline. Null = <see cref="DefaultViewPipeline"/>.</summary>
    public IViewRenderPipeline Pipeline { get; set; }

    /// <summary>
    /// Optional UI composition service executed by the view pipeline after world rendering.
    /// Null falls back to <see cref="DefaultUICompositionService"/>.
    /// </summary>
    public IUICompositionService UICompositionService { get; set; }

    /// <summary>
    /// Optional presenter called after the render pipeline to display the result.
    /// Null = no post-render presentation step.
    /// </summary>
    public IViewPresenter Presenter { get; set; }

    /// <summary>Optional host that owns this view's surface and handles resize/close.</summary>
    public IViewHost Host { get; set; }

    // ---- UI integration ----

    /// <summary>
    /// Per-view MGUI UI root (desktop + screen stack).
    /// Automatically created by <see cref="ViewManager"/> when this view is added
    /// and disposed when this view is removed.
    /// Null before the view is registered or after it has been disposed.
    /// </summary>
    public IUIViewRuntime UIView { get; set; }

    // ---- Post-UI overlays ----

    /// <summary>
    /// Overlays registered on this view, drawn by <see cref="DefaultUICompositionService.Compose"/>
    /// immediately after <see cref="UIView"/>'s own draw (D2, screen-effect-above-ui-tasks.md T1.1).
    /// Null until <see cref="RegisterPostUIOverlay"/> is first called.
    /// </summary>
    private List<IPostUIOverlay> _postUIOverlays;

    /// <summary>The draw order of each overlay of <see cref="_postUIOverlays"/>, index for index.</summary>
    private List<int> _postUIOverlayOrders;

    /// <summary>
    /// Post-UI overlays currently registered on this view, in registration order. Never null: an
    /// empty, shared array when none are registered, so composing this view never allocates.
    /// </summary>
    public IReadOnlyList<IPostUIOverlay> PostUIOverlays => _postUIOverlays ?? (IReadOnlyList<IPostUIOverlay>)Array.Empty<IPostUIOverlay>();

    /// <summary>
    /// Registers <paramref name="overlay"/> to be drawn after this view's UI composition. A no-op if
    /// it is already registered. The backing list is a small preallocated one (capacity 4): several
    /// overlays may target the same view, and nothing here targets a view exclusively.
    /// </summary>
    /// <param name="overlay">The overlay.</param>
    /// <param name="order">
    /// Draw order, lower first, then registration order (E19.TR-4a, D-TR4A-4). A second registration of the
    /// same overlay is ignored whatever its order.
    /// </param>
    public void RegisterPostUIOverlay(IPostUIOverlay overlay, int order = PostUIOverlayOrder.Default)
    {
        ArgumentNullException.ThrowIfNull(overlay);
        _postUIOverlays ??= new List<IPostUIOverlay>(4);
        _postUIOverlayOrders ??= new List<int>(4);
        if (_postUIOverlays.Contains(overlay))
        {
            return;
        }

        // Stable insertion: after every overlay of an order lower than or equal to this one.
        var index = _postUIOverlayOrders.Count;
        while (index > 0 && _postUIOverlayOrders[index - 1] > order)
        {
            index--;
        }

        _postUIOverlays.Insert(index, overlay);
        _postUIOverlayOrders.Insert(index, order);
    }

    /// <summary>
    /// Removes a previously registered post-UI overlay. A no-op if it was never registered.
    /// </summary>
    public void UnregisterPostUIOverlay(IPostUIOverlay overlay)
    {
        var index = _postUIOverlays?.IndexOf(overlay) ?? -1;
        if (index >= 0)
        {
            _postUIOverlays.RemoveAt(index);
            _postUIOverlayOrders.RemoveAt(index);
        }
    }

    // ---- Screen-space layers (ADR-0391) ----

    /// <summary>The screen-space layers of this view, by order then registration. Null until a layer is first registered.</summary>
    private List<IScreenLayer> _screenLayers;

    /// <summary>The order of each layer of <see cref="_screenLayers"/>, index for index.</summary>
    private List<int> _screenLayerOrders;

    /// <summary>The orders already reported as shared on this view, so each is reported once.</summary>
    private List<int> _reportedSharedScreenLayerOrders;

    private int _interfaceOrder = ScreenLayerOrder.Interface;

    /// <summary>
    /// The order of the interface (<see cref="UIView"/>) among the screen-space layers of this view (ADR-0391):
    /// <see cref="ScreenLayerOrder.Interface"/> by default. A layer of a lower order draws under the interface, a layer of a
    /// higher order above it. An order shared with a registered layer is reported once (the result is not guaranteed).
    /// </summary>
    public int InterfaceOrder
    {
        get => _interfaceOrder;
        set
        {
            _interfaceOrder = value;
            if (_screenLayerOrders != null && _screenLayerOrders.Contains(value))
            {
                ReportSharedScreenLayerOrder(value);
            }
        }
    }

    /// <summary>
    /// The screen-space layers registered on this view, in draw order (order, then registration). Never null: an empty,
    /// shared array when none are registered, so composing this view never allocates.
    /// </summary>
    public IReadOnlyList<IScreenLayer> ScreenLayers => _screenLayers ?? (IReadOnlyList<IScreenLayer>)Array.Empty<IScreenLayer>();

    /// <summary>The order the layer at <paramref name="index"/> of <see cref="ScreenLayers"/> was registered with.</summary>
    public int GetScreenLayerOrder(int index) => _screenLayerOrders[index];

    /// <summary>True, with its order, when <paramref name="layer"/> is registered on this view.</summary>
    public bool TryGetScreenLayerOrder(IScreenLayer layer, out int order)
    {
        var index = _screenLayers?.IndexOf(layer) ?? -1;
        order = index >= 0 ? _screenLayerOrders[index] : 0;
        return index >= 0;
    }

    /// <summary>
    /// The lowest order among the screen-space layers of this view, the interface included (<see cref="InterfaceOrder"/>).
    /// </summary>
    public int LowestScreenLayerOrder
    {
        get
        {
            int lowest = _interfaceOrder;
            if (_screenLayerOrders is { Count: > 0 } && _screenLayerOrders[0] < lowest)
            {
                lowest = _screenLayerOrders[0];
            }

            return lowest;
        }
    }

    /// <summary>
    /// Registers <paramref name="layer"/> as a screen-space layer of this view at <paramref name="order"/> (ADR-0391). A no-op
    /// if it is already registered, whatever its order: to change the order, unregister then register again. The backing list
    /// is a small preallocated one (capacity 4). An order already taken on this view, the interface order included, is
    /// reported once: the draw order of two layers of the same order is not guaranteed.
    /// </summary>
    public void RegisterScreenLayer(IScreenLayer layer, int order)
    {
        ArgumentNullException.ThrowIfNull(layer);
        _screenLayers ??= new List<IScreenLayer>(4);
        _screenLayerOrders ??= new List<int>(4);
        if (_screenLayers.Contains(layer))
        {
            return;
        }

        if (order == _interfaceOrder || _screenLayerOrders.Contains(order))
        {
            ReportSharedScreenLayerOrder(order);
        }

        // Stable insertion: after every layer of an order lower than or equal to this one.
        var index = _screenLayerOrders.Count;
        while (index > 0 && _screenLayerOrders[index - 1] > order)
        {
            index--;
        }

        _screenLayers.Insert(index, layer);
        _screenLayerOrders.Insert(index, order);
    }

    /// <summary>Removes a screen-space layer of this view. A no-op if it was never registered.</summary>
    public void UnregisterScreenLayer(IScreenLayer layer)
    {
        var index = _screenLayers?.IndexOf(layer) ?? -1;
        if (index >= 0)
        {
            _screenLayers.RemoveAt(index);
            _screenLayerOrders.RemoveAt(index);
        }
    }

    /// <summary>The number of orders reported as shared on this view (one warning each).</summary>
    internal int SharedScreenLayerOrderReports => _reportedSharedScreenLayerOrders?.Count ?? 0;

    private void ReportSharedScreenLayerOrder(int order)
    {
        _reportedSharedScreenLayerOrders ??= new List<int>(2);
        if (_reportedSharedScreenLayerOrders.Contains(order))
        {
            return;
        }

        _reportedSharedScreenLayerOrders.Add(order);
        Logs.WriteWarning($"[ScreenLayers] View '{Name}': two screen-space layers share the order {order}; their draw order is not guaranteed (ADR-0391). Use distinct orders.");
    }

    // ---- Debug ----

    /// <summary>Optional name for debugging purposes.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// When true, a <see cref="DebugOverlay"/> is drawn over this view each frame.
    /// Default: false.
    /// </summary>
    public bool ShowDebugOverlay { get; set; }

    /// <summary>
    /// Set once <see cref="PixelPerfectDiagnostics"/> has reported a degraded pixel-perfect
    /// contract for this view, so the warning is logged only once instead of every frame.
    /// </summary>
    internal bool PixelPerfectWarningLogged { get; set; }

    /// <summary>
    /// Set once <see cref="RenderPipeline"/> has reported that it ignores a <c>LinearHdr</c> request on this view, drawn in two
    /// resolutions with the legacy colour pipeline only (ADR-0333 D9), so the warning is logged once per view.
    /// </summary>
    internal bool LayeredLinearHdrWarningLogged { get; set; }

    /// <summary>
    /// Aggregated render statistics for the last completed render of this view.
    /// Reset by <see cref="RenderPipeline"/> before each rendered frame.
    /// </summary>
    public RenderStats RenderStats { get; } = new();

    // ---- User / editor metadata ----

    /// <summary>Raised whenever <see cref="Invalidate"/> marks the view dirty.</summary>
    public event Action<RenderView> Invalidated;

    /// <summary>
    /// Arbitrary user-defined payload attached to this view.
    /// In editor mode this holds an <c>EditorViewContext</c> instance carrying
    /// the per-view camera, gizmo, grid, axis components and input providers.
    /// Null in standalone game builds.
    /// </summary>
    public object Tag { get; set; }

    // ---- Constructor ----

    public RenderView(Scene.World.World world, CameraComponent camera, IRenderSurface surface)
    {
        World   = world;
        Camera  = camera;
        Surface = surface;
    }
}
