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
/// The parts of an animated sprite drawn in a plane of the world, on a real device (ADR-0467): the part of the highest draw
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
    //  Brought nearer as a whole by a depth offset (ADR-0470).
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

    //  A sprite of three parts whose mode is never set (ADR-0484): a left part, red then yellow; a blue right part; a white badge
    //  over their joint. One unit of the world is four pixels, and the camera looks at the sprite from +z.
    private static Color[] RenderComposed(Matrix rotation, SpriteEffects flip = SpriteEffects.None, float scaleX = 1f,
        SpriteOrientationMode? mode = null, bool withSortKey = false)
    {
        using var scene = new Scene();
        scene.Rig.AddPart(scene.CreateSprite(8, (x, _) => x < 4 ? Color.Red : Color.Yellow), 0, new Vector2(-4f, 0f));
        scene.Rig.AddPart(scene.CreateSprite(8, Color.Blue), 1, new Vector2(4f, 0f));
        scene.Rig.AddPart(scene.CreateSprite(4, Color.White), 2);
        scene.Rig.Play();
        scene.Rig.Root.LocalOrientation = Quaternion.CreateFromRotationMatrix(rotation);
        scene.Rig.Root.LocalScale = new Vector3(scaleX, 1f, 1f);
        scene.Rig.Sprite.SpriteEffect = flip;
        if (mode is { } chosen)
        {
            scene.Rig.Sprite.OrientationMode = chosen;
        }

        if (withSortKey)
        {
            SpriteRendererQueueProbe.SetField(scene.Rig.Sprite, "_depthSortable2DComponent", new DepthSortable2DComponent());
        }

        var camera = new Vector3(0f, 0f, 100f);
        return scene.Render(new RenderFrame(Matrix.CreateLookAt(camera, Vector3.Zero, Vector3.Up),
            Matrix.CreateOrthographic(16f, 16f, NearPlane, 1000f), camera, new Rectangle(0, 0, TargetSize, TargetSize)));
    }

    private static Color At(Color[] pixels, float x, float y) => pixels[(int)(32f - y * 4f) * TargetSize + (int)(32f + x * 4f)];

    [GpuTheory]
    [InlineData(SpriteEffects.None)]
    [InlineData(SpriteEffects.FlipHorizontally)]
    public void ByDefault_EveryPartTurnsWithTheEntity_FlippedOrNot(SpriteEffects flip)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            Color outer = flip == SpriteEffects.None ? Color.Red : Color.Yellow;
            Color inner = flip == SpriteEffects.None ? Color.Yellow : Color.Red;
            Matrix quarterTurn = Matrix.CreateRotationZ(MathHelper.PiOver2);

            //  A quarter turn counterclockwise brings the left of the sprite to the bottom.
            Color[] turned = RenderComposed(quarterTurn, flip);
            Assert.Equal(outer, At(turned, 0f, -6f));
            Assert.Equal(inner, At(turned, 0f, -3f));
            Assert.Equal(Color.White, At(turned, 0f, 0f));
            Assert.Equal(Color.Blue, At(turned, 0f, 6f));
            Assert.Equal(Color.Black, At(turned, -6f, 0f));

            //  Turned by 60 degrees about the vertical axis, its half width goes from 8 to 4.
            Color[] leaning = RenderComposed(Matrix.CreateRotationY(MathHelper.Pi / 3f), flip);
            Assert.Equal(outer, At(leaning, -3f, 3f));
            Assert.Equal(Color.Blue, At(leaning, 3f, 3f));
            Assert.Equal(Color.Black, At(leaning, -6f, 3f));

            //  Seen from behind, it is not drawn.
            Assert.All(RenderComposed(Matrix.CreateRotationY(MathHelper.Pi), flip), pixel => Assert.Equal(Color.Black, pixel));

            //  The planar mode ignores these turns: the same picture as without any.
            Color[] still = RenderComposed(Matrix.Identity, flip, mode: SpriteOrientationMode.Planar);
            Assert.Equal(outer, At(still, -6f, 0f));
            Assert.Equal(still, RenderComposed(quarterTurn, flip, mode: SpriteOrientationMode.Planar));
            Assert.Equal(still, RenderComposed(Matrix.CreateRotationY(MathHelper.Pi), flip, mode: SpriteOrientationMode.Planar));
            Assert.NotEqual(still, turned);
        });
    }

    [GpuFact]
    public void AnUnturnedSprite_LooksAsInThePlanarMode_ButForTheOrderOfItsPartsWithoutASortKey()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            Assert.Equal(RenderComposed(Matrix.Identity, mode: SpriteOrientationMode.Planar, withSortKey: true),
                RenderComposed(Matrix.Identity, withSortKey: true));

            //  Without a key, the planar mode moves a part of a higher draw order away along z: the badge is behind the other two.
            Color[] planar = RenderComposed(Matrix.Identity, mode: SpriteOrientationMode.Planar);
            Color[] byDefault = RenderComposed(Matrix.Identity);
            Assert.Equal(Color.Yellow, At(planar, -1f, 0f));
            Assert.Equal(Color.White, At(byDefault, -1f, 0f));
            Assert.Equal(At(planar, -6f, 0f), At(byDefault, -6f, 0f));
            Assert.Equal(At(planar, 6f, 0f), At(byDefault, 6f, 0f));
        });
    }

    [GpuFact]
    public void ByDefault_ASpriteMirroredByItsScale_IsMirroredAsAWhole_AndTurnsWithItsEntity()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            //  Mirrored, then turned about the vertical axis by half a turn: each part is back at its place, seen from its visible side.
            Color[] pixels = RenderComposed(Matrix.CreateRotationY(MathHelper.Pi), scaleX: -1f);
            Assert.Equal(RenderComposed(Matrix.Identity), pixels);

            //  And turned in its plane as well: the left goes to the bottom.
            Color[] turned = RenderComposed(Matrix.CreateRotationY(MathHelper.Pi) * Matrix.CreateRotationZ(MathHelper.PiOver2), scaleX: -1f);
            Assert.Equal(RenderComposed(Matrix.CreateRotationZ(MathHelper.PiOver2)), turned);
            Assert.NotEqual(pixels, turned);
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
