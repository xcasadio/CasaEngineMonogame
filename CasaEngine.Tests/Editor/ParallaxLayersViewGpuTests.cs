using CasaEngine.Editor.Runtime.Overlays;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Captures;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Rendering.ParallaxLayers;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>What an edit view draws of the parallax layers, beside a view that moves them (ADR-0612 D8).</summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class ParallaxLayersViewGpuTests
{
    private const int Width = 128;
    private const int Height = 96;

    [GpuFact]
    public void AnEditView_DrawsALayerAtItsPlace_WithItsOffsetAndItsCopies()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new LayerScene();
            var layer = new ParallaxLayerComponent { ViewShare = Vector2.Zero, Offset = new Vector2(5f, -3f) };
            scene.Add("hills", scene.Sprite(scene.Texture(16, Color.White), new Vector3(10f, 0f, 0f)), layer);
            RenderFrame game = LayerScene.Frame2D(30f, 0f, Width, Height);
            RenderFrame edit = game with { ShowsParallaxLayersInPlace = true };

            Assert.Equal(new Vector3(35f, -3f, 0f), Assert.Single(scene.Queue(in game)));
            Assert.Equal(new Vector3(15f, -3f, 0f), Assert.Single(scene.Queue(in edit)));

            // The copies cover the edit view too: one row, across the whole picture.
            layer.RepeatSize = new Vector2(16f, 0f);
            Color[] picture = scene.Render(in edit, Color.Black);
            for (int x = 0; x < Width; x++)
            {
                Assert.Equal(Color.White, picture[(Height / 2 + 3) * Width + x]);
                Assert.Equal(Color.Black, picture[(Height / 2 - 12) * Width + x]);
            }
        });
    }

    [GpuTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheParallax_DoesNotDependOnTheHiddenEntities(bool drawsHiddenEntities)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new LayerScene();
            Entity hidden = scene.Add("hidden", scene.Sprite(scene.Texture(16, Color.White), Vector3.Zero), new ParallaxLayerComponent { ViewShare = Vector2.Zero });
            hidden.IsVisible = false;
            RenderFrame game = LayerScene.Frame2D(30f, 0f, Width, Height);

            foreach ((bool inPlace, float expected) in new[] { (true, 0f), (false, 30f) })
            {
                RenderFrame frame = game with { ShowsParallaxLayersInPlace = inPlace };
                scene.World.Draw(in frame, drawsHiddenEntities);
                List<float> places = scene.Read(entry => ((Matrix)WorldVideoHarness.Field(entry, "WorldMatrix")).Translation.X);
                scene.Clear();

                Assert.Equal(drawsHiddenEntities ? [expected] : [], places);
            }
        });
    }

    // The edit view and the corner preview of a camera, drawn one after the other by the pipeline of the editor.
    [GpuFact]
    public void TwoViewsOfOneWorld_EachFollowTheirOwnSetting()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new LayerScene();
            scene.Add("sky", scene.Sprite(scene.Texture(16, Color.White), Vector3.Zero), new ParallaxLayerComponent { ViewShare = Vector2.Zero });
            RenderTargetPool previousShared = RenderTargetPool.Shared;
            using var pool = new RenderTargetPool(scene.Device);
            RenderTargetPool.Shared = pool;
            try
            {
                using var spriteBatch = new SpriteBatch(scene.Device);
                using var pipeline = new RenderPipeline(scene.Device, [scene.Renderer], spriteBatch);
                pipeline.SetTonemapEffect(GpuDeviceHost.Instance.Game.Content.Load<Effect>(BuiltInShaderCatalog.TonemapContentName));
                using var editSurface = new RenderTargetSurface(scene.Device, 64, 64, SurfaceFormat.Color, DepthFormat.Depth24, pool);
                using var cornerSurface = new RenderTargetSurface(scene.Device, 64, 64, SurfaceFormat.Color, DepthFormat.Depth24, pool);
                RenderView edit = NewView(editSurface);
                edit.Pipeline = new OverlayViewPipeline();
                edit.ShowsParallaxLayersInPlace = true;
                RenderView corner = NewView(cornerSurface);

                pipeline.Render([edit, corner]);

                // The camera is over (20, 0), two pixels per unit.
                Assert.Equal((Color.Black, Color.White), (At(editSurface, 32), At(editSurface, 0)));
                Assert.Equal((Color.White, Color.Black), (At(cornerSurface, 32), At(cornerSurface, 0)));

                RenderView NewView(IRenderSurface surface)
                {
                    var camera = new PerspectiveCameraComponent { NearPlane = 1f, FarPlane = 100f, FieldOfView = MathHelper.PiOver2 };
                    camera.SetPositionAndTarget(new Vector3(20f, 0f, 16f), new Vector3(20f, 0f, 0f));
                    camera.OnScreenResized(64, 64);
                    return new RenderView(scene.World, camera, surface) { IsActive = true, ClearColor = Color.Black };
                }
            }
            finally
            {
                RenderTargetPool.Shared = previousShared;
            }

            static Color At(RenderTargetSurface surface, int x)
            {
                var pixel = new Color[1];
                surface.RenderTarget.GetData(0, new Rectangle(x, 32, 1, 1), pixel, 0, 1);
                return pixel[0];
            }
        });
    }

    [GpuFact]
    public void AnImageTakenFromAnEditView_ShowsTheLayersAsItDoes()
    {
        RenderFrame frame = LayerScene.Frame2D(30f, 0f, Width, Height);
        SceneCaptureCamera camera = SceneCaptureCamera.OfView(Vector3.Zero, 10f, 10f);

        Assert.True(camera.TryCreateShot(in frame, out SceneCaptureShot game));
        frame = frame with { ShowsParallaxLayersInPlace = true };
        Assert.True(camera.TryCreateShot(in frame, out SceneCaptureShot edit));

        Assert.False(game.ShowsParallaxLayersInPlace);
        Assert.True(edit.ShowsParallaxLayersInPlace);
    }
}
