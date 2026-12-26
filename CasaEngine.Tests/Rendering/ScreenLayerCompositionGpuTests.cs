using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// The frame the render pipeline gives to the screen-space layers of a view, on a real device (ADR-0391): after the tonemapping
/// of the linear HDR pipeline it says that the view is composed after the tonemapping (display colours, no scene depth bound);
/// in the legacy pipeline it does not. Skipped where no device can be created.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class ScreenLayerCompositionGpuTests
{
    [GpuTheory]
    [InlineData(ColorPipelineMode.LinearHdr, true)]
    [InlineData(ColorPipelineMode.Legacy, false)]
    public void TheScreenLayers_AreToldWhetherTheViewIsComposedAfterTheTonemapping(ColorPipelineMode mode, bool expected)
    {
        var layer = new RecordingLayer();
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
                pipeline.SetTonemapEffect(GpuDeviceHost.Instance.Game.Content.Load<Effect>(BuiltInShaderCatalog.TonemapContentName));

                using var surface = new RenderTargetSurface(device, 32, 24, SurfaceFormat.Color, DepthFormat.Depth24, pool);
                var world = new World();
                world.EnvironmentSettings.ColorPipeline.Mode = mode;
                world.EnvironmentSettings.MarkDirty();
                var camera = new PerspectiveCameraComponent();
                camera.SetPositionAndTarget(new Vector3(0.0f, 0.0f, -5.0f), Vector3.Zero);
                camera.OnScreenResized(32, 24);
                camera.FarPlane = 1000.0f;
                camera.NearPlane = 1.0f;
                var view = new RenderView(world, camera, surface);
                view.RegisterScreenLayer(layer, ScreenLayerOrder.Screen2D);

                pipeline.Render(new[] { view });
            }
            finally
            {
                RenderTargetPool.Shared = previousShared;
            }
        });

        Assert.Equal(1, layer.Calls);
        Assert.Equal(expected, layer.ComposedAfterTonemap);
    }

    private sealed class RecordingLayer : IScreenLayer
    {
        public int Calls { get; private set; }

        public bool ComposedAfterTonemap { get; private set; }

        public void Draw(GraphicsDevice graphicsDevice, RenderView view, in RenderFrame frame)
        {
            Calls++;
            ComposedAfterTonemap = frame.ComposedAfterTonemap;
        }
    }
}
