using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Rendering;

/// <summary>Drawing allocates nothing: the technique name of a lit material, and what each view adds to a render.</summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class DrawAllocationTests
{
    [Fact]
    public void TheTechniqueNameOfALitMaterial_IsReadWithoutAllocating()
    {
        // The vertex colour variants are the ones whose name used to be assembled at each call.
        var features = new[] { ShaderFeature.VertexColor, ShaderFeature.VertexColor | ShaderFeature.BasColorTexture,
            ShaderFeature.VertexColor | ShaderFeature.BasColorTexture | ShaderFeature.NormalMap };
        var length = 0;

        var before = AllocationWindow.Start();
        for (var i = 0; i < features.Length; i++)
        {
            length += LitDiffuseMaterial.GetTechniqueName(features[i], oneLight: false, hasReflection: false).Length;
            length += LitDiffuseMaterial.GetTechniqueName(features[i], oneLight: true, hasReflection: false).Length;
            length += LitDiffuseMaterial.GetTechniqueName(features[i], oneLight: false, hasReflection: true).Length;
        }

        var bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.True(length > 0);
        Assert.Equal(0, bytes);
    }

    // What one more view costs a render, once warm: the render itself may allocate, a view must not add to it.
    [GpuFact]
    public void AViewAddsNoAllocationToARender()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            var previousShared = RenderTargetPool.Shared;
            using var pool = new RenderTargetPool(device);
            using var spriteBatch = new SpriteBatch(device);
            RenderTargetPool.Shared = pool;
            var pipeline = new RenderPipeline(device, Array.Empty<IViewFlushableRenderer>(), spriteBatch);
            try
            {
                var world = new World();
                var one = new List<RenderView> { View(world, 64) };
                var three = new List<RenderView> { View(world, 64), View(world, 64), View(world, 64) };
                device.SetRenderTarget(null);

                var bytesOfOne = Measure(pipeline, one);
                var bytesOfThree = Measure(pipeline, three);

                Assert.Equal(bytesOfOne, bytesOfThree);
            }
            finally
            {
                pipeline.Dispose();
                RenderTargetPool.Shared = previousShared;
                device.SetRenderTarget(null);
            }
        });
    }

    private static long Measure(RenderPipeline pipeline, List<RenderView> views)
    {
        for (var frame = 0; frame < 20; frame++)
        {
            pipeline.Render(views);
        }

        var before = AllocationWindow.Start();
        for (var frame = 0; frame < 100; frame++)
        {
            pipeline.Render(views);
        }

        return GC.GetAllocatedBytesForCurrentThread() - before;
    }

    private static RenderView View(World world, int size)
        => new(world, new Camera2dComponent(), new BackBufferSurface(new Rectangle(0, 0, size, size)))
        {
            Pipeline = new NothingPipeline()
        };

    private sealed class NothingPipeline : IViewRenderPipeline
    {
        public void RenderView(GraphicsDevice graphicsDevice, RenderView view, in RenderFrame frame,
            IReadOnlyList<IViewFlushableRenderer> renderers)
        {
        }
    }
}
