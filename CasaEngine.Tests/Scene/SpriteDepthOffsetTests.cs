using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Rendering;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Scene;

/// <summary>What the sprite components queue with a depth offset (ADR-0394). No GPU: the queue is read back.</summary>
public sealed class SpriteDepthOffsetTests
{
    private const float Offset = 25f;

    private static readonly Rectangle Source = new(8, 4, 20, 10);
    private static readonly Point Origin = new(5, 3);

    private readonly WorldVideoHarness _harness = new(null);
    private readonly SpriteRendererQueueProbe _probe;
    private readonly StaticSpriteComponent _static = new();
    private readonly AnimatedSpriteRig _rig;

    public SpriteDepthOffsetTests()
    {
        _probe = new SpriteRendererQueueProbe(_harness.Renderer);
        Sprite sprite = SpriteRendererQueueProbe.CreateSprite(Source, Origin);
        var entity = new Entity { Name = "static", RootComponent = _static };
        typeof(Entity).GetProperty(nameof(Entity.World))!.SetValue(entity, _harness.World);
        SpriteRendererQueueProbe.SetField(_static, "_sprite", sprite);
        SpriteRendererQueueProbe.SetField(_static, "_spriteData", sprite.SpriteData);
        SpriteRendererQueueProbe.SetField(_static, "_spriteRendererComponent", _harness.Renderer);
        _static.LocalPosition = new Vector3(6f, 2f, -4f);
        _static.LocalOrientation = Quaternion.CreateFromYawPitchRoll(0.4f, 0.1f, 0.2f);
        _static.LocalScale = new Vector3(2f, 1.5f, 1f);

        _rig = new AnimatedSpriteRig(_harness.World, _harness.Renderer);
        _rig.Root.LocalPosition = _static.LocalPosition;
        _rig.Root.LocalOrientation = _static.LocalOrientation;
        _rig.AddPart(sprite, 0);
        _rig.AddPart(sprite, 1, new Vector2(3f, 4f), 0.3f);
        var corners = _rig.AddPart(sprite, 2);
        _rig.AddCorners(corners, new Vector2(-5f, 5f), new Vector2(5f, 6f), new Vector2(-6f, -5f), new Vector2(5f, -5f));
        _rig.Play();
    }

    private static RenderFrame Frame(bool orthographic = false, float side = 1f)
    {
        var camera = new Vector3(60f * side, 70f, 160f);
        return new RenderFrame(Matrix.CreateLookAt(camera, Vector3.Zero, Vector3.Up),
            orthographic ? Matrix.CreateOrthographic(320f, 180f, 1f, 2000f) : Matrix.CreatePerspectiveFieldOfView(0.8f, 16f / 9f, 1f, 2000f),
            camera, new Rectangle(0, 0, 1280, 720));
    }

    private void Submit(bool animated, RenderFrame? frame)
    {
        _harness.World.SetCurrentRenderFrame(frame);
        if (animated)
        {
            _rig.Sprite.SubmitOriented(Rectangle.Empty);
        }
        else
        {
            _static.Submit(Rectangle.Empty);
        }

        _harness.World.SetCurrentRenderFrame(null);
    }

    private void Set(bool animated, SpriteOrientationMode mode, float offset)
    {
        if (animated)
        {
            _rig.Sprite.OrientationMode = mode;
            _rig.Sprite.DepthOffset = offset;
        }
        else
        {
            _static.OrientationMode = mode;
            _static.DepthOffset = offset;
        }
    }

