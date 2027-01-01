using System.Linq;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Captures;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering.ParallaxLayers;

/// <summary>Where each view draws the root sprite of an entity with a parallax layer, without repetition (ADR-0612 D1 to D5).</summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class ParallaxLayerDrawGpuTests
{
    private const int Width = 128;
    private const int Height = 96;

    [GpuFact]
    public void WithItsDefaultSettings_TheSpriteIsDrawnToThePixelAsWithoutTheComponent()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            RenderFrame frame = LayerScene.FramePerspective(new Vector3(7f, 3f, 90f), new Vector3(2f, 1f, 0f), Width, Height);
            Color[] plain = Draw(false);

            Assert.True(plain.Distinct().Count() > 2);
            Assert.Equal(plain, Draw(true));

            Color[] Draw(bool layered)
            {
                using var scene = new LayerScene();
                StaticSpriteComponent sprite = scene.Sprite(scene.Texture(32, 24, Pattern), new Vector3(3f, -2f, 1f));
                sprite.LocalOrientation = Quaternion.CreateFromYawPitchRoll(0.2f, 0.1f, 0.4f);
                scene.Add("sprite", sprite, layered ? [new ParallaxLayerComponent()] : []);
                return scene.Render(in frame, Color.Black);
            }
        });
    }

    [GpuFact]
    public void EachView_ShowsTheLayerWhereItsOwnCameraPutsIt()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new LayerScene();
            scene.Add("hills", scene.Sprite(scene.Texture(16, Color.White), new Vector3(10f, 5f, 0f)), Layer(0.3f));

            foreach ((float x, float y) in new[] { (30f, 5f), (-20f, 15f), (30f, 5f) })
            {
                RenderFrame frame = LayerScene.Frame2D(x, y, Width, Height);
                AssertClose(new Vector3(10f + (x - 10f) * 0.7f, 5f + (y - 5f) * 0.7f, 0f), Assert.Single(scene.Queue(in frame)));
            }
        });
    }

    [GpuFact]
    public void AddedThenRemoved_InAWorldThatIsNotUpdated_TheLayerMovesTheSpriteThenGivesItBack()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new LayerScene();
            Entity entity = scene.Add("sky", scene.Sprite(scene.Texture(16, Color.White), Vector3.Zero));
            RenderFrame frame = LayerScene.Frame2D(20f, 0f, Width, Height);
            RenderFrame away = LayerScene.Frame2D(900f, 0f, Width, Height);
            var layer = Layer(0f);
            AssertClose(Vector3.Zero, Assert.Single(scene.Queue(in frame)));
            Assert.Empty(scene.Queue(in away));

            entity.AddComponent(layer);
            AssertClose(new Vector3(20f, 0f, 0f), Assert.Single(scene.Queue(in frame)));
            AssertClose(new Vector3(900f, 0f, 0f), Assert.Single(scene.Queue(in away)));

            layer.ViewShare = Vector2.One;
            layer.Offset = new Vector2(3f, 4f);
            AssertClose(new Vector3(3f, 4f, 0f), Assert.Single(scene.Queue(in frame)));

            entity.RemoveComponent(layer);
            AssertClose(Vector3.Zero, Assert.Single(scene.Queue(in frame)));
            layer.ViewShare = Vector2.Zero;
            Assert.Empty(scene.Queue(in away));

            // A disabled entity is not drawn, and its layer comes back with it.
            entity.AddComponent(layer);
            entity.IsEnabled = false;
            Assert.Empty(scene.Queue(in away));
            entity.IsEnabled = true;
            Assert.Single(scene.Queue(in away));
        });
    }

    [GpuFact]
    public void OfTwoLayers_TheFirstOneIsApplied_AndTheOtherTakesItsPlaceWhenItLeaves()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new LayerScene();
            ParallaxLayerComponent first = Layer(0f);
            ParallaxLayerComponent second = Layer(0.5f);
            Entity entity = scene.Add("sky", scene.Sprite(scene.Texture(16, Color.White), Vector3.Zero), first, second);
            RenderFrame frame = LayerScene.Frame2D(40f, 0f, Width, Height);

            AssertClose(new Vector3(40f, 0f, 0f), Assert.Single(scene.Queue(in frame)));
            entity.RemoveComponent(first);
            AssertClose(new Vector3(20f, 0f, 0f), Assert.Single(scene.Queue(in frame)));
        });
    }

    [GpuFact]
    public void UnderARootThatIsNotASprite_TheSpritesStayWhereTheyAre()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new LayerScene();
            Texture2D texture = scene.Texture(8, Color.White);
            var root = new TransformComponent { LocalPosition = new Vector3(1f, 2f, 0f) };
            root.AddChildComponent(scene.Sprite(texture, new Vector3(10f, 0f, 0f)));
            root.AddChildComponent(scene.Sprite(texture, new Vector3(-10f, 0f, 0f)));
            scene.Add("group", root, Layer(0f));
            RenderFrame frame = LayerScene.Frame2D(20f, 10f, Width, Height);

            List<Vector3> places = scene.Queue(in frame);

            Assert.Equal(2, places.Count);
            Assert.Contains(places, place => Vector3.Distance(place, new Vector3(11f, 2f, 0f)) < 1e-3f);
            Assert.Contains(places, place => Vector3.Distance(place, new Vector3(-9f, 2f, 0f)) < 1e-3f);
        });
    }

    [GpuTheory]
    [InlineData(0f)]
    [InlineData(0.3f)]
    public void TheDistanceBetweenTwoImages_IsMultipliedByTheShare_UnlessTheirOffsetsKeepIt(float share)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new LayerScene();
            Texture2D texture = scene.Texture(8, Color.White);
            ParallaxLayerComponent left = Layer(share);
            ParallaxLayerComponent right = Layer(share);
            scene.Add("left", scene.Sprite(texture, Vector3.Zero), left);
            scene.Add("right", scene.Sprite(texture, new Vector3(20f, 0f, 0f)), right);
            RenderFrame frame = LayerScene.Frame2D(5f, 3f, Width, Height);

            List<Vector3> places = scene.Queue(in frame);
            Assert.Equal(20f * share, MathF.Abs(places[1].X - places[0].X), 1e-3f);

            right.Offset = new Vector2(20f * (1f - share), 0f);
            places = scene.Queue(in frame);
            Assert.Equal(20f, MathF.Abs(places[1].X - places[0].X), 1e-3f);
        });
    }

    [GpuFact]
    public void AMirroredOrScaledSprite_KeepsTheDirectionAndTheUnitsOfItsSettings()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            foreach (SpriteBillboardMode billboard in new[] { SpriteBillboardMode.None, SpriteBillboardMode.FaceCamera })
            {
                foreach (var scale in new[] { new Vector3(-3f, 2f, 1f), new Vector3(2f, -0.5f, 1f), new Vector3(-1f, -1f, 1f) })
                {
                    using var scene = new LayerScene();
                    StaticSpriteComponent sprite = scene.Sprite(scene.Texture(8, Color.White), Vector3.Zero);
                    sprite.LocalScale = scale;
                    sprite.Billboard = billboard;
                    scene.Add("mirror", sprite, new ParallaxLayerComponent { Offset = new Vector2(5f, 3f) });
                    RenderFrame frame = LayerScene.Frame2D(0f, 0f, Width, Height);

                    AssertClose(new Vector3(5f, 3f, 0f), Assert.Single(scene.Queue(in frame)));
                }
            }
        });
    }

    [GpuFact]
    public void ASpriteThatFacesTheCamera_MovesInThePlaneTheViewDrawsItIn()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new LayerScene();
            StaticSpriteComponent sprite = scene.Sprite(scene.Texture(8, Color.White), Vector3.Zero);
            sprite.Billboard = SpriteBillboardMode.FaceCamera;
            scene.Add("sun", sprite, Layer(0f));
            foreach (Vector3 eye in new[] { new Vector3(60f, 20f, 90f), new Vector3(-80f, 5f, 40f) })
            {
                RenderFrame frame = LayerScene.FramePerspective(eye, new Vector3(10f, 30f, -5f), Width, Height);

                Vector3 place = Vector3.Transform(Assert.Single(scene.Queue(in frame)), frame.View);

                // In the middle of the picture, at the depth of the sprite.
                AssertClose(new Vector3(0f, 0f, Vector3.Transform(Vector3.Zero, frame.View).Z), place, 1e-2f);
            }
        });
    }

    [GpuTheory]
    [InlineData(0f)]
    [InlineData(0.3f)]
    [InlineData(1f)]
    public void DuringAShake_TheLayerIsDrawnAsAnOrdinarySpriteAtThePlaceItHasWithoutTheShake(float share)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            RenderFrame still = LayerScene.FramePerspective(new Vector3(12f, 4f, 90f), new Vector3(12f, 4f, 0f), Width, Height);
            using var layered = new LayerScene();
            layered.Add("layer", layered.Sprite(layered.Texture(32, 24, Pattern), Vector3.Zero), Layer(share));
            Vector3 place = Assert.Single(layered.Queue(in still));
            using var ordinary = new LayerScene();
            ordinary.Add("sprite", ordinary.Sprite(ordinary.Texture(32, 24, Pattern), place));

            foreach ((Vector3 position, Vector3 degrees) in new[]
                     {
                         (new Vector3(3f, -2f, 1f), Vector3.Zero),
                         (Vector3.Zero, new Vector3(2f, -3f, 15f)),
                     })
            {
                RenderFrame shaken = LayerScene.Shake(in still, position, degrees);

                Assert.Equal(place, Assert.Single(layered.Queue(in shaken)));
                AssertSame(ordinary.Render(in shaken, Color.Black), layered.Render(in shaken, Color.Black));
            }
        });
    }

    [GpuTheory]
    [InlineData(0f, false)]
    [InlineData(0f, true)]
    [InlineData(0.3f, false)]
    [InlineData(0.3f, true)]
    public void ACaptureOfAPartOfTheView_ShowsTheLayerWhereTheViewDoes(float share, bool shaken)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new LayerScene();
            Entity entity = scene.Add("layer", scene.Sprite(scene.Texture(64, 48, Pattern), new Vector3(-6f, 2f, 0f)), Layer(share));
            RenderFrame frame = LayerScene.FramePerspective(new Vector3(20f, 6f, 90f), new Vector3(20f, 6f, 0f), Width, Height);
            if (shaken)
            {
                frame = LayerScene.Shake(in frame, new Vector3(2f, 1f, 0f), new Vector3(0f, 0f, 8f));
            }

            Color[] view = scene.Render(in frame, Color.Black);

            // A rectangle of whole pixels, far from the middle of the picture.
            var cut = new Rectangle(8, 16, 56, 40);
            float unitsPerPixel = 2f * 90f * MathF.Tan(MathHelper.PiOver4 / 2f) / Height;
            Vector3 centre = Vector3.Transform(
                new Vector3((cut.Center.X - Width / 2f) * unitsPerPixel, (Height / 2f - cut.Center.Y) * unitsPerPixel, -90f), Matrix.Invert(frame.View));
            SceneCaptureCamera camera = SceneCaptureCamera.OfView(centre, cut.Width * unitsPerPixel, cut.Height * unitsPerPixel);
            Assert.True(camera.TryCreateShot(in frame, out SceneCaptureShot shot));

            using var spriteBatch = new SpriteBatch(scene.Device);
            var pass = new SceneCapturePass(scene.Device, [scene.Renderer], spriteBatch, scene.Texture(1, Color.White));
            using var target = new RenderTarget2D(scene.Device, cut.Width, cut.Height, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8, 0,
                RenderTargetUsage.PreserveContents);
            var description = new SceneCaptureDescription("Capture", scene.World, [entity], in camera, cut.Width, cut.Height, Color.Black);
            pass.Render(description, in shot, default, target, false, null);
            scene.Device.SetRenderTarget(null);
            var captured = new Color[cut.Width * cut.Height];
            target.GetData(captured);

            var expected = new Color[captured.Length];
            for (int index = 0; index < expected.Length; index++)
            {
                expected[index] = view[(cut.Y + index / cut.Width) * Width + cut.X + index % cut.Width];
            }

            Assert.True(expected.Distinct().Count() > 4, "the rectangle should show the layer");
            AssertSame(expected, captured);
        });
    }

    [GpuFact]
    public void ALayerIsDrawnWhenItsSpriteIsOutOfTheView_AndIsNotQueuedWhenTheViewCannotShowIt()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new LayerScene();
            ParallaxLayerComponent layer = Layer(0f);
            scene.Add("sky", scene.Sprite(scene.Texture(16, Color.White), new Vector3(5000f, 0f, 0f)), layer);
            RenderFrame frame = LayerScene.Frame2D(0f, 0f, Width, Height);

            AssertClose(Vector3.Zero, Assert.Single(scene.Queue(in frame)));

            // Just out of the picture, then just in it.
            layer.Offset = new Vector2(Width / 2f + 8.5f, 0f);
            Assert.Empty(scene.Queue(in frame));
            layer.Offset = new Vector2(Width / 2f + 7.5f, 0f);
            Assert.Single(scene.Queue(in frame));

            // Behind the camera.
            RenderFrame behind = LayerScene.FramePerspective(new Vector3(0f, 0f, -50f), new Vector3(0f, 0f, -100f), Width, Height);
            Assert.Empty(scene.Queue(in behind));
        });
    }

    [GpuFact]
    public void TwoBlendedLayersOfOnePlane_FollowTheirDrawOrder_WhereverTheViewPutsThem()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            foreach (int order in new[] { -1, 1 })
            {
                using var scene = new LayerScene();
                Entity red = AddBlended(scene, Color.Red, order);
                AddBlended(scene, Color.Blue, 0);
                Assert.NotNull(red);
                RenderFrame frame = LayerScene.Frame2D(30f, 0f, Width, Height);

                Color centre = scene.Render(in frame, Color.Black)[Height / 2 * Width + Width / 2];

                Assert.Equal(order < 0 ? Color.Blue : Color.Red, centre);
            }

            static Entity AddBlended(LayerScene scene, Color color, int drawOrder)
            {
                StaticSpriteComponent sprite = scene.Sprite(scene.Texture(16, color), Vector3.Zero);
                sprite.BlendMode = SpriteBlendMode.AlphaBlend;
                sprite.DrawOrder = drawOrder;
                return scene.Add(color.ToString(), sprite, Layer(0f));
            }
        });
    }

    [GpuFact]
    public void DrawingFiftyLayers_AllocatesNothing()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new LayerScene();
            Texture2D texture = scene.Texture(16, Color.White);
            for (int index = 0; index < 50; index++)
            {
                scene.Add("layer", scene.Sprite(texture, new Vector3(index, 0f, -index)), Layer(index / 50f));
            }

            RenderFrame frame = LayerScene.Frame2D(40f, 3f, Width, Height);
            for (int index = 0; index < 5; index++)
            {
                DrawAndForget();
            }

            long before = AllocationWindow.Start();
            for (int index = 0; index < 10; index++)
            {
                scene.World.Draw(in frame);
            }

            Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
            Assert.Equal(500, scene.Harness.Queue.Count);

            void DrawAndForget()
            {
                for (int index = 0; index < 10; index++)
                {
                    scene.World.Draw(in frame);
                }

                scene.Clear();
            }
        });
    }

    private static ParallaxLayerComponent Layer(float share) => new() { ViewShare = new Vector2(share) };

    private static Color Pattern(int x, int y) => new(40 + x * 3, 30 + y * 4, (x / 4 + y / 4) % 2 == 0 ? 220 : 60, 255);

    // A pixel on an edge may go to either side: the matrices are not the same to the last bit.
    private static void AssertSame(Color[] expected, Color[] actual)
    {
        int different = expected.Where((color, index) => color != actual[index]).Count();
        Assert.True(different <= expected.Length / 200, $"{different} pixels of {expected.Length} differ");
    }

    private static void AssertClose(Vector3 expected, Vector3 actual, float tolerance = 1e-3f)
        => Assert.True(Vector3.Distance(expected, actual) < tolerance, $"expected {expected}, was {actual}");
}
