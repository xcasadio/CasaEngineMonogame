using CasaEngine.Framework.Cutscenes;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>The transition laws and the look-at orientation of the camera shots (pure logic).</summary>
public sealed class CameraShotBlendTests
{
    private static readonly Vector3 Start = new(0f, 0f, 0f);
    private static readonly Vector3 End = new(10f, -4f, 2f);

    [Fact]
    public void EaseWeight_IsExactAtBounds_AndHalfAtMiddle()
    {
        Assert.Equal(0f, CameraShotBlend.EaseWeight(0f));
        Assert.Equal(1f, CameraShotBlend.EaseWeight(1f));
        Assert.Equal(0f, CameraShotBlend.EaseWeight(-3f));
        Assert.Equal(1f, CameraShotBlend.EaseWeight(7f));
        Assert.Equal(0.5f, CameraShotBlend.EaseWeight(0.5f), 5);
        Assert.True(CameraShotBlend.EaseWeight(0.1f) < 0.1f);
    }

    [Fact]
    public void Timed_Cut_IsTheTargetAtOnce()
    {
        Vector3 value = CameraShotBlend.Timed(CameraShotCurve.Cut, Start, End, 0f, 5f, out bool finished);
        Assert.True(finished);
        Assert.Equal(End, value);
    }

    [Fact]
    public void Timed_Linear_InterpolatesAndEndsExactly()
    {
        Vector3 half = CameraShotBlend.Timed(CameraShotCurve.Linear, Start, End, 1f, 2f, out bool finished);
        Assert.False(finished);
        Assert.Equal(new Vector3(5f, -2f, 1f), half);

        Vector3 atStart = CameraShotBlend.Timed(CameraShotCurve.Linear, Start, End, 0f, 2f, out finished);
        Assert.False(finished);
        Assert.Equal(Start, atStart);

        Vector3 atEnd = CameraShotBlend.Timed(CameraShotCurve.Linear, Start, End, 2f, 2f, out finished);
        Assert.True(finished);
        Assert.Equal(End, atEnd);
    }

    [Fact]
    public void Timed_Ease_IsSlowAtStart_HalfAtMiddle_AndExactAtEnd()
    {
        Vector3 early = CameraShotBlend.Timed(CameraShotCurve.Ease, Start, End, 0.2f, 2f, out _);
        Assert.True(early.X < 1f);
        Vector3 middle = CameraShotBlend.Timed(CameraShotCurve.Ease, Start, End, 1f, 2f, out bool finished);
        Assert.False(finished);
        Assert.Equal(5f, middle.X, 4);
        Vector3 end = CameraShotBlend.Timed(CameraShotCurve.Ease, Start, End, 3f, 2f, out finished);
        Assert.True(finished);
        Assert.Equal(End, end);
    }

    [Fact]
    public void Timed_ZeroDuration_EndsAtOnce()
    {
        Vector3 value = CameraShotBlend.Timed(CameraShotCurve.Linear, Start, End, 0f, 0f, out bool finished);
        Assert.True(finished);
        Assert.Equal(End, value);
    }

    [Fact]
    public void Damp_OneHalfLifeStep_HalvesTheGapExactly()
    {
        Vector3 value = CameraShotBlend.Damp(End, Start, 0.5f, 0.5f, 0.001f, out bool finished);
        Assert.False(finished);
        Assert.Equal(End * 0.5f, value);

        Vector3 second = CameraShotBlend.Damp(value, Start, 0.5f, 0.5f, 0.001f, out _);
        Assert.Equal(End * 0.25f, second);
    }

    [Fact]
    public void Damp_TwoHalfSteps_EqualOneFullStep()
    {
        Vector3 half = CameraShotBlend.Damp(End, Start, 0.25f, 1f, 0.0001f, out _);
        Vector3 twice = CameraShotBlend.Damp(half, Start, 0.25f, 1f, 0.0001f, out _);
        Vector3 once = CameraShotBlend.Damp(End, Start, 0.5f, 1f, 0.0001f, out _);
        Assert.True(Vector3.Distance(once, twice) < 1e-4f);
    }

