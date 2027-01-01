using CasaEngine.Framework.Configuration.Project;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Rendering;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Application;

/// <summary>
/// Creates the default full-screen backbuffer view used by the runtime when no custom views were registered.
/// </summary>
public sealed class DefaultRuntimeViewBootstrapper : IRuntimeViewBootstrapper
{
    public static DefaultRuntimeViewBootstrapper Instance { get; } = new();

    private DefaultRuntimeViewBootstrapper()
    {
    }

    public void BootstrapViews(CasaEngineGame game, Scene.World.World world, ViewManager viewManager)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(viewManager);

        BootstrapViews(
            world, viewManager, game.ScreenSizeWidth, game.ScreenSizeHeight, game.ActiveVirtualResolution, game.GraphicsDevice);
    }

    /// <summary>
    /// <see cref="BootstrapViews(CasaEngineGame, Scene.World.World, ViewManager)"/> with what it reads from the game given
    /// as parameters: the window size and the virtual resolution in force. Used by the tests, and by the resume of a world
    /// (ADR-0293), which are not given a running game. Nothing is built when <paramref name="viewManager"/> already has a view.
    /// </summary>
    /// <param name="graphicsDevice">Needed only by a buffered virtual resolution mode, which creates a render target.</param>
    internal void BootstrapViews(
        Scene.World.World world,
        ViewManager viewManager,
        int windowWidth,
        int windowHeight,
        VirtualResolutionSettings virtualResolution,
        GraphicsDevice graphicsDevice = null)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(viewManager);

        if (viewManager.Views.Count > 0)
        {
            return;
        }

        var camera = FindStartCamera(world) ?? world.CreateDefaultCamera();

        CreateDefaultView(world, viewManager, camera, windowWidth, windowHeight, virtualResolution, graphicsDevice);
    }

    /// <summary>The camera a world starts with: an active one, of a root entity first, else of any entity. Null without one.</summary>
    public static CameraComponent FindStartCamera(Scene.World.World world)
        => world.Entities.Select(static entity => entity.GetComponent<CameraComponent>())
            .FirstOrDefault(static camera => camera is { IsActiveInWorld: true })
           ?? ActiveCameraSearch.FindFirstActiveCamera(world);

    /// <summary>
    /// Creates the default view over the layout area of <paramref name="viewManager"/> (the whole window unless it has
    /// layout insets, ADR-0070), or -- with a virtual resolution -- over its integer-fit image (ADR-0048), the camera
    /// framing exactly the virtual resolution. With a buffered mode (ADR-0087) the view renders into a target of the
    /// virtual size instead, its camera at zoom 1, and a <see cref="VirtualResolutionPresenter"/> that owns the target
    /// shows it in the window. Fitted before the view is registered so the UI runtime created on registration already
    /// sees the final rectangle.
    /// </summary>
    /// <param name="graphicsDevice">Needed only by a buffered mode, which creates a render target.</param>
    internal static ViewId CreateDefaultView(
        Scene.World.World world,
        ViewManager viewManager,
        CameraComponent camera,
        int windowWidth,
        int windowHeight,
        VirtualResolutionSettings virtualResolution,
        GraphicsDevice graphicsDevice = null)
    {
        var layoutArea = viewManager.GetLayoutArea(windowWidth, windowHeight);

        if (virtualResolution != null && virtualResolution.Mode.IsBuffered())
        {
            VirtualResolutionRuntime.ThrowIfLayoutAreaIsNotTheWindow(layoutArea, windowWidth, windowHeight);
            ArgumentNullException.ThrowIfNull(graphicsDevice);

            // NativeFit (ADR-0300) and LayeredIntegerFit (ADR-0333): the target has the presented size from the start; the
            // presenter keeps it so. LayeredIntegerFit also draws its 2D layers into targets of the virtual size.
            bool layered = virtualResolution.Mode == VirtualResolutionMode.LayeredIntegerFit;
            var targetSize = virtualResolution.Mode == VirtualResolutionMode.NativeFit || layered
                ? VirtualResolutionLayout.ComputePresentation(
                    windowWidth, windowHeight, virtualResolution.Width, virtualResolution.Height, virtualResolution.Mode).Size
                : new Point(virtualResolution.Width, virtualResolution.Height);

            // The camera is checked before any target is created, so a refused camera leaks nothing.
            if (camera != null)
            {
                VirtualResolutionRuntime.ThrowIfLayeredCameraIsNotPerspective(camera, virtualResolution.Mode);
            }

            var target = new RenderTargetSurface(graphicsDevice, targetSize.X, targetSize.Y);
            var layeredTargets = layered
                ? new LayeredViewTargets(graphicsDevice, virtualResolution.Width, virtualResolution.Height)
                : null;
            var presenter = new VirtualResolutionPresenter(
                target, virtualResolution.Mode, virtualResolution.Width, virtualResolution.Height, windowWidth, windowHeight,
                layeredTargets);
            VirtualResolutionRuntime.FrameBufferedCamera(camera, presenter);

            return viewManager.CreateView(new ViewDefinition
            {
                World = world,
                Camera = camera,
                Surface = target,
                Presenter = presenter,
                Pipeline = layered ? new LayeredViewPipeline() : null,
                Name = "Default view",
                ClearColor = Color.CornflowerBlue,
            });
        }

        var surface = new BackBufferSurface(layoutArea);
        if (virtualResolution != null)
        {
            VirtualResolutionRuntime.ThrowIfLayoutAreaIsNotTheWindow(layoutArea, windowWidth, windowHeight);
            VirtualResolutionLayout.Apply(surface, camera, windowWidth, windowHeight, virtualResolution);
        }
        else if (layoutArea != new Rectangle(0, 0, windowWidth, windowHeight))
        {
            // The world sized the camera to the window; the view only gets the area.
            camera.OnScreenResized(layoutArea.Width, layoutArea.Height);
        }

        return viewManager.CreateView(new ViewDefinition
        {
            World = world,
            Camera = camera,
            Surface = surface,
            Name = "Default view",
            ClearColor = Color.CornflowerBlue,
        });
    }
}