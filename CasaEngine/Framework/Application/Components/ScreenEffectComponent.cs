using CasaEngine.Core.Logging;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Rendering.ScreenEffects;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Application.Components;

/// <summary>
/// Drives the engine screen fade/tint overlay from the game loop.
/// </summary>
/// <remarks>
/// All the logic lives in <see cref="ScreenEffects.ScreenEffectService"/>, which knows nothing
/// about MonoGame: this component only owns the 1x1 overlay pixel and submits it through
/// <see cref="SpriteRendererComponent"/> - the same house pattern as
/// <see cref="AudioSystemComponent"/>/<see cref="Audio.AudioService"/>.
///
/// <see cref="Update"/> advances <see cref="Service"/> and chooses how the overlay reaches the screen. The quad of the scene, used
/// below the interface under a 2D camera, is queued by <see cref="Draw(GameTime)"/>, so once per drawn frame however many updates
/// ran before it (ADR-0581): it goes into <see cref="SpriteRendererComponent"/>'s sorted list, consumed at
/// <see cref="Rendering.Depth.RenderPass2D.ScreenEffects"/> on the next <c>Flush</c>. The draw order puts it before the views are
/// drawn.
///
/// While <see cref="ScreenEffectLayer.AboveUI"/>, no quad of the scene is queued: this
/// component instead registers itself as an <see cref="IPostUIOverlay"/> on the active view (D2/D3,
/// docs/tasks/archive/screen-effect-above-ui-tasks.md, T1.2), and <see cref="Draw(GraphicsDevice, RenderView, in RenderFrame)"/> submits the same
/// quad and flushes it immediately, the same out-of-pipeline pattern as
/// <see cref="Rendering.TileMapSurfaceComponent"/>'s own direct <c>Flush</c> call.
///
/// Screen-space layer (ADR-0391): while <see cref="ScreenEffectService.SortOrder"/> is set, or while the overlay is
/// <see cref="ScreenEffectLayer.BelowUI"/> under a camera that is not 2D, or under a 2D camera whose view has another
/// screen-space layer at or under <see cref="ScreenLayerOrder.Veil"/>, no quad of the scene is queued and <see cref="Update"/> registers
/// this component as an <see cref="IScreenLayer"/> of the active view instead, at <c>SortOrder ?? ScreenLayerOrder.Veil</c>.
/// The view then draws the overlay among its screen-space layers, in screen space over the rectangle of the view.
///
/// Veils (ADR-0434 D6): each <see cref="ScreenVeil"/> of the service is drawn in screen space in every view of its world, not
/// only the active one. The veils of a view that share an order share one registered layer, so their order is defined; when
/// the main overlay is a layer of that view at the same order, it draws them after itself instead.
/// </remarks>
public class ScreenEffectComponent : DrawableGameComponent, IPostUIOverlay, IScreenLayer
{
    private static readonly Rectangle PixelSource = new(0, 0, 1, 1);

    private readonly CasaEngineGame _game;
    private Texture2D _pixelTexture;
    private bool _isDisposed;

    /// <summary>
    /// The view this component is currently registered as a post-UI overlay on, or null when not
    /// registered (<see cref="ScreenEffectService.Layer"/> is <see cref="ScreenEffectLayer.BelowUI"/>,
    /// the effect is not <see cref="ScreenEffectService.Active"/>, or no active view exists yet).
    /// </summary>
    private RenderView _registeredOverlayView;

    /// <summary>The view this component is registered on as a screen-space layer, or null (ADR-0391).</summary>
    private RenderView _registeredScreenLayerView;

    /// <summary>The order this component is registered with on <see cref="_registeredScreenLayerView"/>.</summary>
    private int _registeredScreenLayerOrder;

    /// <summary>The path chosen by the last <see cref="Update"/>.</summary>
    private OverlayPath _path;

    /// <summary>True once <see cref="BeginView"/> saw <see cref="_registeredScreenLayerView"/> about to be drawn since the last <see cref="Update"/>.</summary>
    private bool _registeredViewDrawn;

    /// <summary>True once the composition of <see cref="_registeredScreenLayerView"/> called the overlay as a screen-space layer since the last <see cref="Update"/>.</summary>
    private bool _composedAsScreenLayer;

    /// <summary>True once the overlay lost because its view was drawn without composing its screen-space layers was reported.</summary>
    private bool _uncomposedOverlayReported;

    /// <summary>The layers that draw the veils, one for each view and order in use.</summary>
    private readonly List<VeilLayer> _veilLayers = [];

    /// <summary>The veil layers not in use, kept to be registered again without allocating.</summary>
    private readonly Stack<VeilLayer> _freeVeilLayers = new();

    /// <summary>How the overlay reaches the screen (ADR-0391).</summary>
    internal enum OverlayPath
    {
        /// <summary>Nothing is drawn: the overlay is not active.</summary>
        None,

        /// <summary>A world quad under the 2D camera, queued by <see cref="Draw(GameTime)"/> and drawn with the scene.</summary>
        World2D,

        /// <summary>A screen-space layer of the active view, at <c>SortOrder ?? ScreenLayerOrder.Veil</c>.</summary>
        ScreenLayer,

