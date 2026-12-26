using CasaEngine.Framework.Application;
using CasaEngine.Framework.DebugTools;
using CasaEngine.Framework.DebugTools.Internal;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Application;
using CasaEngine.Tests.UI;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using MGUI.Core.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace CasaEngine.Tests.DebugTools;

/// <summary>The draws of the game are counted apart from those of the debug menu.</summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class MeasurementDrawsGpuTests
{
    private sealed class DeviceService(GraphicsDevice device) : IGraphicsDeviceService
    {
        public GraphicsDevice GraphicsDevice => device;
        public event EventHandler<EventArgs>? DeviceCreated { add { } remove { } }
        public event EventHandler<EventArgs>? DeviceDisposing { add { } remove { } }
        public event EventHandler<EventArgs>? DeviceReset { add { } remove { } }
        public event EventHandler<EventArgs>? DeviceResetting { add { } remove { } }
    }

    /// <summary>A menu that draws one sprite, over a desktop without a device.</summary>
    private sealed class DrawingMenuHost : IDebugMenuHost
    {
        private readonly HeadlessUiTestHarness.HeadlessRuntime _runtime;
        private readonly SpriteBatch _spriteBatch;
        private readonly Texture2D _pixel;
        private int _time;

        public DrawingMenuHost(SpriteBatch spriteBatch, Texture2D pixel)
        {
            _spriteBatch = spriteBatch;
            _pixel = pixel;
            (Desktop, _runtime) = HeadlessUiTestHarness.NewDesktop(800, 600);
        }

        public MGDesktop Desktop { get; }
        public bool IsMouseVisible { get; set; }
        public void Update(GameTime gameTime) => HeadlessUiTestHarness.AdvanceFrame(_runtime, Desktop, _time += 16);

        public void Draw()
        {
            _spriteBatch.Begin();
            _spriteBatch.Draw(_pixel, new Rectangle(0, 0, 4, 4), Color.White);
            _spriteBatch.End();
        }

        public void Dispose()
        {
        }
    }

    [GpuFact]
    public void TheDrawsOfTheGame_AreTheSameWithTheMenuOpenOrClosed()
    {
        var game = default((DrawTotals Closed, DrawTotals Open, DrawTotals ToolsClosed, DrawTotals ToolsOpen));
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            var previousShared = RenderTargetPool.Shared;
            using var pool = new RenderTargetPool(device);
            RenderTargetPool.Shared = pool;
            using var spriteBatch = new SpriteBatch(device);
            using var pixel = new Texture2D(device, 1, 1);
            pixel.SetData(new[] { Color.White });
            using var pipeline = new RenderPipeline(device, Array.Empty<IViewFlushableRenderer>(), spriteBatch);
            try
            {
                var rig = new HeadlessGameRig(GameplayExecutionPolicies.Runtime);
                rig.Game.Services.AddService(typeof(IGraphicsDeviceService), new DeviceService(device));
                rig.Set(typeof(CasaEngineGame), "_renderPipeline", pipeline);
                var view = HeadlessGameRig.NewView("Main");
                rig.Manager.ViewManager.Add(view);
                view.World = HeadlessGameRig.NewWorld("First", "Camera");
                var camera = new PerspectiveCameraComponent();
                camera.SetPositionAndTarget(new Vector3(0.0f, 0.0f, -5.0f), Vector3.Zero);
                camera.OnScreenResized(640, 360);
                camera.FarPlane = 1000.0f;
                camera.NearPlane = 1.0f;
                view.Camera = camera;
                rig.Game.CreateDebugMenuHost = () => new DrawingMenuHost(spriteBatch, pixel);
                rig.Game.DebugTools.IsEnabled = true;
                Assert.True(rig.Game.DebugTools.TryFind("perf.measure", out var measure));
                Assert.True(rig.Game.DebugTools.TrySet(measure, DebugToolValue.Toggle(true)).Succeeded);

                var measurement = rig.Game.Measurement;
                rig.Draw();
                game.Closed = measurement.GameDraws;
                game.ToolsClosed = measurement.ToolDraws;

                rig.Game.ReadDebugMenuInput(new KeyboardState(rig.Game.DebugTools.MenuKey), default);
                rig.Draw();
                Assert.True(rig.Game.IsDebugMenuOpen);
                game.Open = measurement.GameDraws;
                game.ToolsOpen = measurement.ToolDraws;
            }
            finally
            {
                RenderTargetPool.Shared = previousShared;
                device.SetRenderTarget(null);
            }
        });

        Assert.True(game.Closed.Draws > 0);
        Assert.Equal(game.Closed, game.Open);
        Assert.Equal(default, game.ToolsClosed);
        Assert.Equal(1, game.ToolsOpen.Sprites);
    }
}
