using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Rendering;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Animation;

/// <summary>What an animated sprite queues in the modes that turn it (ADR-0467). No GPU: the queue is read back.</summary>
public class AnimatedSpriteOrientationTests
{
    private static readonly Rectangle Source = new(8, 4, 20, 10);
    private static readonly Point Origin = new(5, 3);
    private static readonly Rectangle Viewport = new(0, 0, 1280, 720);
    private static readonly Vector3 RootPosition = new(40f, 10f, -25f);
    private static readonly Vector3 CameraPosition = new(120f, 90f, 160f);

    private static readonly Matrix Projection = Matrix.CreatePerspectiveFieldOfView(0.8f, 1280f / 720f, 1f, 5000f);

    private static RenderFrame Frame(Vector3 cameraPosition, float roll = 0f)
    {
        var up = Vector3.Transform(Vector3.Up, Matrix.CreateFromAxisAngle(Vector3.Normalize(RootPosition - cameraPosition), roll));
        return new RenderFrame(Matrix.CreateLookAt(cameraPosition, RootPosition, up), Projection, cameraPosition, Viewport);
    }

    private readonly WorldVideoHarness _harness = new(null);
    private readonly SpriteRendererQueueProbe _probe;
    private readonly AnimatedSpriteRig _rig;

    public AnimatedSpriteOrientationTests()
    {
        _probe = new SpriteRendererQueueProbe(_harness.Renderer);
        _rig = new AnimatedSpriteRig(_harness.World, _harness.Renderer);
        _rig.Root.LocalPosition = RootPosition;
        _rig.Root.LocalOrientation = Quaternion.CreateFromYawPitchRoll(0.5f, 0.2f, 0.1f);
        _rig.Root.LocalScale = new Vector3(2f, 2f, 2f);
        _rig.Sprite.LocalScale = new Vector3(1.5f, 0.5f, 1f);
    }

    private void Submit(RenderFrame frame)
    {
        _harness.World.SetCurrentRenderFrame(frame);
        _rig.Sprite.SubmitOriented(Rectangle.Empty);
        _harness.World.SetCurrentRenderFrame(null);
    }

    private static Vector2 Pixel(Vector3 position, in RenderFrame frame)
    {
        Vector4 clip = Vector4.Transform(new Vector4(position, 1f), frame.ViewProjection);
        return new Vector2((clip.X / clip.W + 1f) * 640f, (1f - clip.Y / clip.W) * 360f);
    }

    private static void AssertSamePixel(Vector3 expected, Vector3 actual, in RenderFrame frame, string what)
    {
        Vector2 expectedPixel = Pixel(expected, in frame);
        Vector2 actualPixel = Pixel(actual, in frame);
        Assert.True((expectedPixel - actualPixel).Length() < 0.01f, $"{what}: expected {expectedPixel}, got {actualPixel}");
    }

    //  The axes of the sprite in the world, written here without the code under test.
    private static (Vector3 X, Vector3 Y) ExpectedAxes(SpriteOrientationMode mode, in RenderFrame frame, Matrix component)
    {
        Matrix camera = Matrix.Invert(frame.View);
        switch (mode)
        {
            case SpriteOrientationMode.World:
                return (new Vector3(component.M11, component.M12, component.M13), new Vector3(component.M21, component.M22, component.M23));
            case SpriteOrientationMode.FaceCamera:
                return (camera.Right * 3f, camera.Up * 1f);
            default:
                Vector3 toViewer = Vector3.Normalize(new Vector3(camera.Backward.X, 0f, camera.Backward.Z));
                return (new Vector3(toViewer.Z, 0f, -toViewer.X) * 3f, Vector3.Up);
        }
    }

    [Fact]
    public void TheDefaultMode_IsWorld_AndACloneKeepsTheMode()
    {
        Assert.Equal(SpriteOrientationMode.World, new AnimatedSpriteComponent().OrientationMode);
        Assert.Equal(SpriteOrientationMode.Planar, new AnimatedSpriteComponent { OrientationMode = SpriteOrientationMode.Planar }.Clone().OrientationMode);
        Assert.Equal(SpriteOrientationMode.FaceCamera, new AnimatedSpriteComponent { OrientationMode = SpriteOrientationMode.FaceCamera }.Clone().OrientationMode);
        Assert.Throws<ArgumentOutOfRangeException>(() => new AnimatedSpriteComponent { OrientationMode = (SpriteOrientationMode)17 });
    }

