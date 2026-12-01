using CasaEngine.Framework.Scene.Cameras;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Scene;

/// <summary>
/// Pins the viewport navigation and the orbit around an up axis (ai-agent/tasks/editor-hidden-entities-up-axis-tasks.md,
/// P6): the Y up behaviour is unchanged to the bit, the Z up basis is the Y up one turned a quarter of a turn about X.
/// </summary>
public class ViewportCameraNavigationUpAxisTests
{
    private const float Tolerance = 1e-4f;

    private static readonly float[] Yaws = { -6.5f, -3.1f, -1f, -0.3f, 0f, 0.2f, 0.785f, 1.5707964f, 2.9f, 3.1415927f, 5.5f };
    private static readonly float[] Pitches = { -1.5607964f, -1f, -0.4f, 0f, 0.1f, 0.7f, 1.2f, 1.5607964f };

    private static ViewportNavigationResult Step(
        ViewportCameraNavigation navigation,
        ref ViewportCameraState state,
        ViewportMouseButtons buttons,
        float dx = 0f,
        float dy = 0f,
        ViewportNavigationKeys keys = ViewportNavigationKeys.None,
        float elapsed = 0.1f)
    {
        var input = new ViewportNavigationInput
        {
            Buttons = buttons,
            MouseDeltaX = dx,
            MouseDeltaY = dy,
            Keys = keys,
            ElapsedSeconds = elapsed,
        };
        return navigation.Update(ref state, input);
    }

    private static void AssertVector(Vector3 expected, Vector3 actual)
    {
        Assert.Equal(expected.X, actual.X, Tolerance);
        Assert.Equal(expected.Y, actual.Y, Tolerance);
        Assert.Equal(expected.Z, actual.Z, Tolerance);
    }

    private static void AssertSameBits(Vector3 expected, Vector3 actual)
    {
        Assert.Equal(BitConverter.SingleToInt32Bits(expected.X), BitConverter.SingleToInt32Bits(actual.X));
        Assert.Equal(BitConverter.SingleToInt32Bits(expected.Y), BitConverter.SingleToInt32Bits(actual.Y));
        Assert.Equal(BitConverter.SingleToInt32Bits(expected.Z), BitConverter.SingleToInt32Bits(actual.Z));
    }

    private static (PerspectiveCameraComponent Camera, OrbitCameraComponent Orbit) CreateOrbitCamera()
    {
        var camera = new PerspectiveCameraComponent();
        camera.OnScreenResized(1920, 1080);
        camera.FarPlane = 1000f;
        camera.NearPlane = 1f;
        var orbit = new OrbitCameraComponent();
        var entity = new Entity { RootComponent = camera };
        entity.AddComponent(orbit);
        return (camera, orbit);
    }

    [Fact]
    public void YUp_MatchesTheFormulaWithoutAxisBitForBit()
    {
        foreach (float yaw in Yaws)
        {
            AssertSameBits(new Vector3(MathF.Cos(yaw), 0f, MathF.Sin(yaw)), ViewportCameraNavigation.ComputeRight(yaw, ViewportUpAxis.Y));
            AssertSameBits(ViewportCameraNavigation.ComputeRight(yaw), ViewportCameraNavigation.ComputeRight(yaw, ViewportUpAxis.Y));

            foreach (float pitch in Pitches)
            {
                float cosPitch = MathF.Cos(pitch);
                var oldForward = new Vector3(MathF.Sin(yaw) * cosPitch, MathF.Sin(pitch), -MathF.Cos(yaw) * cosPitch);
                AssertSameBits(oldForward, ViewportCameraNavigation.ComputeForward(yaw, pitch, ViewportUpAxis.Y));
                AssertSameBits(oldForward, ViewportCameraNavigation.ComputeForward(yaw, pitch));
            }
        }
    }

    [Fact]
    public void YUp_OrbitDirectionAndPoseMatchTheOldOrientationBitForBit()
    {
        foreach (float yaw in Yaws)
        {
            foreach (float pitch in Pitches)
            {
                var (camera, orbit) = CreateOrbitCamera();
                orbit.Target = new Vector3(1f, 2f, 3f);
                orbit.Distance = 7f;
                orbit.Yaw = yaw;
                orbit.Pitch = pitch;

                Quaternion oldOrientation = Quaternion.CreateFromAxisAngle(Vector3.Up, -yaw)
                    * Quaternion.CreateFromAxisAngle(Vector3.Right, pitch);
                Vector3 oldDirection = Vector3.Transform(Vector3.Forward, oldOrientation);

                AssertSameBits(oldDirection, orbit.Direction);
                AssertSameBits(Vector3.Transform(Vector3.Right, oldOrientation), orbit.Right);
                AssertSameBits(orbit.Target - oldDirection * orbit.Distance, camera.LocalPosition);
                Assert.Equal(oldOrientation, camera.LocalOrientation);
            }
        }
    }

