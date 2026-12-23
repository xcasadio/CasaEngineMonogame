using CasaEngine.Framework.Application;
using CasaEngine.Framework.Configuration.Project;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// The default view of a buffered mode on a real device (ADR-0087): a render target of the virtual size, a
/// <see cref="VirtualResolutionPresenter"/> placed for the window, the camera at the virtual viewport and zoom 1, which a
/// full resize keeps, and a target released on a world change. Skipped where no device can be created.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public class BufferedViewGpuTests
{
    [GpuFact]
    public void CreateDefaultView_InABufferedMode_RendersIntoATargetOfTheVirtualSize()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var camera = new Camera2dComponent();
            camera.OnScreenResized(1200, 720);
            camera.Zoom = 3f;
            var viewManager = new ViewManager();
            var settings = new VirtualResolutionSettings { Width = 640, Height = 480, Mode = VirtualResolutionMode.BufferedFit };

            var id = DefaultRuntimeViewBootstrapper.CreateDefaultView(
                new World(), viewManager, camera, 1200, 720, settings, GpuDeviceHost.Instance.GraphicsDevice);

            Assert.True(viewManager.TryGetView(id, out var view));
            var surface = Assert.IsType<RenderTargetSurface>(view.Surface);
            Assert.Equal(640, surface.RenderTarget.Width);
            Assert.Equal(480, surface.RenderTarget.Height);
            var presenter = Assert.IsType<VirtualResolutionPresenter>(view.Presenter);
            Assert.Equal(new Rectangle(120, 0, 960, 720), presenter.PresentedRect);
            Assert.Equal(640, camera.Viewport.Width);
            Assert.Equal(480, camera.Viewport.Height);
            Assert.Equal(1f, camera.Zoom);
            Assert.Null(view.Host);

            presenter.Dispose();
        });
    }

    [GpuFact]
    public void AFullResize_KeepsTheTargetSize_AndTheCameraAtTheVirtualViewport()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var camera = new Camera2dComponent();
            var viewManager = new ViewManager();
            var settings = new VirtualResolutionSettings { Width = 320, Height = 240, Mode = VirtualResolutionMode.BufferedIntegerFit };
            var id = DefaultRuntimeViewBootstrapper.CreateDefaultView(
                new World(), viewManager, camera, 1200, 720, settings, GpuDeviceHost.Instance.GraphicsDevice);
            Assert.True(viewManager.TryGetView(id, out var view));

            // CasaEngineGame.OnScreenResized: the world first sizes every camera to the window, then the buffered view.
            camera.OnScreenResized(1600, 900);
            VirtualResolutionRuntime.TryResizeBufferedView(viewManager.Views, 1600, 900);

            var surface = Assert.IsType<RenderTargetSurface>(view.Surface);
            Assert.Equal(320, surface.RenderTarget.Width);
            Assert.Equal(240, surface.RenderTarget.Height);
            Assert.Equal(320, camera.Viewport.Width);
            Assert.Equal(240, camera.Viewport.Height);
            Assert.Equal(1f, camera.Zoom);
            Assert.Equal(new Rectangle(320, 90, 960, 720), ((VirtualResolutionPresenter)view.Presenter).PresentedRect);

            ((VirtualResolutionPresenter)view.Presenter).Dispose();
        });
    }

    [GpuFact]
    public void AWorldChange_ReleasesTheTarget()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var viewManager = new ViewManager();
            viewManager.ViewRemoved += VirtualResolutionRuntime.ReleaseOwnedPresentation;
            var settings = new VirtualResolutionSettings { Width = 320, Height = 240, Mode = VirtualResolutionMode.BufferedIntegerFit };
            var id = DefaultRuntimeViewBootstrapper.CreateDefaultView(
                new World(), viewManager, new Camera2dComponent(), 1200, 720, settings, GpuDeviceHost.Instance.GraphicsDevice);
            Assert.True(viewManager.TryGetView(id, out var view));
            var surface = (RenderTargetSurface)view.Surface;

            viewManager.Clear();

            Assert.Null(surface.RenderTarget);
            Assert.True(((VirtualResolutionPresenter)view.Presenter).IsDisposed);
        });
    }

    [GpuFact]
    public void CreateDefaultView_InNativeFit_RendersIntoATargetOfThePresentedSize()
    {
        // ADR-0300: the image of BufferedFit, but the target has its size in window pixels and the presenter copies it 1:1.
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var camera = new PerspectiveCameraComponent();
            camera.OnScreenResized(1920, 1080);
            var viewManager = new ViewManager();
            var settings = new VirtualResolutionSettings { Width = 320, Height = 240, Mode = VirtualResolutionMode.NativeFit };

            var id = DefaultRuntimeViewBootstrapper.CreateDefaultView(
                new World(), viewManager, camera, 1920, 1080, settings, GpuDeviceHost.Instance.GraphicsDevice);

            Assert.True(viewManager.TryGetView(id, out var view));
            var surface = Assert.IsType<RenderTargetSurface>(view.Surface);
            Assert.Equal(1440, surface.RenderTarget.Width);
            Assert.Equal(1080, surface.RenderTarget.Height);
            var presenter = Assert.IsType<VirtualResolutionPresenter>(view.Presenter);
            Assert.Equal(new Rectangle(240, 0, 1440, 1080), presenter.PresentedRect);
            Assert.Equal(1440, camera.Viewport.Width);
            Assert.Equal(1080, camera.Viewport.Height);
            Assert.Equal(new Vector2(0, 0), presenter.WindowToVirtual(new Vector2(240, 0)));
            Assert.Equal(new Vector2(720, 540), presenter.WindowToVirtual(new Vector2(960, 540)));

            presenter.Dispose();
        });
    }

    [GpuFact]
    public void AFullResize_InNativeFit_ResizesTheTargetAndTheCameraToTheNewImage()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var camera = new PerspectiveCameraComponent();
            var viewManager = new ViewManager();
            var settings = new VirtualResolutionSettings { Width = 320, Height = 240, Mode = VirtualResolutionMode.NativeFit };
            var id = DefaultRuntimeViewBootstrapper.CreateDefaultView(
                new World(), viewManager, camera, 1092, 720, settings, GpuDeviceHost.Instance.GraphicsDevice);
            Assert.True(viewManager.TryGetView(id, out var view));
            var surface = Assert.IsType<RenderTargetSurface>(view.Surface);
            Assert.Equal(960, surface.RenderTarget.Width);
            Assert.Equal(720, surface.RenderTarget.Height);

            // CasaEngineGame.OnScreenResized: the world first sizes every camera to the window, then the buffered view.
            camera.OnScreenResized(1920, 1080);
            VirtualResolutionRuntime.TryResizeBufferedView(viewManager.Views, 1920, 1080);

            Assert.Equal(1440, surface.RenderTarget.Width);
            Assert.Equal(1080, surface.RenderTarget.Height);
            Assert.Equal(new Rectangle(0, 0, 1440, 1080), surface.ViewportRect);
            Assert.Equal(1440, camera.Viewport.Width);
            Assert.Equal(1080, camera.Viewport.Height);
            Assert.Equal(new Rectangle(240, 0, 1440, 1080), ((VirtualResolutionPresenter)view.Presenter).PresentedRect);

            ((VirtualResolutionPresenter)view.Presenter).Dispose();
        });
    }

    // ADR-0333 D8: the native target has the presented size at the whole factor and follows the window; the two targets of the
    // virtual size keep it, and the presenter releases them.
    [GpuFact]
    public void CreateDefaultView_InTheLayeredMode_HasANativeTargetAndTwoTargetsOfTheVirtualSize()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var camera = new PerspectiveCameraComponent();
            var viewManager = new ViewManager();
            var settings = new VirtualResolutionSettings { Width = 320, Height = 224, Mode = VirtualResolutionMode.LayeredIntegerFit };
            var id = DefaultRuntimeViewBootstrapper.CreateDefaultView(
                new World(), viewManager, camera, 1300, 1000, settings, GpuDeviceHost.Instance.GraphicsDevice);

            Assert.True(viewManager.TryGetView(id, out var view));
            var surface = Assert.IsType<RenderTargetSurface>(view.Surface);
            var presenter = Assert.IsType<VirtualResolutionPresenter>(view.Presenter);
            Assert.Equal(new Rectangle(10, 52, 1280, 896), presenter.PresentedRect);
            Assert.Equal(1280, surface.RenderTarget.Width);
            Assert.Equal(896, surface.RenderTarget.Height);
            Assert.Equal(1280, camera.Viewport.Width);
            Assert.Equal(896, camera.Viewport.Height);
            var layered = presenter.LayeredTargets;
            Assert.NotNull(layered);
            Assert.Equal(320, layered.Color.Width);
            Assert.Equal(224, layered.Depth.Height);
            Assert.Equal(Microsoft.Xna.Framework.Graphics.SurfaceFormat.Single, layered.Depth.Format);

            camera.OnScreenResized(700, 500);
            VirtualResolutionRuntime.TryResizeBufferedView(viewManager.Views, 700, 500);
            Assert.Equal(640, surface.RenderTarget.Width);
            Assert.Equal(448, surface.RenderTarget.Height);
            Assert.Equal(2, presenter.LayeredScale);
            Assert.Equal(320, layered.Color.Width);

            presenter.Dispose();
            Assert.True(layered.IsDisposed);
            Assert.True(layered.Color.IsDisposed);
            Assert.True(layered.Depth.IsDisposed);
        });
    }

    [GpuFact]
    public void CreateDefaultView_InTheLayeredMode_RefusesACameraThatIsNotPerspective()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var viewManager = new ViewManager();
            var settings = new VirtualResolutionSettings { Width = 320, Height = 224, Mode = VirtualResolutionMode.LayeredIntegerFit };

            Assert.Throws<InvalidOperationException>(() => DefaultRuntimeViewBootstrapper.CreateDefaultView(
                new World(), viewManager, new Camera2dComponent(), 1280, 896, settings, GpuDeviceHost.Instance.GraphicsDevice));
            Assert.Empty(viewManager.Views);
        });
    }
}
