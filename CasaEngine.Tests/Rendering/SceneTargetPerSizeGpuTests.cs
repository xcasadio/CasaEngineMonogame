using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Rendering;

[Collection(GpuDeviceCollection.Name)]
public sealed class SceneTargetPerSizeGpuTests
{
    [GpuFact]
    public void TwoViewsOfDifferentSizes_KeepOneTargetEach_AndAnUnusedSizeIsReleased()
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
                // Shadows on a cleared back buffer view send it through the scene target.
                var world = new World();
                world.EnvironmentSettings.Shadows.Enabled = true;
                world.EnvironmentSettings.MarkDirty();
                var views = new List<RenderView> { View(world, 64), View(world, 65) };
                device.SetRenderTarget(null);

                for (int frame = 0; frame < 5; frame++)
                {
                    pipeline.Render(views);
                }

                Assert.Equal(2, pipeline.SceneTargetCreationCount);
                Assert.Equal(0, pipeline.SceneTargetDisposalCount);

                views.RemoveAt(1);
                for (int frame = 0; frame < HdrTargetEviction.MaxIdleRenders + 2; frame++)
                {
                    pipeline.Render(views);
                }

                Assert.Equal(2, pipeline.SceneTargetCreationCount);
                Assert.Equal(1, pipeline.SceneTargetDisposalCount);

                pipeline.Dispose();

                Assert.Equal(2, pipeline.SceneTargetDisposalCount);
            }
            finally
            {
                RenderTargetPool.Shared = previousShared;
                device.SetRenderTarget(null);
            }
        });
    }

    private static RenderView View(World world, int height)
        => new(world, new Camera2dComponent(), new BackBufferSurface(new Rectangle(0, 0, 64, height)))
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
