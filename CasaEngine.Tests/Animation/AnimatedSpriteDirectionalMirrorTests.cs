using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Rendering;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Animation;

/// <summary>
/// The mirror of a direction, and the bounds of a directional animation. What is mirrored is read back from the queue of the
/// renderer: each texel must be at the place of the same texel of the plain drawing, on the other side of the origin.
/// </summary>
public class AnimatedSpriteDirectionalMirrorTests
{
    private static readonly Rectangle Source = new(8, 4, 20, 10);
    private static readonly Vector2 SpritePosition = new(3f, -2f);
    private static readonly Vector2 SpriteScale = new(2f, 3f);

    private readonly WorldVideoHarness _harness = new(null);
    private readonly SpriteRendererQueueProbe _probe;
    private readonly AnimatedSpriteRig _rig;

    public AnimatedSpriteDirectionalMirrorTests()
    {
        //  A device that only answers its scissor rectangle.
        var device = (GraphicsDevice)RuntimeHelpers.GetUninitializedObject(typeof(GraphicsDevice));
        GC.SuppressFinalize(device);
        typeof(Game).GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
            .Single(field => field.FieldType == typeof(IGraphicsDeviceService)).SetValue(_harness.Game, new DeviceService(device));
        _probe = new SpriteRendererQueueProbe(_harness.Renderer);
        _rig = new AnimatedSpriteRig(_harness.World, _harness.Renderer);
        _rig.Sprite.LocalPosition = new Vector3(SpritePosition, 0f);
        _rig.Sprite.LocalScale = new Vector3(SpriteScale, 1f);
    }

    private sealed class DeviceService(GraphicsDevice device) : IGraphicsDeviceService
    {
        public GraphicsDevice GraphicsDevice => device;
        public event EventHandler<EventArgs> DeviceCreated { add { } remove { } }
        public event EventHandler<EventArgs> DeviceDisposing { add { } remove { } }
        public event EventHandler<EventArgs> DeviceReset { add { } remove { } }
        public event EventHandler<EventArgs> DeviceResetting { add { } remove { } }
    }

    private static DirectionalAnimation2d Set(params (Animation2dData Animation, bool FlipX)[] directions)
    {
        var data = new DirectionalAnimation2dData { Name = "set" + Guid.NewGuid() };
        for (var index = 0; index < directions.Length; index++)
        {
            data.Directions.Add(new DirectionalAnimation2dDirection { AngleDegrees = index * 360f / directions.Length, FlipX = directions[index].FlipX });
        }

        return new DirectionalAnimation2d(data, directions.Select(direction => direction.Animation).ToList());
    }

    private void Play(DirectionalAnimation2d set)
    {
        _rig.Sprite.AddDirectionalAnimation(set);
        _rig.Sprite.SetCurrentAnimation(set, true);
    }

    /// <summary>Draws the parts of the rig as the only direction of a set, mirrored or not.</summary>
    private List<(Vector3 Position, Vector2 Texel)[]> Draw(SpriteOrientationMode mode, bool mirrored)
    {
        Play(Set((_rig.Data, mirrored)));
        _rig.Sprite.OrientationMode = mode;
        _probe.Clear();
        if (mode == SpriteOrientationMode.Planar)
        {
            _rig.Sprite.Draw(0f);
        }
        else
        {
            _rig.Sprite.SubmitOriented(Rectangle.Empty);
        }

        return Enumerable.Range(0, _probe.Queue.Count).Select(index => _probe[index].Vertices()).ToList();
    }

    private static void AssertMirrored((Vector3 Position, Vector2 Texel)[] plain, (Vector3 Position, Vector2 Texel)[] mirrored, Vector2 texelOffset)
    {
        foreach (var (position, texel) in plain)
        {
            var expected = new Vector3(2f * SpritePosition.X - position.X, position.Y, position.Z);
            Assert.Contains(mirrored, vertex => (vertex.Position - expected).Length() < 1e-3f && (vertex.Texel - texel - texelOffset).Length() < 1e-3f);
        }
    }

