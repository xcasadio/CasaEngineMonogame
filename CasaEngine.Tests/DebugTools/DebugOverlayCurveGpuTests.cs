using CasaEngine.Framework.Application;
using CasaEngine.Framework.DebugTools;
using CasaEngine.Framework.DebugTools.Internal;
using CasaEngine.Framework.Rendering;
using CasaEngine.Tests.Application;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using FontStashSharp;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.DebugTools;

/// <summary><c>perf.overlay</c> over a game drawn on a device.</summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class DebugOverlayCurveGpuTests
{
    private sealed class DeviceService(GraphicsDevice device) : IGraphicsDeviceService
    {
        public GraphicsDevice GraphicsDevice => device;
        public event EventHandler<EventArgs>? DeviceCreated { add { } remove { } }
        public event EventHandler<EventArgs>? DeviceDisposing { add { } remove { } }
        public event EventHandler<EventArgs>? DeviceReset { add { } remove { } }
        public event EventHandler<EventArgs>? DeviceResetting { add { } remove { } }
    }

    [GpuFact]
    public void TheCurve_IsDrawnOverTheGame_SurvivesAWorldChange_AndCostsNoByteOnceWarm()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            var previousShared = RenderTargetPool.Shared;
            using var pool = new RenderTargetPool(device);
            RenderTargetPool.Shared = pool;
            using var spriteBatch = new SpriteBatch(device);
            using var fontSystem = new FontSystem();
            fontSystem.AddFont(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Content", "Fonts", "ttf", "LiberationSans-Regular.ttf")));
            var overlay = new DebugOverlay(spriteBatch, fontSystem);
            using var pipeline = new RenderPipeline(device, Array.Empty<IViewFlushableRenderer>(), spriteBatch) { DebugOverlay = overlay };
            try
            {
                var rig = new HeadlessGameRig(GameplayExecutionPolicies.Runtime);
                rig.Game.Services.AddService(typeof(IGraphicsDeviceService), new DeviceService(device));
                rig.Set(typeof(CasaEngineGame), "_renderPipeline", pipeline);
                rig.Manager.SetWorldToLoad(HeadlessGameRig.NewWorld("First", "Camera"));
                rig.UpdateWorld();
                long clock = 0;
                rig.Game.Measurement = new MeasurementTools(rig.Game, () => clock, 1000, () => DateTime.MinValue);
                var tools = new DebugToolRegistry { IsEnabled = true };
                rig.Game.Measurement.Register(tools);

                Assert.True(tools.TryFind("perf.overlay", out var curve));
                Assert.True(tools.TrySet(curve, DebugToolValue.Toggle(true)).Succeeded);
                Frame(rig);
                Frame(rig);

                Assert.NotEmpty(rig.Manager.ViewManager.Views);
                Assert.All(rig.Manager.ViewManager.Views, view => Assert.False(view.ShowDebugOverlay));
                Assert.True(rig.Game.Measurement.ToolDraws.Sprites > 0);

                rig.Manager.SetWorldToLoad(HeadlessGameRig.NewWorld("Second", "Camera"));
                rig.UpdateWorld();
                Frame(rig);

                Assert.True(rig.Game.Measurement.ToolDraws.Sprites > 0);
                Assert.True(tools.Read(curve).AsBool());

                var measurement = rig.Game.Measurement;
                var viewport = new Rectangle(0, 0, 320, 200);
                device.SetRenderTarget(null);
                for (var i = 0; i < 3; i++)
                {
                    Draw(overlay, measurement, viewport);
                }

                var before = AllocationWindow.Start();
                for (var i = 0; i < 20; i++)
                {
                    Draw(overlay, measurement, viewport);
                }

                Assert.Equal(0L, GC.GetAllocatedBytesForCurrentThread() - before);
            }
            finally
            {
                overlay.Dispose();
                RenderTargetPool.Shared = previousShared;
                device.SetRenderTarget(null);
            }
        });
    }

    private static void Frame(HeadlessGameRig rig)
    {
        rig.Update();
        rig.Draw();
    }

    private static void Draw(DebugOverlay overlay, MeasurementTools measurement, Rectangle viewport)
        => overlay.DrawCurve(measurement.CurveSamples(), MeasurementTools.CurveCapacity, measurement.HitchMilliseconds,
            measurement.CurveText(), viewport);
}
