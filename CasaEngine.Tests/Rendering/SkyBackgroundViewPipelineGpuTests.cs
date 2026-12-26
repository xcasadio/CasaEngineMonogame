using System.Reflection;
using CasaEngine.Framework.Rendering;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>The textures of a sky pipeline can be released by the game that made it.</summary>
[Collection(GpuDeviceCollection.Name)]
public class SkyBackgroundViewPipelineGpuTests
{
    [GpuFact]
    public void Dispose_ReleasesTheResources_AndALaterDrawMakesNewOnes()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var pipeline = new SkyBackgroundViewPipeline(new SkySettings());
            Prepare(pipeline);
            var resources = Resources(pipeline);
            Assert.Equal(4, resources.Count);

            var disposable = Assert.IsAssignableFrom<IDisposable>(pipeline);
            disposable.Dispose();
            disposable.Dispose();

            Assert.All(resources, resource => Assert.True(resource.IsDisposed));
            Assert.Empty(Resources(pipeline));

            Prepare(pipeline);
            Assert.All(Resources(pipeline), resource => Assert.False(resource.IsDisposed));
            disposable.Dispose();
        });
    }

    [GpuFact]
    public void TheScene_FindsTheDeviceStates_ThatTheSkyFound()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            var scene = new StatesRecorder();
            using var pipeline = new SkyBackgroundViewPipeline(new SkySettings(), scene);
            using var target = new RenderTarget2D(device, 64, 64);
            var frame = new RenderFrame(Matrix.Identity,
                Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver4, 1f, 0.1f, 1000f), Vector3.Zero,
                new Rectangle(0, 0, 64, 64));
            device.SetRenderTarget(target);
            try
            {
                device.BlendState = BlendState.NonPremultiplied;
                device.DepthStencilState = DepthStencilState.DepthRead;
                device.RasterizerState = RasterizerState.CullClockwise;
                device.SamplerStates[0] = SamplerState.PointWrap;

                pipeline.RenderView(device, null!, in frame, []);

                Assert.Same(BlendState.NonPremultiplied, scene.Blend);
                Assert.Same(DepthStencilState.DepthRead, scene.DepthStencil);
                Assert.Same(RasterizerState.CullClockwise, scene.Rasterizer);
                Assert.Same(SamplerState.PointWrap, scene.Sampler);
            }
            finally
            {
                device.BlendState = BlendState.Opaque;
                device.DepthStencilState = DepthStencilState.Default;
                device.RasterizerState = RasterizerState.CullCounterClockwise;
                device.SamplerStates[0] = SamplerState.LinearWrap;
                device.SetRenderTarget(null);
            }
        });
    }

    private sealed class StatesRecorder : IViewRenderPipeline
    {
        public BlendState? Blend { get; private set; }

        public DepthStencilState? DepthStencil { get; private set; }

        public RasterizerState? Rasterizer { get; private set; }

        public SamplerState? Sampler { get; private set; }

        public void RenderView(GraphicsDevice graphicsDevice, RenderView view, in RenderFrame frame,
            IReadOnlyList<IViewFlushableRenderer> renderers)
        {
            Blend = graphicsDevice.BlendState;
            DepthStencil = graphicsDevice.DepthStencilState;
            Rasterizer = graphicsDevice.RasterizerState;
            Sampler = graphicsDevice.SamplerStates[0];
        }
    }

    private static void Prepare(SkyBackgroundViewPipeline pipeline)
    {
        Method("EnsureResources").Invoke(pipeline, [GpuDeviceHost.Instance.GraphicsDevice]);
        Method("EnsureLinearGradientTexture").Invoke(pipeline, null);
    }

    private static MethodInfo Method(string name)
        => typeof(SkyBackgroundViewPipeline).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)!;

    private static List<GraphicsResource> Resources(SkyBackgroundViewPipeline pipeline)
        => typeof(SkyBackgroundViewPipeline).GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
            .Select(field => field.GetValue(pipeline)).OfType<GraphicsResource>().ToList();
}
