using System.Reflection;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Rendering.Draw2D;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// Audit S15-D3: drawing the 2d queues leaves the states of the device as they were.
/// </summary>
public sealed class Renderer2DDeviceStateTests
{
    [GpuFact]
    public void Flush_LeavesTheStatesOfTheDeviceAsTheyWere()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            GraphicsDevice device = GpuDeviceHost.Instance.GraphicsDevice;
            var harness = new WorldVideoHarness(null, device);
            using var spriteBatch = new SpriteBatch(device);
            using var target = new RenderTarget2D(device, 16, 16);
            var renderer = new Renderer2DComponent(harness.Game) { SpriteBatch = spriteBatch };
            var lines = (Line2dRenderer)typeof(Renderer2DComponent)
                .GetField("_line2dRenderer", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(renderer)!;
            lines.Initialize(device);

            var previousBlend = device.BlendState;
            var previousDepth = device.DepthStencilState;
            var previousRasterizer = device.RasterizerState;
            var previousSampler = device.SamplerStates[0];
            try
            {
                device.SetRenderTarget(target);
                device.BlendState = BlendState.Additive;
                device.DepthStencilState = DepthStencilState.DepthRead;
                device.RasterizerState = RasterizerState.CullClockwise;
                device.SamplerStates[0] = SamplerState.AnisotropicWrap;
                renderer.DrawLine(Vector2.Zero, new Vector2(8f, 8f), Color.White, 0f, new Rectangle(0, 0, 16, 16));

                renderer.Flush(default);

                Assert.Same(BlendState.Additive, device.BlendState);
                Assert.Same(DepthStencilState.DepthRead, device.DepthStencilState);
                Assert.Same(RasterizerState.CullClockwise, device.RasterizerState);
                Assert.Same(SamplerState.AnisotropicWrap, device.SamplerStates[0]);
            }
            finally
            {
                device.SetRenderTarget(null);
                device.BlendState = previousBlend;
                device.DepthStencilState = previousDepth;
                device.RasterizerState = previousRasterizer;
                device.SamplerStates[0] = previousSampler;
            }
        });
    }
}
