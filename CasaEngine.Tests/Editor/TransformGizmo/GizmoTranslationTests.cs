#nullable enable
using CasaEngine.Core.Math.Geometry;
using CasaEngine.Editor.Runtime.TransformGizmos;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Transform;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;
using Xunit.Abstractions;

namespace CasaEngine.Tests.Editor.TransformGizmo;

/// <summary>
/// The move of the new gizmo, computed from the press (ADR-0596). The grazing angle cases are those of
/// <c>GizmoGrazingAngleTests</c> (ADR-0433) played on the new calculation. No graphics device.
/// </summary>
public sealed class GizmoTranslationTests
{
    private const float EyeDistance = 10f;
    private const float FieldOfView = MathHelper.PiOver4;

    /// <summary>1 / sin(10 degrees) is 5.76; the rest is the perspective over the pixels of the move.</summary>
    private const float MaxGain = 6.5f;

    private static readonly Viewport View = new(0, 0, 1920, 1080);
    private static readonly Vector2 Centre = new(960f, 540f);
    private static readonly float PixelSize = 2f * EyeDistance * MathF.Tan(FieldOfView / 2f) / View.Height;
    private static readonly float[] Angles = [90f, 60f, 45f, 30f, 20f, 12f, 9f, 5f, 2f, 1f, 0.5f, 0.1f, 0.01f, 0f];
    private static readonly float[] Turns = [0f, 37f, 90f, 200f];

    private readonly ITestOutputHelper _output;

    public GizmoTranslationTests(ITestOutputHelper output)
    {
        _output = output;
    }

    private sealed class Item : ITransformableObject
    {
        public Vector3 Position { get; set; }

        public Vector3 Scale { get; set; } = Vector3.One;

        public Quaternion Orientation { get; set; } = Quaternion.Identity;

        public Vector3 Forward => Vector3.Transform(Vector3.Forward, Orientation);

        public Vector3 Up => Vector3.Transform(Vector3.Up, Orientation);

        public BoundingBox BoundingBox => new(Position - Vector3.One, Position + Vector3.One);
    }

    /// <summary>A camera that looks at one object, and a simulated mouse.</summary>
    private sealed class Scene
    {
        private readonly ITransformableObject _item;
        private readonly bool _local;
        private GizmoTranslation? _gesture;

        public Scene(ITransformableObject item, bool local = false)
        {
            _item = item;
            _local = local;
        }

        public GizmoCamera Camera { get; private set; }

        public GizmoTranslation Gesture => _gesture!;

        /// <summary>The camera is at <paramref name="toEye"/> (a direction) from the object, which is at the centre of the view.</summary>
        public void LookFrom(Vector3 toEye, bool isOrthographic = false)
        {
            Vector3 eye = _item.Position + Vector3.Normalize(toEye) * EyeDistance;
            Vector3 up = MathF.Abs(Vector3.Normalize(toEye).Y) > 0.9f ? Vector3.UnitZ : Vector3.UnitY;
            float height = PixelSize * View.Height;
            SetCamera(
                Matrix.CreateLookAt(eye, _item.Position, up),
                isOrthographic
                    ? Matrix.CreateOrthographic(height * View.AspectRatio, height, 0.1f, 1000f)
                    : Matrix.CreatePerspectiveFieldOfView(FieldOfView, View.AspectRatio, 0.1f, float.PositiveInfinity));
        }

        public void SetCamera(Matrix view, Matrix projection) => Camera = new GizmoCamera(view, projection, View);

        public void Press(GizmoHandle handle, Vector2 pointer)
        {
            GizmoPose[] start = [GizmoPose.From(_item)];
            _gesture = new GizmoTranslation(handle, Camera, pointer, _item.Position, _local ? _item.Orientation : Quaternion.Identity, _local ? TransformSpace.Local : TransformSpace.World, start);
        }

        public void MoveTo(Vector2 pointer, bool precise = false)
        {
            _gesture!.Update(Camera, pointer, precise);
            _item.Position = _gesture.Poses[0].Position;
        }
    }

    private static bool IsPlane(GizmoHandle axis) => axis is GizmoHandle.XY or GizmoHandle.YZ or GizmoHandle.ZX;