    [Fact]
    public void ZUp_AtYawAndPitchZero_ForwardIsPlusYAndRightIsPlusX()
    {
        AssertVector(Vector3.UnitY, ViewportCameraNavigation.ComputeForward(0f, 0f, ViewportUpAxis.Z));
        AssertVector(Vector3.UnitX, ViewportCameraNavigation.ComputeRight(0f, ViewportUpAxis.Z));
        AssertVector(-Vector3.UnitZ, ViewportCameraNavigation.ComputeForward(0f, 0f, ViewportUpAxis.Y));
        AssertVector(Vector3.UnitX, ViewportCameraNavigation.ComputeRight(0f, ViewportUpAxis.Y));
    }

    [Fact]
    public void ZUp_PositivePitchRaisesTheForwardTowardPlusZ()
    {
        Vector3 forward = ViewportCameraNavigation.ComputeForward(0.4f, 0.6f, ViewportUpAxis.Z);

        Assert.True(forward.Z > 0f);
        Assert.Equal(MathF.Sin(0.6f), forward.Z, Tolerance);
        Assert.Equal(1f, forward.Length(), Tolerance);
    }

    [Fact]
    public void ZUp_TheBasisIsTheYUpBasisTurnedAboutX()
    {
        foreach (float yaw in Yaws)
        {
            foreach (float pitch in Pitches)
            {
                Vector3 y = ViewportCameraNavigation.ComputeForward(yaw, pitch, ViewportUpAxis.Y);
                AssertVector(new Vector3(y.X, -y.Z, y.Y), ViewportCameraNavigation.ComputeForward(yaw, pitch, ViewportUpAxis.Z));

                Vector3 right = ViewportCameraNavigation.ComputeRight(yaw, ViewportUpAxis.Y);
                AssertVector(new Vector3(right.X, -right.Z, right.Y), ViewportCameraNavigation.ComputeRight(yaw, ViewportUpAxis.Z));
            }
        }
    }

    [Fact]
    public void ZUp_TheBasisIsRightHanded()
    {
        Vector3 forward = ViewportCameraNavigation.ComputeForward(0.7f, 0.3f, ViewportUpAxis.Z);
        Vector3 right = ViewportCameraNavigation.ComputeRight(0.7f, ViewportUpAxis.Z);
        Vector3 up = Vector3.Cross(right, forward);

        Assert.True(up.Z > 0f);
        AssertVector(Vector3.Cross(forward, up), right);
    }

    [Fact]
    public void ZUp_Look_KeepsTheEyeStill()
    {
        var navigation = new ViewportCameraNavigation();
        var state = new ViewportCameraState(new Vector3(1f, 2f, 3f), 10f, 0.3f, 0.4f, ViewportUpAxis.Z);
        Vector3 eye = state.Eye;

        Step(navigation, ref state, ViewportMouseButtons.Right);
        Step(navigation, ref state, ViewportMouseButtons.Right, dx: 60f, dy: 25f);

        Assert.NotEqual(0.3f, state.Yaw);
        AssertVector(eye, state.Eye);
    }

    [Fact]
    public void ZUp_MoveAndTurn_DoesNotMakeTheEyeClimb()
    {
        var navigation = new ViewportCameraNavigation();
        var state = new ViewportCameraState(new Vector3(1f, 2f, 3f), 10f, 0.3f, 0.5f, ViewportUpAxis.Z);
        Vector3 eye = state.Eye;

        Step(navigation, ref state, ViewportMouseButtons.Left);
        Step(navigation, ref state, ViewportMouseButtons.Left, dx: 20f, dy: -30f);

        Assert.Equal(eye.Z, state.Eye.Z, Tolerance);
        Assert.True(Vector2.Distance(new Vector2(eye.X, eye.Y), new Vector2(state.Eye.X, state.Eye.Y)) > 0.1f);
    }

    [Fact]
    public void ZUp_Pan_FollowsTheMouseInTheViewPlane()
    {
        var navigation = new ViewportCameraNavigation();
        var state = new ViewportCameraState(Vector3.Zero, 10f, 0f, 0f, ViewportUpAxis.Z);

        Step(navigation, ref state, ViewportMouseButtons.Middle);
        Step(navigation, ref state, ViewportMouseButtons.Middle, dx: 10f, dy: -20f);

        float scale = navigation.PanSensitivity * 10f;
        AssertVector(new Vector3(10f * scale, 0f, 20f * scale), state.Pivot);
    }

    [Fact]
    public void ZUp_FlyWorldUpKeys_MoveAlongZ()
    {
        var navigation = new ViewportCameraNavigation();
        var state = new ViewportCameraState(new Vector3(1f, 2f, 3f), 10f, 0.9f, 0.3f, ViewportUpAxis.Z);

        Step(navigation, ref state, ViewportMouseButtons.Right);
        Step(navigation, ref state, ViewportMouseButtons.Right, keys: ViewportNavigationKeys.WorldUp);

        AssertVector(new Vector3(1f, 2f, 3f + navigation.FlySpeed * 0.1f), state.Pivot);

        Step(navigation, ref state, ViewportMouseButtons.Right, keys: ViewportNavigationKeys.WorldDown);

        AssertVector(new Vector3(1f, 2f, 3f), state.Pivot);
    }

