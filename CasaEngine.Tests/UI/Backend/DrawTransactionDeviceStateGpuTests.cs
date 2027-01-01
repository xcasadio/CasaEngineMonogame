using CasaEngine.Framework.UI.Backend.MonoGame;
using MGUI.Shared.Input;
using MGUI.Shared.Rendering;
using MGUI.Shared.Rendering.Clipping;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace CasaEngine.Tests.UI.Backend;

/// <summary>
/// Real-GPU proof that a <see cref="CasaDrawTransaction"/> gives the <see cref="GraphicsDevice"/> back the state its caller had
/// when it opened it (MGUI ADR-0069).
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public class DrawTransactionDeviceStateGpuTests
{
    private sealed class TestRenderHost : IRenderHost, IRawInputSource
    {
        private readonly HeadlessGame _game;

        public TestRenderHost(HeadlessGame game)
        {
            _game = game;
        }

        public GraphicsDevice GraphicsDevice => _game.GraphicsDevice;
        public Rectangle GetBounds() => new(0, 0, 640, 360);
        public object GetService(Type serviceType) => _game.Services.GetService(serviceType);
        public MouseState GetMouseState() => default;
        public KeyboardState GetKeyboardState() => default;

        public event EventHandler<TimeSpan> PreviewUpdate { add { } remove { } }
        public event EventHandler<EventArgs> EndUpdate { add { } remove { } }
    }

    private sealed record DeviceState(RasterizerState Rasterizer, BlendState Blend, DepthStencilState DepthStencil, SamplerState Sampler,
        Rectangle Scissor, Viewport Viewport, Texture Target)
    {
        public static DeviceState Of(GraphicsDevice device)
        {
            RenderTargetBinding[] targets = device.GetRenderTargets();
            return new DeviceState(device.RasterizerState, device.BlendState, device.DepthStencilState, device.SamplerStates[0],
                device.ScissorRectangle, device.Viewport, targets.Length > 0 ? targets[0].RenderTarget : null);
        }
    }

    private static CasaDesktopRuntime CreateRuntime()
        => CasaMonoGameBackendBootstrap.Create(new TestRenderHost(GpuDeviceHost.Instance.Game)).Runtime;

    private static CasaDrawTransaction Open(CasaDesktopRuntime runtime)
        => (CasaDrawTransaction)runtime.BeginDrawTransaction(DrawSettings.Default, false);

    private static RenderTarget2D CreateTarget(GraphicsDevice device, int width, int height)
        => new(device, width, height, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8);

    /// <summary>States that the UI sets none of, so that any it leaves behind shows.</summary>
    private static DeviceState SetTheStatesOfACaller(GraphicsDevice device, RenderTarget2D target)
    {
        device.SetRenderTarget(target);
        device.Viewport = new Viewport(4, 6, 600, 340);
        device.ScissorRectangle = new Rectangle(3, 5, 500, 300);
        device.RasterizerState = RasterizerState.CullClockwise;
        device.BlendState = BlendState.Additive;
        device.DepthStencilState = DepthStencilState.DepthRead;
        device.SamplerStates[0] = SamplerState.AnisotropicWrap;
        return DeviceState.Of(device);
    }

    private static void ResetTheStates(GraphicsDevice device)
    {
        device.SetRenderTarget(null);
        device.RasterizerState = RasterizerState.CullCounterClockwise;
        device.BlendState = BlendState.Opaque;
        device.DepthStencilState = DepthStencilState.Default;
        device.SamplerStates[0] = SamplerState.LinearWrap;
    }

    private static void DrawSomething(CasaDrawTransaction transaction)
    {
        transaction.DrawTextureTo(transaction.WhitePixel, null, new Rectangle(0, 0, 64, 64));
        transaction.FillTriangle(Vector2.Zero, new Vector2(10, 10), Color.Red, new Vector2(30, 10), Color.Lime, new Vector2(10, 30), Color.Blue);
    }

    /// <summary>The second use goes through the re-arm of the transaction of the runtime, the first through its constructor.</summary>
    [GpuFact]
    public void ADraw_GivesTheDeviceBackTheStatesOfItsCaller()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            GraphicsDevice device = GpuDeviceHost.Instance.GraphicsDevice;
            using RenderTarget2D target = CreateTarget(device, 640, 360);
            try
            {
                CasaDesktopRuntime runtime = CreateRuntime();
                DeviceState caller = SetTheStatesOfACaller(device, target);

                for (var use = 0; use < 2; use++)
                {
                    using (CasaDrawTransaction transaction = Open(runtime))
                    {
                        DrawSomething(transaction);
                    }

                    Assert.Equal(caller, DeviceState.Of(device));
                }
            }
            finally
            {
                ResetTheStates(device);
            }
        });
    }

    [GpuFact]
    public void ADrawThatThrows_GivesTheDeviceBackTheStatesOfItsCaller()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            GraphicsDevice device = GpuDeviceHost.Instance.GraphicsDevice;
            using RenderTarget2D target = CreateTarget(device, 640, 360);
            using RenderTarget2D other = CreateTarget(device, 64, 64);
            try
            {
                CasaDesktopRuntime runtime = CreateRuntime();
                DeviceState caller = SetTheStatesOfACaller(device, target);

                //  Typed: a lambda that only throws would also match a delegate that returns a task.
                Action failingDraw = () =>
                {
                    using CasaDrawTransaction transaction = Open(runtime);
                    transaction.SetRenderTargetTemporary(other, null);
                    transaction.PushRectangleClip(new Rectangle(10, 10, 20, 20), true);
                    DrawSomething(transaction);
                    throw new InvalidOperationException("The draw failed.");
                };

                Assert.Throws<InvalidOperationException>(failingDraw);

                Assert.Equal(caller, DeviceState.Of(device));
            }
            finally
            {
                ResetTheStates(device);
            }
        });
    }

    [GpuFact]
    public void ATransactionOpenedDuringAnother_GivesBackTheStatesItFound()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            GraphicsDevice device = GpuDeviceHost.Instance.GraphicsDevice;
            using RenderTarget2D target = CreateTarget(device, 640, 360);
            try
            {
                CasaDesktopRuntime outer = CreateRuntime();
                CasaDesktopRuntime inner = CreateRuntime();
                DeviceState caller = SetTheStatesOfACaller(device, target);

                using (CasaDrawTransaction transaction = Open(outer))
                {
                    using ClipHandle clip = transaction.PushRectangleClip(new Rectangle(10, 10, 50, 50), false);
                    DeviceState middle = DeviceState.Of(device);

                    using (CasaDrawTransaction nested = Open(inner))
                    {
                        using ClipHandle nestedClip = nested.PushRectangleClip(new Rectangle(1, 2, 3, 4), false);
                        DrawSomething(nested);
                    }

                    Assert.Equal(middle, DeviceState.Of(device));
                }

                Assert.Equal(caller, DeviceState.Of(device));
            }
            finally
            {
                ResetTheStates(device);
            }
        });
    }
}