        /// <summary>A post-UI overlay of the active view (<see cref="ScreenEffectLayer.AboveUI"/>).</summary>
        PostUI,
    }

    public ScreenEffectComponent(Game game) : base(game)
    {
        ArgumentNullException.ThrowIfNull(game);

        _game = game as CasaEngineGame;
        Service = new ScreenEffectService();

        UpdateOrder = (int)ComponentUpdateOrder.ScreenEffects;
        DrawOrder = (int)ComponentDrawOrder.DebugManager; // before the views are drawn
        game.Components.Add(this);
    }

    /// <summary>Overlay state: colour, blend mode, active flag, ramp.</summary>
    public ScreenEffectService Service { get; }

    /// <summary>
    /// The picture the overlay draws instead of its white pixel, or null (the default) for a plain colour overlay. Set by
    /// <see cref="SetOverlayPicture"/>, removed by <see cref="ClearOverlayPicture"/>. The component does not own it.
    /// </summary>
    public Texture2D OverlayPicture { get; private set; }

    /// <summary>The rectangle of <see cref="OverlayPicture"/> the overlay stretches over the covered part of the view.</summary>
    public Rectangle OverlayPictureSource { get; private set; }

    /// <summary>
    /// Makes the overlay draw <paramref name="source"/> of <paramref name="picture"/>, stretched over the part of the view it
    /// covers and multiplied by the colour of <see cref="Service"/>, with its blend and layer (ADR-0284). A picture is a
    /// rendering setting of this component, not overlay state: <see cref="ScreenEffectService.SetOverlay(byte,byte,byte,SpriteBlendMode)"/>,
    /// the ramps and <see cref="ScreenEffectService.Clear"/> keep it until <see cref="ClearOverlayPicture"/>. The caller
    /// keeps ownership of <paramref name="picture"/> and may update its pixels between frames.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="picture"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="source"/> is empty.</exception>
    public void SetOverlayPicture(Texture2D picture, Rectangle source)
    {
        ArgumentNullException.ThrowIfNull(picture);
        if (source.Width <= 0 || source.Height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(source), source, "The source of an overlay picture is not empty.");
        }

