using CasaEngine.Framework.Application;
using CasaEngine.Framework.Configuration.Project;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Application;

/// <summary>
/// The runtime side of a buffered view (ADR-0087) that needs no graphics device: after a window resize the camera goes
/// back to the virtual viewport at zoom 1 and the presenter follows the window; the target the default view owns is
/// released when the view is removed, including by <see cref="ViewManager.Clear"/> on a world change, and nothing else is.
/// </summary>
public class BufferedViewRuntimeTests
{
    private sealed class OwnedSurface : IRenderSurface, IDisposable
    {
        public bool IsDisposed { get; private set; }

        public bool IsBackBuffer => false;

        public Rectangle ViewportRect => new(0, 0, 640, 480);

        public RenderTarget2D RenderTarget => null;

        public void Apply(GraphicsDevice graphicsDevice)
        {
        }

        public void Restore(GraphicsDevice graphicsDevice)
        {
        }

        public void Dispose() => IsDisposed = true;
    }

    private static RenderView AddBufferedView(ViewManager viewManager, Camera2dComponent camera, VirtualResolutionPresenter presenter, IRenderSurface surface)
    {
        var id = viewManager.CreateView(new ViewDefinition
        {
            World = new World(),
            Camera = camera,
            Surface = surface,
            Presenter = presenter,
            Name = "Default view",
        });
        Assert.True(viewManager.TryGetView(id, out var view));
        return view;
    }

    [Fact]
    public void AResize_PutsTheCameraBackToTheVirtualViewportAtZoomOne_AndMovesThePresentation()
    {
        var surface = new OwnedSurface();
        var presenter = new VirtualResolutionPresenter(surface, VirtualResolutionMode.BufferedFit, 640, 480, 1200, 720);
        var camera = new Camera2dComponent();
        var viewManager = new ViewManager();
        AddBufferedView(viewManager, camera, presenter, surface);

        // What World.OnScreenResized does just before: every camera to the window.
        camera.OnScreenResized(1280, 720);
        camera.Zoom = 3f;

        bool handled = VirtualResolutionRuntime.TryResizeBufferedView(viewManager.Views, 1280, 720);

        Assert.True(handled);
        Assert.Equal(640, camera.Viewport.Width);
        Assert.Equal(480, camera.Viewport.Height);
        Assert.Equal(1f, camera.Zoom);
        Assert.Equal(new Rectangle(160, 0, 960, 720), presenter.PresentedRect);
        Assert.Equal(new Rectangle(0, 0, 640, 480), surface.ViewportRect);
    }

    [Fact]
    public void AResize_OfAnIntegerFitView_IsNotHandledHere()
    {
        var viewManager = new ViewManager();
        DefaultRuntimeViewBootstrapper.CreateDefaultView(
            new World(), viewManager, new Camera2dComponent(), 1200, 720, new VirtualResolutionSettings { Width = 400, Height = 240 });

        Assert.False(VirtualResolutionRuntime.TryResizeBufferedView(viewManager.Views, 1280, 720));
    }

    [Fact]
    public void RemovingTheView_ReleasesTheOwnedTarget()
    {
        var surface = new OwnedSurface();
        var presenter = new VirtualResolutionPresenter(surface, VirtualResolutionMode.BufferedIntegerFit, 640, 480, 1200, 720);
        var viewManager = new ViewManager();
        viewManager.ViewRemoved += VirtualResolutionRuntime.ReleaseOwnedPresentation;
        var view = AddBufferedView(viewManager, new Camera2dComponent(), presenter, surface);

        viewManager.Remove(view);

        Assert.True(presenter.IsDisposed);
        Assert.True(surface.IsDisposed);
    }

    [Fact]
    public void AWorldChange_ReleasesTheOldTarget_AndKeepsOnlyTheNewOne()
    {
        var viewManager = new ViewManager();
        viewManager.ViewRemoved += VirtualResolutionRuntime.ReleaseOwnedPresentation;

        var firstSurface = new OwnedSurface();
        var first = new VirtualResolutionPresenter(firstSurface, VirtualResolutionMode.BufferedFit, 640, 480, 1200, 720);
        AddBufferedView(viewManager, new Camera2dComponent(), first, firstSurface);

        // GameManager.UpdateWorld clears the views before the next world builds its own.
        viewManager.Clear();
        var secondSurface = new OwnedSurface();
        var second = new VirtualResolutionPresenter(secondSurface, VirtualResolutionMode.BufferedIntegerFit, 320, 240, 1200, 720);
        AddBufferedView(viewManager, new Camera2dComponent(), second, secondSurface);

        Assert.True(firstSurface.IsDisposed);
        Assert.False(secondSurface.IsDisposed);
        Assert.False(second.IsDisposed);
    }

