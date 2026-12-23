using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>The depth offset of the sprites on a real device (ADR-0414): what they cover, and a picture that does not move.</summary>
[Trait("Category", "Graphics")]
public sealed class SpriteDepthOffsetGpuTests
{
    private const int TargetSize = 64;

    private static readonly Color SpriteColor = new(200, 30, 30);
    private static readonly Color OtherColor = new(30, 200, 30);
    private static readonly Rectangle Viewport = new(0, 0, TargetSize, TargetSize);

    /// <summary>
    /// The picture of a sprite goes below a flat ground by 10 units. The smallest offset that shows it whole is the one the
    /// documentation gives, in an orthographic projection: 10 / tan(pitch), or 10 / sin(pitch) for an upright sprite.
    /// </summary>
    [GpuTheory]
    [InlineData(SpriteOrientationMode.FaceCamera, 15f, false)]
    [InlineData(SpriteOrientationMode.FaceCamera, 30f, true)]
    [InlineData(SpriteOrientationMode.FaceCamera, 60f, false)]
    [InlineData(SpriteOrientationMode.FaceCameraUpright, 15f, true)]
    [InlineData(SpriteOrientationMode.FaceCameraUpright, 30f, false)]
    [InlineData(SpriteOrientationMode.FaceCameraUpright, 60f, true)]
    public void ASpriteThatGoesBelowTheGround_ShowsWhole_FromTheDocumentedOffset(SpriteOrientationMode mode, float pitchDegrees, bool animated)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new SpriteOrientationGpuTests.Scene();
            float pitch = MathHelper.ToRadians(pitchDegrees);
            const float below = 10f;
            const float halfHeight = 20f;
            float up = halfHeight - below;
            var position = new Vector3(0f, mode == SpriteOrientationMode.FaceCamera ? up * MathF.Cos(pitch) : up, 0f);
            var subject = new Subject(scene, animated, mode, position, 2f * halfHeight / 8f, (_, _) => SpriteColor);
            RenderFrame frame = Frame(new Vector3(0f, MathF.Sin(pitch), MathF.Cos(pitch)) * 500f, Vector3.Zero, orthographic: true);
            Sprite ground = scene.CreateSprite(8, OtherColor);
            Matrix groundPlane = Matrix.CreateScale(200f, 200f, 1f) * Matrix.CreateRotationX(-MathHelper.PiOver2);
            void DrawGround() => scene.Harness.Renderer.DrawSprite(ground, in groundPlane, Color.White, SpriteBlendMode.Opaque, 0, Viewport, drawDebug: false);

            int whole = Count(subject.Render(frame, 0f));
            float smallest = below / (mode == SpriteOrientationMode.FaceCamera ? MathF.Tan(pitch) : MathF.Sin(pitch));