    [Theory]
    [InlineData(SpriteOrientationMode.Planar)]
    [InlineData(SpriteOrientationMode.World)]
    [InlineData(SpriteOrientationMode.FaceCamera)]
    public void EveryTexelOfARectangle_ChangesSide_WhateverItsOriginItsRotationAndItsFlips(SpriteOrientationMode mode)
    {
        _rig.AddPart(SpriteRendererQueueProbe.CreateSprite(Source, new Point(10, 5)), 1, new Vector2(10f, 0f));
        _rig.AddPart(SpriteRendererQueueProbe.CreateSprite(Source, new Point(-4, 17)), 2, new Vector2(7f, -4f), rotation: 0.6f);
        _rig.AddPart(SpriteRendererQueueProbe.CreateSprite(Source, new Point(3, 3)), 3, new Vector2(-6f, 1f), rotation: -1.2f).DefaultFlipX = true;
        _rig.AddPart(SpriteRendererQueueProbe.CreateSprite(Source, new Point(3, 3)), 4, new Vector2(-6f, 1f), rotation: 0.3f).DefaultFlipY = true;

        var plain = Draw(mode, mirrored: false);
        var mirrored = Draw(mode, mirrored: true);

        Assert.Equal(4, plain.Count);
        Assert.Equal(4, mirrored.Count);
        //  The same place in the queue: the draw order is kept.
        for (var index = 0; index < plain.Count; index++)
        {
            AssertMirrored(plain[index], mirrored[index], Vector2.Zero);
        }

        //  A centred image 10 units on the right goes 10 units on the left.
        Assert.Equal(SpritePosition.X - 10f * SpriteScale.X, mirrored[0].Average(vertex => vertex.Position.X), 1e-3f);
    }

    [Theory]
    [InlineData(SpriteOrientationMode.Planar, 1f, -1f, 0f)]
    [InlineData(SpriteOrientationMode.Planar, -1f, 1f, 0f)]
    [InlineData(SpriteOrientationMode.World, 1f, 0f, 0f)]
    [InlineData(SpriteOrientationMode.World, -1f, 0f, 0f)]
    public void EveryTexelOfAQuad_ChangesSide(SpriteOrientationMode mode, float side, float texelU, float texelV)
    {
        //  In the planar mode, an axis that runs to the left names its window one texel back (ADR-0068).
        var part = _rig.AddPart(SpriteRendererQueueProbe.CreateSprite(Source, Point.Zero), 1, new Vector2(7f, -4f));
        _rig.AddCorners(part, new Vector2(-12f * side, 11f), new Vector2(13f * side, 11f), new Vector2(-10f * side, -8f), new Vector2(14f * side, -8f));

        var plain = Assert.Single(Draw(mode, mirrored: false));
        var mirrored = Assert.Single(Draw(mode, mirrored: true));

        AssertMirrored(plain, mirrored, new Vector2(texelU, texelV));
    }

    [Fact]
    public void AQuadTurnedAQuarter_MovesTheOtherAxisOfItsWindow()
    {
        //  The u axis runs to the bottom, the v axis to the left: the mirror sends v to the right.
        var part = _rig.AddPart(SpriteRendererQueueProbe.CreateSprite(Source, Point.Zero), 1);
        _rig.AddCorners(part, new Vector2(5f, 10f), new Vector2(5f, -10f), new Vector2(-5f, 10f), new Vector2(-5f, -10f));

        var plain = Assert.Single(Draw(SpriteOrientationMode.Planar, mirrored: false));
        var mirrored = Assert.Single(Draw(SpriteOrientationMode.Planar, mirrored: true));

        AssertMirrored(plain, mirrored, new Vector2(0f, 1f));
    }

