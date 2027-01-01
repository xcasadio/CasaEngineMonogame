using System.Linq;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;
using Xunit.Abstractions;

namespace CasaEngine.Tests.Rendering.ParallaxLayers;

/// <summary>
/// The screen texel snap (ADR-0301) of a parallax layer (ADR-0612), read as in <see cref="ScreenTexelSnapGpuTests"/>: a near
/// layer hides one texel out of two of a far image, whose hidden texels have a witness colour. A pixel of that colour is a pixel
/// where the two picked different texels.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class ParallaxLayerSnapGpuTests
{
    /// <summary>What is behind the near layer.</summary>
    public enum Back
    {
        /// <summary>A snapped sprite without layer, child of the camera.</summary>
        Scenery,

        /// <summary>A snapped layer repeated too.</summary>
        RepeatedLayer,
    }

    // 240 lines seen from a distance of 300: a plane at depth d scaled by d / 300 has (height / 240) pixels for a texel.
    private const float ProjectionDistance = 300f;
    private const int ImageSize = 64;

    private static readonly Color Front = new(30, 200, 30);
    private static readonly Color Witness = new(220, 30, 30);
    private static readonly Color Other = new(30, 30, 220);

    private readonly ITestOutputHelper _output;

    public ParallaxLayerSnapGpuTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [GpuTheory]
    [InlineData(1440, 1080, true, SpriteBillboardMode.None, Back.Scenery)]
    [InlineData(1092, 819, true, SpriteBillboardMode.None, Back.Scenery)]
    [InlineData(1092, 819, true, SpriteBillboardMode.FaceCamera, Back.Scenery)]
    [InlineData(1440, 1080, false, SpriteBillboardMode.None, Back.Scenery)]
    [InlineData(1092, 819, false, SpriteBillboardMode.None, Back.Scenery)]
    [InlineData(1092, 819, false, SpriteBillboardMode.FaceCamera, Back.Scenery)]
    [InlineData(1440, 1080, true, SpriteBillboardMode.None, Back.RepeatedLayer)]
    [InlineData(1092, 819, true, SpriteBillboardMode.None, Back.RepeatedLayer)]
    public void ASnappedLayer_PicksTheTexelsOfTheSceneryBehindIt(int width, int height, bool isRepeated, SpriteBillboardMode billboard, Back back)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            int plain = CountWitness(width, height, isRepeated, billboard, back, snap: false);
            int snapped = CountWitness(width, height, isRepeated, billboard, back, snap: true);
            _output.WriteLine($"{plain} witness pixels without the snap, {snapped} with it.");

            Assert.True(plain > 0, "The plain path shows no witness pixel: the test does not see the defect.");
            Assert.Equal(0, snapped);
        });
    }

    [GpuFact]
    public void TheDepthOfASnappedLayer_IsWrittenWhereItsColourIs()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            const int width = 273;
            const int height = 205;
            using var scene = new LayerScene();
            PerspectiveCameraComponent camera = CreateCamera(width, height);
            AddLayer(scene, camera, 10f, Checkerboard(scene, Front, Color.Transparent), true, SpriteBillboardMode.None, snap: true);
            RenderFrame frame = RenderFrameFactory.From(camera, new Rectangle(0, 0, width, height));
            Color[] picture = scene.Render(in frame, Color.Black);

            using var target = new RenderTarget2D(scene.Device, width, height, false, SurfaceFormat.Single, DepthFormat.Depth24);
            scene.Device.SetRenderTarget(target);
            scene.Device.ScissorRectangle = target.Bounds;
            scene.Device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer, Vector4.One, 1f, 0);
            scene.World.Draw(in frame);
            scene.Renderer.FlushDepth(in frame);
            scene.Clear();
            scene.Device.SetRenderTarget(null);
            var depths = new float[width * height];
            target.GetData(depths);

            Assert.Equal(picture.Select(pixel => pixel == Front), depths.Select(depth => depth < 1f));
            Assert.Contains(picture, pixel => pixel == Front);
            Assert.Contains(picture, pixel => pixel == Color.Black);
        });
    }

    private static int CountWitness(int width, int height, bool isRepeated, SpriteBillboardMode billboard, Back back, bool snap)
    {
        using var scene = new LayerScene();
        PerspectiveCameraComponent camera = CreateCamera(width, height);
        Texture2D backTexture = Checkerboard(scene, Witness, Other);
        Action submit = null;
        if (back == Back.Scenery)
        {
            StaticSpriteComponent scenery = scene.Sprite(backTexture, new Vector3(0f, 0f, -57f));
            scenery.LocalScale = new Vector3(57f / ProjectionDistance, 57f / ProjectionDistance, 1f);
            scenery.ScreenTexelSnap = snap;
            LayerScene.SetField(scenery, "_spriteRendererComponent", scene.Renderer);
            camera.AddChildComponent(scenery);
            submit = () => scenery.Submit(new Rectangle(0, 0, width, height));
        }
        else
        {
            AddLayer(scene, camera, 57f, backTexture, true, billboard, snap);
        }

        AddLayer(scene, camera, 10f, Checkerboard(scene, Front, Color.Transparent), isRepeated, billboard, snap);
        RenderFrame frame = RenderFrameFactory.From(camera, new Rectangle(0, 0, width, height));
        Color[] pixels = scene.Render(in frame, Color.Black, submit);
        Assert.Contains(Front, pixels);
        Assert.Contains(Other, pixels);

        // The edge of an image without repetition may fall on either side of a pixel.
        float half = back == Back.Scenery ? ImageSize * height / 480f - 2f : float.MaxValue;
        int count = 0;
        for (int index = 0; index < pixels.Length; index++)
        {
            bool isInside = MathF.Abs(index % width + 0.5f - width / 2f) < half && MathF.Abs(index / width + 0.5f - height / 2f) < half;
            count += isInside && pixels[index] == Witness ? 1 : 0;
        }

        return count;
    }

    // Far from the origin of the world and turned, so that the places in the world are rounded.
    private static PerspectiveCameraComponent CreateCamera(int width, int height)
    {
        var camera = new PerspectiveCameraComponent
        {
            LocalPosition = new Vector3(5000f, 800f, 3000f),
            LocalOrientation = Quaternion.CreateFromYawPitchRoll(0.5f, -0.4f, 0.3f),
        };
        camera.NearPlane = 1f;
        camera.FarPlane = 1000f;
        camera.OnScreenResized(width, height);
        camera.FieldOfView = 2f * MathF.Atan(120f / ProjectionDistance);
        _ = new Entity { Name = "camera", RootComponent = camera };
        return camera;
    }

    // A layer that stays in the middle of the view, whatever the place of its sprite in its plane.
    private static void AddLayer(LayerScene scene, PerspectiveCameraComponent camera, float depth, Texture2D texture, bool isRepeated,
        SpriteBillboardMode billboard, bool snap)
    {
        float scale = depth / ProjectionDistance;
        Matrix turn = Matrix.CreateFromQuaternion(camera.LocalOrientation);
        StaticSpriteComponent sprite = scene.Sprite(texture, camera.LocalPosition + turn.Forward * depth + turn.Right * 37f + turn.Up * 11f);
        sprite.LocalOrientation = camera.LocalOrientation;
        sprite.LocalScale = new Vector3(scale, scale, 1f);
        sprite.Billboard = billboard;
        sprite.ScreenTexelSnap = snap;
        scene.Add("layer", sprite, new ParallaxLayerComponent
        {
            ViewShare = Vector2.Zero,
            RepeatSize = isRepeated ? new Vector2(ImageSize * scale) : Vector2.Zero,
        });
    }

    private static Texture2D Checkerboard(LayerScene scene, Color even, Color odd)
        => scene.Texture(ImageSize, ImageSize, (x, y) => (x + y) % 2 == 0 ? even : odd);
}
