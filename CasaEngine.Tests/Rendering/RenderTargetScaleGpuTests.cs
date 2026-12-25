using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// The size of a render-target view with a <see cref="RenderView.ResolutionScale"/>: the pipeline applies the scale to the
/// size that was asked for, never to the size it already reduced, at each render. Skipped where no device can be created.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public class RenderTargetScaleGpuTests
{
    private const int Draws = 10;

    private static Point Size(RenderTargetSurface surface) => new(surface.RenderTarget.Width, surface.RenderTarget.Height);

    private static RenderView View(RenderTargetSurface surface, float scale)
        => new(new World(), new Camera2dComponent(), surface) { ResolutionScale = scale };

    [GpuFact]
    public void AHalfScaleView_KeepsTheSameTargetAtEveryDraw()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var surface = new RenderTargetSurface(GpuDeviceHost.Instance.GraphicsDevice, 800, 600);
            var view = View(surface, 0.5f);

            for (int i = 0; i < Draws; i++)
            {
                RenderPipeline.ApplyResolutionScale(view);
                Assert.Equal(new Point(400, 300), Size(surface));
            }
        });
    }

    [GpuFact]
    public void AScaleOfOne_KeepsTheRequestedSize()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var surface = new RenderTargetSurface(GpuDeviceHost.Instance.GraphicsDevice, 800, 600);
            var target = surface.RenderTarget;
            var view = View(surface, 1f);

            for (int i = 0; i < Draws; i++)
            {
                RenderPipeline.ApplyResolutionScale(view);
            }

            Assert.Same(target, surface.RenderTarget);
            Assert.Equal(new Point(800, 600), Size(surface));
        });
    }

    [GpuFact]
    public void AHostedHalfScaleView_KeepsItsSize_AndItsTarget_WhenTheSameSizeIsAskedAgainBetweenDraws()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var host = new RenderTargetHost(ViewId.Next(), GpuDeviceHost.Instance.GraphicsDevice, 800, 600);
            var view = View(host.Surface, 0.5f);
            view.Host = host;
            RenderPipeline.ApplyResolutionScale(view);
            var target = host.Surface.RenderTarget;

            for (int i = 0; i < Draws; i++)
            {
                // The editor asks for the size of its panel at each input frame, before the render.
                host.Surface.RequestResize(host.Width, host.Height);
                host.Surface.ApplyPendingResize();
                RenderPipeline.ApplyResolutionScale(view);
            }

            Assert.Equal(new Point(800, 600), new Point(host.Width, host.Height));
            Assert.Equal(new Point(400, 300), Size(host.Surface));
            Assert.Same(target, host.Surface.RenderTarget);
        });
    }

    [GpuFact]
    public void EnsureSize_WithTheRequestedSize_GivesItBackAfterAScaledViewLeft()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var surface = new RenderTargetSurface(GpuDeviceHost.Instance.GraphicsDevice, 800, 600);
            RenderPipeline.ApplyResolutionScale(View(surface, 0.5f));

            surface.EnsureSize(800, 600);

            Assert.Equal(new Point(800, 600), Size(surface));
        });
    }

    [GpuFact]
    public void ANewRequestedSize_IsTheNewBaseOfTheScale_AndAScaleBackToOne_RestoresIt()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var surface = new RenderTargetSurface(GpuDeviceHost.Instance.GraphicsDevice, 800, 600);
            var view = View(surface, 0.5f);
            RenderPipeline.ApplyResolutionScale(view);

            surface.EnsureSize(640, 480);
            RenderPipeline.ApplyResolutionScale(view);
            Assert.Equal(new Point(320, 240), Size(surface));

            view.ResolutionScale = 1f;
            RenderPipeline.ApplyResolutionScale(view);
            Assert.Equal(new Point(640, 480), Size(surface));
        });
    }
}