    [Theory]
    [InlineData(SpriteOrientationMode.World, false)]
    [InlineData(SpriteOrientationMode.World, true)]
    [InlineData(SpriteOrientationMode.FaceCamera, false)]
    [InlineData(SpriteOrientationMode.FaceCamera, true)]
    [InlineData(SpriteOrientationMode.FaceCameraUpright, false)]
    [InlineData(SpriteOrientationMode.FaceCameraUpright, true)]
    public void EveryPart_KeepsItsPlaceItsRotationItsFlipsAndItsCorners_InThePlaneOfTheSprite(SpriteOrientationMode mode, bool withSortKey)
    {
        Vector2 cornerTopLeft = new(-12f, 11f), cornerTopRight = new(13f, 9f), cornerBottomLeft = new(-10f, -8f), cornerBottomRight = new(14f, -7f);
        var position = new Vector2(7f, -4f);
        const float rotation = 0.6f;
        var sprite = SpriteRendererQueueProbe.CreateSprite(Source, Origin);
        _rig.AddPart(sprite, 1, position, rotation).DefaultFlipX = true;
        var corners = _rig.AddPart(sprite, 2, position);
        _rig.AddCorners(corners, cornerTopLeft, cornerTopRight, cornerBottomLeft, cornerBottomRight);
        _rig.Play();
        _rig.Sprite.OrientationMode = mode;
        if (withSortKey)
        {
            SpriteRendererQueueProbe.SetField(_rig.Sprite, "_depthSortable2DComponent", new DepthSortable2DComponent());
        }

        RenderFrame frame = Frame(CameraPosition, roll: 0.4f);
        Submit(frame);

        Assert.Equal(2, _probe.Queue.Count);
        var (axisX, axisY) = ExpectedAxes(mode, in frame, _rig.Sprite.WorldMatrixWithScale);
        Vector3 origin = _rig.Sprite.WorldMatrixWithScale.Translation;
        Vector3 ToWorld(Vector2 point) => origin + axisX * point.X + axisY * point.Y;

        //  The rectangle turns about its centre, as in the planar mode; mirrored, its left shows the right of the window.
        var centre = position + new Vector2(-Origin.X + Source.Width / 2f, Origin.Y - Source.Height / 2f);
        Vector2 Turned(float x, float y) => centre + new Vector2(
            x * MathF.Cos(rotation) - y * MathF.Sin(rotation), x * MathF.Sin(rotation) + y * MathF.Cos(rotation));
        AssertSamePixel(ToWorld(Turned(-10f, 5f)), _probe[0].CornerAt(new Vector2(28f, 4f)), in frame, "part 0, top left");
        AssertSamePixel(ToWorld(Turned(10f, 5f)), _probe[0].CornerAt(new Vector2(8f, 4f)), in frame, "part 0, top right");
        AssertSamePixel(ToWorld(Turned(10f, -5f)), _probe[0].CornerAt(new Vector2(8f, 14f)), in frame, "part 0, bottom right");

        Vector2 texelOffset = SpriteOrientation.ComputeCornerTexelOffset(cornerTopLeft, cornerTopRight, cornerBottomLeft, cornerBottomRight);
        AssertSamePixel(ToWorld(position + cornerTopLeft), _probe[1].CornerAt(new Vector2(8f, 4f) + texelOffset), in frame, "corner top left");
        AssertSamePixel(ToWorld(position + cornerTopRight), _probe[1].CornerAt(new Vector2(28f, 4f) + texelOffset), in frame, "corner top right");
        AssertSamePixel(ToWorld(position + cornerBottomLeft), _probe[1].CornerAt(new Vector2(8f, 14f) + texelOffset), in frame, "corner bottom left");
        AssertSamePixel(ToWorld(position + cornerBottomRight), _probe[1].CornerAt(new Vector2(28f, 14f) + texelOffset), in frame, "corner bottom right");

        Assert.Equal(mode != SpriteOrientationMode.World, _probe[0].Get<bool>("NoCull"));
        for (int index = 0; index < 2; index++)
        {
            Assert.Equal(withSortKey, _probe[index].Get<bool>("HasSortKey"));
            if (withSortKey)
            {
                Assert.Equal(index + 1, _probe[index].Get<RenderSortKey2D>("SortKey").LocalSortOffset);
            }
            else
            {
                Assert.Equal(origin.Z, _probe[index].Get<float>("SortZ"));
                Assert.Equal(index + 1, _probe[index].Get<int>("DrawOrder"));
            }
        }
    }