    [Fact]
    public void YUp_FlyWorldUpKeys_MoveAlongY()
    {
        var navigation = new ViewportCameraNavigation();
        var state = new ViewportCameraState(new Vector3(1f, 2f, 3f), 10f, 0.9f, 0.3f);

        Step(navigation, ref state, ViewportMouseButtons.Right);
        Step(navigation, ref state, ViewportMouseButtons.Right, keys: ViewportNavigationKeys.WorldUp);

        AssertVector(new Vector3(1f, 2f + navigation.FlySpeed * 0.1f, 3f), state.Pivot);
    }

    [Theory]
    [InlineData(ViewportUpAxis.Y)]
    [InlineData(ViewportUpAxis.Z)]
    public void DraggingRight_TurnsTheViewToTheRight(ViewportUpAxis upAxis)
    {
        var navigation = new ViewportCameraNavigation();
        var state = new ViewportCameraState(Vector3.Zero, 10f, 0f, 0f, upAxis);
        Vector3 right = ViewportCameraNavigation.ComputeRight(0f, upAxis);
        Vector3 up = ViewportCameraNavigation.GetUpVector(upAxis);
        float heightBefore = Vector3.Dot(state.Forward, up);

        Step(navigation, ref state, ViewportMouseButtons.Right);
        Step(navigation, ref state, ViewportMouseButtons.Right, dx: 40f);

        Vector3 turned = state.Forward;
        Assert.True(Vector3.Dot(turned, right) > 0.1f);
        Assert.Equal(heightBefore, Vector3.Dot(turned, up), Tolerance);
    }

    [Fact]
    public void ZUp_ApplyTo_PosesTheCameraAtTheEye()
    {
        var (camera, orbit) = CreateOrbitCamera();
        var state = new ViewportCameraState(new Vector3(1f, 2f, 3f), 10f, 0.3f, -0.2f, ViewportUpAxis.Z);

        state.ApplyTo(orbit);

        Assert.Equal(ViewportUpAxis.Z, orbit.UpAxis);
        AssertVector(state.Eye, camera.LocalPosition);
        AssertVector(state.Forward, orbit.Direction);
        AssertVector(state.Forward, Vector3.Transform(Vector3.Forward, camera.LocalOrientation));
        Assert.True(Vector3.Transform(Vector3.Up, camera.LocalOrientation).Z > 0f);
    }

    [Fact]
    public void ZUp_From_ReadsTheUpAxisOfTheOrbit()
    {
        var (_, orbit) = CreateOrbitCamera();
        orbit.UpAxis = ViewportUpAxis.Z;

        Assert.Equal(ViewportUpAxis.Z, ViewportCameraState.From(orbit).UpAxis);
        Assert.Equal(ViewportUpAxis.Y, ViewportCameraState.From(new OrbitCameraComponent()).UpAxis);
    }

    [Fact]
    public void ZUp_SetCamera_ThenReadingThePoseGivesTheSamePosition()
    {
        var (camera, orbit) = CreateOrbitCamera();
        orbit.UpAxis = ViewportUpAxis.Z;
        var position = new Vector3(6f, -9f, 4f);
        var target = new Vector3(1f, 2f, 0.5f);

        orbit.SetCamera(position, target);

        AssertVector(position, camera.LocalPosition);
        AssertVector(Vector3.Normalize(target - position), Vector3.Transform(Vector3.Forward, camera.LocalOrientation));
        AssertVector(position, ViewportCameraState.From(orbit).Eye);
        AssertVector(target, orbit.Target);
    }

    [Fact]
    public void ZUp_SetCamera_StraightAbove_LooksDown()
    {
        var (camera, orbit) = CreateOrbitCamera();
        orbit.UpAxis = ViewportUpAxis.Z;

        orbit.SetCamera(new Vector3(0f, 0f, 10f), Vector3.Zero);

        AssertVector(-Vector3.UnitZ, Vector3.Transform(Vector3.Forward, camera.LocalOrientation));
    }

    [Fact]
    public void ZUp_NegativeDistance_LooksBackAtTheTargetWithoutRoll()
    {
        var (camera, orbit) = CreateOrbitCamera();
        orbit.UpAxis = ViewportUpAxis.Z;
        orbit.Target = new Vector3(1f, 2f, 3f);
        orbit.Yaw = 0.8f;
        orbit.Pitch = 0.45f;
        orbit.Distance = -6f;

        AssertVector(-orbit.Direction, Vector3.Transform(Vector3.Forward, camera.LocalOrientation));
        Assert.True(Vector3.Transform(Vector3.Up, camera.LocalOrientation).Z > 0f);
        AssertVector(orbit.Target + orbit.Direction * 6f, camera.LocalPosition);
    }

    [Fact]
    public void Clone_KeepsTheUpAxis()
    {
        var orbit = new OrbitCameraComponent { UpAxis = ViewportUpAxis.Z };

        OrbitCameraComponent clone = orbit.Clone();

        Assert.Equal(ViewportUpAxis.Z, clone.UpAxis);
    }
}
