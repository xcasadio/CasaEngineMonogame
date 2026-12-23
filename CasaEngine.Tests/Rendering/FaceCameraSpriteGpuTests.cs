using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Framework.Application.Components;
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
/// ADR-0417 on a real device: a static sprite turned edge-on to a tilted camera far from the origin is drawn facing it in the
/// mode, on the plain path and on the screen texel path, through <c>World.Draw</c> and a flush, read back; its bounding box
/// keeps it in the frame where the box of its own orientation would cull it. The depth path is covered by
/// <see cref="PerLayerResolutionGpuTests"/>.
/// </summary>
public sealed class FaceCameraSpriteGpuTests
{
    private const int TargetSize = 64;
    private const float Distance = 100f;
    private static readonly Color SpriteColor = new(220, 60, 30);

    [GpuFact]
    public void AnEdgeOnSprite_InTheMode_IsDrawnFacingTheCamera_OnThePlainPath()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            byte[] facing = Render(SpriteBillboardMode.FaceCamera, screenTexelSnap: false, pixelOffsetX: 0f, out int queued, out _);
            byte[] plain = Render(SpriteBillboardMode.None, screenTexelSnap: false, pixelOffsetX: 0f, out _, out _);

            Assert.Equal(1, queued);
            //  8 texels of 4 pixels, centred: pixels 16 to 48.
            AssertColor(SpriteColor, PixelAt(facing, 32, 32), "centre in the mode");
            AssertColor(SpriteColor, PixelAt(facing, 18, 18), "top left in the mode");
            AssertColor(SpriteColor, PixelAt(facing, 46, 46), "bottom right in the mode");
            AssertColor(Color.Black, PixelAt(facing, 12, 32), "left of the quad in the mode");
            AssertColor(Color.Black, PixelAt(facing, 32, 52), "under the quad in the mode");
            AssertColor(Color.Black, PixelAt(plain, 18, 18), "the same sprite without the mode, seen edge-on");
        });
    }

    [GpuFact]
    public void AnEdgeOnSprite_InTheMode_IsDrawnFacingTheCamera_OnTheScreenTexelPath()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            byte[] snapped = Render(SpriteBillboardMode.FaceCamera, screenTexelSnap: true, pixelOffsetX: 0f, out _, out int warnings);
            byte[] plain = Render(SpriteBillboardMode.FaceCamera, screenTexelSnap: false, pixelOffsetX: 0f, out _, out _);

            //  The drawn quad has a screen grid: no warning, so the snapped path drew it.
            Assert.Equal(0, warnings);
            for (int y = 0; y < TargetSize; y += 3)
            {
                for (int x = 0; x < TargetSize; x += 3)
                {
                    AssertColor(PixelAt(plain, x, y), PixelAt(snapped, x, y), $"pixel ({x}, {y})");
                }
            }

            AssertColor(SpriteColor, PixelAt(snapped, 32, 32), "centre");
        });
    }

    [GpuFact]
    public void ASpriteThatTheBoxOfItsOrientationWouldCull_IsKeptAndDrawnInTheMode()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            //  A camera along the axes of the world, so that the box of the edge-on sprite is the thin slab it is. The centre of
            //  the sprite is 12 pixels left of the frame: the facing quad covers the 4 first columns, the slab of its own
            //  orientation is outside the frustum.
            byte[] facing = Render(SpriteBillboardMode.FaceCamera, screenTexelSnap: false, pixelOffsetX: -44f, out int queuedFacing, out _,
                tiltedCamera: false);
            _ = Render(SpriteBillboardMode.None, screenTexelSnap: false, pixelOffsetX: -44f, out int queuedPlain, out _, tiltedCamera: false);

            Assert.Equal(0, queuedPlain);
            Assert.Equal(1, queuedFacing);
            AssertColor(SpriteColor, PixelAt(facing, 1, 32), "the visible part of the facing quad");
            AssertColor(Color.Black, PixelAt(facing, 8, 32), "right of the facing quad");
        });
    }

    [GpuFact]
    public void FlushingFacingSprites_AllocatesNothing()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            GraphicsDevice device = GpuDeviceHost.Instance.GraphicsDevice;
            var harness = new WorldVideoHarness(null, device);
            harness.PrepareRendering(GpuDeviceHost.Instance.Game);
            SetField(harness.Renderer, "_screenTexelEffect",
                GpuDeviceHost.Instance.Game.Content.Load<Effect>(SpriteRendererComponent.ScreenTexelSpriteContentName));
            var camera = new PerspectiveCameraComponent { LocalOrientation = Quaternion.CreateFromYawPitchRoll(0.5f, -0.4f, 0.3f) };
            camera.FarPlane = 1000f;
            camera.NearPlane = 1f;
            camera.OnScreenResized(TargetSize, TargetSize);
            _ = new Entity { Name = "camera", RootComponent = camera };
            using Texture2D texture = CreateTexture(device, 8, SpriteColor);
            var plain = CreateSprite(harness.Renderer, texture, 8);
            plain.Billboard = SpriteBillboardMode.FaceCamera;
            plain.LocalPosition = Vector3.Transform(new Vector3(0f, 0f, -Distance), camera.WorldMatrixNoScale);
            var snapped = CreateSprite(harness.Renderer, texture, 8);
            snapped.Billboard = SpriteBillboardMode.FaceCamera;
            snapped.ScreenTexelSnap = true;
            snapped.LocalPosition = plain.LocalPosition;
            _ = new Entity { Name = "plain", RootComponent = plain };
            _ = new Entity { Name = "snapped", RootComponent = snapped };
            var frame = RenderFrameFactory.From(camera, new Rectangle(0, 0, TargetSize, TargetSize));
            using var target = new RenderTarget2D(device, TargetSize, TargetSize, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8);
            var previousTargets = device.GetRenderTargets();
            device.SetRenderTarget(target);
            try
            {
                for (int index = 0; index < 32; index++)
                {
                    plain.Submit(Rectangle.Empty);
                    snapped.Submit(Rectangle.Empty);
                    harness.Renderer.Flush(frame);
                }

                long before = AllocationWindow.Start();
                for (int index = 0; index < 100; index++)
                {
                    plain.Submit(Rectangle.Empty);
                    snapped.Submit(Rectangle.Empty);
                    harness.Renderer.Flush(frame);
                }

                Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
            }
            finally
            {
                device.SetRenderTargets(previousTargets);
            }
        });
    }

    private static byte[] Render(SpriteBillboardMode mode, bool screenTexelSnap, float pixelOffsetX, out int queued, out int warnings,
        bool tiltedCamera = true)
    {
        GraphicsDevice device = GpuDeviceHost.Instance.GraphicsDevice;
        var harness = new WorldVideoHarness(null, device);
        harness.PrepareRendering(GpuDeviceHost.Instance.Game);
        SetField(harness.Renderer, "_screenTexelEffect",
            GpuDeviceHost.Instance.Game.Content.Load<Effect>(SpriteRendererComponent.ScreenTexelSpriteContentName));

        //  A camera far from the origin of the world, with yaw, pitch and roll. It joins no world, so its viewport is set here.
        var camera = new PerspectiveCameraComponent
        {
            LocalPosition = new Vector3(5000f, 800f, 3000f),
            LocalOrientation = tiltedCamera ? Quaternion.CreateFromYawPitchRoll(0.5f, -0.4f, 0.3f) : Quaternion.Identity,
        };
        camera.FarPlane = 1000f;
        camera.NearPlane = 1f;
        camera.OnScreenResized(TargetSize, TargetSize);
        _ = new Entity { Name = "camera", RootComponent = camera };

        //  8 x 8 texels, 4 pixels per texel, at a distance of the camera, turned a quarter turn about the vertical of the
        //  camera: edge-on without the mode.
        float unit = 2f * Distance * MathF.Tan(camera.FieldOfView * 0.5f) / TargetSize;
        using Texture2D texture = CreateTexture(device, 8, SpriteColor);
        var sprite = CreateSprite(harness.Renderer, texture, 8);
        Matrix cameraRotation = Matrix.CreateFromQuaternion(camera.LocalOrientation);
        sprite.LocalOrientation = Quaternion.CreateFromRotationMatrix(Matrix.CreateRotationY(MathHelper.PiOver2) * cameraRotation);
        sprite.LocalPosition = Vector3.Transform(new Vector3(pixelOffsetX * unit, 0f, -Distance), camera.WorldMatrixNoScale);
        sprite.LocalScale = new Vector3(4f * unit, 4f * unit, 1f);
        sprite.ScreenTexelSnap = screenTexelSnap;
        sprite.Billboard = mode;
        var entity = new Entity { Name = "sprite", RootComponent = sprite };

        var frame = RenderFrameFactory.From(camera, new Rectangle(0, 0, TargetSize, TargetSize));
        harness.World.SpatialServices.WorldIndex.Add(entity, entity.GetBoundingBox());
        entity.CompleteEntry();

        using var target = new RenderTarget2D(device, TargetSize, TargetSize, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8);
        var previousTargets = device.GetRenderTargets();
        device.SetRenderTarget(target);
        device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer | ClearOptions.Stencil, Color.Black, 1f, 0);

        harness.World.Draw(in frame);
        queued = harness.Queue.Count;
        harness.Renderer.Flush(frame);

        device.SetRenderTargets(previousTargets);
        var pixels = new byte[TargetSize * TargetSize * 4];
        target.GetData(pixels);
        var warned = (HashSet<object>)typeof(SpriteRendererComponent)
            .GetField("_screenTexelWarnedOwners", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(harness.Renderer)!;
        warnings = warned.Count;
        return pixels;
    }

    private static Texture2D CreateTexture(GraphicsDevice device, int size, Color color)
    {
        var texture = new Texture2D(device, size, size, false, SurfaceFormat.Color);
        var data = new Color[size * size];
        Array.Fill(data, color);
        texture.SetData(data);
        return texture;
    }

    //  A static sprite with its picture and its renderer set by hand: no asset catalogue.
    private static StaticSpriteComponent CreateSprite(SpriteRendererComponent renderer, Texture2D texture, int size)
    {
        var spriteData = new SpriteData
        {
            PositionInTexture = new Rectangle(0, 0, size, size),
            Origin = new Point(size / 2, size / 2),
        };
        var sprite = (Sprite)RuntimeHelpers.GetUninitializedObject(typeof(Sprite));
        SetBackingField(sprite, nameof(Sprite.Texture), new CasaEngine.Framework.Assets.Textures.Texture { Resource = texture });
        SetBackingField(sprite, nameof(Sprite.SpriteData), spriteData);

        var component = new StaticSpriteComponent();
        SetField(component, "_spriteData", spriteData);
        SetField(component, "_sprite", sprite);
        SetField(component, "_spriteRendererComponent", renderer);
        return component;
    }

    private static void SetField(object instance, string name, object value)
    {
        var field = instance.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        field!.SetValue(instance, value);
    }

    private static void SetBackingField(object instance, string propertyName, object value)
    {
        var field = instance.GetType().GetField($"<{propertyName}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        field!.SetValue(instance, value);
    }

    private static Color PixelAt(byte[] pixels, int x, int y)
    {
        var index = (y * TargetSize + x) * 4;
        return new Color(pixels[index], pixels[index + 1], pixels[index + 2], pixels[index + 3]);
    }

    private static void AssertColor(Color expected, Color actual, string what)
    {
        Assert.True(
            Math.Abs(expected.R - actual.R) <= 2 && Math.Abs(expected.G - actual.G) <= 2 && Math.Abs(expected.B - actual.B) <= 2,
            $"{what}: expected {expected}, got {actual}");
    }
}
