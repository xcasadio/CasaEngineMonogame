using System.Text.Json;
using CasaEngine.Framework.DebugTools;
using CasaEngine.Framework.UI;
using CasaEngine.Editor.Remote.Protocol;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.DebugTools.Internal;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Remote;
using CasaEngine.Tests.Application;
using CasaEngine.Tests.UI;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using MGUI.Core.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StbImageSharp;
using Xunit;

namespace CasaEngine.Tests.Remote;

/// <summary><c>capture.game</c>: the picture of the back buffer, with and without what the tools draw.</summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class GameCaptureGpuTests
{
    private const int MarkSize = 4;

    private sealed class DeviceService(GraphicsDevice device) : IGraphicsDeviceService
    {
        public GraphicsDevice GraphicsDevice => device;
        public event EventHandler<EventArgs>? DeviceCreated { add { } remove { } }
        public event EventHandler<EventArgs>? DeviceDisposing { add { } remove { } }
        public event EventHandler<EventArgs>? DeviceReset { add { } remove { } }
        public event EventHandler<EventArgs>? DeviceResetting { add { } remove { } }
    }

    /// <summary>A menu that draws one magenta square in the top left corner.</summary>
    private sealed class MarkingMenuHost : IDebugMenuHost
    {
        private readonly HeadlessUiTestHarness.HeadlessRuntime _runtime;
        private readonly SpriteBatch _spriteBatch;
        private readonly Texture2D _pixel;
        private int _time;

        public MarkingMenuHost(SpriteBatch spriteBatch, Texture2D pixel)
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
            _spriteBatch.Draw(_pixel, new Rectangle(0, 0, MarkSize, MarkSize), Color.Magenta);
            _spriteBatch.End();
        }

        public void Dispose()
        {
        }
    }

    private static RemoteCall Enqueue(GameRemoteHost host, object? parameters = null, string method = "capture.game")
    {
        var call = new RemoteCall(new RemoteRequest
        {
            Id = 1,
            Method = method,
            Params = parameters == null ? null : RemoteMessageCodec.ToElement(parameters),
        });
        host.Access.Dispatcher.Enqueue(call);
        host.Access.Pump();
        return call;
    }

    private static Color[] Load(RemoteCall call, out JsonElement result)
    {
        Assert.True(call.IsCompleted);
        var response = call.Completion.Result;
        Assert.Null(response.Error);
        result = response.Result!.Value;
        using var stream = File.OpenRead(result.GetProperty("file").GetString()!);
        var image = ImageResult.FromStream(stream, ColorComponents.RedGreenBlueAlpha);
        var pixels = new Color[image.Width * image.Height];
        for (int i = 0; i < pixels.Length; i++)
        {
            pixels[i] = new Color(image.Data[i * 4], image.Data[i * 4 + 1], image.Data[i * 4 + 2], image.Data[i * 4 + 3]);
        }

        return pixels;
    }

    private static (RenderTargetBinding[] Targets, Viewport Viewport, BlendState, DepthStencilState, RasterizerState, Rectangle) State(GraphicsDevice device)
        => (device.GetRenderTargets(), device.Viewport, device.BlendState, device.DepthStencilState, device.RasterizerState, device.ScissorRectangle);

    /// <summary>A window interface that fills the top left corner.</summary>
    private sealed class CornerWindowUI(SpriteBatch spriteBatch, Texture2D pixel) : IUIViewRuntime
    {
        public bool IsPointerOverUI => false;
        public bool IsPointerCaptured => false;
        public bool IsKeyboardCaptured => false;
        public UIViewInputState InputState => new(false, false, false, false);
        public bool HasModalInput => false;
        public UIViewMetrics Metrics => default;

        public void Draw()
        {
            spriteBatch.Begin();
            spriteBatch.Draw(pixel, new Rectangle(0, 0, MarkSize, MarkSize), Color.Lime);
            spriteBatch.End();
        }

        public void Update(GameTime gameTime) { }
        public void UpdateMetrics(UIViewMetrics metrics) { }
        public void PushScreen(IUIScreen screen) { }
        public IUIScreen PopScreen() => null!;
        public void RemoveScreen(IUIScreen screen) { }
        public void Dispose() { }
    }

    [GpuFact]
    public void TheWindowInterface_IsHiddenWithTheInterfaceFamily()
    {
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
            var rig = new HeadlessGameRig(GameplayExecutionPolicies.Runtime);
            try
            {
                rig.Game.Services.AddService(typeof(IGraphicsDeviceService), new DeviceService(device));
                rig.Set(typeof(CasaEngineGame), "_renderPipeline", pipeline);
                rig.Game.SetWindowUI(new CornerWindowUI(spriteBatch, pixel), new BackBufferSurface(new Rectangle(0, 0, 640, 360)));
                var tools = rig.Game.DebugTools;
                tools.IsEnabled = true;
                var corner = new Color[1];
                var at = new Rectangle(1, 1, 1, 1);

                rig.Draw();
                device.GetBackBufferData(at, corner, 0, 1);
                Assert.Equal(Color.Lime, corner[0]);

                Assert.True(tools.TryFind("render.interface", out var family));
                Assert.True(tools.TrySet(family, DebugToolValue.Toggle(false)).Succeeded);
                device.Clear(Color.Black);
                rig.Draw();
                device.GetBackBufferData(at, corner, 0, 1);
                Assert.NotEqual(Color.Lime, corner[0]);
            }
            finally
            {
                rig.Game.DebugTools.IsEnabled = false;
                RenderTargetPool.Shared = previousShared;
                device.SetRenderTarget(null);
            }
        });
    }

    [GpuFact]
    public void TheCapture_IsTheBackBuffer_WithTheMenuOnlyWhenAsked_AndLeavesTheDeviceAsItWas()
    {
        string directory = Path.Combine(Path.GetTempPath(), "casa-remote-capture-" + Guid.NewGuid().ToString("N"));
        try
        {
            GpuDeviceHost.Instance.Invoke(() => Run(directory));
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    private static void Run(string directory)
    {
        var device = GpuDeviceHost.Instance.GraphicsDevice;
        var previousShared = RenderTargetPool.Shared;
        using var pool = new RenderTargetPool(device);
        RenderTargetPool.Shared = pool;
        using var spriteBatch = new SpriteBatch(device);
        using var pixel = new Texture2D(device, 1, 1);
        pixel.SetData(new[] { Color.White });
        using var pipeline = new RenderPipeline(device, Array.Empty<IViewFlushableRenderer>(), spriteBatch);
        var rig = new HeadlessGameRig(GameplayExecutionPolicies.Runtime);
        try
        {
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
            rig.Game.CreateDebugMenuHost = () => new MarkingMenuHost(spriteBatch, pixel);
            using var host = GameRemoteHost.OpenIfAsked(
                rig.Game, "Game.json", _ => "1", Path.Combine(directory, "discovery"), refuseWhenElevated: false,
                pictureDirectory: Path.Combine(directory, "pictures"))!;
            rig.Game.ReadDebugMenuInput(new KeyboardState(rig.Game.DebugTools.MenuKey), default);
            rig.Draw();
            Assert.True(rig.Game.IsDebugMenuOpen);
            var stateWithoutCapture = State(device);

            var without = Enqueue(host);
            var with = Enqueue(host, new { tools = true });
            Assert.False(without.IsCompleted);
            rig.Draw();
            var stateWithCapture = State(device);
            var backBuffer = new Color[device.PresentationParameters.BackBufferWidth * device.PresentationParameters.BackBufferHeight];
            device.GetBackBufferData(backBuffer);
            host.Access.Pump();

            // The report of a running game: its picture is the frame just drawn, without the menu.
            var reported = Enqueue(host, method: "debug.report");
            rig.Draw();
            host.Access.Pump();
            var report = Load(reported, out var described);
            Assert.NotEqual(Color.Magenta, report[0]);
            Assert.Equal(rig.Game.GameManager.LastFrameTime.FrameIndex, described.GetProperty("frame").GetInt64());
            Assert.True(File.Exists(described.GetProperty("report_file").GetString()));

            var plain = Load(without, out var result);
            var marked = Load(with, out _);
            Assert.Equal("game", result.GetProperty("kind").GetString());
            Assert.Equal(device.PresentationParameters.BackBufferWidth, result.GetProperty("width").GetInt32());
            Assert.Equal(device.PresentationParameters.BackBufferHeight, result.GetProperty("height").GetInt32());
            Assert.NotEqual(Color.Magenta, plain[0]);
            Assert.Equal(Color.Magenta, marked[0]);
            Assert.Equal(backBuffer.Select(color => new Color(color.R, color.G, color.B)), marked.Select(color => new Color(color.R, color.G, color.B)));
            Assert.All(marked, color => Assert.Equal(byte.MaxValue, color.A));
            Assert.Equal(stateWithoutCapture.Targets.Length, stateWithCapture.Targets.Length);
            Assert.Equal(stateWithoutCapture.Viewport.Bounds, stateWithCapture.Viewport.Bounds);
            Assert.Same(stateWithoutCapture.Item3, stateWithCapture.Item3);
            Assert.Same(stateWithoutCapture.Item4, stateWithCapture.Item4);
            Assert.Same(stateWithoutCapture.Item5, stateWithCapture.Item5);
            Assert.Equal(stateWithoutCapture.Item6, stateWithCapture.Item6);
        }
        finally
        {
            rig.Game.DebugTools.IsEnabled = false;
            RenderTargetPool.Shared = previousShared;
            device.SetRenderTarget(null);
        }
    }
}