    /// <summary>The axis itself, or the normal of the plane.</summary>
    private static Vector3 DirectionOf(GizmoHandle axis) => axis switch
    {
        GizmoHandle.X or GizmoHandle.YZ => Vector3.UnitX,
        GizmoHandle.Y or GizmoHandle.ZX => Vector3.UnitY,
        _ => Vector3.UnitZ,
    };

    /// <summary>The direction to the eye at <paramref name="degrees"/> from the axis, or above the plane.</summary>
    private static Vector3 ToEye(GizmoHandle axis, float degrees, float turnDegrees)
    {
        Vector3 direction = DirectionOf(axis);
        var side = new Vector3(direction.Z, direction.X, direction.Y);
        side = Vector3.Transform(side, Quaternion.CreateFromAxisAngle(direction, MathHelper.ToRadians(turnDegrees)));
        (float sin, float cos) = MathF.SinCos(MathHelper.ToRadians(degrees));
        return IsPlane(axis) ? direction * sin + side * cos : direction * cos + side * sin;
    }

    private static bool IsFinite(Vector3 value) => float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z);

    [Theory]
    [InlineData(GizmoHandle.X, 0f, 1f, 0f)]
    [InlineData(GizmoHandle.Y, 0f, 0f, 1f)]
    [InlineData(GizmoHandle.Z, 0f, 1f, 0f)]
    public void AnAxisAcrossTheView_FollowsThePointerWhenItsUsualPlaneIsSeenFromTheEdge(GizmoHandle axis, float x, float y, float z)
    {
        var item = new Item();
        var scene = new Scene(item);
        scene.LookFrom(new Vector3(x, y, z));
        Vector3 along = View.Project(DirectionOf(axis), ProjectionOf(scene), ViewOf(scene), Matrix.Identity);
        Vector2 step = Vector2.Normalize(new Vector2(along.X, along.Y) - Centre) * 50f;
        scene.Press(axis, Centre);

        scene.MoveTo(Centre + step);

        Assert.True(Vector3.Distance(DirectionOf(axis) * 50f * PixelSize, item.Position) < 1e-3f, $"Moved {item.Position}.");
    }

    [Theory]
    [InlineData(GizmoHandle.X, 45f)]
    [InlineData(GizmoHandle.Y, 45f)]
    [InlineData(GizmoHandle.Z, 45f)]
    [InlineData(GizmoHandle.XY, 30f)]
    [InlineData(GizmoHandle.YZ, 30f)]
    [InlineData(GizmoHandle.ZX, 30f)]
    [InlineData(GizmoHandle.ZX, 11f)]
    [InlineData(GizmoHandle.ZX, 5f)]
    [InlineData(GizmoHandle.X, 5f)]
    [InlineData(GizmoHandle.X, 0f)]
    public void ADragAcrossTheWholeView_IsContinuousBoundedAndReversible(GizmoHandle axis, float degrees)
    {
        var item = new Item();
        var scene = new Scene(item);
        scene.LookFrom(ToEye(axis, degrees, 37f));
        scene.Press(axis, Centre);

        Vector3 eye = Matrix.Invert(ViewOf(scene)).Translation;
        float widestStep = 0f;
        float farthest = 0f;
        Vector3 previous = item.Position;
        foreach (Vector2 corner in new[] { new Vector2(960f, 0f), new Vector2(0f, 0f), new Vector2(0f, 1079f), new Vector2(1919f, 1079f), new Vector2(1919f, 0f), Centre })
        {
            foreach (Vector2 pointer in PixelsTo(corner))
            {
                scene.MoveTo(pointer);
                Assert.True(IsFinite(item.Position));
                // A step in pixels of the place the object has reached.
                float reached = MathF.Max(EyeDistance, Vector3.Distance(eye, previous));
                widestStep = MathF.Max(widestStep, Vector3.Distance(previous, item.Position) / (PixelSize * reached / EyeDistance));
                farthest = MathF.Max(farthest, item.Position.Length());
                previous = item.Position;
            }
        }

        _output.WriteLine($"{axis} {degrees} deg: widest step x{widestStep:0.##}, farthest {farthest:0.##}");
        // 1 / sin(5 degrees) is 11.5, at the distance of the object and across a diagonal step.
        Assert.True(widestStep < 13f, $"A step of one pixel moved the object {widestStep} pixels.");
        Assert.True(farthest < 12.5f * EyeDistance, $"The object went {farthest} away.");
        Assert.True(item.Position.Length() < 0.01f, $"Back at the start, the object is at {item.Position}.");
    }

    private Vector2 _pointer = Centre;

    private IEnumerable<Vector2> PixelsTo(Vector2 end)
    {
        Vector2 start = _pointer;
        int steps = (int)MathF.Max(MathF.Abs(end.X - start.X), MathF.Abs(end.Y - start.Y));
        for (int step = 1; step <= steps; step++)
        {
            _pointer = Vector2.Lerp(start, end, step / (float)steps);
            _pointer = new Vector2(MathF.Round(_pointer.X), MathF.Round(_pointer.Y));
            yield return _pointer;
        }
    }

    [Theory]
    [InlineData(GizmoHandle.X, 2)]
    [InlineData(GizmoHandle.Y, 0)]
    [InlineData(GizmoHandle.Z, 0)]
    [InlineData(GizmoHandle.XY, 2)]
    [InlineData(GizmoHandle.YZ, 0)]
    [InlineData(GizmoHandle.ZX, 1)]
    public void AtOrdinaryAngles_TheDragStaysOnTheUsualPlane(GizmoHandle axis, int normal)
    {
        foreach (Vector3 toEye in new[] { new Vector3(5f, 6f, 7f), new Vector3(-4f, 3f, 6f), new Vector3(4f, 2f, -8f) })
        {
            var start = new Vector3(3f, 2f, -4f);
            var item = new Item { Position = start };
            var scene = new Scene(item);
            scene.LookFrom(toEye);
            scene.Press(axis, Centre);
            Vector2 pointer = Centre + new Vector2(70f, -45f);
            scene.MoveTo(pointer);

            Ray ray = RayHelper.CalculateRayFromScreenCoordinate(pointer, ProjectionOf(scene), ViewOf(scene), View);
            float distance = normal switch
            {
                0 => (start.X - ray.Position.X) / ray.Direction.X,
                1 => (start.Y - ray.Position.Y) / ray.Direction.Y,
                _ => (start.Z - ray.Position.Z) / ray.Direction.Z,
            };
            Vector3 hit = ray.Position + ray.Direction * distance - start;
            Vector3 expected = axis switch
            {
                GizmoHandle.X => new Vector3(hit.X, 0f, 0f),
                GizmoHandle.Y => new Vector3(0f, hit.Y, 0f),
                GizmoHandle.Z => new Vector3(0f, 0f, hit.Z),
                GizmoHandle.XY => new Vector3(hit.X, hit.Y, 0f),
                GizmoHandle.YZ => new Vector3(0f, hit.Y, hit.Z),
                _ => new Vector3(hit.X, 0f, hit.Z),
            };
            Assert.True(Vector3.Distance(expected, item.Position - start) < 1e-4f, $"Expected {expected}, got {item.Position - start}.");
        }
    }

    /// <summary>The scenario of the review: the camera looks down by 30 degrees, almost along X, and the hand is 30 degrees off the axis.</summary>
    [Theory]
    [InlineData(11f, -30f)]
    [InlineData(11f, 30f)]
    [InlineData(13f, -30f)]
    [InlineData(13f, 0f)]
    [InlineData(13f, 30f)]
    [InlineData(19f, -30f)]
    [InlineData(25f, -30f)]
    public void PullingAnAxisNearItsDirectionOnTheScreen_MovesTheObjectThatWay(float yaw, float handDegrees)
    {
        (float sinYaw, float cosYaw) = MathF.SinCos(MathHelper.ToRadians(yaw));
        (float sinPitch, float cosPitch) = MathF.SinCos(MathHelper.ToRadians(30f));
        var item = new Item();
        var scene = new Scene(item);
        scene.LookFrom(new Vector3(-cosPitch * cosYaw, sinPitch, cosPitch * sinYaw));

        float along = PullAlong(scene, item, GizmoHandle.X, handDegrees, 50f);

        _output.WriteLine($"camera {yaw} deg off X, hand {handDegrees} deg off the axis: x{along:0.##}");
        Assert.True(along > 0.5f, $"The object moved {along} times the pointer.");
    }

    /// <summary>
    /// Below 20 degrees between the view and the usual plane, no direction of the hand reverses an axis. Above, the usual plane is
    /// kept: the hand can only reverse the axis when it goes more than 35 degrees away from it.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnAxis_GoesTheWayOfTheHand(bool isOrthographic)
    {
        // The lower edges of the bands, in degrees between the view and the usual plane.
        float[] bands = [0f, 2f, 10f, 20f, 30f, 45f];
        var pulls = new int[bands.Length];
        var reversed = new int[bands.Length];
        var worst = new float[bands.Length];
        int reversedNearTheAxis = 0;
        foreach (GizmoHandle axis in new[] { GizmoHandle.X, GizmoHandle.Y, GizmoHandle.Z })
        {
            Vector3 usualNormal = axis == GizmoHandle.X ? Vector3.UnitZ : Vector3.UnitX;
            for (float degrees = 1f; degrees <= 90f; degrees += 4f)
            {
                for (float turn = 3f; turn < 360f; turn += 15f)
                {
                    Vector3 toEye = Vector3.Normalize(ToEye(axis, degrees, turn));
                    float facing = MathHelper.ToDegrees(MathF.Asin(MathF.Min(1f, MathF.Abs(Vector3.Dot(toEye, usualNormal)))));
                    int band = Array.FindLastIndex(bands, edge => facing >= edge);
                    for (float hand = -80f; hand <= 80f; hand += 10f)
                    {
                        var item = new Item();
                        var scene = new Scene(item);
                        scene.LookFrom(toEye, isOrthographic);
                        float along = PullAlong(scene, item, axis, hand, 40f);
                        pulls[band]++;
                        if (along < 0f)
                        {
                            reversed[band]++;
                            worst[band] = MathF.Max(worst[band], -along);
                            reversedNearTheAxis += MathF.Abs(hand) < 35f ? 1 : 0;
                        }
                    }
                }
            }
        }

        for (int band = 0; band < bands.Length; band++)
        {
            _output.WriteLine($"{(isOrthographic ? "ortho" : "persp")} from {bands[band]} deg: {reversed[band]} of {pulls[band]} reversed ({100f * reversed[band] / pulls[band]:0.#} %), up to x{worst[band]:0.##}");
        }

        Assert.Equal(0, reversed[0] + reversed[1] + reversed[2]);
        Assert.Equal(0, reversedNearTheAxis);
    }

    /// <summary>Presses the centre of the gizmo and pulls at an angle from the axis on the screen. The move along the axis, in moves of the pointer.</summary>
    private static float PullAlong(Scene scene, Item item, GizmoHandle axis, float handDegrees, float pixels)
    {
        Vector3 start = item.Position;
        Vector3 ahead = View.Project(start + DirectionOf(axis) * 0.01f, ProjectionOf(scene), ViewOf(scene), Matrix.Identity);
        Vector3 behind = View.Project(start - DirectionOf(axis) * 0.01f, ProjectionOf(scene), ViewOf(scene), Matrix.Identity);
        var direction = Vector2.Normalize(new Vector2(ahead.X - behind.X, ahead.Y - behind.Y));
        (float sin, float cos) = MathF.SinCos(MathHelper.ToRadians(handDegrees));
        var move = new Vector2(direction.X * cos - direction.Y * sin, direction.X * sin + direction.Y * cos) * pixels;
        move = new Vector2(MathF.Round(move.X), MathF.Round(move.Y));
        scene.Press(axis, Centre);
        scene.MoveTo(Centre + move);
        return Vector3.Dot(item.Position - start, DirectionOf(axis)) / (move.Length() * PixelSize);
    }

    [Theory]
    [InlineData(GizmoHandle.X, 30f)]
    [InlineData(GizmoHandle.X, 3f)]
    [InlineData(GizmoHandle.ZX, 30f)]
    [InlineData(GizmoHandle.ZX, 3f)]
    public void TheCameraMovingDuringADrag_MovesTheObjectBySmallSteps(GizmoHandle axis, float degrees)
    {
        var item = new Item();
        var scene = new Scene(item);
        Vector3 eye = ToEye(axis, degrees, 37f) * EyeDistance;
        scene.LookFrom(eye);
        scene.Press(axis, Centre);
        Matrix projection = ProjectionOf(scene);
        Vector3 look = -Vector3.Normalize(eye);
        const float CameraStep = 0.02f;
        float widestStep = 0f;
        for (int frame = 1; frame <= 100; frame++)
        {
            // Up, then forward, by steps of the camera, the pointer at rest.
            eye += frame <= 50 ? Vector3.UnitY * CameraStep : look * CameraStep;
            scene.SetCamera(Matrix.CreateLookAt(eye, eye + look, Vector3.UnitY), projection);
            Vector3 previous = item.Position;
            scene.MoveTo(Centre);
            Assert.True(IsFinite(item.Position));
            widestStep = MathF.Max(widestStep, Vector3.Distance(previous, item.Position) / CameraStep);
        }

        _output.WriteLine($"{axis} {degrees} deg: widest step x{widestStep:0.##} of the camera");
        Assert.True(widestStep < 11.5f, $"A step of the camera moved the object {widestStep} times as far.");
    }

    /// <summary>The far end of an axis is seen at a smaller angle than its middle: the worst place to hold it.</summary>
    [Fact]
    public void HoldingTheFarEndOfAnAxis_StaysInProportion()
    {
        float worst = 0f;
        for (float degrees = 1f; degrees <= 40f; degrees += 0.5f)
        {
            foreach (float turn in Turns)
            {
                foreach (int pixels in new[] { 3, 10 })
                {
                    for (int direction = 0; direction < 8; direction++)
                    {
                        var item = new Item();
                        var scene = new Scene(item);
                        scene.LookFrom(-ToEye(GizmoHandle.X, degrees, turn));
                        Vector3 tip = View.Project(Vector3.UnitX * 4f * EyeDistance / 25f, ProjectionOf(scene), ViewOf(scene), Matrix.Identity);
                        var press = new Vector2(MathF.Round(tip.X), MathF.Round(tip.Y));
                        (float sin, float cos) = MathF.SinCos(direction * MathHelper.PiOver4);
                        var move = new Vector2(MathF.Round(cos * pixels), MathF.Round(sin * pixels));
                        scene.Press(GizmoHandle.X, press);
                        scene.MoveTo(press + move);
                        worst = MathF.Max(worst, item.Position.Length() / (move.Length() * PixelSize));
                    }
                }
            }
        }

        _output.WriteLine($"far end: x{worst:0.##}");
        Assert.True(worst < 9f, $"The object moved {worst} times the pointer.");
    }

    public static IEnumerable<object[]> Handles()
    {
        foreach (GizmoHandle axis in new[] { GizmoHandle.X, GizmoHandle.Y, GizmoHandle.Z, GizmoHandle.XY, GizmoHandle.YZ, GizmoHandle.ZX })
        {
            foreach (bool isOrthographic in new[] { false, true })
            {
                yield return [axis, false, isOrthographic];
                yield return [axis, true, isOrthographic];
            }
        }
    }

    [Theory]
    [MemberData(nameof(Handles))]
    public void AMoveOfAFewPixels_StaysInProportionAtEveryAngle(GizmoHandle axis, bool local, bool isOrthographic)
    {
        float worst = 0f;
        foreach (float degrees in Angles)
        {
            foreach (float turn in Turns)
            {
                foreach (int pixels in new[] { 3, 10 })
                {
                    for (int direction = 0; direction < 8; direction++)
                    {
                        Quaternion orientation = local ? Quaternion.CreateFromYawPitchRoll(0.7f, 0.2f, -0.4f) : Quaternion.Identity;
                        var item = new Item { Position = new Vector3(3f, 2f, -4f), Orientation = orientation };
                        Vector3 start = item.Position;
                        var scene = new Scene(item, local);
                        scene.LookFrom(Vector3.Transform(ToEye(axis, degrees, turn), orientation), isOrthographic);
                        scene.Press(axis, Centre);

                        (float sin, float cos) = MathF.SinCos(direction * MathHelper.PiOver4);
                        var move = new Vector2(MathF.Round(cos * pixels), MathF.Round(sin * pixels));
                        scene.MoveTo(Centre + move);

                        Vector3 change = item.Position - start;
                        worst = IsFinite(change) ? MathF.Max(worst, change.Length() / (move.Length() * PixelSize)) : float.PositiveInfinity;
                    }
                }
            }
        }

        _output.WriteLine($"{axis} local={local} ortho={isOrthographic}: x{worst:0.##}");
        Assert.True(worst < MaxGain, $"The object moved {worst} times the pointer.");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheCentreHandle_KeepsTheObjectUnderThePointerAtTheSameDepth(bool isOrthographic)
    {
        var start = new Vector3(3f, 2f, -4f);
        var item = new Item { Position = start };
        var scene = new Scene(item);
        scene.LookFrom(new Vector3(5f, 6f, 7f), isOrthographic);
        scene.Press(GizmoHandle.Center, Centre);
        Vector2 pointer = Centre + new Vector2(170f, -90f);

        scene.MoveTo(pointer);

        Vector3 seen = View.Project(item.Position, scene.Camera.Projection, scene.Camera.View, Matrix.Identity);
        Assert.True(Vector2.Distance(new Vector2(seen.X, seen.Y), pointer) < 0.05f, $"Seen at {seen}.");
        Assert.Equal(0f, Vector3.Dot(item.Position - start, scene.Camera.Forward), 3);
    }

    [Theory]
    [InlineData(GizmoHandle.X)]
    [InlineData(GizmoHandle.XY)]
    [InlineData(GizmoHandle.Center)]
    public void ThePointerBackAtThePress_PutsTheObjectBackExactly(GizmoHandle handle)
    {
        var start = new Vector3(3f, 2f, -4f);
        var item = new Item { Position = start };
        var scene = new Scene(item);
        scene.LookFrom(new Vector3(5f, 6f, 7f));
        scene.Press(handle, Centre);
        scene.MoveTo(Centre + new Vector2(211f, 87f));
        scene.MoveTo(Centre + new Vector2(-40f, -300f));

        scene.MoveTo(Centre);

        Assert.Equal(start, item.Position);
        Assert.Equal(Vector3.Zero, scene.Gesture.Delta);
    }

    [Fact]
    public void ShiftDuringAGesture_DoesNotJumpAndMovesTenTimesSlower()
    {
        var item = new Item();
        var scene = new Scene(item);
        scene.LookFrom(Vector3.UnitZ);
        scene.Press(GizmoHandle.X, Centre);
        scene.MoveTo(Centre + new Vector2(100f, 0f));
        float reached = item.Position.X;

        scene.MoveTo(Centre + new Vector2(100f, 0f), precise: true);
        Assert.Equal(reached, item.Position.X, 4);

        scene.MoveTo(Centre + new Vector2(200f, 0f), precise: true);
        Assert.Equal(reached + 10f * PixelSize, item.Position.X, 4);

        scene.MoveTo(Centre + new Vector2(200f, 0f));
        Assert.Equal(reached + 10f * PixelSize, item.Position.X, 4);

        scene.MoveTo(Centre + new Vector2(300f, 0f));
        Assert.Equal(reached + 110f * PixelSize, item.Position.X, 4);
    }

    [Fact]
    public void SeveralObjects_MoveByTheSameDistance()
    {
        GizmoPose[] start =
        [
            new(new Vector3(-2f, 0f, 0f), Quaternion.Identity, Vector3.One),
            new(new Vector3(2f, 1f, 0f), Quaternion.Identity, new Vector3(2f)),
        ];
        var camera = new GizmoCamera(
            Matrix.CreateLookAt(new Vector3(0f, 0f, EyeDistance), Vector3.Zero, Vector3.Up),
            Matrix.CreatePerspectiveFieldOfView(FieldOfView, View.AspectRatio, 0.1f, float.PositiveInfinity),
            View);
        var gesture = new GizmoTranslation(GizmoHandle.X, camera, Centre, Vector3.Zero, Quaternion.Identity, TransformSpace.World, start);

        gesture.Update(camera, Centre + new Vector2(50f, 0f), false);

        Assert.Equal(start[0].Position + gesture.Delta, gesture.Poses[0].Position);
        Assert.Equal(start[1].Position + gesture.Delta, gesture.Poses[1].Position);
        Assert.Equal(start[1].Scale, gesture.Poses[1].Scale);
        Assert.True(gesture.Delta.X > 0f);
    }

    [Fact]
    public void TwoHundredStepsOfOnePixel_FarFromTheOrigin_ReachTheSameAsOneStep()
    {
        var start = new Vector3(10_000f, 0f, 0f);
        var slow = new Item { Position = start };
        var direct = new Item { Position = start };
        var slowScene = new Scene(slow);
        var directScene = new Scene(direct);
        slowScene.LookFrom(Vector3.UnitZ);
        directScene.LookFrom(Vector3.UnitZ);
        slowScene.Press(GizmoHandle.X, Centre);
        directScene.Press(GizmoHandle.X, Centre);

        for (int pixel = 1; pixel <= 200; pixel++)
        {
            slowScene.MoveTo(Centre + new Vector2(pixel, 0f));
        }

        directScene.MoveTo(Centre + new Vector2(200f, 0f));
        Assert.Equal(direct.Position, slow.Position);
        Assert.InRange(slow.Position.X - start.X, 200f * PixelSize - 0.01f, 200f * PixelSize + 0.01f);
    }

    [Theory]
    [InlineData(GizmoHandle.ZX, 45f)]
    [InlineData(GizmoHandle.ZX, 1f)]
    [InlineData(GizmoHandle.Center, 45f)]
    public void AFrameOfAMove_AllocatesNothing(GizmoHandle handle, float degrees)
    {
        var scene = new Scene(new Item());
        scene.LookFrom(ToEye(GizmoHandle.ZX, degrees, 37f));
        scene.Press(handle, Centre);
        for (int frame = 0; frame < 50; frame++)
        {
            scene.MoveTo(Centre + new Vector2(frame, -frame * 5f), frame % 7 == 0);
        }

        long before = AllocationWindow.Start();
        for (int frame = 0; frame < 50; frame++)
        {
            scene.MoveTo(Centre + new Vector2(frame, -frame * 5f), frame % 7 == 0);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(0f)]
    public void AChildEntityOnAnAxisSeenFromItsEnd_StaysInProportion(float degrees)
    {
        var parent = new Entity { RootComponent = new TransformComponent { LocalPosition = new Vector3(20f, 0f, 5f) } };
        var child = new Entity { RootComponent = new TransformComponent { LocalPosition = new Vector3(1f, 2f, 3f) } };
        parent.AddChild(child);
        ITransformableObject item = child.RootComponent!;
        Vector3 start = item.Position;
        var scene = new Scene(item);
        scene.LookFrom(ToEye(GizmoHandle.X, degrees, 37f));
        scene.Press(GizmoHandle.X, Centre);

        scene.MoveTo(Centre + new Vector2(3f, 3f));

        Assert.True(Vector3.Distance(start, item.Position) < MaxGain * 4.3f * PixelSize, $"Moved {item.Position - start}.");
        Assert.Equal(new Vector3(20f, 0f, 5f), parent.RootComponent!.Position);
    }

    [Theory]
    [InlineData(GizmoHandle.X)]
    [InlineData(GizmoHandle.Y)]
    [InlineData(GizmoHandle.Z)]
    [InlineData(GizmoHandle.XY)]
    [InlineData(GizmoHandle.YZ)]
    [InlineData(GizmoHandle.ZX)]
    public void ACameraTurnedAwayDuringADrag_MovesNothing(GizmoHandle handle)
    {
        ITransformableObject item = new TransformComponent();
        var scene = new Scene(item);
        var eye = new Vector3(5f, 6f, 7f);
        scene.LookFrom(eye);
        scene.Press(handle, Centre);
        scene.MoveTo(Centre + new Vector2(40f, -30f));
        Vector3 reached = item.Position;
        Assert.NotEqual(Vector3.Zero, reached);

        // Turned away from the three planes: no line of a pixel meets them.
        Vector3 from = Vector3.Normalize(eye) * EyeDistance;
        scene.SetCamera(Matrix.CreateLookAt(from, from * 2f, Vector3.Up), scene.Camera.Projection);
        scene.MoveTo(Centre + new Vector2(40f, -30f));

        Assert.Equal(reached, item.Position);
    }

    private static Matrix ViewOf(Scene scene) => scene.Camera.View;

    private static Matrix ProjectionOf(Scene scene) => scene.Camera.Projection;
}
