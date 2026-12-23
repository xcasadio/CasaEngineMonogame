using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Rendering;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Scene;

/// <summary>What a static sprite queues in the modes that face the camera (ADR-0391). No GPU: the queue is read back.</summary>
public class StaticSpriteOrientationTests
{
    private static readonly Rectangle Source = new(8, 4, 20, 10);
    private static readonly Point Origin = new(5, 3);
    private static readonly Vector3 CameraPosition = new(120f, 90f, 160f);

    private readonly WorldVideoHarness _harness = new(null);
    private readonly SpriteRendererQueueProbe _probe;
    private readonly StaticSpriteComponent _sprite = new();

    public StaticSpriteOrientationTests()
    {
        _probe = new SpriteRendererQueueProbe(_harness.Renderer);
        var parent = new TransformComponent
        {
            LocalPosition = new Vector3(40f, 10f, -25f),
            LocalOrientation = Quaternion.CreateFromYawPitchRoll(0.5f, 0.2f, 0.1f),
            LocalScale = new Vector3(2f, 2f, 2f),
        };
        parent.AddChildComponent(_sprite);
        var entity = new Entity { Name = "static", RootComponent = parent };
        typeof(Entity).GetProperty(nameof(Entity.World))!.SetValue(entity, _harness.World);
        _sprite.LocalPosition = new Vector3(3f, 0f, 0f);
        _sprite.LocalScale = new Vector3(1.5f, 0.5f, 1f);
        Sprite sprite = SpriteRendererQueueProbe.CreateSprite(Source, Origin);
        SpriteRendererQueueProbe.SetField(_sprite, "_sprite", sprite);
        SpriteRendererQueueProbe.SetField(_sprite, "_spriteData", sprite.SpriteData);
        SpriteRendererQueueProbe.SetField(_sprite, "_spriteRendererComponent", _harness.Renderer);
    }

    private static RenderFrame Frame()
    {
        Vector3 up = Vector3.Transform(Vector3.Up, Quaternion.CreateFromAxisAngle(Vector3.Normalize(CameraPosition), 0.4f));
        return new RenderFrame(Matrix.CreateLookAt(CameraPosition, Vector3.Zero, up), Matrix.CreatePerspectiveFieldOfView(0.8f, 16f / 9f, 1f, 5000f),
            CameraPosition, new Rectangle(0, 0, 1280, 720));
    }

    private void Submit()
    {
        _harness.World.SetCurrentRenderFrame(Frame());
        _sprite.Submit(Rectangle.Empty);
        _harness.World.SetCurrentRenderFrame(null);
    }

    private static void AssertPoint(Vector3 expected, Vector3 actual, string what)
    {
        Assert.True((expected - actual).Length() < 1e-2f, $"{what}: expected {expected}, got {actual}");
    }

    [Theory]
    [InlineData(SpriteOrientationMode.FaceCamera)]
    [InlineData(SpriteOrientationMode.FaceCameraUpright)]
    public void TheCorners_FaceTheCamera_WithThePositionAndTheScaleOfTheComponent(SpriteOrientationMode mode)
    {
        _sprite.OrientationMode = mode;
        Matrix before = _sprite.WorldMatrixWithScale;

        Submit();

        Matrix camera = Matrix.Invert(Frame().View);
        Vector3 up = mode == SpriteOrientationMode.FaceCamera ? camera.Up : Vector3.Up;
        Vector3 right = mode == SpriteOrientationMode.FaceCamera
            ? camera.Right
            : Vector3.Normalize(new Vector3(camera.Backward.Z, 0f, -camera.Backward.X));
        Vector3 position = before.Translation;
        AssertPoint(position + right * (-5f * 3f) + up * (3f * 1f), _probe[0].CornerAt(new Vector2(8f, 4f)), "top left");
        AssertPoint(position + right * (15f * 3f) + up * (3f * 1f), _probe[0].CornerAt(new Vector2(28f, 4f)), "top right");
        AssertPoint(position + right * (15f * 3f) + up * (-7f * 1f), _probe[0].CornerAt(new Vector2(28f, 14f)), "bottom right");
        Assert.Equal(before, _sprite.WorldMatrixWithScale);
    }

