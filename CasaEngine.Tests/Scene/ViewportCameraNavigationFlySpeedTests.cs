using CasaEngine.Framework.Scene.Cameras;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Scene;

/// <summary>
/// Pins the fly speed tied to the pivot distance (ai-agent/tasks/editor-camera-scale-tasks.md, P1): 0 keeps the
/// fixed speed to the bit, a positive reference distance scales the fly, the wheel keeps its fine adjustment.
/// </summary>
public class ViewportCameraNavigationFlySpeedTests
{
    private const float Tolerance = 1e-3f;

    private static ViewportNavigationResult Step(
        ViewportCameraNavigation navigation,
        ref ViewportCameraState state,
        ViewportMouseButtons buttons,
        ViewportNavigationKeys keys = ViewportNavigationKeys.None,
        float wheel = 0f,
        float elapsed = 0.1f)
    {
        var input = new ViewportNavigationInput
        {
            Buttons = buttons,
            Keys = keys,
            WheelNotches = wheel,
            ElapsedSeconds = elapsed,
        };
        return navigation.Update(ref state, input);
    }

    [Fact]
    public void TheReferenceDistanceIsZeroByDefault()
    {
        Assert.Equal(0f, new ViewportCameraNavigation().FlySpeedReferenceDistance);
    }

    [Theory]
    [InlineData(10f)]
    [InlineData(3f)]
    [InlineData(3000f)]
    public void WithoutAReferenceDistance_TheFlyIsTheFixedSpeed_ToTheBit(float distance)
    {
        var navigation = new ViewportCameraNavigation { FlySpeed = 7.3f };
        var state = new ViewportCameraState(new Vector3(1f, 2f, 3f), distance, 0.3f, -0.2f);
        var expectedDirection = ViewportCameraNavigation.ComputeForward(0.3f, -0.2f);

        Step(navigation, ref state, ViewportMouseButtons.Right, ViewportNavigationKeys.Forward, elapsed: 0.016f);

        Vector3 expected = new Vector3(1f, 2f, 3f) + Vector3.Normalize(expectedDirection) * (7.3f * 0.016f);
        Assert.Equal(expected.X, state.Pivot.X, 6);
        Assert.Equal(expected.Y, state.Pivot.Y, 6);
        Assert.Equal(expected.Z, state.Pivot.Z, 6);
    }

    [Fact]
    public void WithoutAReferenceDistance_TheMoveIsTheSameWhateverTheDistance()
    {
        var navigation = new ViewportCameraNavigation();
        var near = new ViewportCameraState(Vector3.Zero, 10f, 0.4f, 0.1f);
        var far = new ViewportCameraState(Vector3.Zero, 5000f, 0.4f, 0.1f);

        Step(navigation, ref near, ViewportMouseButtons.Right, ViewportNavigationKeys.Forward | ViewportNavigationKeys.Right);
        Step(navigation, ref far, ViewportMouseButtons.Right, ViewportNavigationKeys.Forward | ViewportNavigationKeys.Right);

        Assert.Equal(near.Pivot, far.Pivot);
    }

    [Fact]
    public void AtTheReferenceDistance_TheFlyKeepsTheFixedSpeed()
    {
        var scaled = new ViewportCameraNavigation { FlySpeedReferenceDistance = 10f };
        var fixedSpeed = new ViewportCameraNavigation();
        var scaledState = new ViewportCameraState(Vector3.Zero, 10f, 0.4f, 0.1f);
        var fixedState = scaledState;

        Step(scaled, ref scaledState, ViewportMouseButtons.Right, ViewportNavigationKeys.Forward);
        Step(fixedSpeed, ref fixedState, ViewportMouseButtons.Right, ViewportNavigationKeys.Forward);

        Assert.Equal(fixedState.Pivot, scaledState.Pivot);
    }

    [Fact]
    public void FarFromThePivot_TheFlyIsProportionalToTheDistance()
    {
        var navigation = new ViewportCameraNavigation { FlySpeedReferenceDistance = 10f };
        var state = new ViewportCameraState(Vector3.Zero, 3000f, 0f, 0f);

        Step(navigation, ref state, ViewportMouseButtons.Right, ViewportNavigationKeys.Forward);

        // 10 units per second at the reference distance, times 300, for 0.1 second.
        Assert.Equal(0f, state.Pivot.X, Tolerance);
        Assert.Equal(0f, state.Pivot.Y, Tolerance);
        Assert.Equal(-300f, state.Pivot.Z, Tolerance);
    }

    [Fact]
    public void CloseToThePivot_TheFlyIsSlower()
    {
        var navigation = new ViewportCameraNavigation { FlySpeedReferenceDistance = 10f };
        var state = new ViewportCameraState(Vector3.Zero, 1f, 0f, 0f);

        Step(navigation, ref state, ViewportMouseButtons.Right, ViewportNavigationKeys.Forward);

        Assert.Equal(-0.1f, state.Pivot.Z, Tolerance);
    }

    [Fact]
    public void TheFly_DoesNotChangeTheDistance()
    {
        var navigation = new ViewportCameraNavigation { FlySpeedReferenceDistance = 10f };
        var state = new ViewportCameraState(Vector3.Zero, 3000f, 0.2f, 0.3f);

        Step(navigation, ref state, ViewportMouseButtons.Right, ViewportNavigationKeys.Forward | ViewportNavigationKeys.WorldUp);

        Assert.Equal(3000f, state.Distance);
    }

    [Fact]
    public void RightHeldWheel_StillChangesTheFlySpeedWithinItsBounds()
    {
        var navigation = new ViewportCameraNavigation { FlySpeedReferenceDistance = 10f };
        var state = new ViewportCameraState(Vector3.Zero, 3000f, 0f, 0f);
        ViewportCameraState before = state;

        Step(navigation, ref state, ViewportMouseButtons.Right, wheel: 2f);
        Assert.Equal(before, state);
        Assert.Equal(10f * 1.25f * 1.25f, navigation.FlySpeed, Tolerance);

        Step(navigation, ref state, ViewportMouseButtons.Right, wheel: 1000f);
        Assert.Equal(navigation.MaxFlySpeed, navigation.FlySpeed);

        Step(navigation, ref state, ViewportMouseButtons.Right, wheel: -2000f);
        Assert.Equal(navigation.MinFlySpeed, navigation.FlySpeed);
    }

    [Theory]
    [InlineData(-1f)]
    [InlineData(-0.001f)]
    [InlineData(float.NaN)]
    public void ANegativeOrNaNReferenceDistance_IsRefused(float value)
    {
        var navigation = new ViewportCameraNavigation { FlySpeedReferenceDistance = 10f };

        Assert.Throws<ArgumentOutOfRangeException>(() => navigation.FlySpeedReferenceDistance = value);
        Assert.Equal(10f, navigation.FlySpeedReferenceDistance);
    }

    [Fact]
    public void ZeroIsAccepted_AndGoesBackToTheFixedSpeed()
    {
        var navigation = new ViewportCameraNavigation { FlySpeedReferenceDistance = 10f };
        navigation.FlySpeedReferenceDistance = 0f;
        var state = new ViewportCameraState(Vector3.Zero, 3000f, 0f, 0f);

        Step(navigation, ref state, ViewportMouseButtons.Right, ViewportNavigationKeys.Forward);

        Assert.Equal(-1f, state.Pivot.Z, Tolerance);
    }
}
