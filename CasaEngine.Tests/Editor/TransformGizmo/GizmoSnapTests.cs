#nullable enable
using CasaEngine.Editor.Runtime.TransformGizmos;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Editor.TransformGizmo;

/// <summary>Steps from the start of a gesture, or the world grid for a move. No graphics device.</summary>
public sealed class GizmoSnapTests
{
    private static readonly Viewport View = new(0, 0, 1920, 1080);

    // Orthographic, 100 pixels for a unit, looking down -Z: a pointer move is a move in the world.
    private static readonly GizmoCamera Camera = new(
        Matrix.CreateLookAt(new Vector3(0f, 0f, 50f), Vector3.Zero, Vector3.Up),
        Matrix.CreateOrthographic(19.2f, 10.8f, 0.1f, 1000f),
        View);

    private static readonly GizmoSnap Relative = new(true, false, 5f, MathHelper.ToRadians(30f), 0.5f);
    private static readonly GizmoSnap Grid = Relative with { Grid = true };
    private static readonly Vector2 Press = new(960f, 540f);

    private static GizmoPose At(float x, float y = 0f) => new(new Vector3(x, y, 0f), Quaternion.Identity, Vector3.One);

    private static GizmoTranslation Move(GizmoSnap snap, Quaternion? axes, params GizmoPose[] start)
        => new(GizmoHandle.X, Camera, Press, start[0].Position, axes ?? Quaternion.Identity, axes is null ? TransformSpace.World : TransformSpace.Local, start, snap);

    [Theory]
    [InlineData(520f, 6.3f)]
    [InlineData(260f, 6.3f)]
    [InlineData(-260f, -3.7f)]
    [InlineData(240f, 1.3f)]
    [InlineData(-240f, 1.3f)]
    [InlineData(-520f, -3.7f)]
    public void RelativeSteps_AdvanceFromTheStartBothWays(float pixels, float expected)
    {
        GizmoTranslation gesture = Move(Relative, null, At(1.3f));

        gesture.Update(Camera, Press + new Vector2(pixels, 0f), false);

        Assert.Equal(expected, gesture.Poses[0].Position.X, 4);
    }

    [Fact]
    public void WithTheGrid_TheGizmoLandsOnTheGridAndTheOthersKeepTheirGap()
    {
        GizmoTranslation gesture = Move(Grid, null, At(1.3f), At(2f, 1.25f));

        gesture.Update(Camera, Press + new Vector2(400f, 0f), false);

        Assert.Equal(5f, gesture.Poses[0].Position.X, 4);
        Assert.Equal(5.7f, gesture.Poses[1].Position.X, 4);
        Assert.Equal(1.25f, gesture.Poses[1].Position.Y);
    }

    [Fact]
    public void WithTheGrid_APointerAtRestLeavesTheObjectWhereItIs()
    {
        GizmoTranslation gesture = Move(Grid, null, At(1.3f));

        gesture.Update(Camera, Press, false);

        Assert.Equal(1.3f, gesture.Poses[0].Position.X);
    }

    [Theory]
    [InlineData(1f, 1.3f)]
    [InlineData(-1f, 1.3f)]
    [InlineData(240f, 1.3f)]
    [InlineData(-240f, 1.3f)]
    [InlineData(260f, 5f)]
    [InlineData(-260f, 0f)]
    public void WithTheGrid_AnAxisSnapsOnceTheHandHasMovedItHalfAStep(float pixels, float expected)
    {
        GizmoTranslation gesture = Move(Grid, null, At(1.3f));

        gesture.Update(Camera, Press + new Vector2(pixels, 0f), false);

        Assert.Equal(expected, gesture.Poses[0].Position.X, 4);
    }

    [Fact]
    public void WithTheGridAndTheCentre_AnAxisTheHandDidNotMoveKeepsItsStartingValue()
    {
        // The camera of the review: turned by 0.6 degrees, so that a move to the right goes a little in depth.
        (float sin, float cos) = MathF.SinCos(MathHelper.ToRadians(0.6f));
        var camera = new GizmoCamera(
            Matrix.CreateLookAt(new Vector3(sin, 0f, cos) * 50f, Vector3.Zero, Vector3.Up),
            Matrix.CreateOrthographic(19.2f, 10.8f, 0.1f, 1000f),
            View);
        var start = new GizmoPose(new Vector3(1.3f), Quaternion.Identity, Vector3.One);
        Assert.True(camera.TryProject(start.Position, out Vector2 press));
        var gesture = new GizmoTranslation(GizmoHandle.Center, camera, press, start.Position, Quaternion.Identity, TransformSpace.World, [start], Grid);

        gesture.Update(camera, press + new Vector2(3f, 0f), false);
        Assert.Equal(start.Position, gesture.Poses[0].Position);

        gesture.Update(camera, press + new Vector2(300f, 0f), false);
        Assert.Equal(5f, gesture.Poses[0].Position.X, 4);
        Assert.Equal(1.3f, gesture.Poses[0].Position.Y);
        Assert.Equal(1.3f, gesture.Poses[0].Position.Z);
    }

