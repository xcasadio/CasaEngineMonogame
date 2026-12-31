#nullable enable
using CasaEngine.Editor.Runtime.TransformGizmos;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Editor.TransformGizmo;

/// <summary>The scale of the new gizmo: a factor of the size at the press (ADR-0596). No graphics device.</summary>
public sealed class GizmoScalingTests
{
    private const float AxisPixels = 100f;

    private static readonly Viewport View = new(0, 0, 1920, 1080);

    private static GizmoCamera LookFrom(Vector3 toEye, float distance = 10f, bool isOrthographic = false)
    {
        Matrix projection = isOrthographic
            ? Matrix.CreateOrthographic(8f * View.AspectRatio, 8f, 0.1f, 10000f)
            : Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver4, View.AspectRatio, 0.1f, float.PositiveInfinity);
        return new GizmoCamera(Matrix.CreateLookAt(Vector3.Normalize(toEye) * distance, Vector3.Zero, Vector3.Up), projection, View);
    }

    /// <summary>The length in the world that covers <see cref="AxisPixels"/> at the pivot, seen from <paramref name="distance"/>.</summary>
    private static float AxisLength(float distance) => AxisPixels * 2f * distance * MathF.Tan(MathHelper.PiOver4 / 2f) / View.Height;

    private static Vector2 Pixel(in GizmoCamera camera, Vector3 world)
    {
        Assert.True(camera.TryProject(world, out Vector2 pixel));
        return pixel;
    }

    private static GizmoScaling Press(
        GizmoHandle handle,
        in GizmoCamera camera,
        Vector2 pointer,
        GizmoPose[]? start = null,
        Quaternion? axes = null,
        float distance = 10f,
        bool uniform = false,
        bool planar = false,
        bool aroundEachOrigin = false)
        => new(
            handle,
            camera,
            pointer,
            Vector3.Zero,
            axes ?? Quaternion.Identity,
            start ?? [new GizmoPose(Vector3.Zero, Quaternion.Identity, Vector3.One)],
            AxisLength(distance),
            AxisPixels,
            aroundEachOrigin,
            uniform,
            planar);

    private static GizmoPose Posed(Vector3 scale) => new(Vector3.Zero, Quaternion.Identity, scale);

    [Theory]
    [InlineData(5f)]
    [InlineData(20f)]
    [InlineData(2000f)]
    public void TheSameGestureOnTheScreen_GivesTheSameFactorAtAnyDistance(float distance)
    {
        GizmoCamera camera = LookFrom(Vector3.UnitZ, distance);
        Vector2 press = Pixel(camera, Vector3.UnitX * AxisLength(distance));
        GizmoScaling gesture = Press(GizmoHandle.X, camera, press, distance: distance);

        gesture.Update(camera, press + new Vector2(25f, 0f), false);

        Assert.Equal(1.25f, gesture.Factors.X, 3);
        Assert.Equal(1f, gesture.Factors.Y);
    }

    [Theory]
    [InlineData(100f)]
    [InlineData(0.01f)]
    [InlineData(-1f)]
    public void TheFactorMultipliesTheStartingSize(float size)
    {
        GizmoCamera camera = LookFrom(Vector3.UnitZ);
        Vector2 press = Pixel(camera, Vector3.UnitX * AxisLength(10f));
        GizmoScaling gesture = Press(GizmoHandle.X, camera, press, [Posed(new Vector3(size, 1f, 1f))]);

        gesture.Update(camera, press + new Vector2(50f, 0f), false);

        // The pointer is read through the camera: the factor is exact to a few ten thousandths.
        Assert.InRange(gesture.Poses[0].Scale.X / size, 1.4995f, 1.5005f);
        Assert.Equal(1f, gesture.Poses[0].Scale.Y);
    }

    [Theory]
    [InlineData(GizmoHandle.X)]
    [InlineData(GizmoHandle.Y)]
    [InlineData(GizmoHandle.XY)]
    [InlineData(GizmoHandle.Center)]
    public void AMirroredObject_KeepsItsSignAndNoAxisIsFlattened(GizmoHandle handle)
    {
        GizmoCamera camera = LookFrom(Vector3.UnitZ);
        Vector2 press = Pixel(camera, Vector3.Zero) + new Vector2(10f, -10f);
        GizmoScaling gesture = Press(handle, camera, press, [Posed(new Vector3(-1f, 1f, 1f))]);

        foreach (Vector2 move in new[] { new Vector2(60f, -60f), new Vector2(-2000f, 2000f) })
        {
            gesture.Update(camera, press + move, false);

            Vector3 scale = gesture.Poses[0].Scale;
            Assert.True(scale.X < 0f && scale.Y > 0f && scale.Z > 0f, $"Scale {scale}.");
        }
    }

    [Fact]
    public void FarBelowZeroAndBack_TheObjectHasItsSizeAgain()
    {
        GizmoCamera camera = LookFrom(Vector3.UnitZ);
        Vector2 press = Pixel(camera, Vector3.UnitX * AxisLength(10f));
        GizmoScaling gesture = Press(GizmoHandle.X, camera, press);

        gesture.Update(camera, press - new Vector2(900f, 0f), false);
        Assert.Equal(GizmoScaling.MinFactor, gesture.Poses[0].Scale.X);

        for (int turn = 0; turn < 20; turn++)
        {
            gesture.Update(camera, press + new Vector2(300f, 0f), false);
            gesture.Update(camera, press - new Vector2(300f, 0f), false);
        }

        gesture.Update(camera, press, false);

        Assert.Equal(Vector3.One, gesture.Poses[0].Scale);
    }

    [Theory]
    [InlineData(false, 1.5f)]
    [InlineData(true, 1f)]
    public void TheCentreHandle_GivesOneFactorUpAndToTheRight(bool planar, float depthFactor)
    {
        GizmoCamera camera = LookFrom(Vector3.UnitZ);
        Vector2 press = Pixel(camera, Vector3.Zero);
        GizmoScaling gesture = Press(GizmoHandle.Center, camera, press, planar: planar);
        float along = 50f / MathF.Sqrt(2f);

        gesture.Update(camera, press + new Vector2(along, -along), false);

        Assert.Equal(1.5f, gesture.Factors.X, 4);
        Assert.Equal(1.5f, gesture.Factors.Y, 4);
        Assert.Equal(depthFactor, gesture.Factors.Z, 4);
    }

    [Fact]
    public void InUniformMode_AnAxisHandleScalesEveryAxis()
    {
        GizmoCamera camera = LookFrom(Vector3.UnitZ);
        Vector2 press = Pixel(camera, Vector3.UnitX * AxisLength(10f));
        GizmoScaling gesture = Press(GizmoHandle.X, camera, press, uniform: true);

        gesture.Update(camera, press + new Vector2(50f, 0f), false);

        Assert.Equal(1.5f, gesture.Factors.Z, 3);
        Assert.Equal(gesture.Factors.X, gesture.Factors.Y);
    }

    [Fact]
    public void ATurnedObject_ScalesAlongItsOwnAxes()
    {
        Quaternion axes = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathHelper.PiOver2);
        GizmoCamera camera = LookFrom(Vector3.UnitZ);
        // The X axis of the object points up.
        Vector2 press = Pixel(camera, Vector3.UnitY * AxisLength(10f));
        GizmoScaling gesture = Press(GizmoHandle.X, camera, press, axes: axes);

        gesture.Update(camera, press + new Vector2(0f, -50f), false);

        Assert.Equal(1.5f, gesture.Factors.X, 3);
        Assert.Equal(1f, gesture.Factors.Y);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SeveralObjects_GrowAndMoveAwayFromThePivot(bool aroundEachOrigin)
    {
        GizmoPose[] start =
        [
            new(new Vector3(-1f, 0.5f, 0f), Quaternion.Identity, Vector3.One),
            new(new Vector3(1f, -0.5f, 0f), Quaternion.Identity, new Vector3(2f)),
        ];
        GizmoCamera camera = LookFrom(Vector3.UnitZ);
        Vector2 press = Pixel(camera, Vector3.Zero);
        GizmoScaling gesture = Press(GizmoHandle.Center, camera, press, start, aroundEachOrigin: aroundEachOrigin);
        float along = 100f / MathF.Sqrt(2f);

        gesture.Update(camera, press + new Vector2(along, -along), false);

        float spread = aroundEachOrigin ? 1f : 2f;
        Assert.True(Vector3.Distance(start[0].Position * spread, gesture.Poses[0].Position) < 1e-4f, $"At {gesture.Poses[0].Position}.");
        Assert.True(Vector3.Distance(new Vector3(4f), gesture.Poses[1].Scale) < 1e-3f);
    }

    [Fact]
    public void ASizeOfZero_OpensWhenPulledOutAndStaysWhenPushedIn()
    {
        GizmoCamera camera = LookFrom(Vector3.UnitZ);
        Vector2 press = Pixel(camera, Vector3.UnitX * AxisLength(10f));
        GizmoScaling gesture = Press(GizmoHandle.X, camera, press, [Posed(new Vector3(0f, 1f, 1f))]);

        gesture.Update(camera, press + new Vector2(50f, 0f), false);
        Assert.Equal(0.5f, gesture.Poses[0].Scale.X, 3);

        gesture.Update(camera, press - new Vector2(50f, 0f), false);
        Assert.Equal(0f, gesture.Poses[0].Scale.X);
    }

    [Theory]
    [InlineData(GizmoHandle.X)]
    [InlineData(GizmoHandle.Center)]
    public void AFrameOfAScale_AllocatesNothing(GizmoHandle handle)
    {
        GizmoCamera camera = LookFrom(new Vector3(3f, 4f, 5f));
        Vector2 press = Pixel(camera, Vector3.UnitX * AxisLength(10f));
        GizmoScaling gesture = Press(handle, camera, press);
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

    [Theory]
    [InlineData(0.1f, 0.1f)]
    [InlineData(0.25f, 0.25f)]
    [InlineData(0.5f, 0.5f)]
    public void WithAnOfferedScaleStep_TheFactorStaysAboveZero(float step, float smallest)
    {
        GizmoCamera camera = LookFrom(Vector3.UnitZ);
        Vector2 press = Pixel(camera, Vector3.UnitX * AxisLength(10f));
        var snap = new GizmoSnap(true, false, 5f, 1f, step);
        var gesture = new GizmoScaling(GizmoHandle.X, camera, press, Vector3.Zero, Quaternion.Identity,
            [new GizmoPose(Vector3.Zero, Quaternion.Identity, Vector3.One)], AxisLength(10f), AxisPixels, false, false, false, snap);

        foreach (bool precise in new[] { false, true })
        {
            gesture.Update(camera, press + new Vector2(-5000f, 0f), precise);

            // The last step before the smallest factor, never zero and never a mirror.
            Assert.Equal(smallest, gesture.Factors.X, 4);
        }
    }

    [Fact]
    public void ShiftFarBelowTheSmallestFactor_StartsAgainFromThatFactor()
    {
        GizmoCamera camera = LookFrom(Vector3.UnitZ);
        Vector2 press = Pixel(camera, Vector3.UnitX * AxisLength(10f));
        GizmoScaling gesture = Press(GizmoHandle.X, camera, press);
        var below = press + new Vector2(-900f, 0f);
        gesture.Update(camera, below, false);
        gesture.Update(camera, below, true);

        // 500 pixels back, ten times slower: half a factor more.
        gesture.Update(camera, below + new Vector2(500f, 0f), true);

        Assert.InRange(gesture.Factors.X, 0.509f, 0.511f);
    }
}