    [Fact]
    public void RemovingAViewWithoutABufferedPresenter_ReleasesNothing()
    {
        var viewManager = new ViewManager();
        viewManager.ViewRemoved += VirtualResolutionRuntime.ReleaseOwnedPresentation;
        var surface = new OwnedSurface();
        var id = viewManager.CreateView(new ViewDefinition
        {
            World = new World(),
            Camera = new Camera2dComponent(),
            Surface = surface,
            Name = "Custom view",
        });

        Assert.True(viewManager.TryGetView(id, out var view));
        viewManager.Remove(view);

        Assert.False(surface.IsDisposed);
    }

    [Fact]
    public void ThePresenter_RefusesTheDirectMode()
    {
        Assert.Throws<ArgumentException>(() =>
            new VirtualResolutionPresenter(null, VirtualResolutionMode.IntegerFit, 400, 240, 1200, 720));
    }

    [Fact]
    public void NativeFit_IsBuffered_AndPresentsLikeBufferedFit()
    {
        Assert.True(VirtualResolutionMode.NativeFit.IsBuffered());
        Assert.Equal(
            VirtualResolutionLayout.ComputePresentation(1092, 720, 320, 240, VirtualResolutionMode.BufferedFit),
            VirtualResolutionLayout.ComputePresentation(1092, 720, 320, 240, VirtualResolutionMode.NativeFit));
    }

    [Fact]
    public void ANativeFitPresenter_HasATargetOfThePresentedSize_AndMapsTheWindowOneToOne()
    {
        var presenter = new VirtualResolutionPresenter(null, VirtualResolutionMode.NativeFit, 320, 240, 1920, 1080);

        Assert.Equal(new Rectangle(240, 0, 1440, 1080), presenter.PresentedRect);
        Assert.Equal(1440, presenter.TargetWidth);
        Assert.Equal(1080, presenter.TargetHeight);
        Assert.Equal(320, presenter.VirtualWidth);
        Assert.Equal(new Point(10, 20), presenter.WindowToVirtualPixel(new Point(250, 20)));

        presenter.Resize(1092, 720);
        Assert.Equal(960, presenter.TargetWidth);
        Assert.Equal(720, presenter.TargetHeight);
    }

    // ADR-0333 D3 and D8: the native target has the presented size at the whole factor of BufferedIntegerFit and follows the
    // window, the window maps 1:1 to it, and the factor from virtual to native pixels is exact.
    [Theory]
    [InlineData(320, 224, 320, 224, 1, 0, 0)]
    [InlineData(800, 600, 320, 224, 2, 80, 76)]
    [InlineData(1280, 896, 320, 224, 4, 0, 0)]
    [InlineData(1300, 1000, 320, 224, 4, 10, 52)]
    [InlineData(200, 100, 320, 224, 1, -60, -62)]
    public void ALayeredPresenter_HasANativeTargetAtTheWholeFactor(
        int windowWidth, int windowHeight, int virtualWidth, int virtualHeight, int factor, int x, int y)
    {
        var presenter = new VirtualResolutionPresenter(
            null, VirtualResolutionMode.LayeredIntegerFit, virtualWidth, virtualHeight, windowWidth, windowHeight);

        Assert.Equal(new Rectangle(x, y, virtualWidth * factor, virtualHeight * factor), presenter.PresentedRect);
        Assert.Equal(virtualWidth * factor, presenter.TargetWidth);
        Assert.Equal(virtualHeight * factor, presenter.TargetHeight);
        Assert.Equal(factor, presenter.LayeredScale);
        Assert.Equal(new Point(5, 7), presenter.WindowToVirtualPixel(new Point(x + 5, y + 7)));
        Assert.Null(presenter.LayeredTargets);
    }