        OverlayPicture = picture;
        OverlayPictureSource = source;
    }

    /// <summary>Makes the overlay draw its plain colour again.</summary>
    public void ClearOverlayPicture()
    {
        OverlayPicture = null;
        OverlayPictureSource = Rectangle.Empty;
    }

    public override void Update(GameTime gameTime)
    {
        Service.Update((float)gameTime.ElapsedGameTime.TotalSeconds);
        ReportUncomposedOverlay();

        var activeView = _game?.GameManager?.ViewManager?.ActiveView;
        _path = ResolvePath(activeView);

        // The veils leave the orders they no longer use before the overlay takes its own, and take theirs after it.
        ReleaseVeilLayers(activeView);
        UpdateAboveUIRegistration(activeView, _path == OverlayPath.PostUI);
        UpdateScreenLayerRegistration(activeView, _path == OverlayPath.ScreenLayer, ScreenLayerOrderOf(Service));
        RegisterVeilLayers(activeView);

        base.Update(gameTime);
    }

    public override void Draw(GameTime gameTime)
    {
        if (_path == OverlayPath.World2D && _game?.SpriteRendererComponent != null)
        {
            var activeView = _game.GameManager?.ViewManager?.ActiveView;
            var camera = activeView?.Camera as Camera2dComponent;
            var cameraPosition = ResolveOverlayCentre(camera);

            int viewportWidth;
            int viewportHeight;
            if (!TryGetCameraViewSize(camera, out viewportWidth, out viewportHeight))
            {
                // No active 2d camera (or an unsized viewport, e.g. before the first resize): fall
                // back to the raw screen size in pixels - the pre-existing behaviour, still correct
                // as long as the sizes SubmitOverlay receives are pixels on both sides (D-E9b-12).
                // The fade/tint overlay must never stop being submitted just because the camera view
                // size could not be resolved.
                viewportWidth = _game.ScreenSizeWidth;
                viewportHeight = _game.ScreenSizeHeight;
            }

            var scissorRectangle = ResolveOverlayScissor(
                activeView?.Surface, ResolveScissorRectangle(viewportWidth, viewportHeight));
            SubmitOverlay(_game.SpriteRendererComponent, cameraPosition, viewportWidth, viewportHeight, scissorRectangle: scissorRectangle);
        }

        base.Draw(gameTime);
    }

    /// <summary>
    /// Registers/unregisters this component as a post-UI overlay on the active view (D2/D3,
    /// docs/tasks/archive/screen-effect-above-ui-tasks.md, T1.2). Registered exactly while
    /// <see cref="ScreenEffectLayer.AboveUI"/> and <see cref="ScreenEffectService.Active"/> both
    /// hold; unregistered the moment either stops holding (layer flips back to
    /// <see cref="ScreenEffectLayer.BelowUI"/>, <c>Active</c> goes false - including via
    /// <see cref="ScreenEffectService.Clear"/> - or the active view itself changes).
    /// </summary>
    /// <remarks>
    /// O4 (screen-effect-above-ui-tasks.md): this component never targeted any view explicitly
    /// before T1.2 - it read <c>ActiveView</c> only for its camera. <c>ActiveView</c> is therefore
    /// also what <c>AboveUI</c> registers on, keeping the same single dependency this component
    /// already had. No allocation: registration only adds/removes this instance from the view's
    /// preallocated overlay list.
    /// </remarks>
    private void UpdateAboveUIRegistration(RenderView activeView, bool shouldBeRegistered)
    {
        if (_registeredOverlayView != null && (!shouldBeRegistered || _registeredOverlayView != activeView))
        {
            _registeredOverlayView.UnregisterPostUIOverlay(this);
            _registeredOverlayView = null;
        }

        if (shouldBeRegistered && _registeredOverlayView == null && activeView != null)
        {
            activeView.RegisterPostUIOverlay(this);
            _registeredOverlayView = activeView;
        }
    }

    /// <summary>
    /// Registers this component as a screen-space layer of the active view at <paramref name="order"/> exactly while
    /// <paramref name="shouldBeRegistered"/> (ADR-0391); unregisters it when that stops holding, when the active view changes or
    /// when the order changes, then registers it again. Registration changes with the state, never per frame.
    /// </summary>
    private void UpdateScreenLayerRegistration(RenderView activeView, bool shouldBeRegistered, int order)
    {
        if (_registeredScreenLayerView != null
            && (!shouldBeRegistered || _registeredScreenLayerView != activeView || _registeredScreenLayerOrder != order))
        {
            _registeredScreenLayerView.UnregisterScreenLayer(this);
            _registeredScreenLayerView = null;
        }

        if (shouldBeRegistered && _registeredScreenLayerView == null && activeView != null)
        {
            activeView.RegisterScreenLayer(this, order);
            _registeredScreenLayerView = activeView;
            _registeredScreenLayerOrder = order;
        }
    }

    /// <summary>The path of the overlay on <paramref name="view"/>, the active view, from the state of <see cref="Service"/>.</summary>
    private OverlayPath ResolvePath(RenderView view)
        => ResolvePath(
            Service.Active,
            Service.Layer,
            Service.SortOrder,
            view?.Camera is Camera2dComponent,
            view == null ? int.MaxValue : Math.Min(LowestOtherScreenLayerOrder(view, this), LowestVeilOrderUnderTheOverlay(view)));

    /// <summary>
    /// The path of the overlay (ADR-0391). An explicit <paramref name="sortOrder"/> makes it a screen-space layer under any
    /// camera, whatever <paramref name="layer"/>. Otherwise <see cref="ScreenEffectLayer.AboveUI"/> is a post-UI overlay, and
    /// <see cref="ScreenEffectLayer.BelowUI"/> is a screen-space layer at <see cref="ScreenLayerOrder.Veil"/> under a camera that is
    /// not 2D; under a 2D camera it keeps the world quad of the scene, unless another screen-space layer of the view (the
    /// interface included) is at or under <see cref="ScreenLayerOrder.Veil"/>, in which case it becomes a screen-space layer too,
    /// so that the order asked for holds.
    /// </summary>
    internal static OverlayPath ResolvePath(bool active, ScreenEffectLayer layer, int? sortOrder, bool cameraIs2d, int lowestOtherScreenLayerOrder)
    {
        if (!active)
        {
            return OverlayPath.None;
        }

        if (sortOrder.HasValue)
        {
            return OverlayPath.ScreenLayer;
        }

        if (layer == ScreenEffectLayer.AboveUI)
        {
            return OverlayPath.PostUI;
        }

        if (!cameraIs2d || lowestOtherScreenLayerOrder <= ScreenLayerOrder.Veil)
        {
            return OverlayPath.ScreenLayer;
        }

        return OverlayPath.World2D;
    }

    /// <summary>The order of the overlay among the screen-space layers: <see cref="ScreenEffectService.SortOrder"/>, else <see cref="ScreenLayerOrder.Veil"/>.</summary>
    internal static int ScreenLayerOrderOf(ScreenEffectService service) => service.SortOrder ?? ScreenLayerOrder.Veil;

    /// <summary>
    /// The lowest order among the screen-space layers of <paramref name="view"/>, its interface included, leaving out
    /// <paramref name="self"/>: the overlay's own registration does not decide its path. The layers of the veils are left out
    /// too (see <see cref="LowestVeilOrderUnderTheOverlay"/>). No allocation.
    /// </summary>
    internal static int LowestOtherScreenLayerOrder(RenderView view, IScreenLayer self)
    {
        int lowest = view.InterfaceOrder;
        var layers = view.ScreenLayers;
        for (int i = 0; i < layers.Count; i++)
        {
            if (!ReferenceEquals(layers[i], self) && layers[i] is not VeilLayer && view.GetScreenLayerOrder(i) < lowest)
            {
                lowest = view.GetScreenLayerOrder(i);
            }
        }

        return lowest;
    }

    /// <summary>
    /// The lowest order of the veils of <paramref name="view"/> that are under <see cref="ScreenLayerOrder.Veil"/>, or
    /// <see cref="int.MaxValue"/>. A veil at that order or above does not count: it draws after the overlay whether the overlay is
    /// a quad of the scene or a layer, so it must not change how the overlay is drawn (ADR-0434 D6).
    /// </summary>
    private int LowestVeilOrderUnderTheOverlay(RenderView view)
    {
        int lowest = int.MaxValue;
        var veils = Service.Veils;
        for (int i = 0; i < veils.Count; i++)
        {
            ScreenVeil veil = veils[i];
            if (ReferenceEquals(veil.World, view.World) && !veil.IsAboveInterface && veil.ScreenLayerOrderOrDefault < ScreenLayerOrder.Veil)
            {
                lowest = Math.Min(lowest, veil.ScreenLayerOrderOrDefault);
            }
        }

        return lowest;
    }

    /// <summary>Unregisters the veil layers no veil needs any more: veil removed or moved, view removed or given to another world.</summary>
    private void ReleaseVeilLayers(RenderView activeView)
    {
        if (_veilLayers.Count == 0)
        {
            return;
        }

        for (int i = 0; i < _veilLayers.Count; i++)
        {
            _veilLayers[i].IsNeeded = false;
        }

        VisitVeilLayers(activeView, register: false);
        for (int i = _veilLayers.Count - 1; i >= 0; i--)
        {
            VeilLayer layer = _veilLayers[i];
            if (!layer.IsNeeded)
            {
                _veilLayers.RemoveAt(i);
                layer.Unregister();
                _freeVeilLayers.Push(layer);
            }
        }
    }

    private void RegisterVeilLayers(RenderView activeView)
    {
        if (Service.Veils.Count > 0)
        {
            VisitVeilLayers(activeView, register: true);
        }
    }

    /// <summary>Goes through the layers the veils need, one for each view of their world and order, but those the overlay draws itself.</summary>
    private void VisitVeilLayers(RenderView activeView, bool register)
    {
        var views = _game?.GameManager?.ViewManager?.Views;
        if (views == null)
        {
            return;
        }

        var veils = Service.Veils;
        for (int veilIndex = 0; veilIndex < veils.Count; veilIndex++)
        {
            ScreenVeil veil = veils[veilIndex];
            bool aboveInterface = veil.IsAboveInterface;
            int order = aboveInterface ? 0 : veil.ScreenLayerOrderOrDefault;
            for (int viewIndex = 0; viewIndex < views.Count; viewIndex++)
            {
                RenderView view = views[viewIndex];
                if (!ReferenceEquals(view.World, veil.World)
                    || (ReferenceEquals(view, activeView) && OverlayDrawsVeils(aboveInterface, order)))
                {
                    continue;
                }

                VeilLayer layer = FindVeilLayer(view, aboveInterface, order);
                if (layer != null)
                {
                    layer.IsNeeded = true;
                }
                else if (register)
                {
                    layer = _freeVeilLayers.TryPop(out VeilLayer free) ? free : new VeilLayer(this);
                    layer.Register(view, aboveInterface, order);
                    _veilLayers.Add(layer);
                }
            }
        }
    }

    /// <summary>True when the main overlay is itself the layer of the active view the veils of this order draw in.</summary>
    private bool OverlayDrawsVeils(bool aboveInterface, int order)
        => aboveInterface
            ? _path == OverlayPath.PostUI
            : _path == OverlayPath.ScreenLayer && ScreenLayerOrderOf(Service) == order;

    private VeilLayer FindVeilLayer(RenderView view, bool aboveInterface, int order)
    {
        for (int i = 0; i < _veilLayers.Count; i++)
        {
            VeilLayer layer = _veilLayers[i];
            if (ReferenceEquals(layer.View, view) && layer.AboveInterface == aboveInterface && layer.Order == order)
            {
                return layer;
            }
        }

        return null;
    }

    /// <summary>
    /// Draws the veils of the world of <paramref name="view"/> that have this order, in the order they were added, in screen space
    /// over the rectangle of the view, then flushes them at once.
    /// </summary>
    private void DrawVeils(GraphicsDevice graphicsDevice, RenderView view, in RenderFrame frame, bool aboveInterface, int order)
    {
        var veils = Service.Veils;
        var renderer = _game?.SpriteRendererComponent;
        int width = frame.ViewportRect.Width;
        int height = frame.ViewportRect.Height;
        if (veils.Count == 0 || renderer == null || width <= 0 || height <= 0)
        {
            return;
        }

        int submitted = 0;
        for (int i = 0; i < veils.Count; i++)
        {
            ScreenVeil veil = veils[i];
            if (!ReferenceEquals(veil.World, view.World)
                || veil.IsAboveInterface != aboveInterface
                || (!aboveInterface && veil.ScreenLayerOrderOrDefault != order)
                || !veil.TryGetDrawColor(out Color color)
                || GetOrCreatePixelTexture() is not { } pixel)
            {
                continue;
            }

            // The rank in the sort key keeps the order of the veils: the sort of the renderer is not stable.
            renderer.DrawSprite(
                pixel,
                PixelSource,
                Point.Zero,
                new Vector2(-width / 2f, height / 2f),
                0f,
                new Vector2(width, height),
                color,
                0f,
                new RenderSortKey2D((int)RenderPass2D.ScreenEffects, 0, submitted, 0, 0, 0, 0),
                SpriteEffects.None,
                ResolveDrawScissor(graphicsDevice, in frame),
                veil.Blend,
                ignoresDepth: true);
            submitted++;
        }

        if (submitted > 0)
        {
            RenderFrame colourFrame = ResolveOverlayColourFrame(in frame);
            RenderFrame screenFrame = ResolveScreenSpaceFrame(in colourFrame, width, height);
            renderer.Flush(in screenFrame, view.RenderStats);
        }
    }

    /// <summary>
    /// <see cref="IPostUIOverlay"/> entry point: called by
    /// <see cref="DefaultUICompositionService.Compose"/> right after the view's own UI has drawn,
    /// while <see cref="ScreenEffectLayer.AboveUI"/> keeps this component registered on <paramref
    /// name="view"/>. Submits the same overlay quad <see cref="Draw(GameTime)"/> submits in
    /// <see cref="ScreenEffectLayer.BelowUI"/> mode, then flushes it immediately (D3): the
    /// out-of-pipeline pattern already used by <see cref="Rendering.TileMapSurfaceComponent"/>'s own
    /// direct <c>Flush</c> call, so nothing from this overlay is ever left queued from one frame to
    /// the next.
    /// </summary>
    /// <remarks>
    /// Under a 2D camera the quad keeps the camera centre and the camera view size, drawn through the frame of the view. Under
    /// any other camera it is drawn in screen space over the rectangle of the view (<see cref="RenderFrame.ViewportRect"/>), not
    /// the size of the window, so a split or buffered view is covered exactly (ADR-0391). After the tonemapping the colour is
    /// a display colour (<see cref="ResolveOverlayColourFrame"/>).
    /// </remarks>
    public void Draw(GraphicsDevice graphicsDevice, RenderView view, in RenderFrame frame)
    {
        DrawAboveInterface(graphicsDevice, view, in frame);
        if (ReferenceEquals(view, _registeredOverlayView))
        {
            DrawVeils(graphicsDevice, view, in frame, aboveInterface: true, 0);
        }
    }

    private void DrawAboveInterface(GraphicsDevice graphicsDevice, RenderView view, in RenderFrame frame)
    {
        var renderer = _game?.SpriteRendererComponent;
        if (renderer == null)
        {
            return;
        }

        var camera = view.Camera as Camera2dComponent;
        if (camera == null)
        {
            if (SubmitScreenSpaceOverlay(renderer, in frame, ResolveDrawScissor(graphicsDevice, in frame), out var screenFrame))
            {
                renderer.Flush(in screenFrame, view.RenderStats);
            }

            return;
        }

        var cameraPosition = ResolveOverlayCentre(camera);

        int viewportWidth;
        int viewportHeight;
        if (!TryGetCameraViewSize(camera, out viewportWidth, out viewportHeight))
        {
            viewportWidth = _game.ScreenSizeWidth;
            viewportHeight = _game.ScreenSizeHeight;
        }

        var scissorRectangle = graphicsDevice != null
            ? graphicsDevice.ScissorRectangle
            : new Rectangle(0, 0, viewportWidth, viewportHeight);

        SubmitOverlay(renderer, cameraPosition, viewportWidth, viewportHeight, scissorRectangle: scissorRectangle);

        RenderFrame colourFrame = ResolveOverlayColourFrame(in frame);
        renderer.Flush(in colourFrame, view.RenderStats);
    }

    /// <summary>
    /// <see cref="IScreenLayer"/> entry point (ADR-0391): called by the composition of the view among its screen-space layers,
    /// while <see cref="Update"/> keeps this component registered on <paramref name="view"/>. Submits the overlay in screen
    /// space over the rectangle of the view, then flushes it at once. The path chosen by <see cref="Update"/> holds for the
    /// whole frame: it is not chosen again here, so a screen-space layer that moves after <see cref="Update"/> (the 2D layer
    /// going back above the veil, for instance) never leaves a frame without the overlay. The overlay is never drawn twice:
    /// <see cref="Draw(GameTime)"/> queues it with the scene only on the world path, where this component is not registered.
    /// </summary>
    void IScreenLayer.Draw(GraphicsDevice graphicsDevice, RenderView view, in RenderFrame frame)
    {
        if (!ReferenceEquals(view, _registeredScreenLayerView))
        {
            return;
        }

        _composedAsScreenLayer = true;
        var renderer = _game?.SpriteRendererComponent;
        if (renderer == null)
        {
            return;
        }

        if (SubmitScreenSpaceOverlay(renderer, in frame, ResolveDrawScissor(graphicsDevice, in frame), out var screenFrame))
        {
            renderer.Flush(in screenFrame, view.RenderStats);
        }

        DrawVeils(graphicsDevice, view, in frame, aboveInterface: false, _registeredScreenLayerOrder);
    }

    /// <summary>
    /// Called for each view just before it is drawn (the game's <c>BeforeViewRender</c>): records that the view this overlay
    /// is a screen-space layer of is drawn this frame, so a composition that skips its screen-space layers is reported
    /// (<see cref="ReportUncomposedOverlay"/>). A view that is not drawn this frame (on demand, throttled or disabled) is not
    /// seen here and is never reported.
    /// </summary>
    internal void BeginView(RenderView view)
    {
        if (view != null && ReferenceEquals(view, _registeredScreenLayerView))
        {
            _registeredViewDrawn = true;
        }
    }

    /// <summary>True once a view was drawn with this overlay as a screen-space layer and its composition did not draw it.</summary>
    internal bool UncomposedOverlayReported => _uncomposedOverlayReported;

    /// <summary>
    /// At the start of <see cref="Update"/>, for the frame drawn since the previous one: when the view this overlay is a
    /// screen-space layer of was drawn but its composition did not call the overlay (a composition service or a view pipeline
    /// provided by the host that does not call <see cref="DefaultUICompositionService.ComposeScreen"/>), the overlay was not
    /// drawn; a warning is written once (ADR-0391). Then the record of the frame is cleared.
    /// </summary>
    private void ReportUncomposedOverlay()
    {
        if (ShouldReportUncomposedOverlay(_registeredViewDrawn, _composedAsScreenLayer, _uncomposedOverlayReported))
        {
            _uncomposedOverlayReported = true;
            Logs.WriteWarning("[ScreenEffect] A view was drawn without composing its screen-space layers: the screen effect overlay, a screen-space layer of that view, was not drawn. A composition service or a view pipeline provided by the host calls DefaultUICompositionService.ComposeScreen (ADR-0391).");
        }

        _registeredViewDrawn = false;
        _composedAsScreenLayer = false;
    }

    /// <summary>True when the view of the overlay was drawn and its composition did not call the overlay, not reported yet.</summary>
    internal static bool ShouldReportUncomposedOverlay(bool viewDrawn, bool composed, bool alreadyReported)
        => viewDrawn && !composed && !alreadyReported;

    /// <summary>
    /// Submits the overlay in screen space: the quad, the wipe band, the picture or the mask covers the rectangle of the view
    /// (<see cref="RenderFrame.ViewportRect"/>, one unit per pixel of its target), and <paramref name="screenFrame"/> is the
    /// frame that draws it there, in display colours after the tonemapping. False, with nothing submitted, for an empty view.
    /// No device is read: testable with an explicit texture.
    /// </summary>
    internal bool SubmitScreenSpaceOverlay(SpriteRendererComponent renderer, in RenderFrame frame, Rectangle scissorRectangle, out RenderFrame screenFrame, Texture2D overlayTexture = null)
    {
        int width = frame.ViewportRect.Width;
        int height = frame.ViewportRect.Height;
        if (width <= 0 || height <= 0)
        {
            screenFrame = default;
            return false;
        }

        SubmitOverlay(renderer, Vector3.Zero, width, height, overlayTexture, scissorRectangle);
        RenderFrame colourFrame = ResolveOverlayColourFrame(in frame);
        screenFrame = ResolveScreenSpaceFrame(in colourFrame, width, height);
        return true;
    }

    /// <summary>
    /// The frame whose colour settings draw the overlay. When the view was composed after the tonemapping
    /// (<see cref="RenderFrame.ComposedAfterTonemap"/>), the destination holds display colours: the overlay colour is not
    /// decoded to linear light (<c>LinearColorActive</c> false). Otherwise the frame is kept, so a view composed in the HDR
    /// target (a pipeline without a scene phase) keeps the linear colour of its scene and is tonemapped with it.
    /// </summary>
    internal static RenderFrame ResolveOverlayColourFrame(in RenderFrame frame)
        => frame.ComposedAfterTonemap && frame.Environment.LinearColorActive
            ? frame with { Environment = frame.Environment with { LinearColorActive = false } }
            : frame;

    /// <summary>The scissor at draw time: the device's, as the post-UI overlay already does; the view rectangle without a device.</summary>
    private static Rectangle ResolveDrawScissor(GraphicsDevice graphicsDevice, in RenderFrame frame)
        => graphicsDevice != null ? graphicsDevice.ScissorRectangle : frame.ViewportRect;

    /// <summary>
    /// The frame that draws the overlay quad of a view without a 2d camera: an orthographic projection of
    /// <paramref name="viewportWidth"/> x <paramref name="viewportHeight"/> world units seen from
    /// <see cref="Camera2dComponent.DefaultDistance"/> in front of the origin, so the quad that <see cref="SubmitOverlay"/>
    /// centres on the origin fills the viewport whatever the camera of the view. The viewport, environment, lighting and
    /// shadows of <paramref name="frame"/> are kept.
    /// </summary>
    internal static RenderFrame ResolveScreenSpaceFrame(in RenderFrame frame, int viewportWidth, int viewportHeight)
    {
        Vector3 eye = new Vector3(0f, 0f, Camera2dComponent.DefaultDistance);
        Matrix view = Matrix.CreateLookAt(eye, Vector3.Zero, Vector3.Up);
        Matrix projection = Matrix.CreateOrthographic(viewportWidth, viewportHeight, 1f, 2f * Camera2dComponent.DefaultDistance);
        return new RenderFrame(view, projection, eye, frame.ViewportRect, frame.Environment, frame.Lighting, frame.Shadows)
        {
            Ibl = frame.Ibl,
            SceneDepth = frame.SceneDepth,
        };
    }

    /// <summary>
    /// Pure seam (D-E9b-12): the camera's view size in world units - <c>(Viewport.Width / Zoom,
    /// Viewport.Height / Zoom)</c> - for a non-null <paramref name="camera"/> with a non-empty
    /// viewport (Alundra: 320x236); <see langword="false"/> for a null camera or an empty viewport
    /// (e.g. no active view yet). Neither this method nor <see cref="Draw(GameTime)"/>'s use of it reads
    /// <c>_game</c> or any device - testable with a bare <see cref="Camera2dComponent"/> and no game
    /// at all.
    /// </summary>
    internal static Vector3 ResolveOverlayCentre(Camera2dComponent camera)
    {
        if (camera == null)
        {
            return Vector3.Zero;
        }

        //  The point the camera is centred on (ADR-0150): its world position, the default distance in front of it.
        Vector3 position = camera.WorldMatrixNoScale.Translation;
        return new Vector3(position.X, position.Y, position.Z - Camera2dComponent.DefaultDistance);
    }

    internal static bool TryGetCameraViewSize(Camera2dComponent camera, out int width, out int height)
    {
        if (camera == null || camera.Viewport.Width <= 0 || camera.Viewport.Height <= 0)
        {
            width = 0;
            height = 0;
            return false;
        }

        width = (int)(camera.Viewport.Width / camera.Zoom);
        height = (int)(camera.Viewport.Height / camera.Zoom);
        return true;
    }

    /// <summary>
    /// The scissor of the below-UI overlay, resolved in <see cref="Draw(GameTime)"/>, outside any render pass. A view that renders
    /// into a target, as a buffered virtual resolution does (ADR-0087), is bounded by its target. The device scissor
    /// read at that time belongs to the back buffer, and would cut the overlay in a window smaller than the target.
    /// A back-buffer view keeps <paramref name="deviceScissor"/>, as before.
    /// </summary>
    internal static Rectangle ResolveOverlayScissor(IRenderSurface activeSurface, Rectangle deviceScissor)
        => activeSurface is { IsBackBuffer: false } ? activeSurface.ViewportRect : deviceScissor;

    private Rectangle ResolveScissorRectangle(int viewportWidth, int viewportHeight)
    {
        GraphicsDevice graphicsDevice;
        try
        {
            // Same guard as GetOrCreatePixelTexture: a headless/partially-constructed Game can throw
            // from the GraphicsDevice getter itself rather than returning null.
            graphicsDevice = _game?.GraphicsDevice;
        }
        catch (Exception)
        {
            graphicsDevice = null;
        }

        return graphicsDevice?.ScissorRectangle ?? new Rectangle(0, 0, viewportWidth, viewportHeight);
    }

    /// <summary>
    /// Submits the full-viewport overlay quad, if <see cref="Service"/> is active. Every input is
    /// caller-supplied - no <see cref="GraphicsDevice"/>, no <c>ScreenSizeWidth</c>/<c>Height</c>, no
    /// <c>ActiveView</c> is read here - so this method is exercisable with no device at all, by
    /// passing an explicit <paramref name="overlayTexture"/>. When <paramref name="overlayTexture"/>
    /// is null, the component's own 1x1 pixel is used, lazily created against the live
    /// <see cref="GraphicsDevice"/> (bypassed - nothing is submitted - if none is available).
    /// An <see cref="OverlayPicture"/> takes the place of both, its <see cref="OverlayPictureSource"/>
    /// stretched over the covered area. While the service has a <see cref="ScreenEffectService.Mask"/>, the veil is drawn
    /// through it instead, stretched over the whole view (ADR-0343), and the picture and the texture are not used; a mask
    /// without a texture submits nothing.
    /// </summary>
    /// <remarks>
    /// The placement formula mirrors the DLL's <c>BackdropRenderer.Draw</c> tint block exactly: a
    /// quad scaled to the full viewport, positioned at <c>cameraPosition - halfViewport</c> with the Y
    /// flip this engine's 2D world (+Y up) needs against screen space (+Y down), so it cancels the
    /// active camera's own view transform and always covers the screen regardless of where the
    /// camera is.
    ///
    /// The overlay is submitted with <c>ignoresDepth: true</c> (ADR-0034): a full-screen
    /// veil must darken every pixel regardless of what world sprite already wrote its depth there,
    /// not just the pixels farther from the camera than the nearest opaque sprite.
    /// </remarks>
    public void SubmitOverlay(SpriteRendererComponent renderer, Vector3 cameraPosition, int viewportWidth, int viewportHeight, Texture2D overlayTexture = null, Rectangle? scissorRectangle = null)
    {
        if (!Service.Active || renderer == null || viewportWidth <= 0 || viewportHeight <= 0)
        {
            return;
        }

        if (Service.Mask != null)
        {
            SubmitMaskedOverlay(renderer, cameraPosition, viewportWidth, viewportHeight, scissorRectangle);
            return;
        }

        var texture = OverlayPicture ?? overlayTexture ?? GetOrCreatePixelTexture();
        var source = OverlayPicture != null ? OverlayPictureSource : PixelSource;
        if (texture == null)
        {
            return;
        }

        if (!Service.GetCoveredArea(viewportWidth, viewportHeight, out var coveredX, out var coveredY, out var coveredWidth, out var coveredHeight))
        {
            return;
        }

        var halfWidth = viewportWidth / 2f;
        var halfHeight = viewportHeight / 2f;
        // World Y points up and the quad extends down from its position, while the covered area is
        // measured down from the top of the view.
        var worldPosition = new Vector2(cameraPosition.X - halfWidth + coveredX, cameraPosition.Y + halfHeight - coveredY);
        var color = new Color(Service.R, Service.G, Service.B, Service.A);
        var sortKey = new RenderSortKey2D((int)RenderPass2D.ScreenEffects, 0, 0, 0, 0, 0, 0);
        var resolvedScissorRectangle = scissorRectangle ?? new Rectangle(0, 0, viewportWidth, viewportHeight);

        renderer.DrawSprite(
            texture,
            source,
            Point.Zero,
            worldPosition,
            0f,
            new Vector2(coveredWidth / (float)source.Width, coveredHeight / (float)source.Height),
            color,
            cameraPosition.Z,
            sortKey,
            SpriteEffects.None,
            resolvedScissorRectangle,
            Service.Blend,
            ignoresDepth: true);
    }

    // ADR-0343: the source of the mask stretched over the whole view, placed like the plain veil.
    private void SubmitMaskedOverlay(SpriteRendererComponent renderer, Vector3 cameraPosition, int viewportWidth, int viewportHeight, Rectangle? scissorRectangle)
    {
        var mask = Service.Mask;
        if (mask.Texture == null || mask.Texture.IsDisposed)
        {
            return;
        }

        var source = mask.Source;
        var worldPosition = new Vector2(cameraPosition.X - (viewportWidth / 2f), cameraPosition.Y + (viewportHeight / 2f));
        var sortKey = new RenderSortKey2D((int)RenderPass2D.ScreenEffects, 0, 0, 0, 0, 0, 0);

        renderer.DrawScreenTransitionMask(
            mask,
            Service.Coverage,
            Service.MaskSoftness,
            Service.MaskInvert,
            worldPosition,
            new Vector2(viewportWidth / (float)source.Width, viewportHeight / (float)source.Height),
            new Color(Service.R, Service.G, Service.B, Service.A),
            cameraPosition.Z,
            sortKey,
            scissorRectangle ?? new Rectangle(0, 0, viewportWidth, viewportHeight),
            Service.Blend);
    }

    private Texture2D GetOrCreatePixelTexture()
    {
        if (_pixelTexture != null)
        {
            return _pixelTexture;
        }

        GraphicsDevice graphicsDevice;
        try
        {
            // Guards against more than a null _game: a headless/partially-constructed Game (as used
            // by this component's own unit tests) can throw from the GraphicsDevice getter itself
            // rather than returning null - either way, no device means bypass, never an exception.
            graphicsDevice = _game?.GraphicsDevice;
        }
        catch (Exception)
        {
            return null;
        }

        if (graphicsDevice == null)
        {
            return null;
        }

        _pixelTexture = new Texture2D(graphicsDevice, 1, 1, false, SurfaceFormat.Color);
        _pixelTexture.SetData(new[] { Color.White });
        return _pixelTexture;
    }

    protected override void Dispose(bool disposing)
    {
        try
        {
            if (disposing && !_isDisposed)
            {
                _pixelTexture?.Dispose();
                _pixelTexture = null;

                // Never leave a dangling overlay registration on the view once this component is
                // gone: RenderView.PostUIOverlays would otherwise still hold and call into it.
                _registeredOverlayView?.UnregisterPostUIOverlay(this);
                _registeredOverlayView = null;
                _registeredScreenLayerView?.UnregisterScreenLayer(this);
                _registeredScreenLayerView = null;
                foreach (VeilLayer layer in _veilLayers)
                {
                    layer.Unregister();
                }

                _veilLayers.Clear();

                _isDisposed = true;
            }
        }
        finally
        {
            base.Dispose(disposing);
        }
    }

    /// <summary>
    /// The veils of one view that share an order (ADR-0434 D6): one registration, so that their order does not depend on the view.
    /// Reused from one registration to the next.
    /// </summary>
    private sealed class VeilLayer(ScreenEffectComponent owner) : IScreenLayer, IPostUIOverlay
    {
        public RenderView View { get; private set; }

        public bool AboveInterface { get; private set; }

        public int Order { get; private set; }

        /// <summary>Used by <see cref="ReleaseVeilLayers"/> only.</summary>
        public bool IsNeeded { get; set; }

        public void Register(RenderView view, bool aboveInterface, int order)
        {
            View = view;
            AboveInterface = aboveInterface;
            Order = order;
            if (aboveInterface)
            {
                view.RegisterPostUIOverlay(this);
            }
            else
            {
                view.RegisterScreenLayer(this, order);
            }
        }

        public void Unregister()
        {
            View.UnregisterPostUIOverlay(this);
            View.UnregisterScreenLayer(this);
            View = null;
        }

        public void Draw(GraphicsDevice graphicsDevice, RenderView view, in RenderFrame frame)
            => owner.DrawVeils(graphicsDevice, view, in frame, AboveInterface, Order);
    }
}