    public static TheoryData<bool, SpriteOrientationMode, bool> Cases
    {
        get
        {
            var data = new TheoryData<bool, SpriteOrientationMode, bool>();
            foreach (bool animated in new[] { false, true })
            {
                foreach (var mode in new[] { SpriteOrientationMode.World, SpriteOrientationMode.FaceCamera, SpriteOrientationMode.FaceCameraUpright })
                {
                    data.Add(animated, mode, false);
                    data.Add(animated, mode, true);
                }
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void EveryEntry_ComesNearerByTheOffset_AndKeepsItsPictureItsOrderAndItsBounds(bool animated, SpriteOrientationMode mode, bool orthographic)
    {
        RenderFrame frame = Frame(orthographic);
        SceneComponent component = animated ? _rig.Sprite : _static;
        Set(animated, mode, 0f);
        BoundingBox bounds = component.GetBoundingBox();
        Matrix transform = component.WorldMatrixWithScale;
        Submit(animated, frame);
        int count = _probe.Queue.Count;
        Set(animated, mode, Offset);
        Submit(animated, frame);

        Assert.Equal(animated ? 3 : 1, count);
        Assert.Equal(2 * count, _probe.Queue.Count);
        for (int index = 0; index < count; index++)
        {
            var plain = _probe[index];
            var nearer = _probe[count + index];
            var from = plain.Vertices();
            var to = nearer.Vertices();
            for (int corner = 0; corner < 4; corner++)
            {
                Vector3 before = Vector3.Transform(from[corner].Position, frame.View);
                Vector3 after = Vector3.Transform(to[corner].Position, frame.View);
                //  In a perspective, a point farther than the origin of the sprite comes nearer by a little more.
                Assert.InRange(after.Z - before.Z, Offset * (orthographic ? 0.999f : 0.75f), Offset * (orthographic ? 1.001f : 1.25f));
                Assert.Equal(from[corner].Texel, to[corner].Texel);
                Vector4 first = Vector4.Transform(new Vector4(before, 1f), frame.Projection);
                Vector4 second = Vector4.Transform(new Vector4(after, 1f), frame.Projection);
                Assert.True((new Vector2(first.X, first.Y) / first.W - new Vector2(second.X, second.Y) / second.W).Length() < 1e-4f);
            }

            Assert.Equal(plain.Get<float>("SortZ"), nearer.Get<float>("SortZ"));
            Assert.Equal(plain.Get<int>("DrawOrder"), nearer.Get<int>("DrawOrder"));
            Assert.Equal(plain.Get<bool>("NoCull"), nearer.Get<bool>("NoCull"));
            Assert.True(nearer.Get<bool>("InViewSpace"));
        }

        Assert.Equal(bounds, component.GetBoundingBox());
        Assert.Equal(transform, component.WorldMatrixWithScale);
    }

    [Theory]
    [InlineData(SpriteOrientationMode.World)]
    [InlineData(SpriteOrientationMode.FaceCamera)]
    public void WithoutAnOffset_AStaticSprite_IsQueuedInTheWorld_AsBefore(SpriteOrientationMode mode)
    {
        Set(false, mode, 0f);
        Submit(false, Frame());

        Assert.False(_probe[0].Get<bool>("InViewSpace"));
        Assert.Equal(mode == SpriteOrientationMode.FaceCamera, _probe[0].Get<bool>("ScreenTexelFromWorldMatrix"));
        Assert.Equal(mode == SpriteOrientationMode.FaceCamera, _probe[0].Get<bool>("NoCull"));
        if (mode == SpriteOrientationMode.World)
        {
            Vector3 corner = Vector3.Transform(new Vector3(-Origin.X, Origin.Y, 0f), _static.WorldMatrixWithScale);
            Assert.True((corner - _probe[0].CornerAt(new Vector2(Source.Left, Source.Top))).Length() < 1e-4f);
        }
    }

    [Fact]
    public void TheOtherSettingsOfAStaticSprite_DoNotChange()
    {
        _static.BlendMode = SpriteBlendMode.Additive;
        _static.Translucent = true;
        _static.ColorScale = 1.5f;
        _static.Color = Color.Coral;
        _static.DrawOrder = 4;
        _static.ScreenTexelSnap = true;
        Set(false, SpriteOrientationMode.World, 0f);
        Submit(false, Frame());
        Set(false, SpriteOrientationMode.World, Offset);
        Submit(false, Frame());

        foreach (string field in new[] { "BlendMode", "Translucent", "ColorScale", "Color", "DrawOrder", "ScreenTexelOwner", "SortZ", "HasSortKey", "NoCull" })
        {
            Assert.Equal(_probe[0].Get<object>(field), _probe[1].Get<object>(field));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheSortKeyOfADepthSortableComponent_DoesNotChange(bool animated)
    {
        SpriteRendererQueueProbe.SetField(animated ? _rig.Sprite : _static, "_depthSortable2DComponent", new DepthSortable2DComponent { OrderInLayer = 3 });
        Set(animated, SpriteOrientationMode.FaceCamera, 0f);
        Submit(animated, Frame());
        int count = _probe.Queue.Count;
        Set(animated, SpriteOrientationMode.FaceCamera, Offset);
        Submit(animated, Frame());

        for (int index = 0; index < count; index++)
        {
            Assert.True(_probe[count + index].Get<bool>("HasSortKey"));
            Assert.Equal(_probe[index].Get<RenderSortKey2D>("SortKey"), _probe[count + index].Get<RenderSortKey2D>("SortKey"));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EachView_BringsTheSpriteTowardItsOwnCamera(bool animated)
    {
        foreach (float side in new[] { 1f, -1f })
        {
            RenderFrame frame = Frame(side: side);
            _probe.Clear();
            Set(animated, SpriteOrientationMode.World, 0f);
            Submit(animated, frame);
            int count = _probe.Queue.Count;
            Set(animated, SpriteOrientationMode.World, Offset);
            Submit(animated, frame);

            Vector3 plain = _probe[0].Vertices()[0].Position;
            Vector3 nearer = _probe[count].Vertices()[0].Position;

            //  On the line from the corner to the camera of this view.
            Assert.True(Vector3.Dot(Vector3.Normalize(nearer - plain), Vector3.Normalize(frame.CameraPosition - plain)) > 0.9999f);
            Assert.InRange((nearer - plain).Length(), Offset * 0.75f, Offset * 1.5f);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WithoutAView_TheOffsetChangesNothing(bool animated)
    {
        Set(animated, SpriteOrientationMode.World, 0f);
        Submit(animated, null);
        int count = _probe.Queue.Count;
        Set(animated, SpriteOrientationMode.World, Offset);
        Submit(animated, null);

        for (int index = 0; index < count; index++)
        {
            Assert.Equal(_probe[index].Get<Matrix>("WorldMatrix"), _probe[count + index].Get<Matrix>("WorldMatrix"));
        }
    }

    [Theory]
    [InlineData(-1f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void AnInvalidOffset_IsRefused_TheDefaultIsZero_AndACloneKeepsIt(float value)
    {
        Assert.Equal(0f, new StaticSpriteComponent().DepthOffset);
        Assert.Equal(0f, new AnimatedSpriteComponent().DepthOffset);
        Assert.Throws<ArgumentOutOfRangeException>(() => _static.DepthOffset = value);
        Assert.Throws<ArgumentOutOfRangeException>(() => _rig.Sprite.DepthOffset = value);
        Assert.Equal(7f, new StaticSpriteComponent { DepthOffset = 7f }.Clone().DepthOffset);
        Assert.Equal(7f, new AnimatedSpriteComponent { DepthOffset = 7f }.Clone().DepthOffset);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Submitting_AllocatesNothing(bool animated)
    {
        Set(animated, SpriteOrientationMode.FaceCameraUpright, Offset);
        _harness.World.SetCurrentRenderFrame(Frame());
        void Run()
        {
            for (int index = 0; index < 100; index++)
            {
                if (animated)
                {
                    _rig.Sprite.SubmitOriented(Rectangle.Empty);
                }
                else
                {
                    _static.Submit(Rectangle.Empty);
                }
            }
        }

        Run();
        _probe.Clear();
        long before = AllocationWindow.Start();
        Run();

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}