    [Theory]
    [InlineData(SpriteBlendMode.Opaque, false)]
    [InlineData(SpriteBlendMode.AlphaBlend, true)]
    [InlineData(SpriteBlendMode.Additive, true)]
    [InlineData(SpriteBlendMode.Subtractive, false)]
    public void TheOtherSettings_AreThoseOfTheWorldMode(SpriteBlendMode blendMode, bool translucent)
    {
        _sprite.BlendMode = blendMode;
        _sprite.Translucent = translucent;
        _sprite.ColorScale = 1.5f;
        _sprite.Color = Color.Coral;
        _sprite.DrawOrder = 4;
        _sprite.ScreenTexelSnap = true;
        Submit();
        _sprite.OrientationMode = SpriteOrientationMode.FaceCamera;
        Submit();

        Assert.Equal(2, _probe.Queue.Count);
        for (int index = 0; index < 2; index++)
        {
            var entry = _probe[index];
            Assert.Equal(blendMode, entry.Get<SpriteBlendMode>("BlendMode"));
            Assert.Equal(translucent, entry.Get<bool>("Translucent"));
            Assert.Equal(1.5f, entry.Get<float>("ColorScale"));
            Assert.Equal(Color.Coral, entry.Get<Color>("Color"));
            Assert.Equal(4, entry.Get<int>("DrawOrder"));
            Assert.Same(_sprite, entry.Get<object>("ScreenTexelOwner"));
            Assert.Equal(index == 1, entry.Get<bool>("ScreenTexelFromWorldMatrix"));
            Assert.Equal(index == 1, entry.Get<bool>("NoCull"));
            Assert.False(entry.Get<bool>("HasSortKey"));
        }

        Assert.Equal(_sprite.WorldMatrixWithScale.Translation.Z, _probe[1].Get<float>("SortZ"));
    }

    [Fact]
    public void WithADepthSortableComponent_TheKeyIsTheOneOfTheWorldMode()
    {
        SpriteRendererQueueProbe.SetField(_sprite, "_depthSortable2DComponent", new DepthSortable2DComponent { OrderInLayer = 3 });
        Submit();
        _sprite.OrientationMode = SpriteOrientationMode.FaceCameraUpright;
        Submit();

        Assert.True(_probe[1].Get<bool>("HasSortKey"));
        Assert.Equal(_probe[0].Get<RenderSortKey2D>("SortKey"), _probe[1].Get<RenderSortKey2D>("SortKey"));
    }

    [Fact]
    public void ASpriteFacingARolledCamera_HasAScreenGrid_FromTheMatrixOfItsEntry()
    {
        _sprite.OrientationMode = SpriteOrientationMode.FaceCamera;
        Submit();
        RenderFrame frame = Frame();

        Matrix world = _probe[0].Get<Matrix>("WorldMatrix");
        bool hasGrid = ScreenTexelGrid.TryCompute(in world, frame.ViewProjection, 1280, 720, Source.Width, Source.Height, out _, out Vector2 texelSize);

        Assert.True(hasGrid);
        Assert.True(texelSize.X > 0f && texelSize.Y > 0f);
    }

    [Theory]
    [InlineData(SpriteOrientationMode.FaceCamera)]
    [InlineData(SpriteOrientationMode.FaceCameraUpright)]
    public void TheBounds_HoldTheCorners_ForEveryCamera_AndNoMoreThanASphereNeeds(SpriteOrientationMode mode)
    {
        _sprite.OrientationMode = mode;

        SpriteBoundsAssert.HoldTheCornersOfEveryView(_sprite, _harness.World, _probe, () => _sprite.Submit(Rectangle.Empty), tight: true);
    }

    [Fact]
    public void TheBoundsOfTheWorldMode_AreThoseOfTheTransform()
    {
        var expected = CasaEngine.Core.Math.Geometry.BoundingBoxHelper.Transform(
            SpriteDataBoundsCalculator.CalculateLocalBounds(new SpriteData { PositionInTexture = Source, Origin = Origin }), _sprite.WorldMatrixWithScale);

        Assert.Equal(expected, _sprite.GetBoundingBox());
    }

    [Fact]
    public void Planar_IsRefused_TheDefaultIsWorld_AndACloneKeepsTheMode()
    {
        Assert.Equal(SpriteOrientationMode.World, new StaticSpriteComponent().OrientationMode);
        Assert.Throws<ArgumentOutOfRangeException>(() => _sprite.OrientationMode = SpriteOrientationMode.Planar);
        Assert.Throws<ArgumentOutOfRangeException>(() => _sprite.OrientationMode = (SpriteOrientationMode)17);
        Assert.Equal(SpriteOrientationMode.World, _sprite.OrientationMode);
        Assert.Equal(SpriteOrientationMode.FaceCamera, new StaticSpriteComponent { OrientationMode = SpriteOrientationMode.FaceCamera }.Clone().OrientationMode);
    }

    [Fact]
    public void Submitting_AllocatesNothing()
    {
        _sprite.OrientationMode = SpriteOrientationMode.FaceCameraUpright;
        _harness.World.SetCurrentRenderFrame(Frame());
        for (int index = 0; index < 100; index++)
        {
            _sprite.Submit(Rectangle.Empty);
        }

        _probe.Clear();
        long before = AllocationWindow.Start();
        for (int index = 0; index < 100; index++)
        {
            _sprite.Submit(Rectangle.Empty);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}