    [Theory]
    [InlineData(1f, 0f, 1f, 0f, 0f, 0f)]
    [InlineData(3f, 0f, 2f, 0f, 0f, 0f)]
    [InlineData(-1f, 0f, 1f, 0f, 1f, 0f)]
    [InlineData(-3f, 0f, 1f, 0f, 1f, 0f)]
    [InlineData(1f, 0f, -1f, 0f, 0f, 1f)]
    [InlineData(-1f, 0f, -2f, 0f, 1f, 1f)]
    [InlineData(1f, MathHelper.PiOver2, 1f, 0f, 1f, 0f)]
    [InlineData(0f, 0f, 1f, 0f, 0f, 0f)]
    public void TheTexelOffset_IsOneOnAMirroredAxis_AndNothingOnAnother(float scaleX, float rotation, float scaleY, float shear, float expectedU, float expectedV)
    {
        Vector2 Corner(float x, float y)
        {
            var scaled = new Vector2(x * scaleX + y * shear, y * scaleY);
            return new Vector2(scaled.X * MathF.Cos(rotation) - scaled.Y * MathF.Sin(rotation), scaled.X * MathF.Sin(rotation) + scaled.Y * MathF.Cos(rotation));
        }

        Vector2 offset = SpriteOrientation.ComputeCornerTexelOffset(Corner(-10f, 5f), Corner(10f, 5f), Corner(-10f, -5f), Corner(10f, -5f));

        Assert.Equal(expectedU, offset.X, 1e-4f);
        Assert.Equal(expectedV, offset.Y, 1e-4f);
    }

    [Theory]
    [InlineData(SpriteOrientationMode.World)]
    [InlineData(SpriteOrientationMode.FaceCamera)]
    [InlineData(SpriteOrientationMode.FaceCameraUpright)]
    public void APartOfHigherDrawOrder_IsNearerToTheViewer_AndCoversTheSamePixels(SpriteOrientationMode mode)
    {
        var sprite = SpriteRendererQueueProbe.CreateSprite(Source, Origin);
        for (int index = 0; index < 5; index++)
        {
            _rig.AddPart(sprite, 5 - index);
        }

        _rig.Play();
        _rig.Sprite.OrientationMode = mode;

        foreach (bool orthographic in new[] { false, true })
        {
            RenderFrame frame = Frame(CameraPosition);
            if (orthographic)
            {
                frame = new RenderFrame(frame.View, Matrix.CreateOrthographic(640f, 360f, 1f, 5000f), CameraPosition, Viewport);
            }

            _probe.Clear();
            Submit(frame);

            for (int index = 1; index < 5; index++)
            {
                var previous = _probe[index - 1].Vertices();
                var current = _probe[index].Vertices();
                for (int corner = 0; corner < 4; corner++)
                {
                    float previousDepth = Vector3.Transform(previous[corner].Position, frame.View).Z;
                    float currentDepth = Vector3.Transform(current[corner].Position, frame.View).Z;
                    Assert.True(currentDepth > previousDepth, $"part {index}, corner {corner}: {currentDepth} after {previousDepth}");
                    AssertSamePixel(previous[corner].Position, current[corner].Position, in frame, $"part {index}, corner {corner}");
                }
            }
        }
    }

    [Fact]
    public void InTheWorldMode_AQuadSeenFromBehind_IsNotQueued()
    {
        var part = _rig.AddPart(SpriteRendererQueueProbe.CreateSprite(Source, Origin), 1);
        _rig.AddCorners(part, new Vector2(-5f, 5f), new Vector2(5f, 5f), new Vector2(-5f, -5f), new Vector2(5f, -5f));
        _rig.Play();
        _rig.Sprite.OrientationMode = SpriteOrientationMode.World;
        Vector3 front = Vector3.Transform(Vector3.Backward, _rig.Root.LocalOrientation) * 200f;

        Submit(Frame(RootPosition - front));
        Assert.Empty(_probe.Queue);

        Submit(Frame(RootPosition + front));
        Assert.Single(_probe.Queue);
    }

    [Fact]
    public void TwoViewsOfTheSameImage_EachSeeTheSpriteFromTheFront_AndTheEntityDoesNotMove()
    {
        _rig.AddPart(SpriteRendererQueueProbe.CreateSprite(Source, Origin), 1);
        _rig.Play();
        _rig.Sprite.OrientationMode = SpriteOrientationMode.FaceCamera;
        Matrix before = _rig.Sprite.WorldMatrixWithScale;
        BoundingBox bounds = _rig.Sprite.GetBoundingBox();
        RenderFrame first = Frame(CameraPosition);
        RenderFrame second = Frame(new Vector3(-200f, 30f, -100f), roll: 1f);

        Submit(first);
        Submit(second);

        int index = 0;
        foreach (RenderFrame frame in new[] { first, second })
        {
            Vector3 left = Vector3.Transform(_probe[index].CornerAt(new Vector2(8f, 4f)), frame.View);
            Vector3 right = Vector3.Transform(_probe[index].CornerAt(new Vector2(28f, 4f)), frame.View);
            Vector3 bottom = Vector3.Transform(_probe[index].CornerAt(new Vector2(8f, 14f)), frame.View);
            Assert.True((right - left - new Vector3(60f, 0f, 0f)).Length() < 1e-2f, $"view {index}: top edge {right - left}");
            Assert.True((bottom - left - new Vector3(0f, -10f, 0f)).Length() < 1e-2f, $"view {index}: left edge {bottom - left}");
            index++;
        }

        Assert.Equal(before, _rig.Sprite.WorldMatrixWithScale);
        Assert.Equal(bounds, _rig.Sprite.GetBoundingBox());
    }

