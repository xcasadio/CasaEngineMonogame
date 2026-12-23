using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// The parts of an animated sprite drawn in a plane of the world, on a real device (ADR-0391): the part of the highest draw
/// order stays in front while the camera goes all the way round, near and far, and the depth decides against another object.
/// </summary>
[Trait("Category", "Graphics")]
public sealed class SpriteOrientationGpuTests
{
    private const int TargetSize = 64;
    private const float NearPlane = 1f;
    //  Beyond the far side of the leaning sprite of the world mode at the longest distance.
    private const float FarPlane = 100000f;
    private const float FieldOfView = 0.8f;

    private static readonly Color[] PartColors = [new(200, 30, 30), new(30, 200, 30), new(30, 30, 220), new(200, 200, 30)];

    [GpuTheory]
    [InlineData(SpriteOrientationMode.World, 5f, false, 0f)]
    [InlineData(SpriteOrientationMode.World, 15000f, false, 0f)]
    [InlineData(SpriteOrientationMode.FaceCamera, 5f, false, 0f)]
    [InlineData(SpriteOrientationMode.FaceCamera, 400f, false, 0f)]
    [InlineData(SpriteOrientationMode.FaceCamera, 15000f, false, 0f)]
    [InlineData(SpriteOrientationMode.FaceCameraUpright, 5f, false, 0f)]
    [InlineData(SpriteOrientationMode.FaceCameraUpright, 15000f, false, 0f)]
    [InlineData(SpriteOrientationMode.World, 400f, true, 0f)]
    [InlineData(SpriteOrientationMode.FaceCameraUpright, 400f, true, 0f)]
    //  Brought nearer as a whole by a depth offset (ADR-0394).
    [InlineData(SpriteOrientationMode.World, 400f, false, 100f)]
    [InlineData(SpriteOrientationMode.World, 15000f, false, 4000f)]
    [InlineData(SpriteOrientationMode.FaceCamera, 5f, false, 1000f)]
    [InlineData(SpriteOrientationMode.FaceCamera, 400f, true, 100f)]
    [InlineData(SpriteOrientationMode.FaceCameraUpright, 15000f, false, 4000f)]
    public void TheHighestPart_StaysInFront_WhileTheCameraGoesRound(SpriteOrientationMode mode, float distance, bool orthographic, float depthOffset)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene();
            //  Far from the origin of the world, where its coordinates are rounded the most.
            scene.Rig.Root.LocalPosition = new Vector3(5000f, 800f, -3000f);
            scene.Rig.Sprite.OrientationMode = mode;
            scene.Rig.Sprite.DepthOffset = depthOffset;
            //  The sprite covers the whole frame at every distance: 8 texels, eight times the frame, for the world mode leans.
            float scale = 8f * 2f * distance * MathF.Tan(FieldOfView * 0.5f) / 8f;
            scene.Rig.Sprite.LocalScale = new Vector3(scale, scale, 1f);
            for (int index = 0; index < PartColors.Length; index++)
            {
                //  Turned parts: the depth of each is interpolated over other triangles than the depth of the one below.
                var part = scene.Rig.AddPart(scene.CreateSprite(8, PartColors[index]), index, rotation: index * 0.37f);
                if (index == 2)
                {
                    scene.Rig.AddCorners(part, new Vector2(-5f, 4f), new Vector2(4f, 5f), new Vector2(-4f, -5f), new Vector2(5f, -4f));
                }
            }

            scene.Rig.Play();