    [Fact]
    public void WithTheGridAndAPlane_EachAxisSnapsForItself()
    {
        var start = new GizmoPose(new Vector3(1.3f, 1.3f, 0f), Quaternion.Identity, Vector3.One);
        var gesture = new GizmoTranslation(GizmoHandle.XY, Camera, Press, start.Position, Quaternion.Identity, TransformSpace.World, [start], Grid);

        gesture.Update(Camera, Press + new Vector2(300f, -100f), false);

        Assert.Equal(5f, gesture.Poses[0].Position.X, 4);
        Assert.Equal(1.3f, gesture.Poses[0].Position.Y);
        AssertShiftDoesNotJump(gesture, Press + new Vector2(300f, -100f), () => gesture.Poses[0].Position.X, 5f);
        Assert.Equal(1.3f, gesture.Poses[0].Position.Y);
    }

    [Fact]
    public void InLocalSpace_TheGridHasNoEffect()
    {
        Quaternion axes = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 0.01f);
        GizmoTranslation gesture = Move(Grid, axes, At(1.3f));

        gesture.Update(Camera, Press + new Vector2(520f, 0f), false);

        Assert.Equal(5f, gesture.Delta.Length(), 3);
    }

    [Fact]
    public void InLocalSpaceOfAnObjectThatIsNotTurned_TheGridHasNoEffect()
    {
        GizmoTranslation gesture = Move(Grid, Quaternion.Identity, At(1.3f));

        gesture.Update(Camera, Press + new Vector2(520f, 0f), false);

        Assert.Equal(6.3f, gesture.Poses[0].Position.X, 4);
    }

    [Fact]
    public void Shift_DividesTheStepByTen()
    {
        GizmoTranslation gesture = Move(Relative, null, At(0f));

        // 570 pixels are 5.7 units, ten times slower: 0.57, on steps of 0.5.
        gesture.Update(Camera, Press + new Vector2(570f, 0f), true);

        Assert.Equal(0.5f, gesture.Poses[0].Position.X, 4);
    }

    private static void AssertShiftDoesNotJump(GizmoGesture gesture, Vector2 pointer, Func<float> value, float expected)
    {
        foreach (bool precise in new[] { false, true, false, true })
        {
            gesture.Update(Camera, pointer, precise);
            Assert.Equal(expected, value(), 3);
        }
    }

    [Theory]
    [InlineData(240f, 0f)]
    [InlineData(490f, 5f)]
    public void ShiftPressedOrReleasedAtRest_DoesNotMoveASnappedObject(float pixels, float expected)
    {
        GizmoTranslation gesture = Move(Relative, null, At(0f));

        AssertShiftDoesNotJump(gesture, Press + new Vector2(pixels, 0f), () => gesture.Delta.X, expected);
    }

    [Fact]
    public void WithShift_TheFineStepsAreCountedFromTheValueReached()
    {
        GizmoTranslation gesture = Move(Relative, null, At(0f));
        gesture.Update(Camera, Press + new Vector2(520f, 0f), false);
        gesture.Update(Camera, Press + new Vector2(520f, 0f), true);

        // 700 pixels are 7 units, ten times slower: 0.7, one fine step of 0.5.
        gesture.Update(Camera, Press + new Vector2(1220f, 0f), true);
        Assert.Equal(5.5f, gesture.Delta.X, 4);

        AssertShiftDoesNotJump(gesture, Press + new Vector2(1220f, 0f), () => gesture.Delta.X, 5.5f);

        // And the whole steps again from there.
        gesture.Update(Camera, Press + new Vector2(1220f, 0f), false);
        gesture.Update(Camera, Press + new Vector2(1730f, 0f), false);
        Assert.Equal(10.5f, gesture.Delta.X, 4);
    }

    [Fact]
    public void WithTheGrid_ShiftDoesNotJumpAndTheObjectNeverGoesAgainstTheHand()
    {
        GizmoTranslation gesture = Move(Grid, null, At(1.3f));
        var reached = Press + new Vector2(400f, 0f);
        AssertShiftDoesNotJump(gesture, reached, () => gesture.Poses[0].Position.X, 5f);

        gesture.Update(Camera, reached, true);
        gesture.Update(Camera, reached + new Vector2(600f, 0f), true);
        Assert.Equal(5.5f, gesture.Poses[0].Position.X, 4);
        AssertShiftDoesNotJump(gesture, reached + new Vector2(600f, 0f), () => gesture.Poses[0].Position.X, 5.5f);

        gesture.Update(Camera, reached + new Vector2(600f, 0f), false);
        gesture.Update(Camera, reached + new Vector2(610f, 0f), false);
        Assert.Equal(5.5f, gesture.Poses[0].Position.X, 4);
        gesture.Update(Camera, reached + new Vector2(910f, 0f), false);
        Assert.Equal(10f, gesture.Poses[0].Position.X, 4);
    }

    [Fact]
    public void ShiftPressedAtRest_DoesNotTurnASnappedObject()
    {
        var press = Press + new Vector2(200f, 0f);
        var gesture = new GizmoRotation(GizmoHandle.Z, Camera, press, Vector3.Zero, Quaternion.Identity, [At(0f)], 2f, false, Relative);
        (float sin, float cos) = MathF.SinCos(MathHelper.ToRadians(14f));

        AssertShiftDoesNotJump(gesture, Press + new Vector2(200f * cos, -200f * sin), () => gesture.Angle, 0f);
    }

    [Fact]
    public void ShiftPressedAtRest_DoesNotScaleASnappedObject()
    {
        var press = Press + new Vector2(100f, 0f);
        var gesture = new GizmoScaling(GizmoHandle.X, Camera, press, Vector3.Zero, Quaternion.Identity, [At(0f)], 1f, 100f, false, false, false, Relative);

        AssertShiftDoesNotJump(gesture, press + new Vector2(20f, 0f), () => gesture.Factors.X, 1f);
    }

    [Theory]
    [InlineData(50f, 60f)]
    [InlineData(-50f, -60f)]
    [InlineData(-70f, -60f)]
    [InlineData(16f, 30f)]
    [InlineData(-16f, -30f)]
    [InlineData(14f, 0f)]
    [InlineData(-14f, 0f)]
    public void AnAngle_GoesToTheNearestStep(float degrees, float expected)
    {
        var press = Press + new Vector2(200f, 0f);
        var gesture = new GizmoRotation(GizmoHandle.Z, Camera, press, Vector3.Zero, Quaternion.Identity, [At(0f)], 2f, false, Relative);
        (float sin, float cos) = MathF.SinCos(MathHelper.ToRadians(degrees));

        gesture.Update(Camera, Press + new Vector2(200f * cos, -200f * sin), false);

        Assert.Equal(expected, MathHelper.ToDegrees(gesture.Angle), 3);
    }

    [Theory]
    [InlineData(0.5f, 20f, 1f)]
    [InlineData(0.5f, 80f, 2f)]
    [InlineData(0.5f, -70f, 0.5f)]
    [InlineData(0.5f, -80f, 0.5f)]
    [InlineData(0.5f, -5000f, 0.5f)]
    [InlineData(0.25f, -5000f, 0.25f)]
    [InlineData(1f, -70f, 1f)]
    [InlineData(1f, -5000f, 1f)]
    public void AFactor_GoesToTheNearestStepAndNeverReachesZero(float step, float pixels, float expected)
    {
        var press = Press + new Vector2(100f, 0f);
        var gesture = new GizmoScaling(
            GizmoHandle.X, Camera, press, Vector3.Zero, Quaternion.Identity, [At(0f)], 1f, 100f, false, false, false, Relative with { ScaleStep = step });

        gesture.Update(Camera, press + new Vector2(pixels, 0f), false);

        Assert.Equal(expected, gesture.Factors.X, 4);
        Assert.Equal(1f, gesture.Factors.Y);
    }

    // The two decisions of the author: +2.60 on a step of 1 is +3, -1.70 is -2, and a half step goes away from zero both ways.
    [Theory]
    [InlineData(2.6f, 3f)]
    [InlineData(-1.7f, -2f)]
    [InlineData(2.4f, 2f)]
    [InlineData(-2.4f, -2f)]
    [InlineData(2.5f, 3f)]
    [InlineData(-2.5f, -3f)]
    [InlineData(0.5f, 1f)]
    [InlineData(-0.5f, -1f)]
    public void AValue_GoesToTheNearestStep_TheSameBothWays(float value, float expected)
    {
        var snap = new GizmoSnap(true, false, 1f, 1f, 1f);

        Assert.Equal(expected, snap.Distance(value, false), 4);
        Assert.Equal(expected, snap.Angle(value, false), 4);
        Assert.Equal(expected, snap.ScaleChange(value, false), 4);
        Assert.Equal(expected * 0.1f, snap.Distance(value * 0.1f, true), 4);
    }

    [Fact]
    public void Off_ChangesNothing()
    {
        Assert.Equal(1.37f, GizmoSnap.Off.Distance(1.37f, false));
        Assert.Equal(-0.2f, GizmoSnap.Off.Angle(-0.2f, false));
    }
}
