#nullable enable
using CasaEngine.Editor.Runtime.TransformGizmos;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Editor.TransformGizmo;

/// <summary>The turn of the new gizmo: the object follows the pointer along the ring (ADR-0596). No graphics device.</summary>
public sealed class GizmoRotationTests
{
    private const float Distance = 10f;
    private const float Radius = 1f;

    private static readonly Viewport View = new(0, 0, 1920, 1080);

    private static GizmoCamera LookFrom(Vector3 toEye, Vector3 target = default, bool isOrthographic = false)
    {
        Vector3 direction = Vector3.Normalize(toEye);
        Vector3 up = MathF.Abs(direction.Y) > 0.9f ? Vector3.UnitZ : Vector3.UnitY;
        Matrix projection = isOrthographic
            ? Matrix.CreateOrthographic(8f * View.AspectRatio, 8f, 0.1f, 1000f)
            : Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver4, View.AspectRatio, 0.1f, float.PositiveInfinity);
        return new GizmoCamera(Matrix.CreateLookAt(target + direction * Distance, target, up), projection, View);
    }

    private static Vector2 Pixel(in GizmoCamera camera, Vector3 world)
    {
        Assert.True(camera.TryProject(world, out Vector2 pixel));
        return pixel;
    }

    private static Vector3 AxisOf(GizmoHandle handle) => handle switch
    {
        GizmoHandle.X => Vector3.UnitX,
        GizmoHandle.Y => Vector3.UnitY,
        _ => Vector3.UnitZ,
    };

    private static GizmoRotation Press(
        GizmoHandle handle,
        in GizmoCamera camera,
        Vector2 pointer,
        GizmoPose[]? start = null,
        Vector3 pivot = default,
        Quaternion? axes = null,
        bool aroundEachOrigin = false)
        => new(
            handle,
            camera,
            pointer,
            pivot,
            axes ?? Quaternion.Identity,
            start ?? [new GizmoPose(pivot, Quaternion.Identity, Vector3.One)],
            Radius,
            aroundEachOrigin);

    private static Vector2 OnScreenCircle(Vector2 centre, Vector2 start, float degrees)
    {
        // Counter-clockwise on the screen, whose Y goes down.
        Vector2 arm = start - centre;
        (float sin, float cos) = MathF.SinCos(MathHelper.ToRadians(degrees));
        return centre + new Vector2(arm.X * cos + arm.Y * sin, -arm.X * sin + arm.Y * cos);
    }

    private static void Sweep(GizmoRotation gesture, in GizmoCamera camera, Vector2 centre, Vector2 press, float degrees, int steps)
    {
        for (int step = 1; step <= steps; step++)
        {
            gesture.Update(camera, OnScreenCircle(centre, press, degrees * step / steps), false);
        }
    }

    [Theory]
    [InlineData(GizmoHandle.X, 1f, false)]
    [InlineData(GizmoHandle.X, -1f, false)]
    [InlineData(GizmoHandle.Y, 1f, false)]
    [InlineData(GizmoHandle.Y, -1f, false)]
    [InlineData(GizmoHandle.Z, 1f, false)]
    [InlineData(GizmoHandle.Z, -1f, false)]
    [InlineData(GizmoHandle.Z, 1f, true)]
    public void AQuarterTurnAroundTheCentre_TurnsTheObjectByAQuarterTheSameWay(GizmoHandle handle, float side, bool isOrthographic)
    {
        Vector3 axis = AxisOf(handle);
        GizmoCamera camera = LookFrom(axis * side, default, isOrthographic);
        Vector3 grabbed = new Vector3(axis.Y, axis.Z, axis.X) * Radius;
        Vector2 centre = Pixel(camera, Vector3.Zero);
        Vector2 press = Pixel(camera, grabbed);
        GizmoRotation gesture = Press(handle, camera, press);

        Sweep(gesture, camera, centre, press, 90f, 30);

        Assert.Equal(MathHelper.PiOver2 * side, gesture.Angle, 3);
        Vector2 followed = Pixel(camera, Vector3.Transform(grabbed, gesture.Poses[0].Orientation));
        Assert.True(Vector2.Distance(followed, OnScreenCircle(centre, press, 90f)) < 0.5f, $"The grabbed point is at {followed}.");
    }

    [Fact]
    public void TheSameGestureAtFourRates_TurnsByTheSameAngle()
    {
        GizmoCamera camera = LookFrom(new Vector3(3f, 4f, 5f));
        Vector2 centre = Pixel(camera, Vector3.Zero);
        Vector2 press = Pixel(camera, Vector3.UnitX * Radius);
        var angles = new List<float>();
        foreach (int images in new[] { 15, 30, 72, 120 })
        {
            GizmoRotation gesture = Press(GizmoHandle.Y, camera, press);
            Sweep(gesture, camera, centre, press, 130f, images);
            angles.Add(gesture.Angle);
        }

        Assert.All(angles, angle => Assert.Equal(angles[0], angle, 4));
    }

    [Theory]
    [InlineData(0f, 1f)]
    [InlineData(19f, 1f)]
    [InlineData(0f, -1f)]
    public void AlongARingSeenNearItsEdge_TheAngleIsTheDistanceOverTheRadius(float elevation, float side)
    {
        // The camera looks at the ring of Y from `elevation` degrees above it, in front (+Z) or behind.
        (float sin, float cos) = MathF.SinCos(MathHelper.ToRadians(elevation));
        GizmoCamera camera = LookFrom(new Vector3(0f, sin, cos * side));
        Vector2 centre = Pixel(camera, Vector3.Zero);
        float radius = Vector2.Distance(centre, Pixel(camera, Vector3.UnitX * side * Radius));
        Vector2 press = Pixel(camera, Vector3.UnitZ * side * Radius);
        GizmoRotation gesture = Press(GizmoHandle.Y, camera, press);

        gesture.Update(camera, press + new Vector2(50f, 0f), false);

        // The front of the ring goes to the right with the hand: a positive turn around Y, seen from either side.
        Assert.Equal(50f / radius, gesture.Angle, 3);
    }

    [Fact]
    public void TheBackHalfOfARingSeenNearItsEdge_FollowsTheHandToo()
    {
        (float sin, float cos) = MathF.SinCos(MathHelper.ToRadians(15f));
        GizmoCamera camera = LookFrom(new Vector3(0f, sin, cos));
        Vector2 press = Pixel(camera, -Vector3.UnitZ * Radius);
        GizmoRotation gesture = Press(GizmoHandle.Y, camera, press);

        gesture.Update(camera, press + new Vector2(50f, 0f), false);

        Assert.True(gesture.Angle < 0f, $"Angle {gesture.Angle}.");
    }

    [Fact]
    public void PastTwentyDegreesOfElevation_TheRingPlaneIsFollowed()
    {
        (float sin, float cos) = MathF.SinCos(MathHelper.ToRadians(21f));
        GizmoCamera camera = LookFrom(new Vector3(0f, sin, cos));
        Vector3 grabbed = Vector3.UnitZ * Radius;
        GizmoRotation gesture = Press(GizmoHandle.Y, camera, Pixel(camera, grabbed));
        Vector3 reached = Vector3.Transform(grabbed, Quaternion.CreateFromAxisAngle(Vector3.UnitY, 0.6f));

        gesture.Update(camera, Pixel(camera, reached), false);

        Assert.Equal(0.6f, gesture.Angle, 3);
    }

    [Theory]
    [InlineData(410f)]
    [InlineData(-725f)]
    public void MoreThanOneTurn_IsCounted(float degrees)
    {
        GizmoCamera camera = LookFrom(Vector3.UnitZ);
        Vector2 centre = Pixel(camera, Vector3.Zero);
        Vector2 press = Pixel(camera, Vector3.UnitX * Radius);
        GizmoRotation gesture = Press(GizmoHandle.Z, camera, press);

        Sweep(gesture, camera, centre, press, degrees, 80);

        Assert.Equal(degrees, MathHelper.ToDegrees(gesture.Angle), 1);
    }

    [Fact]
    public void ThePointerBackAtThePress_PutsEachObjectBackExactly()
    {
        GizmoPose[] start =
        [
            new(new Vector3(1.3f, 0.7f, 0f), Quaternion.CreateFromYawPitchRoll(0.3f, 0.2f, 0.1f), Vector3.One),
            new(new Vector3(-1.1f, 0f, 2f), Quaternion.Identity, Vector3.One),
        ];
        GizmoCamera camera = LookFrom(Vector3.UnitZ);
        Vector2 press = Pixel(camera, Vector3.UnitX * Radius);
        GizmoRotation gesture = Press(GizmoHandle.Z, camera, press, start);
        Sweep(gesture, camera, Pixel(camera, Vector3.Zero), press, 100f, 20);

        gesture.Update(camera, press, false);

        Assert.Equal(start[0], gesture.Poses[0]);
        Assert.Equal(start[1], gesture.Poses[1]);
    }

    [Fact]
    public void ThePointerCrossingTheCentre_KeepsTheAngleWhileItIsThere()
    {
        GizmoCamera camera = LookFrom(Vector3.UnitZ);
        Vector2 centre = Pixel(camera, Vector3.Zero);
        Vector2 press = centre + new Vector2(100f, 0f);
        GizmoRotation gesture = Press(GizmoHandle.Z, camera, press);
        gesture.Update(camera, centre + new Vector2(20f, -20f), false);
        float reached = gesture.Angle;

        gesture.Update(camera, centre + new Vector2(-3f, 4f), false);

        Assert.Equal(reached, gesture.Angle);
    }

    [Fact]
    public void TheOuterRing_TurnsAroundTheLineOfTheCameraCounterClockwise()
    {
        var toEye = Vector3.Normalize(new Vector3(3f, 4f, 5f));
        GizmoCamera camera = LookFrom(toEye);
        Vector2 centre = Pixel(camera, Vector3.Zero);
        Vector2 press = centre + new Vector2(120f, 0f);
        GizmoRotation gesture = Press(GizmoHandle.ViewRing, camera, press);

        Sweep(gesture, camera, centre, press, 45f, 10);

        Assert.True(Vector3.Distance(toEye, gesture.Axis) < 1e-5f, $"Axis {gesture.Axis}.");
        Assert.Equal(MathHelper.PiOver4, gesture.Angle, 3);
    }

    [Fact]
    public void InLocalSpace_TheRingFollowsTheAxesOfTheObject()
    {
        Quaternion axes = Quaternion.CreateFromYawPitchRoll(0.7f, 0.2f, -0.4f);
        Vector3 axis = Vector3.Transform(Vector3.UnitY, axes);
        GizmoCamera camera = LookFrom(axis);
        Vector2 centre = Pixel(camera, Vector3.Zero);
        Vector2 press = centre + new Vector2(100f, 0f);
        var start = new GizmoPose(Vector3.Zero, axes, Vector3.One);
        GizmoRotation gesture = Press(GizmoHandle.Y, camera, press, [start], axes: axes);

        Sweep(gesture, camera, centre, press, 90f, 10);

        Assert.True(Vector3.Distance(axis, gesture.Axis) < 1e-5f);
        Vector3 up = Vector3.Transform(Vector3.UnitY, gesture.Poses[0].Orientation);
        Assert.True(Vector3.Distance(axis, up) < 1e-4f, $"The axis of the object moved to {up}.");
    }

    [Fact]
    public void AnObjectAlreadyTurned_IsTurnedAroundTheAxisOfTheWorld()
    {
        // Turned around another axis than the one of the gesture: the order of the two rotations shows.
        Quaternion turned = Quaternion.CreateFromAxisAngle(Vector3.UnitX, 0.9f);
        GizmoCamera camera = LookFrom(Vector3.UnitZ);
        Vector2 centre = Pixel(camera, Vector3.Zero);
        Vector2 press = centre + new Vector2(100f, 0f);
        GizmoRotation gesture = Press(GizmoHandle.Z, camera, press, [new GizmoPose(Vector3.Zero, turned, Vector3.One)]);

        Sweep(gesture, camera, centre, press, 90f, 10);

        // Up was (0, cos, sin) in the world; a quarter turn around the Z of the world takes its Y to -X and leaves its Z.
        Vector3 up = Vector3.Transform(Vector3.UnitY, gesture.Poses[0].Orientation);
        var expected = new Vector3(-MathF.Cos(0.9f), 0f, MathF.Sin(0.9f));
        Assert.True(Vector3.Distance(expected, up) < 1e-4f, $"Up at {up}.");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SeveralObjects_TurnAroundThePivotOrEachAroundItself(bool aroundEachOrigin)
    {
        var pivot = new Vector3(1f, 1f, 0f);
        GizmoPose[] start =
        [
            new(pivot + Vector3.UnitX, Quaternion.Identity, Vector3.One),
            new(pivot - Vector3.UnitX, Quaternion.Identity, Vector3.One),
        ];
        GizmoCamera camera = LookFrom(Vector3.UnitZ, pivot);
        Vector2 centre = Pixel(camera, pivot);
        Vector2 press = centre + new Vector2(100f, 0f);
        GizmoRotation gesture = Press(GizmoHandle.Z, camera, press, start, pivot, aroundEachOrigin: aroundEachOrigin);

        Sweep(gesture, camera, centre, press, 90f, 10);

        Vector3 expected = aroundEachOrigin ? start[0].Position : pivot + Vector3.UnitY;
        Assert.True(Vector3.Distance(expected, gesture.Poses[0].Position) < 1e-4f, $"At {gesture.Poses[0].Position}.");
        Vector3 right = Vector3.Transform(Vector3.UnitX, gesture.Poses[1].Orientation);
        Assert.True(Vector3.Distance(Vector3.UnitY, right) < 1e-4f);
    }

    [Fact]
    public void ShiftDuringATurn_DoesNotJumpAndTurnsTenTimesSlower()
    {
        GizmoCamera camera = LookFrom(Vector3.UnitZ);
        Vector2 centre = Pixel(camera, Vector3.Zero);
        Vector2 press = centre + new Vector2(100f, 0f);
        GizmoRotation gesture = Press(GizmoHandle.Z, camera, press);
        gesture.Update(camera, OnScreenCircle(centre, press, 40f), false);

        gesture.Update(camera, OnScreenCircle(centre, press, 40f), true);
        Assert.Equal(40f, MathHelper.ToDegrees(gesture.Angle), 2);
        gesture.Update(camera, OnScreenCircle(centre, press, 90f), true);
        Assert.Equal(45f, MathHelper.ToDegrees(gesture.Angle), 2);
    }

    [Theory]
    [InlineData(45f)]
    [InlineData(5f)]
    public void AFrameOfATurn_AllocatesNothing(float elevation)
    {
        (float sin, float cos) = MathF.SinCos(MathHelper.ToRadians(elevation));
        GizmoCamera camera = LookFrom(new Vector3(0f, sin, cos));
        Vector2 press = Pixel(camera, Vector3.UnitZ * Radius);
        GizmoRotation gesture = Press(GizmoHandle.Y, camera, press);
        for (int frame = 0; frame < 50; frame++)
        {
            gesture.Update(camera, press + new Vector2(frame * 3f, -frame), frame % 7 == 0);
        }

        long before = AllocationWindow.Start();
        for (int frame = 0; frame < 50; frame++)
        {
            gesture.Update(camera, press + new Vector2(frame * 3f, -frame), frame % 7 == 0);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}
