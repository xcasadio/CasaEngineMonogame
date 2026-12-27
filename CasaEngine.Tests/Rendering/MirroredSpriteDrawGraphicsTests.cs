using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// A sprite mirrored by a negative scale, its own or of a parent, reverses the winding of its quad: it is drawn two sided
/// (ADR-0457) and shows the mirror of its picture about its origin. A sprite without a mirror, and a direct call of the
/// renderer, keep their culling.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class MirroredSpriteDrawGraphicsTests
{
    private const int Size = 16;
    private const int Origin = 4;
    private const int TargetSize = 64;

    private static readonly (float X, float Y)[] Signs = [(1f, 1f), (-1f, 1f), (1f, -1f), (-1f, -1f)];

    [GpuFact]
    public void AStaticSprite_ShowsTheMirrorOfItsPicture()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();

            foreach (var perspective in new[] { false, true })
            foreach (var fromParent in new[] { false, true })
            foreach (var sorted in new[] { false, true })
            foreach (var snap in new[] { false, true })
            foreach (var (x, y) in Signs)
            {
                var sprite = rig.CreateSprite(x, y, fromParent, sorted);
                sprite.ScreenTexelSnap = snap;

                var pixels = rig.Render(perspective, () => sprite.Submit(Rectangle.Empty));

                AssertPixels(Expected(x, y), pixels, $"perspective {perspective}, parent {fromParent}, sorted {sorted}, snap {snap}, scale {x} {y}");
            }
        });
    }

    [GpuFact]
    public void ASpriteUnderAParentMirroredOnZ_AndHalfTurned_IsVisible()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            var sprite = rig.CreateSprite(1f, 1f, fromParent: false, sorted: false);
            sprite.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathHelper.Pi);
            var parent = new TransformComponent { LocalScale = new Vector3(1f, 1f, -1f) };
            _ = new Entity { RootComponent = parent };
            parent.Owner.AddChild(sprite.Owner);

            var pixels = rig.Render(perspective: false, () => sprite.Submit(Rectangle.Empty));

            AssertPixels(Expected(-1f, 1f), pixels, "a half turn under a depth mirror");
        });
    }

    [GpuFact]
    public void ASpriteWithoutAMirror_SeenFromBehind_StaysCulled_EvenAfterAMirroredOne()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            var mirrored = rig.CreateSprite(-1f, 1f, fromParent: false, sorted: false);
            var turned = rig.CreateSprite(1f, 1f, fromParent: false, sorted: false);
            turned.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathHelper.Pi);
            // Away from the mirrored sprite: the half turn gives the same picture, which would hide it in place.
            turned.LocalPosition = new Vector3(0f, 20f, 0f);

            var pixels = rig.Render(perspective: false, () =>
            {
                mirrored.Submit(Rectangle.Empty);
                turned.Submit(Rectangle.Empty);
                // A direct call of the renderer keeps its culling too.
                rig.Harness.Renderer.DrawSprite(rig.Picture, new Rectangle(0, 0, Size, Size), new Point(Origin, Origin),
                    new Vector2(-16f, -8f), 0f, new Vector2(-1f, 1f), Color.White, 0f, SpriteEffects.None, Rectangle.Empty);
            });

            AssertPixels(Expected(-1f, 1f), pixels, "the mirrored sprite alone");
        });
    }

    [GpuFact]
    public void AnAnimatedSprite_ShowsTheMirrorOfItsPicture()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();

            foreach (var sorted in new[] { false, true })
            foreach (var (x, y) in Signs)
            {
                var component = rig.CreateAnimatedSprite(x, y, sorted);

                var pixels = rig.Render(perspective: false, () => component.Draw(0f));

                Assert.False(rig.Harness.Renderer.SubmissionTwoSided);
                AssertPixels(Expected(x, y), pixels, $"sorted {sorted}, scale {x} {y}");
            }
        });
    }

    // The image has the size and the mirrors of its matrix (ADR-0547): a mesh a hundred times smaller, or mirrored, above an
    // attachment that takes its scale in world space changes nothing.
    [GpuFact]
    public void AnAnimatedSpriteHeldByAWorldScaleAttachment_KeepsItsOwnSizeAndMirror()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();

            foreach (var meshScale in new[] { new Vector3(0.01f), new Vector3(-1f, 1f, 1f) })
            foreach (var sorted in new[] { false, true })
            {
                var component = rig.CreateAnimatedSprite(1f, 1f, sorted);
                var mesh = new SkinnedMeshComponent
                {
                    SkinnedMesh = CasaEngine.Tests.Animation.BoneAttachmentTestRig.CreateSkinnedMesh(), LocalScale = meshScale,
                };
                mesh.AddChildComponent(new BoneAttachmentComponent
                {
                    Name = "Grip", BoneName = CasaEngine.Tests.Animation.BoneAttachmentTestRig.HandBone, AbsoluteScale = true,
                });
                var actor = new Entity { RootComponent = mesh };
                actor.AddChild(component.Owner);
                component.Owner.ParentAttachmentName = "Grip";
                typeof(Entity).GetMethod("ResolveParentAttachment", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(component.Owner, null);

                var pixels = rig.Render(perspective: false, () => component.Draw(0f));

                AssertPixels(Expected(1f, 1f), pixels, $"mesh {meshScale}, sorted {sorted}");
            }
        });
    }

    // A quarter turn keeps the texels on the pixel grid, so the mirrored picture is the exact flip of the ordinary one.
    [GpuFact]
    public void AnAnimatedSpriteWithATurnedPart_ShowsTheMirrorOfItsPicture()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();

            foreach (var sorted in new[] { false, true })
            {
                var ordinary = rig.CreateAnimatedSprite(1f, 1f, sorted, MathHelper.PiOver2, new Vector2(6f, 2f));
                var reference = rig.Render(perspective: false, () => ordinary.Draw(0f));
                Assert.Contains(reference, pixel => pixel != Color.Black);

                foreach (var (x, y) in Signs)
                {
                    var component = rig.CreateAnimatedSprite(x, y, sorted, MathHelper.PiOver2, new Vector2(6f, 2f));

                    var pixels = rig.Render(perspective: false, () => component.Draw(0f));

                    AssertPixels(Flipped(reference, x < 0f, y < 0f), pixels, $"sorted {sorted}, scale {x} {y}");
                }
            }
        });
    }

    // ADR-0452: facing the camera, the sprite keeps the mirrors of its scale and of those of its parents, and drops every
    // rotation, its own and theirs. Seen from the front and from behind, each camera shows the same picture.
    [GpuFact]
    public void AFacingSprite_KeepsTheMirrorsOfItsScales_ForEveryCamera()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();

            foreach (var fromBehind in new[] { false, true })
            foreach (var fromParent in new[] { false, true })
            foreach (var sorted in new[] { false, true })
            foreach (var snap in new[] { false, true })
            foreach (var z in new[] { 1f, -1f })
            foreach (var (x, y) in Signs)
            {
                var sprite = rig.CreateSprite(x, y, fromParent, sorted, z, parentRoll: fromParent ? 0.5f : 0f);
                sprite.Billboard = SpriteBillboardMode.FaceCamera;
                sprite.ScreenTexelSnap = snap;

                var pixels = rig.Render(perspective: fromBehind, () => sprite.Submit(Rectangle.Empty), fromBehind);

                Assert.False(rig.Harness.Renderer.SubmissionTwoSided);
                AssertPixels(Expected(x, y), pixels,
                    $"behind {fromBehind}, parent {fromParent}, sorted {sorted}, snap {snap}, scale {x} {y} {z}");
            }
        });
    }

    // The flip about the world origin, in the middle of the target.
    private static Color[] Flipped(Color[] pixels, bool horizontally, bool vertically)
    {
        var flipped = new Color[pixels.Length];
        for (var y = 0; y < TargetSize; y++)
        {
            for (var x = 0; x < TargetSize; x++)
            {
                flipped[y * TargetSize + x] =
                    pixels[(vertically ? TargetSize - 1 - y : y) * TargetSize + (horizontally ? TargetSize - 1 - x : x)];
            }
        }

        return flipped;
    }

    // One world unit per pixel, the world origin in the middle of the target: the texel (i, j) of the picture, whose origin
    // is its pixel (4, 4), falls on the pixel below, on the other side of the origin along a mirrored axis.
    private static Color[] Expected(float scaleX, float scaleY)
    {
        var expected = new Color[TargetSize * TargetSize];
        Array.Fill(expected, Color.Black);
        const int centre = TargetSize / 2;
        for (var j = 0; j < Size; j++)
        {
            for (var i = 0; i < Size; i++)
            {
                var x = scaleX > 0f ? centre - Origin + i : centre + Origin - 1 - i;
                var y = scaleY > 0f ? centre - Origin + j : centre + Origin - 1 - j;
                expected[y * TargetSize + x] = Texel(i, j);
            }
        }

        return expected;
    }

    private static Color Texel(int i, int j) => new(i * 16, j * 16, 128);

    private static void AssertPixels(Color[] expected, Color[] actual, string what)
    {
        var differing = 0;
        for (var i = 0; i < expected.Length; i++)
        {
            if (Math.Abs(expected[i].R - actual[i].R) > 1 || Math.Abs(expected[i].G - actual[i].G) > 1
                || Math.Abs(expected[i].B - actual[i].B) > 1)
            {
                differing++;
            }
        }

        Assert.True(differing == 0, $"{what}: {differing} differing pixels");
    }

    private sealed class Rig : IDisposable
    {
        private readonly GraphicsDevice _device = GpuDeviceHost.Instance.Game.GraphicsDevice;
        private readonly RenderTarget2D _target;

        public Rig()
        {
            Harness = new WorldVideoHarness(null, _device);
            Harness.PrepareRendering(GpuDeviceHost.Instance.Game);
            // The screen texel effect is loaded from the content of the game.
            SetField(Harness.Renderer, "_screenTexelEffect",
                GpuDeviceHost.Instance.Game.Content.Load<Effect>(@"Shaders\ScreenTexelSprite"));
            Picture = new Texture2D(_device, Size, Size);
            var texels = new Color[Size * Size];
            for (var i = 0; i < texels.Length; i++)
            {
                texels[i] = Texel(i % Size, i / Size);
            }

            Picture.SetData(texels);
            _target = new RenderTarget2D(_device, TargetSize, TargetSize, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8);
        }

        public WorldVideoHarness Harness { get; }

        public Texture2D Picture { get; }

        public StaticSpriteComponent CreateSprite(float scaleX, float scaleY, bool fromParent, bool sorted,
            float scaleZ = 1f, float parentRoll = 0f)
        {
            var sprite = CreatePicture();
            var component = new StaticSpriteComponent();
            SetField(component, "_spriteData", sprite.SpriteData);
            SetField(component, "_sprite", sprite);
            SetField(component, "_spriteRendererComponent", Harness.Renderer);
            var entity = new Entity { RootComponent = component };
            SetWorld(entity);
            if (sorted)
            {
                SetField(component, "_depthSortable2DComponent", new DepthSortable2DComponent());
            }

            if (fromParent)
            {
                var parent = new TransformComponent
                {
                    LocalScale = new Vector3(scaleX, scaleY, scaleZ),
                    LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, parentRoll),
                };
                _ = new Entity { RootComponent = parent };
                parent.Owner.AddChild(entity);
            }
            else
            {
                component.LocalScale = new Vector3(scaleX, scaleY, scaleZ);
            }

            return component;
        }

        public AnimatedSpriteComponent CreateAnimatedSprite(float scaleX, float scaleY, bool sorted, float partRotation = 0f,
            Vector2 partPosition = default)
        {
            var spriteId = Guid.NewGuid();
            var data = new Animation2dData();
            data.Parts.Add(new Animation2dPartData
            {
                Id = "body",
                DefaultSpriteId = spriteId,
                DefaultRotation = partRotation,
                DefaultPosition = partPosition,
            });
            var component = new AnimatedSpriteComponent { LocalScale = new Vector3(scaleX, scaleY, 1f) };
            var entity = new Entity { RootComponent = component };
            SetWorld(entity);
            component.AddAnimation(new Animation2d(data));
            component.SetCurrentAnimation(0, true);
            ((Dictionary<Guid, Sprite>)Field(component, "_spriteById").GetValue(component)!)[spriteId] = CreatePicture();
            SetField(component, "_spriteRenderer", Harness.Renderer);
            if (sorted)
            {
                SetField(component, "_depthSortable2DComponent", new DepthSortable2DComponent());
            }

            return component;
        }

        public Color[] Render(bool perspective, Action submit, bool fromBehind = false)
        {
            CameraComponent camera;
            if (perspective)
            {
                var perspectiveCamera = new PerspectiveCameraComponent();
                // One pixel per world unit on the plane of the sprites.
                var distance = TargetSize / 2f / MathF.Tan(perspectiveCamera.FieldOfView * 0.5f);
                perspectiveCamera.LocalPosition = new Vector3(0f, 0f, fromBehind ? -distance : distance);
                if (fromBehind)
                {
                    perspectiveCamera.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathHelper.Pi);
                }
                camera = perspectiveCamera;
            }
            else
            {
                var camera2d = new Camera2dComponent();
                camera2d.CentreOn(Vector3.Zero);
                camera = camera2d;
            }

            _ = new Entity { RootComponent = camera };
            camera.FarPlane = 1000f;
            camera.NearPlane = 1f;
            camera.OnScreenResized(TargetSize, TargetSize);
            var frame = RenderFrameFactory.From(camera, new Rectangle(0, 0, TargetSize, TargetSize));

            _device.SetRenderTarget(_target);
            _device.Clear(Color.Black);
            Harness.World.SetCurrentRenderFrame(frame);
            submit();
            Harness.Renderer.Flush(frame);
            _device.SetRenderTarget(null);

            var pixels = new Color[TargetSize * TargetSize];
            _target.GetData(pixels);
            return pixels;
        }

        public void Dispose()
        {
            _target.Dispose();
            Picture.Dispose();
        }

        private Sprite CreatePicture()
        {
            var spriteData = new SpriteData
            {
                PositionInTexture = new Rectangle(0, 0, Size, Size),
                Origin = new Point(Origin, Origin),
            };
            var sprite = (Sprite)RuntimeHelpers.GetUninitializedObject(typeof(Sprite));
            SetField(sprite, $"<{nameof(Sprite.Texture)}>k__BackingField",
                new CasaEngine.Framework.Assets.Textures.Texture { Resource = Picture });
            SetField(sprite, $"<{nameof(Sprite.SpriteData)}>k__BackingField", spriteData);
            return sprite;
        }

        private void SetWorld(Entity entity) => typeof(Entity)
            .GetProperty(nameof(Entity.World), BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
            .SetValue(entity, Harness.World);

        private static FieldInfo Field(object instance, string name)
        {
            var field = instance.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.NotNull(field);
            return field!;
        }

        private static void SetField(object instance, string name, object value) => Field(instance, name).SetValue(instance, value);
    }
}