            Assert.True(whole > 200);
            Assert.True(Count(subject.Render(frame, 0f, DrawGround)) < whole * 0.9f, "without an offset the ground hides the bottom");
            Assert.True(Count(subject.Render(frame, smallest * 0.5f, DrawGround)) < whole, "an offset that is too small");
            Assert.Equal(whole, Count(subject.Render(frame, smallest * 1.01f, DrawGround)));
        });
    }

    [GpuTheory]
    [InlineData(SpriteOrientationMode.FaceCamera, false, false)]
    [InlineData(SpriteOrientationMode.FaceCamera, true, true)]
    [InlineData(SpriteOrientationMode.FaceCameraUpright, false, true)]
    [InlineData(SpriteOrientationMode.FaceCameraUpright, true, false)]
    public void AnObject20UnitsInFront_IsCovered_OnlyByALargerOffset(SpriteOrientationMode mode, bool animated, bool orthographic)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new SpriteOrientationGpuTests.Scene();
            var subject = new Subject(scene, animated, mode, Vector3.Zero, 100f, (_, _) => SpriteColor);
            Sprite other = scene.CreateSprite(8, OtherColor);
            foreach (float angle in new[] { 0f, 1f, 2.5f, 4f })
            {
                Vector3 camera = new Vector3(MathF.Sin(angle), 0f, MathF.Cos(angle)) * 200f;
                RenderFrame frame = Frame(camera, Vector3.Zero, orthographic);
                Matrix quad = Matrix.CreateScale(100f, 100f, 1f) * Matrix.Invert(frame.View);
                quad.Translation = camera * (20f / 200f);
                void DrawOther() => scene.Harness.Renderer.DrawSprite(other, in quad, Color.White, SpriteBlendMode.Opaque, 0, Viewport, drawDebug: false);

                Assert.Equal(0, Count(subject.Render(frame, 0f, DrawOther)));
                Assert.Equal(0, Count(subject.Render(frame, 19f, DrawOther)));
                Assert.Equal(TargetSize * TargetSize, Count(subject.Render(frame, 21f, DrawOther)));
            }
        });
    }

    [GpuTheory]
    [InlineData(SpriteOrientationMode.World, false, false)]
    [InlineData(SpriteOrientationMode.World, true, true)]
    [InlineData(SpriteOrientationMode.FaceCamera, false, true)]
    [InlineData(SpriteOrientationMode.FaceCamera, true, false)]
    [InlineData(SpriteOrientationMode.FaceCameraUpright, false, false)]
    [InlineData(SpriteOrientationMode.FaceCameraUpright, true, true)]
    public void ThePicture_IsTheSame_WithAndWithoutAnOffset(SpriteOrientationMode mode, bool animated, bool orthographic)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            foreach (Vector3 position in new[] { Vector3.Zero, new Vector3(5000f, 800f, -3000f) })
            {
                using var scene = new SpriteOrientationGpuTests.Scene();
                var subject = new Subject(scene, animated, mode, position, 9.37f, (x, y) => (x + y) % 2 == 0 ? SpriteColor : OtherColor);
                foreach (float angle in new[] { 0.13f, -0.4f })
                {
                    Vector3 toCamera = Vector3.Normalize(new Vector3(MathF.Sin(angle), 0.35f, MathF.Cos(angle)));
                    RenderFrame frame = Frame(position + toCamera * 100f, position, orthographic);
                    Color[] plain = subject.Render(frame, 0f);

                    Assert.True(Count(plain) > 400);
                    //  The last one is beyond the camera: it is reduced behind the near plane, and the sprite stays whole.
                    foreach (float offset in new[] { 3f, 40f, 5000f })
                    {
                        Color[] nearer = subject.Render(frame, offset);
                        int different = 0;
                        for (int index = 0; index < plain.Length; index++)
                        {
                            different += plain[index] == nearer[index] ? 0 : 1;
                        }

                        Assert.True(different == 0, $"at {position}, angle {angle}, offset {offset}: {different} pixels moved");
                    }
                }
            }
        });
    }

    /// <summary>
    /// One flush that mixes entries with and without an offset, of the world and of the space of the view, plain and with the screen
    /// texel snap: an object 20 units in front hides those without an offset only.
    /// </summary>
    [GpuFact]
    public void InOneFlush_EachEntryKeepsItsOwnOffset()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new SpriteOrientationGpuTests.Scene();
            SpriteRendererQueueProbe.SetField(scene.Harness.Renderer, "_screenTexelEffect",
                GpuDeviceHost.Instance.Game.Content.Load<Effect>(SpriteRendererComponent.ScreenTexelSpriteContentName));
            RenderFrame frame = Frame(new Vector3(0f, 0f, 200f), Vector3.Zero, orthographic: true);
            Sprite other = scene.CreateSprite(8, OtherColor);
            Matrix quad = Matrix.CreateScale(12f, 12f, 1f) * Matrix.CreateTranslation(0f, 0f, 20f);

            float[] offsets = [0f, 30f, 0f, 30f, 0f, 40f];
            var statics = new Subject[offsets.Length];
            for (int index = 0; index < offsets.Length; index++)
            {
                //  The entries 2, 3 and 5 go through the effect of the snap.
                statics[index] = new Subject(scene, false, SpriteOrientationMode.World, new Vector3(-42f + 14f * index, 0f, 0f), 1.25f,
                    (_, _) => SpriteColor, screenTexelSnap: index is 2 or 3 or 5);
            }

            var animated = new Subject(scene, true, SpriteOrientationMode.World, new Vector3(42f, 0f, 0f), 1.25f, (_, _) => SpriteColor);
            foreach (float animatedOffset in new[] { 0f, 30f })
            {
                Color[] pixels = animated.Render(frame, animatedOffset, () =>
                {
                    for (int index = 0; index < offsets.Length; index++)
                    {
                        statics[index].Submit(offsets[index]);
                    }

                    scene.Harness.Renderer.DrawSprite(other, in quad, Color.White, SpriteBlendMode.Opaque, 0, Viewport, drawDebug: false);
                });

                for (int index = 0; index <= offsets.Length; index++)
                {
                    float offset = index < offsets.Length ? offsets[index] : animatedOffset;
                    int x = (int)((50f - 42f + 14f * index) * TargetSize / 100f);
                    Color pixel = pixels[TargetSize / 2 * TargetSize + x];
                    Assert.True(pixel == (offset > 0f ? SpriteColor : OtherColor), $"entry {index}, offset {offset}: {pixel}");
                }
            }
        });
    }

    [GpuFact]
    public void InThePlanarMode_TheOffsetHasNoEffect()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new SpriteOrientationGpuTests.Scene();
            var subject = new Subject(scene, animated: true, SpriteOrientationMode.Planar, Vector3.Zero, 5f, (_, _) => SpriteColor);
            Sprite other = scene.CreateSprite(8, OtherColor);
            RenderFrame frame = Frame(new Vector3(0f, 0f, 200f), Vector3.Zero, orthographic: true);
            //  In front of the left half of the sprite.
            Matrix quad = Matrix.CreateScale(5f, 5f, 1f) * Matrix.CreateTranslation(-20f, 0f, 20f);
            void DrawOther() => scene.Harness.Renderer.DrawSprite(other, in quad, Color.White, SpriteBlendMode.Opaque, 0, Viewport, drawDebug: false);

            Color[] plain = subject.Render(frame, 0f, DrawOther);

            Assert.InRange(Count(plain), 100, Count(subject.Render(frame, 0f)) - 100);
            Assert.Equal(plain, subject.Render(frame, 100f, DrawOther));
        });
    }

    private static int Count(Color[] pixels) => pixels.Count(pixel => pixel == SpriteColor);

    private static RenderFrame Frame(Vector3 camera, Vector3 target, bool orthographic)
    {
        return new RenderFrame(Matrix.CreateLookAt(camera, target, Vector3.Up),
            orthographic ? Matrix.CreateOrthographic(100f, 100f, 1f, 2000f) : Matrix.CreatePerspectiveFieldOfView(0.8f, 1f, 1f, 2000f),
            camera, Viewport);
    }

    /// <summary>A sprite of 8 texels drawn by one of the two components.</summary>
    private sealed class Subject
    {
        private readonly SpriteOrientationGpuTests.Scene _scene;
        private readonly StaticSpriteComponent _static;

        public Subject(SpriteOrientationGpuTests.Scene scene, bool animated, SpriteOrientationMode mode, Vector3 position, float scale,
            Func<int, int, Color> texel, bool screenTexelSnap = false)
        {
            _scene = scene;
            Sprite sprite = scene.CreateSprite(8, texel);
            if (animated)
            {
                scene.Rig.Root.LocalPosition = position;
                scene.Rig.Sprite.LocalScale = new Vector3(scale, scale, 1f);
                scene.Rig.Sprite.OrientationMode = mode;
                scene.Rig.AddPart(sprite, 0);
                scene.Rig.Play();
                return;
            }

            _static = new StaticSpriteComponent { OrientationMode = mode, LocalPosition = position, LocalScale = new Vector3(scale, scale, 1f), ScreenTexelSnap = screenTexelSnap };
            var entity = new Entity { Name = "static", RootComponent = _static };
            typeof(Entity).GetProperty(nameof(Entity.World))!.SetValue(entity, scene.Harness.World);
            SpriteRendererQueueProbe.SetField(_static, "_sprite", sprite);
            SpriteRendererQueueProbe.SetField(_static, "_spriteData", sprite.SpriteData);
            SpriteRendererQueueProbe.SetField(_static, "_spriteRendererComponent", scene.Harness.Renderer);
        }

        public Color[] Render(RenderFrame frame, float depthOffset, Action queueMore = null)
        {
            if (_static == null)
            {
                _scene.Rig.Sprite.DepthOffset = depthOffset;
                return _scene.Render(frame, queueMore);
            }

            return _scene.Render(frame, () =>
            {
                Submit(depthOffset);
                queueMore?.Invoke();
            });
        }

        /// <summary>Queues the static sprite, while a frame is being rendered.</summary>
        public void Submit(float depthOffset)
        {
            _static.DepthOffset = depthOffset;
            _static.Submit(Viewport);
        }
    }
}
