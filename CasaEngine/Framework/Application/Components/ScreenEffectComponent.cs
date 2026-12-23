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
/// Submission happens from this component's own <see cref="Update"/> while
/// <see cref="ScreenEffectService.Layer"/> is <see cref="ScreenEffectLayer.BelowUI"/> (the default),
/// not <c>Draw</c>: <c>CasaEngineGame.Update</c> runs <c>GameManager.UpdateWorld</c> (where the game
/// DLL pushes this frame's fade/tint state to <see cref="Service"/>) before every
/// <c>GameComponent.Update</c>, so by the time this component runs, the state for the frame is
/// already final. Submitting queues one quad into <see cref="SpriteRendererComponent"/>'s sorted
/// list, consumed at <see cref="Rendering.Depth.RenderPass2D.ScreenEffects"/> on the next
/// <c>Flush</c>.
///
/// While <see cref="ScreenEffectLayer.AboveUI"/>, <see cref="Update"/> submits nothing: this
/// component instead registers itself as an <see cref="IPostUIOverlay"/> on the active view (D2/D3,
/// docs/tasks/archive/screen-effect-above-ui-tasks.md, T1.2), and <see cref="Draw"/> submits the same
/// quad and flushes it immediately, the same out-of-pipeline pattern as
/// <see cref="Rendering.TileMapSurfaceComponent"/>'s own direct <c>Flush</c> call.
/// </remarks>
public class ScreenEffectComponent : GameComponent, IPostUIOverlay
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

    public ScreenEffectComponent(Game game) : base(game)
    {
        ArgumentNullException.ThrowIfNull(game);

        _game = game as CasaEngineGame;
        Service = new ScreenEffectService();

        UpdateOrder = (int)ComponentUpdateOrder.ScreenEffects;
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

        UpdateAboveUIRegistration();

        if (Service.Layer == ScreenEffectLayer.BelowUI && _game?.SpriteRendererComponent != null)
        {
            var camera = _game.GameManager?.ViewManager?.ActiveView?.Camera as Camera2dComponent;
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
                _game.GameManager?.ViewManager?.ActiveView?.Surface, ResolveScissorRectangle(viewportWidth, viewportHeight));
            SubmitOverlay(_game.SpriteRendererComponent, cameraPosition, viewportWidth, viewportHeight, scissorRectangle: scissorRectangle);
        }

        base.Update(gameTime);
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
    private void UpdateAboveUIRegistration()
    {
        var activeView = _game?.GameManager?.ViewManager?.ActiveView;
        var shouldBeRegistered = Service.Layer == ScreenEffectLayer.AboveUI && Service.Active;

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
    /// <see cref="IPostUIOverlay"/> entry point: called by
    /// <see cref="DefaultUICompositionService.Compose"/> right after the view's own UI has drawn,
    /// while <see cref="ScreenEffectLayer.AboveUI"/> keeps this component registered on <paramref
    /// name="view"/>. Submits the same overlay quad <see cref="Update"/> submits in
    /// <see cref="ScreenEffectLayer.BelowUI"/> mode, then flushes it immediately (D3): the
    /// out-of-pipeline pattern already used by <see cref="Rendering.TileMapSurfaceComponent"/>'s own
    /// direct <c>Flush</c> call, so nothing from this overlay is ever left queued from one frame to
    /// the next.
    /// </summary>
    public void Draw(GraphicsDevice graphicsDevice, RenderView view, in RenderFrame frame)
    {
        var renderer = _game?.SpriteRendererComponent;
        if (renderer == null)
        {
            return;
        }

        var camera = view.Camera as Camera2dComponent;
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

        if (camera == null)
        {
            //  A view without a 2d camera (a perspective camera, for instance) would project the quad through its own
            //  matrices and cover only a part of the screen: the quad is drawn through a frame that maps it to the viewport.
            RenderFrame screenFrame = ResolveScreenSpaceFrame(in frame, viewportWidth, viewportHeight);
            renderer.Flush(in screenFrame, view.RenderStats);
            return;
        }

        renderer.Flush(in frame, view.RenderStats);
    }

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
    /// (e.g. no active view yet). Neither this method nor <see cref="Update"/>'s use of it reads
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
    /// The scissor of the below-UI overlay, resolved in <see cref="Update"/>, outside any render pass. A view that renders
    /// into a target, as a buffered virtual resolution does (ADR-0087), is bounded by its target. The device scissor
    /// read at update time belongs to the back buffer, and would cut the overlay in a window smaller than the target.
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

                _isDisposed = true;
            }
        }
        finally
        {
            base.Dispose(disposing);
        }
    }
}