            for (int step = 0; step < 48; step++)
            {
                float angle = step * MathHelper.TwoPi / 48f + 0.01f;
                Vector3 target = scene.Rig.Root.LocalPosition;
                var toCamera = new Vector3(MathF.Sin(angle), 0.3f, MathF.Cos(angle));
                Vector3 camera = target + Vector3.Normalize(toCamera) * distance;
                Matrix projection = orthographic
                    ? Matrix.CreateOrthographic(distance, distance, NearPlane, FarPlane)
                    : Matrix.CreatePerspectiveFieldOfView(FieldOfView, 1f, NearPlane, FarPlane);

                Color[] pixels = scene.Render(new RenderFrame(Matrix.CreateLookAt(camera, target, Vector3.Up), projection, camera,
                    new Rectangle(0, 0, TargetSize, TargetSize)));

                //  In the world mode the sprite is seen from behind for one half of the turn, and edge-on around it.
                float facing = mode == SpriteOrientationMode.World ? MathF.Cos(angle) : 1f;
                if (facing < -0.05f)
                {
                    Assert.All(pixels, pixel => Assert.Equal(Color.Black, pixel));
                }
                else if (facing > 0.75f)
                {
                    for (int index = 0; index < pixels.Length; index++)
                    {
                        Assert.True(PartColors[^1] == pixels[index], $"step {step}, pixel {index % TargetSize},{index / TargetSize}: {pixels[index]}");
                    }
                }
            }
        });
    }

    [GpuTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnUprightSprite_AtTheBottomOfTheFrameOfASteepCamera_IsStillDrawn(bool withCorners)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene();
            scene.Rig.Sprite.OrientationMode = SpriteOrientationMode.FaceCameraUpright;
            scene.Rig.Sprite.LocalScale = new Vector3(4f, 4f, 1f);
            var part = scene.Rig.AddPart(scene.CreateSprite(8, PartColors[0]), 0);
            if (withCorners)
            {
                scene.Rig.AddCorners(part, new Vector2(-4f, 4f), new Vector2(4f, 4f), new Vector2(-4f, -4f), new Vector2(4f, -4f));
            }

            scene.Rig.Play();
            //  The camera looks down at 85 degrees, and the sprite stands behind the point right below it.
            var camera = new Vector3(0f, 100f, 0f);
            var forward = new Vector3(0f, -MathF.Sin(1.4835f), -MathF.Cos(1.4835f));
            scene.Rig.Root.LocalPosition = new Vector3(0f, 0f, 25f);
            var frame = new RenderFrame(Matrix.CreateLookAt(camera, camera + forward, Vector3.Up),
                Matrix.CreatePerspectiveFieldOfView(FieldOfView, 1f, NearPlane, 1000f), camera, new Rectangle(0, 0, TargetSize, TargetSize));

            Color[] pixels = scene.Render(frame);

            Assert.Contains(PartColors[0], pixels);
        });
    }

    [GpuTheory]
    [InlineData(20f)]
    [InlineData(-20f)]
    public void AnObjectOfTheWorld_HidesTheHalfItCovers_OnlyWhenItIsInFront(float objectOffset)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene();
            scene.Rig.Sprite.OrientationMode = SpriteOrientationMode.FaceCamera;
            scene.Rig.Sprite.LocalScale = new Vector3(100f, 100f, 1f);
            scene.Rig.AddPart(scene.CreateSprite(8, PartColors[0]), 0);
            scene.Rig.Play();

            foreach (float angle in new[] { 0f, 1f, 2.5f, 4f })
            {
                var toCamera = new Vector3(MathF.Sin(angle), 0.2f, MathF.Cos(angle));
                toCamera.Normalize();
                Vector3 camera = toCamera * 200f;
                Matrix view = Matrix.CreateLookAt(camera, Vector3.Zero, Vector3.Up);
                var frame = new RenderFrame(view, Matrix.CreatePerspectiveFieldOfView(FieldOfView, 1f, NearPlane, 1000f), camera,
                    new Rectangle(0, 0, TargetSize, TargetSize));
                //  A quad parallel to the screen, before or behind the sprite, whose left side is the middle of the frame.
                Matrix quad = Matrix.CreateScale(100f, 100f, 1f) * Matrix.Invert(view);
                quad.Translation = Vector3.Transform(new Vector3(400f, 0f, -200f + objectOffset), Matrix.Invert(view));
                Sprite sprite = scene.CreateSprite(8, PartColors[1]);

                Color[] pixels = scene.Render(frame, () => scene.Harness.Renderer.DrawSprite(sprite, in quad, Color.White, SpriteBlendMode.Opaque, 0,
                    new Rectangle(0, 0, TargetSize, TargetSize), drawDebug: false));

                Assert.Equal(PartColors[0], pixels[32 * TargetSize + 8]);
                Assert.Equal(objectOffset > 0f ? PartColors[1] : PartColors[0], pixels[32 * TargetSize + 56]);
            }
        });
    }

    internal sealed class Scene : IDisposable
    {
        private readonly List<IDisposable> _resources = new();
        private readonly GraphicsDevice _device = GpuDeviceHost.Instance.GraphicsDevice;
        private readonly RenderTarget2D _target;

        public Scene()
        {
            Harness = new WorldVideoHarness(null, _device);
            Harness.PrepareRendering(GpuDeviceHost.Instance.Game);
            Rig = new AnimatedSpriteRig(Harness.World, Harness.Renderer);
            _target = new RenderTarget2D(_device, TargetSize, TargetSize, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8);
            _resources.Add(_target);
        }

        public WorldVideoHarness Harness { get; }

        public AnimatedSpriteRig Rig { get; }

        public Sprite CreateSprite(int size, Color color) => CreateSprite(size, (_, _) => color);

        public Sprite CreateSprite(int size, Func<int, int, Color> texel)
        {
            var texture = new Texture2D(_device, size, size, false, SurfaceFormat.Color);
            var data = new Color[size * size];
            for (int index = 0; index < data.Length; index++)
            {
                data[index] = texel(index % size, index / size);
            }

            texture.SetData(data);
            _resources.Add(texture);
            Sprite sprite = SpriteRendererQueueProbe.CreateSprite(new Rectangle(0, 0, size, size), new Point(size / 2, size / 2));
            SpriteRendererQueueProbe.SetField(sprite, "<Texture>k__BackingField", new CasaEngine.Framework.Assets.Textures.Texture { Resource = texture });
            return sprite;
        }

        public Color[] Render(RenderFrame frame, Action queueMore = null)
        {
            var previousTargets = _device.GetRenderTargets();
            _device.SetRenderTarget(_target);
            _device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer | ClearOptions.Stencil, Color.Black, 1f, 0);
            Harness.World.SetCurrentRenderFrame(frame);
            Rig.Sprite.Draw(0f);
            queueMore?.Invoke();
            Harness.World.SetCurrentRenderFrame(null);
            Harness.Renderer.Flush(frame);
            _device.SetRenderTargets(previousTargets);
            var pixels = new Color[TargetSize * TargetSize];
            _target.GetData(pixels);
            return pixels;
        }

        public void Dispose()
        {
            foreach (IDisposable resource in _resources)
            {
                resource.Dispose();
            }
        }
    }
}
