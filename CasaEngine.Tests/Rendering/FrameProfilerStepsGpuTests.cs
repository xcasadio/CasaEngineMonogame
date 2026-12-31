using CasaEngine.Framework.DebugTools.Internal;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Rendering;

/// <summary>What one drawn view leaves in the render stats and in a frame recorder.</summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class FrameProfilerStepsGpuTests
{
    [GpuFact]
    public void ADrawnView_KeepsItsClearTime_AndRecordsTheStepsOfTheDraw()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            var previousShared = RenderTargetPool.Shared;
            using var pool = new RenderTargetPool(device);
            RenderTargetPool.Shared = pool;
            try
            {
                using var spriteBatch = new SpriteBatch(device);
                using var pipeline = new RenderPipeline(device, Array.Empty<IViewFlushableRenderer>(), spriteBatch);
                using var surface = new RenderTargetSurface(device, 32, 24, SurfaceFormat.Color, DepthFormat.Depth24, pool);
                var camera = new PerspectiveCameraComponent();
                camera.SetPositionAndTarget(new Vector3(0.0f, 0.0f, -5.0f), Vector3.Zero);
                camera.OnScreenResized(32, 24);
                camera.FarPlane = 1000.0f;
                camera.NearPlane = 1.0f;
                var view = new RenderView(new World(), camera, surface);
                var recorder = new FrameRecorder();

                recorder.BeginFrame();
                pipeline.Render(new[] { view });
                recorder.EndFrame();

                Assert.True(view.RenderStats.ClearCpuMilliseconds > 0.0);
                Assert.Equal(1, recorder.FrameCount);
                Assert.Equal(new[] { "clear", "world", "visibility", "scene", "ui" }, StepNames(recorder));
            }
            finally
            {
                RenderTargetPool.Shared = previousShared;
                device.SetRenderTarget(null);
            }
        });
    }

    private static string[] StepNames(FrameRecorder recorder)
        => Enumerable.Range(0, recorder.StepCount).Select(recorder.GetStepName).ToArray();
}
