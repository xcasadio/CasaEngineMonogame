using System.Linq;
using CasaEngine.Core.Logging;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Rendering.Captures;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;
using Xunit.Abstractions;

namespace CasaEngine.Tests.Rendering.ParallaxLayers;

/// <summary>The repetition of a parallax layer over the view (ADR-0612 D4), read in the pixels and in the queue.</summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class ParallaxLayerRepeatGpuTests
{
    private static readonly Color Background = Color.Magenta;
    private static readonly Color Witness = Color.Lime;

    // The image in its sheet, with the witness colour all around it.
    private static readonly Rectangle Source = new(5, 9, 24, 16);

    private readonly ITestOutputHelper _output;

    public ParallaxLayerRepeatGpuTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [GpuTheory]
    [InlineData(320, 240)]
    [InlineData(1280, 720)]
    [InlineData(3840, 2160)]
    public void AnImageOfASheet_RepeatsOverTheWholeView_TexelForTexel(int width, int height)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            foreach (float scale in new[] { 1f, 3f, 1.3f, 2.7f })
            {
                // Offsets that put the edge of a copy on the edge of a pixel, and between two.
                foreach (var offset in new[] { Vector2.Zero, new Vector2(0.25f, -0.4f), new Vector2(-1234.56f, 777.3f) })
                {
                    using var scene = new LayerScene();
                    StaticSpriteComponent sprite = scene.Sprite(Sheet(scene), Vector3.Zero, Source, Point.Zero);
                    sprite.LocalScale = new Vector3(scale, scale, 1f);
                    scene.Add("sky", sprite, new ParallaxLayerComponent
                    {
                        RepeatSize = new Vector2(Source.Width, Source.Height) * scale,
                        Offset = offset,
                    });
                    RenderFrame frame = LayerScene.Frame2D(0f, 0f, width, height);

                    Color[] pixels = scene.Render(in frame, Background);

                    int wrong = 0;
                    for (int index = 0; index < pixels.Length; index++)
                    {
                        Color pixel = pixels[index];
                        if (pixel == Background || pixel == Witness)
                        {
                            Assert.Fail($"scale {scale}, offset {offset}: pixel {index % width}, {index / width} is {pixel}");
                        }

                        // The texel of the middle of the pixel, composed apart; an edge of texel on the middle may go to either side.
                        float x = (index % width + 0.5f - width / 2f - offset.X) / scale;
                        float y = (index / width + 0.5f - height / 2f + offset.Y) / scale;
                        wrong += pixel == ImageTexel(x, y) ? 0 : IsNearATexelEdge(x, 0.02f) || IsNearATexelEdge(y, 0.02f) ? 0 : 1;
                    }

                    Assert.Equal(0, wrong);
                }
            }
        });
    }

    [GpuFact]
    public void OnOneAxis_TheImageAppearsOnceOnTheOther()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new LayerScene();
            scene.Add("hills", scene.Sprite(Sheet(scene), Vector3.Zero, Source, Point.Zero), new ParallaxLayerComponent { RepeatSize = new Vector2(Source.Width, 0f) });
            RenderFrame frame = LayerScene.Frame2D(0f, 0f, 320, 240);

            Color[] pixels = scene.Render(in frame, Background);

            for (int index = 0; index < pixels.Length; index++)
            {
                int row = index / 320 - 120;
                Color expected = row >= 0 && row < Source.Height ? ImageTexel(index % 320 - 160 + 0.5f, row + 0.5f) : Background;
                Assert.Equal(expected, pixels[index]);
            }
        });
    }

    [GpuTheory]
    [InlineData(1f, 1f)]
    [InlineData(-1f, 1f)]
    [InlineData(1f, -1f)]
    [InlineData(-1f, -1f)]
    public void ACellLargerThanTheImage_LeavesAGap_AndAMirrorTurnsEachCopyInItsPlace(float mirrorX, float mirrorY)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new LayerScene();
            StaticSpriteComponent sprite = scene.Sprite(Sheet(scene), Vector3.Zero, Source, new Point(12, 8));
            sprite.LocalScale = new Vector3(mirrorX, mirrorY, 1f);
            scene.Add("stars", sprite, new ParallaxLayerComponent { RepeatSize = new Vector2(40f, 30f) });
            RenderFrame frame = LayerScene.Frame2D(0f, 0f, 320, 240);

            Color[] pixels = scene.Render(in frame, Background);

            // The same copies, one sprite each.
            using var copies = new LayerScene();
            Texture2D sheet = Sheet(copies);
            for (int column = -5; column <= 5; column++)
            {
                for (int row = -5; row <= 5; row++)
                {
                    StaticSpriteComponent copy = copies.Sprite(sheet, new Vector3(column * 40f, row * 30f, 0f), Source, new Point(12, 8));
                    copy.LocalScale = new Vector3(mirrorX, mirrorY, 1f);
                    copies.Add("copy", copy);
                }
            }

            Assert.Equal(copies.Render(in frame, Background), pixels);
        });
    }

    [GpuFact]
    public void ACellSmallerThanTheImage_CutsIt_AndSaysItOnce()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var logger = new CapturingLogger();
            Logs.AddLogger(logger);
            try
            {
                using var scene = new LayerScene();
                scene.Add("sky", scene.Sprite(Sheet(scene), Vector3.Zero, Source, Point.Zero), new ParallaxLayerComponent { RepeatSize = new Vector2(10f, 16f) });
                RenderFrame frame = LayerScene.Frame2D(0f, 0f, 320, 240);

                Color[] pixels = scene.Render(in frame, Background);
                scene.Render(in frame, Background);

                for (int index = 0; index < pixels.Length; index++)
                {
                    int x = (index % 320 + 320 - 160) % 10;
                    Assert.Equal(ImageTexel(x + 0.5f, index / 320 - 120 + 0.5f), pixels[index]);
                }

                Assert.Contains("'sky'", Assert.Single(logger.Warnings, warning => warning.Contains("repeat_size")));
            }
            finally
            {
                Logs.RemoveLogger(logger);
            }
        });
    }

    [GpuFact]
    public void WithMipmaps_NoLineShowsBetweenTwoCopies()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new LayerScene();

            // Each level has its own colour: a jump of level at the edge of a copy would show.
            using var texture = new Texture2D(scene.Device, 32, 32, true, SurfaceFormat.Color);
            Color[] levels = [Color.Red, Color.Blue, Color.Yellow, Color.Cyan, Color.White, Color.Black];
            for (int level = 0; level < texture.LevelCount; level++)
            {
                int size = 32 >> level;
                texture.SetData(level, null, Enumerable.Repeat(levels[level], size * size).ToArray(), 0, size * size);
            }

            StaticSpriteComponent sprite = scene.Sprite(texture, Vector3.Zero);
            sprite.LocalScale = new Vector3(0.25f, 0.25f, 1f);
            scene.Add("sky", sprite, new ParallaxLayerComponent { RepeatSize = new Vector2(8f) });
            RenderFrame frame = LayerScene.Frame2D(0.3f, 0.2f, 320, 240);

            Assert.Equal(Color.Yellow, Assert.Single(scene.Render(in frame, Background).Distinct()));
        });
    }

    [GpuTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void InPerspective_ARepeatedLayerCoversTheView_ShakenToo(bool shaken)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            foreach (SpriteBillboardMode billboard in new[] { SpriteBillboardMode.None, SpriteBillboardMode.FaceCamera })
            {
                using var scene = new LayerScene();
                StaticSpriteComponent sprite = scene.Sprite(scene.Texture(64, Color.White), new Vector3(0f, 0f, -300f));
                sprite.Billboard = billboard;
                scene.Add("sky", sprite, new ParallaxLayerComponent { ViewShare = Vector2.Zero, RepeatSize = new Vector2(64f) });
                RenderFrame frame = LayerScene.FramePerspective(new Vector3(50f, 20f, 200f), new Vector3(70f, 10f, -300f), 640, 360);
                if (shaken)
                {
                    frame = LayerScene.Shake(in frame, new Vector3(8f, -6f, 3f), new Vector3(4f, -6f, 25f));
                }

                Assert.Equal(Color.White, Assert.Single(scene.Render(in frame, Background).Distinct()));
            }
        });
    }

    // The 3D view of the editor: an infinite far plane.
    [GpuFact]
    public void WithAnInfiniteFarPlane_ARepeatedGroundStopsJustBelowItsHorizon()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            const int width = 1280;
            const int height = 720;
            using var scene = new LayerScene();
            StaticSpriteComponent sprite = scene.Sprite(scene.Texture(64, Color.White), Vector3.Zero);
            sprite.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -MathHelper.PiOver2);
            scene.Add("ground", sprite, new ParallaxLayerComponent { RepeatSize = new Vector2(64f) });
            var eye = new Vector3(500f, 30f, -700f);
            Matrix view = Matrix.CreateLookAt(eye, eye + Vector3.Forward, Vector3.Up);
            Matrix projection = Matrix.CreatePerspectiveFieldOfView(MathHelper.ToRadians(60f), width / (float)height, 0.1f, float.PositiveInfinity);
            var frame = new RenderFrame(view, projection, eye, new Rectangle(0, 0, width, height));

            Color[] pixels = scene.Render(in frame, Background);

            for (int column = 0; column < width; column += 16)
            {
                int first = 0;
                while (first < height && pixels[first * width + column] == Background)
                {
                    first++;
                }

                Assert.InRange(first, height / 2, height / 2 + 1);
                for (int row = first; row < height; row++)
                {
                    Assert.Equal(Color.White, pixels[row * width + column]);
                }
            }

            // In the plane, edge-on.
            var inside = new Vector3(500f, 0f, -700f);
            var edgeOn = new RenderFrame(Matrix.CreateLookAt(inside, inside + Vector3.Forward, Vector3.Up), projection, inside, frame.ViewportRect);
            Assert.Empty(scene.Queue(in edgeOn));
        });
    }

    [GpuFact]
    public void OneEntryIsQueued_WhateverTheNumberOfCopies_AndNoneWhenTheViewShowsNoCopy()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new LayerScene();
            var layer = new ParallaxLayerComponent { RepeatSize = new Vector2(4f) };
            scene.Add("sky", scene.Sprite(scene.Texture(4, Color.White), new Vector3(9000f, 0f, 0f)), layer);
            RenderFrame frame = LayerScene.Frame2D(0f, 0f, 320, 240);
            Assert.Single(scene.Queue(in frame));

            // Above the view on the axis without repetition.
            layer.RepeatSize = new Vector2(4f, 0f);
            Assert.Single(scene.Queue(in frame));
            layer.Offset = new Vector2(0f, 123f);
            Assert.Empty(scene.Queue(in frame));

            // The whole view between two copies.
            layer.Offset = new Vector2(500f, 0f);
            layer.RepeatSize = new Vector2(1000f, 0f);
            Assert.Empty(scene.Queue(in frame));

            RenderFrame behind = LayerScene.FramePerspective(new Vector3(0f, 0f, -50f), new Vector3(0f, 0f, -100f), 320, 240);
            layer.RepeatSize = new Vector2(4f);
            Assert.Empty(scene.Queue(in behind));
        });
    }

    [GpuFact]
    public void OnATiltedPlane_ARepeatedLayerIsSortedAsTheSameSpriteWithoutRepetition()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            Assert.Equal(Order(Vector2.Zero), Order(new Vector2(16f)));

            static List<Color> Order(Vector2 repeatSize)
            {
                using var scene = new LayerScene();
                Texture2D texture = scene.Texture(16, Color.White);
                for (int index = 0; index < 5; index++)
                {
                    StaticSpriteComponent other = scene.Sprite(texture, new Vector3(0f, 0f, index * 10f - 25f));
                    other.Translucent = true;
                    other.Color = new Color(index, 0, 0);
                    scene.Add("other", other);
                }

                StaticSpriteComponent sprite = scene.Sprite(texture, Vector3.Zero);
                sprite.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -1.3f);
                sprite.Translucent = true;
                sprite.Color = Color.Blue;
                scene.Add("layer", sprite, new ParallaxLayerComponent { Offset = new Vector2(0.5f, 0f), RepeatSize = repeatSize });
                RenderFrame frame = LayerScene.FramePerspective(new Vector3(0f, 20f, 100f), new Vector3(0f, 0f, 0f), 320, 240);
                scene.World.Draw(in frame);
                scene.Renderer.FillVertices(frame.View);
                List<Color> order = scene.Read(entry => (Color)WorldVideoHarness.Field(entry, "Color"));
                scene.Clear();
                Assert.Equal(6, order.Count);
                return order;
            }
        });
    }

    [GpuTheory]
    [InlineData(5f, 2f)]
    [InlineData(-2f, -5f)]
    [InlineData(0f, 2f)]
    [InlineData(-5f, -2f)]
    public void ARepeatedAdditiveMist_IsDrawnBetweenTheModelsBehindAndInFront(float modelPlace, float mist)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new CaptureTestScene();
            using var sprites = new LayerScene(scene.Harness);
            StaticSpriteComponent sprite = sprites.Sprite(scene.Texture(new Color(0, 0, 200), 8), new Vector3(200f, 0f, mist));
            sprite.BlendMode = SpriteBlendMode.Additive;
            sprites.Add("mist", sprite, new ParallaxLayerComponent { ViewShare = Vector2.Zero, RepeatSize = new Vector2(8f) });
            var material = new UnlitTextureMaterial
            {
                Tint = new Color(200, 0, 0), BlendState = BlendState.NonPremultiplied, Queue = RenderQueue.Transparent,
                DepthStencilState = DepthStencilState.DepthRead, RasterizerState = RasterizerState.CullNone,
            };
            RenderFrame frame = CaptureTestScene.Frame();

            scene.BindTarget(Color.Black);
            scene.World.Draw(in frame);
            scene.Static.AddMesh(scene.Quad(8f, material), Matrix.CreateTranslation(0f, 0f, modelPlace), Matrix.Identity, null, null, null, false, false, null,
                MeshRenderLayer.Default, 0);
            var view = new RenderView(scene.World, null, null);
            DefaultViewPipeline.FlushRenderers(scene.Device, view, in frame, [scene.Static, scene.Sprites]);
            Color[] pixels = scene.ReadTarget();

            // An opaque red drawn after the mist covers it; drawn before, the mist adds to it.
            bool behind = mist < modelPlace;
            Color model = CaptureTestScene.At(pixels, 0f, 0f);
            Assert.Equal(behind ? 0 : 200, model.B);
            Assert.Equal(200, model.R);
            Assert.Equal(200, CaptureTestScene.At(pixels, 12f, 12f).B);
        });
    }

    [GpuFact]
    public void TheDepthOfARepeatedLayer_IsWrittenForEveryCopy_AndNotBetweenThem()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new LayerScene();
            scene.Add("stars", scene.Sprite(scene.Texture(8, Color.White), new Vector3(0f, 0f, -100f), null, Point.Zero),
                new ParallaxLayerComponent { RepeatSize = new Vector2(16f) });
            RenderFrame frame = LayerScene.Frame2D(0f, 0f, 64, 64);
            using var target = new RenderTarget2D(scene.Device, 64, 64, false, SurfaceFormat.Single, DepthFormat.Depth24);
            scene.Device.SetRenderTarget(target);
            scene.Device.ScissorRectangle = target.Bounds;
            scene.Device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer, Vector4.One, 1f, 0);
            scene.World.Draw(in frame);
            scene.Renderer.FlushDepth(in frame);
            scene.Clear();
            scene.Device.SetRenderTarget(null);
            var depths = new float[64 * 64];
            target.GetData(depths);

            Vector4 clip = Vector4.Transform(new Vector4(0f, 0f, -100f, 1f), frame.ViewProjection);
            for (int index = 0; index < depths.Length; index++)
            {
                bool covered = index % 64 % 16 < 8 && index / 64 % 16 < 8;
                Assert.Equal(covered ? clip.Z / clip.W : 1f, depths[index], 1e-4f);
            }
        });
    }

    [GpuFact]
    public void FiftyRepeatedLayers_AllocateNothing_AndTheirCostIsMeasured()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new LayerScene();
            Texture2D texture = scene.Texture(64, Color.White);
            for (int index = 0; index < 50; index++)
            {
                scene.Add("layer", scene.Sprite(texture, new Vector3(index, 0f, -index)),
                    new ParallaxLayerComponent { ViewShare = new Vector2(index / 50f), RepeatSize = new Vector2(64f) });
            }

            RenderFrame frame = LayerScene.Frame2D(40f, 3f, 320, 240);
            using var target = new RenderTarget2D(scene.Device, 320, 240, false, SurfaceFormat.Color, DepthFormat.Depth24);
            scene.Device.SetRenderTarget(target);
            for (int index = 0; index < 200; index++)
            {
                scene.World.Draw(in frame);
                scene.Renderer.Flush(in frame);
            }

            long queued = 0;
            long before = AllocationWindow.Start();
            long start = System.Diagnostics.Stopwatch.GetTimestamp();
            for (int index = 0; index < 200; index++)
            {
                long draw = System.Diagnostics.Stopwatch.GetTimestamp();
                scene.World.Draw(in frame);
                queued += System.Diagnostics.Stopwatch.GetTimestamp() - draw;
                scene.Renderer.Flush(in frame);
            }

            long total = System.Diagnostics.Stopwatch.GetTimestamp() - start;
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            scene.Device.SetRenderTarget(null);
            double ticksPerMicrosecond = System.Diagnostics.Stopwatch.Frequency / 1e6;
            _output.WriteLine($"50 repeated layers, one view: {queued / ticksPerMicrosecond / 200:F1} us to queue them, {total / ticksPerMicrosecond / 200:F1} us with the draw calls, on the CPU.");

            Assert.Equal(0, allocated);
        });
    }

    private sealed class CapturingLogger : ILogger
    {
        public List<string> Warnings { get; } = new();

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg) => Warnings.Add(msg);
        public void WriteError(string msg) { }
    }

    private static Texture2D Sheet(LayerScene scene) => scene.Texture(48, 40, (x, y) =>
        Source.Contains(x, y) ? ImageColor(x - Source.X, y - Source.Y) : Witness);

    // A colour of its own for each texel of the image.
    private static Color ImageColor(int x, int y) => new(10 + x * 10, 20 + y * 12, 128, 255);

    // The texel of an endless wall of copies, in texels from the top-left corner of one of them.
    private static Color ImageTexel(float x, float y)
        => ImageColor(Wrap((int)MathF.Floor(x), Source.Width), Wrap((int)MathF.Floor(y), Source.Height));

    private static int Wrap(int value, int size) => ((value % size) + size) % size;

    private static bool IsNearATexelEdge(float value, float tolerance) => MathF.Abs(value - MathF.Round(value)) < tolerance;
}
