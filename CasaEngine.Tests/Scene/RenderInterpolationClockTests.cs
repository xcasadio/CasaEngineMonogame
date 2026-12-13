using CasaEngine.Core.Math;
using CasaEngine.Framework.Scene.Interpolation;
using Xunit;

namespace CasaEngine.Tests.Scene;

/// <summary>The render interpolation clock of ADR-0317: steps validated by the owner, alpha over the measured interval.</summary>
public class RenderInterpolationClockTests
{
    private const double Frame = 1d / 60d;

    [Fact]
    public void Alpha_IsOneBeforeAnyStepAndWhenDisabled()
    {
        var clock = new RenderInterpolationClock(1d / 15d);
        Assert.Equal(1f, clock.Alpha);

        clock.Commit();
        clock.Advance(Frame);
        Assert.True(clock.Alpha < 1f);

        clock.IsEnabled = false;
        Assert.Equal(1f, clock.Alpha);
    }

    [Fact]
    public void Alpha_StepsEveryFourFrames_GivesZeroThenQuarters()
    {
        var clock = new RenderInterpolationClock(4d * Frame);
        var alphas = new List<float>();
        for (int frame = 0; frame < 16; frame++)
        {
            clock.Advance(Frame);
            if (frame % 4 == 0)
            {
                clock.Commit();
            }

            if (frame >= 8)
            {
                alphas.Add(clock.Alpha);
            }
        }

        float[] expected = [0f, 0.25f, 0.5f, 0.75f, 0f, 0.25f, 0.5f, 0.75f];
        Assert.Equal(expected.Length, alphas.Count);
        for (int index = 0; index < expected.Length; index++)
        {
            Assert.Equal(expected[index], alphas[index], 4);
        }
    }

    [Fact]
    public void Alpha_OneStepInTwoCommitted_MeasuresTheDoubleIntervalAndStaysContinuous()
    {
        // A logic whose cycle runs one step in two: a step every 4 frames, a commit every 8.
        var clock = new RenderInterpolationClock(2d * Frame);
        float previous = -1f;
        for (int frame = 0; frame < 40; frame++)
        {
            clock.Advance(Frame);
            if (frame % 8 == 0)
            {
                clock.Commit();
                previous = -1f;
            }

            if (frame >= 16)
            {
                Assert.Equal(8d * Frame, clock.IntervalSeconds, 9);
                Assert.Equal((frame % 8) / 8f, clock.Alpha, 4);
                Assert.True(clock.Alpha > previous);
                previous = clock.Alpha;
            }
        }
    }

    [Fact]
    public void Alpha_TimeThatDoesNotAdvance_IsFrozen()
    {
        var clock = new RenderInterpolationClock(4d * Frame);
        clock.Commit();
        clock.Advance(4d * Frame);
        clock.Commit();
        clock.Advance(Frame);
        float alpha = clock.Alpha;

        clock.Advance(0d);
        clock.Advance(-1d);

        Assert.Equal(alpha, clock.Alpha);
    }

    [Fact]
    public void Commit_TwiceAtTheSameInstant_KeepsTheFirstIntervalAndThePreviousState()
    {
        var clock = new RenderInterpolationClock(4d * Frame);
        var target = new RecordingTarget();
        clock.Attach(target);

        clock.Commit();
        clock.Advance(4d * Frame);
        clock.Commit();
        clock.Commit();

        Assert.Equal(4d * Frame, clock.IntervalSeconds, 9);
        Assert.Equal(new[] { false, false, true }, target.KeepPrevious.ToArray());
    }

    [Fact]
    public void Commit_DatedByTheLateOfAFixedStep_DrawsALinearMotionUnderVariableFrames()
    {
        // 30 steps per second under frames around 144 Hz: a value equal to the time of its step is drawn one step late, and
        // so linear in time, only if each step is dated at its own time.
        const double step = 1d / 30d;
        var clock = new RenderInterpolationClock(step);
        double accumulator = 0d;
        double frameEnd = 0d;
        double previousValue = 0d;
        double currentValue = 0d;
        int steps = 0;

        for (int frame = 0; frame < 600; frame++)
        {
            double delta = (1d / 144d) * (frame % 3 == 0 ? 1.13d : frame % 3 == 1 ? 0.91d : 0.96d);
            frameEnd += delta;
            clock.Advance(delta);
            accumulator += delta;
            while (accumulator >= step)
            {
                accumulator -= step;
                steps++;
                previousValue = currentValue;
                currentValue = steps * step;
                clock.Commit(accumulator);
            }

            if (steps >= 3)
            {
                double drawn = previousValue + (currentValue - previousValue) * clock.Alpha;
                Assert.Equal(frameEnd - step, drawn, 1e-4 * step);
            }
        }
    }

    [Fact]
    public void Commit_WhileARenderScopeIsOpen_Throws()
    {
        var clock = new RenderInterpolationClock(Frame);
        clock.OpenRenderScope();
        try
        {
            Assert.True(clock.IsRenderScopeOpen);
            Assert.Throws<InvalidOperationException>(() => clock.Commit());
        }
        finally
        {
            clock.CloseRenderScope();
        }

        Assert.False(clock.IsRenderScopeOpen);
        Assert.False(TransformWriteGuard.IsScopeOpen);
    }

    [Fact]
    public void World_AdvancesItsClocksWithItsUpdatesUnlessTheOwnerDoes()
    {
        var world = new CasaEngine.Framework.Scene.World.World();
        var advanced = world.RuntimeSystems.CreateRenderInterpolationClock(Frame);
        var manual = world.RuntimeSystems.CreateRenderInterpolationClock(Frame);
        manual.AdvancesWithWorld = false;

        world.RuntimeSystems.Update(CasaEngine.Core.Time.FrameTime.FromElapsedTime(0.5f));

        Assert.Equal(0.5d, advanced.TimeSeconds, 6);
        Assert.Equal(0d, manual.TimeSeconds);

        world.RuntimeSystems.ReleaseRenderInterpolationClock(advanced);
        Assert.Single(world.RuntimeSystems.RenderInterpolationClocks);
        Assert.Throws<ArgumentException>(() => world.RuntimeSystems.ReleaseRenderInterpolationClock(advanced));
    }

    private sealed class RecordingTarget : IRenderInterpolated
    {
        public List<bool> KeepPrevious { get; } = [];

        public void CaptureStep(bool keepPrevious)
        {
            KeepPrevious.Add(keepPrevious);
        }
    }
}