    [Fact]
    public void AMirroredSide_IsShownOnItsSideOnly()
    {
        _rig.AddPart(SpriteRendererQueueProbe.CreateSprite(Source, new Point(10, 5)), 1, new Vector2(10f, 0f));
        Play(Set((_rig.Data, false), (_rig.Data, true)));

        foreach (var (z, expected) in new[] { (-50f, false), (50f, true) })
        {
            _harness.World.SetCurrentRenderFrame(new RenderFrame(Matrix.CreateLookAt(new Vector3(0f, 0f, z), Vector3.Zero, Vector3.Up),
                Matrix.CreatePerspectiveFieldOfView(1f, 1f, 1f, 100f), new Vector3(0f, 0f, z), new Rectangle(0, 0, 8, 8)));
            _rig.Sprite.SampleDisplayedState(out var mirrored);
            _harness.World.SetCurrentRenderFrame(null);

            Assert.Equal(expected, mirrored);
        }
    }

    [Theory]
    [InlineData(SpriteOrientationMode.Planar)]
    [InlineData(SpriteOrientationMode.World)]
    [InlineData(SpriteOrientationMode.FaceCamera)]
    [InlineData(SpriteOrientationMode.FaceCameraUpright)]
    public void TheBounds_HoldEveryImageOfEveryDirection_AndNeverChange(SpriteOrientationMode mode)
    {
        const int keyCount = 36;
        const float keyTime = 0.02f;
        var small = AddSprite(new Rectangle(0, 0, 2, 2), new Point(1, 1));
        var animations = new (Animation2dData, bool)[4];
        for (var index = 0; index < animations.Length; index++)
        {
            //  Only the third direction goes far: its image turns around the origin, a key at a time.
            var data = new Animation2dData { Name = "way" + index, AnimationType = AnimationType.Loop };
            data.Parts.Add(new Animation2dPartData { Id = "a", DefaultSpriteId = small });
            var positions = new Animation2dTrackData { TargetPartId = "a", Property = Animation2dTrackProperty.Position };
            for (var key = 0; key <= keyCount; key++)
            {
                var angle = key * MathHelper.TwoPi / keyCount;
                var distance = index == 2 && key > 0 && key < keyCount ? 60f : 1f;
                positions.PositionKeyframes.Add(new(key * keyTime, new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * distance));
            }

            data.Tracks.Add(positions);
            animations[index] = (data, index == 2);
        }

        //  Uneven scales under a turned parent: the axes of the sprite are sheared in the world mode.
        _rig.Root.LocalPosition = new Vector3(40f, 10f, -25f);
        if (mode != SpriteOrientationMode.Planar)
        {
            _rig.Root.LocalOrientation = Quaternion.CreateFromYawPitchRoll(0.5f, 0.2f, 0.9f);
            _rig.Sprite.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.Backward, 0.6f);
        }

        _rig.Root.LocalScale = new Vector3(1f, 3f, 1f);
        Play(Set(animations));
        _rig.Sprite.OrientationMode = mode;
        var bounds = _rig.Sprite.GetBoundingBox();
        var corners = 0;
        var farthest = 0f;

        for (var step = 0; step < keyCount; step++)
        {
            _rig.Sprite.SeekCurrentAnimation((step + 0.5f) * keyTime);
            for (var yaw = 0; yaw < 12; yaw++)
            {
                var angle = yaw * MathHelper.TwoPi / 12f;
                var target = _rig.Sprite.WorldMatrixWithScale.Translation;
                var camera = target + new Vector3(MathF.Sin(angle), 0.5f, MathF.Cos(angle)) * 300f;
                _probe.Clear();
                _harness.World.SetCurrentRenderFrame(new RenderFrame(Matrix.CreateLookAt(camera, target, Vector3.Up),
                    Matrix.CreatePerspectiveFieldOfView(0.8f, 1f, 1f, 5000f), camera, new Rectangle(0, 0, 64, 64)));
                if (mode == SpriteOrientationMode.Planar)
                {
                    _rig.Sprite.Draw(0f);
                }
                else
                {
                    _rig.Sprite.SubmitOriented(Rectangle.Empty);
                }

                _harness.World.SetCurrentRenderFrame(null);
                Assert.Equal(bounds, _rig.Sprite.GetBoundingBox());
                foreach (var (position, _) in _probe[0].Vertices())
                {
                    var outside = Vector3.Max(position - bounds.Max, bounds.Min - position);
                    Assert.True(MathF.Max(outside.X, MathF.Max(outside.Y, outside.Z)) < 0.01f, $"time {step}, yaw {yaw}: {position} outside {bounds}");
                    farthest = MathF.Max(farthest, (position - (bounds.Min + bounds.Max) * 0.5f).Length());
                    corners++;
                }
            }
        }