    [Fact]
    public void Damp_LandsExactlyOnTheTarget_UnderTolerance()
    {
        Vector3 target = new(1f, 1f, 1f);
        Vector3 current = target + new Vector3(0.0015f, 0f, 0f);
        Vector3 value = CameraShotBlend.Damp(current, target, 1f, 1f, 0.001f, out bool finished);
        Assert.True(finished);
        Assert.Equal(target, value);

        int steps = 0;
        current = Start;
        finished = false;
        while (!finished && steps < 1000)
        {
            current = CameraShotBlend.Damp(current, End, 1f, 1f, 0.001f, out finished);
            steps++;
        }

        Assert.True(finished);
        Assert.Equal(End, current);
    }

    [Fact]
    public void Damp_FollowsAMovingTarget()
    {
        Vector3 value = CameraShotBlend.Damp(Start, End, 1f, 1f, 0.001f, out _);
        Assert.Equal(End * 0.5f, value);
        Vector3 moved = End + new Vector3(10f, 0f, 0f);
        Vector3 next = CameraShotBlend.Damp(value, moved, 1f, 1f, 0.001f, out _);
        Assert.Equal(moved - (moved - value) * 0.5f, next);
    }

    [Fact]
    public void Damp_NonPositiveHalfLife_LandsAtOnce()
    {
        Vector3 value = CameraShotBlend.Damp(Start, End, 0.1f, 0f, 0.001f, out bool finished);
        Assert.True(finished);
        Assert.Equal(End, value);
    }

    [Fact]
    public void TryLookAt_MatchesTheForwardDirection_WithoutRoll()
    {
        Vector3 eye = new(1f, 2f, 3f);
        Vector3 target = new(1f, 2f, -7f);
        Assert.True(CameraShotBlend.TryLookAt(eye, target, Vector3.Up, out Quaternion orientation));
        Vector3 forward = Vector3.Transform(Vector3.Forward, orientation);
        Vector3 right = Vector3.Transform(Vector3.Right, orientation);
        Assert.True(Vector3.Distance(forward, new Vector3(0f, 0f, -1f)) < 1e-5f);
        Assert.True(MathF.Abs(right.Y) < 1e-5f);

        Assert.True(CameraShotBlend.TryLookAt(Vector3.Zero, new Vector3(5f, 3f, 5f), Vector3.Up, out orientation));
        forward = Vector3.Transform(Vector3.Forward, orientation);
        Assert.True(Vector3.Distance(forward, Vector3.Normalize(new Vector3(5f, 3f, 5f))) < 1e-5f);
    }

    [Fact]
    public void TryLookAt_HonoursAGivenUp()
    {
        Assert.True(CameraShotBlend.TryLookAt(Vector3.Zero, new Vector3(10f, 0f, 0f), Vector3.Forward, out Quaternion orientation));
        Vector3 up = Vector3.Transform(Vector3.Up, orientation);
        Assert.True(Vector3.Distance(up, Vector3.Forward) < 1e-5f);
    }

    [Fact]
    public void TryLookAt_DegenerateCases_ReturnFalse()
    {
        Vector3 eye = new(1f, 1f, 1f);
        Assert.False(CameraShotBlend.TryLookAt(eye, eye, Vector3.Up, out Quaternion orientation));
        Assert.Equal(Quaternion.Identity, orientation);
        Assert.False(CameraShotBlend.TryLookAt(eye, eye + new Vector3(0f, 5f, 0f), Vector3.Up, out _));
        Assert.False(CameraShotBlend.TryLookAt(eye, eye - new Vector3(0f, 5f, 0f), Vector3.Up, out _));
        Assert.False(CameraShotBlend.TryLookAt(eye, new Vector3(float.NaN, 0f, 0f), Vector3.Up, out _));
        Assert.False(CameraShotBlend.TryLookAt(eye, eye + Vector3.Right, Vector3.Zero, out _));
    }

    [Theory]
    [InlineData(float.NaN, 1f, 0f)]
    [InlineData(0f, float.PositiveInfinity, 0f)]
    [InlineData(0f, 1f, float.NegativeInfinity)]
    public void TryLookAt_ANonFiniteUp_IsDegenerate(float x, float y, float z)
    {
        Assert.False(CameraShotBlend.TryLookAt(Vector3.Zero, new Vector3(5f, 0f, 0f), new Vector3(x, y, z), out Quaternion orientation));
        Assert.Equal(Quaternion.Identity, orientation);
    }
}
