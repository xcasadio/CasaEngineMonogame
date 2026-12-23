using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;
using Xunit.Abstractions;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// The screen texel snap on a real device (ADR-0301): two layers in front of a perspective camera, at two depths, scaled so
/// that they cover the same rectangle with the same texel size, a non-integer number of pixels. The front layer is a
/// checkerboard of opaque and transparent texels; the back layer has a witness colour exactly under the opaque texels of the
/// front, and another colour under its transparent ones. Where both layers pick the same texel, the witness colour is hidden;
/// a pixel of the witness colour is a pixel where they picked different texels. Without the snap the plain path shows such
/// pixels (the defect); with it, none.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class ScreenTexelSnapGpuTests
{
    // 240 design lines seen through a camera of projection distance ProjectionDistance: a layer at depth d scaled by
    // d / ProjectionDistance has (target height / 240) pixels per texel.
    private const float ProjectionDistance = 300f;
    private const float NearDepth = 10f;
    private const float FarDepth = 57f;
    private const int TextureSize = 64;
    private const int Margin = 2;

    private static readonly Color FrontColor = new(30, 200, 30);
    private static readonly Color WitnessColor = new(220, 30, 30);
    private static readonly Color BackColor = new(30, 30, 220);

    private readonly ITestOutputHelper _output;

    public ScreenTexelSnapGpuTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [GpuFact]
    public void AtFourAndAHalfPixelsPerTexel_TheSnapHidesTheWitness_AndThePlainPathShowsIt()
    {
        AssertTheSnapHidesTheWitness(1440, 1080);
    }

    [GpuFact]
    public void AtAnotherFractionalScale_TheSnapHidesTheWitness_AndThePlainPathShowsIt()
    {
        AssertTheSnapHidesTheWitness(1092, 819);
    }

    /// <summary>A depth offset (ADR-0394) moves no pixel: the snap still picks the same texels as in the layer without one.</summary>
    [GpuTheory]
    [InlineData(5f, 0f)]
    [InlineData(0f, 20f)]
    [InlineData(5f, 20f)]
    public void ADepthOffset_KeepsTheTexelsTheSnapPicks(float frontOffset, float backOffset)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            Assert.Equal(0, CountWitness(1440, 1080, snap: true, frontOffset, backOffset));
            Assert.Equal(0, CountWitness(1092, 819, snap: true, frontOffset, backOffset));
            for (int pose = 1; pose <= 12; pose++)
            {
                Assert.Equal(0, CountWitness(1092, 819, snap: true, frontOffset, backOffset, pose));
            }
        });
    }

    private void AssertTheSnapHidesTheWitness(int width, int height)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            int plain = CountWitness(width, height, snap: false);
            int snapped = CountWitness(width, height, snap: true);
            _output.WriteLine($"{width} x {height}: {plain} witness pixels without the snap, {snapped} with it.");

            Assert.True(plain > 0, $"{width} x {height}: the plain path shows no witness pixel; the test does not see the defect.");
            Assert.Equal(0, snapped);
        });
    }

    private static int CountWitness(int width, int height, bool snap, float frontOffset = 0f, float backOffset = 0f, int pose = 0)
    {
        GraphicsDevice device = GpuDeviceHost.Instance.GraphicsDevice;
        var harness = new WorldVideoHarness(null, device);
        harness.PrepareRendering(GpuDeviceHost.Instance.Game);
        SetField(harness.Renderer, "_screenTexelEffect",
            GpuDeviceHost.Instance.Game.Content.Load<Effect>(SpriteRendererComponent.ScreenTexelSpriteContentName));

        // A camera far from the origin of the world, turned: the layers, its children, carry the single-precision rounding of
        // its pose, as a backdrop posed like the camera does. With a camera at the origin both layers round alike and the
        // plain path shows no defect.
        var camera = new PerspectiveCameraComponent
        {
            LocalPosition = new Vector3(5000f, 800f, 3000f),
            LocalOrientation = Quaternion.CreateFromYawPitchRoll(0.5f + pose * 0.47f, -0.4f + pose * 0.06f, 0.3f - pose * 0.21f),
        };
        camera.NearPlane = 1f;
        camera.FarPlane = 1000f;
        camera.OnScreenResized(width, height);
        camera.FieldOfView = 2f * MathF.Atan(120f / ProjectionDistance);

        using Texture2D frontTexture = CreateTexture(device, (x, y) => (x + y) % 2 == 0 ? FrontColor : Color.Transparent);
        using Texture2D backTexture = CreateTexture(device, (x, y) => (x + y) % 2 == 0 ? WitnessColor : BackColor);

        var front = CreateLayer(harness.Renderer, frontTexture, NearDepth, snap);
        var back = CreateLayer(harness.Renderer, backTexture, FarDepth, snap);
        front.DepthOffset = frontOffset;
        back.DepthOffset = backOffset;
        camera.AddChildComponent(front);
        camera.AddChildComponent(back);
        var entity = new Entity { Name = "camera", RootComponent = camera };
        typeof(Entity).GetProperty(nameof(Entity.World))!.SetValue(entity, harness.World);

        var viewport = new Rectangle(0, 0, width, height);
        var frame = RenderFrameFactory.From(camera, viewport);

        using var target = new RenderTarget2D(device, width, height, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8);
        var previousTargets = device.GetRenderTargets();
        device.SetRenderTarget(target);
        device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer | ClearOptions.Stencil, Color.Black, 1f, 0);

        harness.World.SetCurrentRenderFrame(frame);
        front.Submit(viewport);
        back.Submit(viewport);
        harness.World.SetCurrentRenderFrame(null);
        harness.Renderer.Flush(frame);

        device.SetRenderTargets(previousTargets);
        var pixels = new byte[width * height * 4];
        target.GetData(pixels);

        // The rectangle both layers cover, centred on the axis, less a margin at its outer edges.
        float texelPixels = height / 240f;
        float half = TextureSize * texelPixels / 2f;
        int left = (int)MathF.Ceiling(width / 2f - half) + Margin;
        int right = (int)MathF.Floor(width / 2f + half) - Margin;
        int top = (int)MathF.Ceiling(height / 2f - half) + Margin;
        int bottom = (int)MathF.Floor(height / 2f + half) - Margin;

        int count = 0;
        for (int y = top; y < bottom; y++)
        {
            for (int x = left; x < right; x++)
            {
                int index = (y * width + x) * 4;
                if (Math.Abs(pixels[index] - WitnessColor.R) <= 2 && Math.Abs(pixels[index + 1] - WitnessColor.G) <= 2
                    && Math.Abs(pixels[index + 2] - WitnessColor.B) <= 2)
                {
                    count++;
                }
            }
        }

        return count;
    }

    private static StaticSpriteComponent CreateLayer(SpriteRendererComponent renderer, Texture2D texture, float depth, bool snap)
    {
        var spriteData = new SpriteData
        {
            PositionInTexture = new Rectangle(0, 0, TextureSize, TextureSize),
            Origin = new Point(TextureSize / 2, TextureSize / 2),
        };
        var sprite = (Sprite)RuntimeHelpers.GetUninitializedObject(typeof(Sprite));
        SetBackingField(sprite, nameof(Sprite.Texture), new CasaEngine.Framework.Assets.Textures.Texture { Resource = texture });
        SetBackingField(sprite, nameof(Sprite.SpriteData), spriteData);

        var component = new StaticSpriteComponent { ScreenTexelSnap = snap };
        SetField(component, "_spriteData", spriteData);
        SetField(component, "_sprite", sprite);
        SetField(component, "_spriteRendererComponent", renderer);

        float scale = depth / ProjectionDistance;
        component.LocalPosition = new Vector3(0f, 0f, -depth);
        component.LocalScale = new Vector3(scale, scale, 1f);
        return component;
    }

    private static Texture2D CreateTexture(GraphicsDevice device, Func<int, int, Color> texel)
    {
        var texture = new Texture2D(device, TextureSize, TextureSize, false, SurfaceFormat.Color);
        var data = new Color[TextureSize * TextureSize];
        for (int y = 0; y < TextureSize; y++)
        {
            for (int x = 0; x < TextureSize; x++)
            {
                data[y * TextureSize + x] = texel(x, y);
            }
        }

        texture.SetData(data);
        return texture;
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
}