    [Theory]
    [InlineData(SpriteOrientationMode.FaceCamera, false)]
    [InlineData(SpriteOrientationMode.FaceCamera, true)]
    [InlineData(SpriteOrientationMode.FaceCameraUpright, false)]
    [InlineData(SpriteOrientationMode.FaceCameraUpright, true)]
    public void TheBounds_HoldTheCornersDrawn_ForEveryCamera(SpriteOrientationMode mode, bool withCorners)
    {
        //  A turned part away from the origin, whose origin is not its centre.
        var part = _rig.AddPart(SpriteRendererQueueProbe.CreateSprite(Source, new Point(-9, 17)), 1, new Vector2(7f, -4f), rotation: 0.9f);
        if (withCorners)
        {
            _rig.AddCorners(part, new Vector2(-12f, 11f), new Vector2(30f, 9f), new Vector2(-10f, -8f), new Vector2(14f, -7f));
        }

        _rig.Play();
        _rig.Sprite.OrientationMode = mode;

        SpriteBoundsAssert.HoldTheCornersOfEveryView(_rig.Sprite, _harness.World, _probe, () => _rig.Sprite.SubmitOriented(Rectangle.Empty), tight: true);
    }

    [Fact]
    public void TheBoundsOfThePlanarAndWorldModes_AreTheSame_AndThoseOfTheTransform()
    {
        _rig.AddPart(SpriteRendererQueueProbe.CreateSprite(Source, Origin), 1, new Vector2(7f, -4f));
        _rig.Play();
        _rig.Sprite.OrientationMode = SpriteOrientationMode.Planar;
        BoundingBox planar = _rig.Sprite.GetBoundingBox();
        var local = new BoundingBox(new Vector3(2f, -11f, 0f), new Vector3(22f, -1f, 0.1f));

        _rig.Sprite.OrientationMode = SpriteOrientationMode.World;

        Assert.Equal(CasaEngine.Core.Math.Geometry.BoundingBoxHelper.Transform(local, _rig.Sprite.WorldMatrixWithScale), planar);
        Assert.Equal(planar, _rig.Sprite.GetBoundingBox());
    }

    [Fact]
    public void ChangingTheMode_KeepsTheTimeOfTheAnimation()
    {
        _rig.AddPart(SpriteRendererQueueProbe.CreateSprite(Source, Origin), 1);
        var track = new CasaEngine.Framework.Assets.Animations.Animation2dTrackData
        {
            TargetPartId = "part0",
            Property = CasaEngine.Framework.Assets.Animations.Animation2dTrackProperty.Position,
        };
        track.PositionKeyframes.Add(new(2f, Vector2.One));
        _rig.Data.Tracks.Add(track);
        _rig.Play();
        _rig.Sprite.SeekCurrentAnimation(1.25f);

        _rig.Sprite.OrientationMode = SpriteOrientationMode.FaceCameraUpright;

        Assert.Equal(1.25f, _rig.Sprite.CurrentAnimationTimeSeconds);
        Assert.True(_rig.Sprite.IsBoundingBoxDirty);
    }

    [Fact]
    public void Submitting_AllocatesNothing()
    {
        var sprite = SpriteRendererQueueProbe.CreateSprite(Source, Origin);
        _rig.AddPart(sprite, 1);
        _rig.AddCorners(_rig.AddPart(sprite, 2), new Vector2(-5f, 5f), new Vector2(5f, 5f), new Vector2(-5f, -5f), new Vector2(5f, -5f));
        _rig.Play();
        _harness.World.SetCurrentRenderFrame(Frame(CameraPosition));

        foreach (SpriteOrientationMode mode in new[] { SpriteOrientationMode.World, SpriteOrientationMode.FaceCamera, SpriteOrientationMode.FaceCameraUpright })
        {
            _rig.Sprite.OrientationMode = mode;
            for (int index = 0; index < 100; index++)
            {
                _rig.Sprite.SubmitOriented(Rectangle.Empty);
            }

            _probe.Clear();
            long before = AllocationWindow.Start();
            for (int index = 0; index < 100; index++)
            {
                _rig.Sprite.SubmitOriented(Rectangle.Empty);
            }

            Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        }
    }
}