        Assert.Equal(keyCount * 12 * 4, corners);
        //  The farthest image reaches the sphere in the box, and does not leave it.
        var radius = (bounds.Max.X - bounds.Min.X) * 0.5f;
        Assert.InRange(farthest, radius * 0.95f, radius + 0.01f);
    }

    [Fact]
    public void ASpriteReloadedLarger_GrowsTheBounds()
    {
        var id = AddSprite(new Rectangle(0, 0, 4, 4), new Point(2, 2));
        var data = new Animation2dData { Name = "way" };
        data.Parts.Add(new Animation2dPartData { Id = "a", DefaultSpriteId = id });
        Play(Set((data, false)));
        var before = _rig.Sprite.GetBoundingBox();

        var larger = new SpriteData { PositionInTexture = new Rectangle(0, 0, 40, 40), Origin = new Point(20, 20) };
        ((Dictionary<Guid, SpriteData>)SpriteRendererQueueProbe.Field(_rig.Sprite, "_spriteDataById"))[id] = larger;
        Assert.Equal(before, _rig.Sprite.GetBoundingBox());
        _rig.Sprite.ResetDirectionalBounds();

        Assert.Equal((before.Max.X - before.Min.X) * 10f, _rig.Sprite.GetBoundingBox().Max.X - _rig.Sprite.GetBoundingBox().Min.X, 1e-2f);
    }

    [Fact]
    public void DrawingAMirroredDirection_AllocatesNothing()
    {
        _rig.AddPart(SpriteRendererQueueProbe.CreateSprite(Source, new Point(10, 5)), 1, new Vector2(10f, 0f), rotation: 0.2f);
        _rig.AddCorners(_rig.AddPart(SpriteRendererQueueProbe.CreateSprite(Source, Point.Zero), 2), new Vector2(-5f, 5f), new Vector2(5f, 5f), new Vector2(-5f, -5f), new Vector2(5f, -5f));
        Play(Set((_rig.Data, true)));

        foreach (var mode in new[] { SpriteOrientationMode.Planar, SpriteOrientationMode.FaceCamera })
        {
            _rig.Sprite.OrientationMode = mode;
            void Submit(int count)
            {
                for (var index = 0; index < count; index++)
                {
                    if (mode == SpriteOrientationMode.Planar)
                    {
                        _rig.Sprite.Draw(0f);
                    }
                    else
                    {
                        _rig.Sprite.SubmitOriented(Rectangle.Empty);
                    }

                    _rig.Sprite.GetBoundingBox();
                }
            }

            Submit(100);
            _probe.Clear();
            long before = AllocationWindow.Start();
            Submit(100);

            Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
            _probe.Clear();
        }
    }

    private Guid AddSprite(Rectangle source, Point origin)
    {
        var id = Guid.NewGuid();
        var sprite = SpriteRendererQueueProbe.CreateSprite(source, origin);
        ((Dictionary<Guid, Sprite>)SpriteRendererQueueProbe.Field(_rig.Sprite, "_spriteById")).Add(id, sprite);
        ((Dictionary<Guid, SpriteData>)SpriteRendererQueueProbe.Field(_rig.Sprite, "_spriteDataById")).Add(id, sprite.SpriteData);
        return id;
    }
}