    [Fact]
    public void ALayeredPresenter_FollowsTheWindow_AndOtherModesHaveAFactorOfOne()
    {
        var presenter = new VirtualResolutionPresenter(null, VirtualResolutionMode.LayeredIntegerFit, 320, 224, 1280, 896);
        presenter.Resize(700, 500);

        Assert.Equal(2, presenter.LayeredScale);
        Assert.Equal(640, presenter.TargetWidth);
        Assert.Equal(448, presenter.TargetHeight);
        Assert.Equal(1, new VirtualResolutionPresenter(null, VirtualResolutionMode.BufferedIntegerFit, 320, 224, 1280, 896).LayeredScale);
    }

    [Fact]
    public void ALayeredView_FramesAPerspectiveCameraOnTheNativeTarget_AfterAResize()
    {
        var surface = new OwnedSurface();
        var presenter = new VirtualResolutionPresenter(surface, VirtualResolutionMode.LayeredIntegerFit, 320, 224, 1280, 896);
        var camera = new PerspectiveCameraComponent();
        var viewManager = new ViewManager();
        viewManager.CreateView(new ViewDefinition
        {
            World = new World(),
            Camera = camera,
            Surface = surface,
            Presenter = presenter,
            Name = "Default view",
        });

        camera.OnScreenResized(700, 500);
        Assert.True(VirtualResolutionRuntime.TryResizeBufferedView(viewManager.Views, 700, 500));

        Assert.Equal(640, camera.Viewport.Width);
        Assert.Equal(448, camera.Viewport.Height);
    }

    [Fact]
    public void ALayeredView_RefusesACameraThatIsNotPerspective()
    {
        var presenter = new VirtualResolutionPresenter(null, VirtualResolutionMode.LayeredIntegerFit, 320, 224, 1280, 896);
        var camera = new Camera2dComponent();

        var error = Assert.Throws<InvalidOperationException>(() => VirtualResolutionRuntime.FrameBufferedCamera(camera, presenter));

        // The world is named from the camera's entity; a camera outside any world names none.
        Assert.Contains("World '(none)'", error.Message);
        Assert.Contains("LayeredIntegerFit", error.Message);
        Assert.Contains(nameof(PerspectiveCameraComponent), error.Message);

        // Another buffered mode keeps any camera.
        VirtualResolutionRuntime.FrameBufferedCamera(camera, new VirtualResolutionPresenter(null, VirtualResolutionMode.NativeFit, 320, 224, 1280, 896));
    }

    // ADR-0333 D9: a LinearHdr request on a layered view (an environment override at run time) is ignored, with one warning.
    [Theory]
    [InlineData(VirtualResolutionMode.LayeredIntegerFit, CasaEngine.Framework.Rendering.Environment.ColorPipelineMode.Legacy, true)]
    [InlineData(VirtualResolutionMode.NativeFit, CasaEngine.Framework.Rendering.Environment.ColorPipelineMode.LinearHdr, false)]
    public void ALayeredView_IgnoresALinearHdrRequest(
        VirtualResolutionMode mode, CasaEngine.Framework.Rendering.Environment.ColorPipelineMode expected, bool warned)
    {
        var environment = new CasaEngine.Framework.Rendering.Environment.WorldEnvironmentSettings();
        environment.ColorPipeline.Mode = CasaEngine.Framework.Rendering.Environment.ColorPipelineMode.LinearHdr;
        var view = new RenderView(new World(), new PerspectiveCameraComponent(), new OwnedSurface())
        {
            Presenter = new VirtualResolutionPresenter(null, mode, 320, 224, 1280, 896),
            EnvironmentOverride = environment,
        };

        Assert.Equal(expected, RenderPipeline.ResolveColorPipelineMode(view));
        Assert.Equal(expected, RenderPipeline.ResolveColorPipelineMode(view));
        Assert.Equal(warned, view.LayeredLinearHdrWarningLogged);
    }

    [Fact]
    public void ABufferedFitPresenter_KeepsATargetOfTheVirtualSize()
    {
        var presenter = new VirtualResolutionPresenter(null, VirtualResolutionMode.BufferedFit, 320, 240, 1920, 1080);

        Assert.Equal(320, presenter.TargetWidth);
        Assert.Equal(240, presenter.TargetHeight);
    }
}
