using CasaEngine.Framework.Application;
using Xunit;

namespace CasaEngine.Tests.Application;

/// <summary>
/// What <c>CasaEngineGame.ApplyDisplaySettings</c> does with a rate (ADR-0349), on a fake game loop that validates its step
/// as MonoGame 3.8.5.1 does (above zero, not above <c>MaxElapsedTime</c>).
/// </summary>
public class DisplayRateControllerTests
{
    private sealed class FakeLoop : DisplayRateController.ILoop
    {
        private TimeSpan _targetElapsedTime = TimeSpan.FromTicks(166667);

        public int Writes { get; private set; }

        public bool IsFixedTimeStep { get; set; }

        public TimeSpan TargetElapsedTime
        {
            get => _targetElapsedTime;
            set
            {
                if (value <= TimeSpan.Zero || value > MaxElapsedTime)
                {
                    throw new ArgumentOutOfRangeException(nameof(value));
                }

                Writes++;
                _targetElapsedTime = value;
            }
        }

        public TimeSpan MaxElapsedTime { get; set; } = TimeSpan.FromMilliseconds(500);
    }

    private static (DisplayRateController Controller, FakeLoop Loop, FrameRateLimiter Limiter) Create()
    {
        var loop = new FakeLoop();
        var limiter = new FrameRateLimiter();
        return (new DisplayRateController(loop, limiter), loop, limiter);
    }

    [Fact]
    public void Apply_SetsTheLoop_AndTheRateReadsBackAsGiven()
    {
        var (controller, loop, limiter) = Create();
        var rate = new DisplayRateSettings(true, 60d, 75d);

        Assert.False(controller.HasRate);
        Assert.True(controller.Apply(rate));

        Assert.True(loop.IsFixedTimeStep);
        Assert.Equal(TimeSpan.FromTicks(166667), loop.TargetElapsedTime);
        Assert.Equal(rate, controller.Rate);

        // With a fixed step the cap is kept in the rate, not used by the limiter.
        Assert.Equal(75d, controller.Rate.MaxFramesPerSecond);
        Assert.Equal(0d, limiter.MaxFramesPerSecond);
    }

    [Fact]
    public void ApplyingTheSameRateAgain_ReportsNoChange_AndAnotherRateDoes()
    {
        var (controller, _, limiter) = Create();
        controller.Apply(new DisplayRateSettings(true, 60d, 75d));

        Assert.False(controller.Apply(new DisplayRateSettings(true, 60d, 75d)));
        Assert.True(controller.Apply(new DisplayRateSettings(false, 60d, 75d)));
        Assert.Equal(75d, limiter.MaxFramesPerSecond);
        Assert.False(controller.Apply(new DisplayRateSettings(false, 60d, 75d)));
        Assert.True(controller.Apply(new DisplayRateSettings(false, 120d, 75d)));
        Assert.True(controller.Apply(new DisplayRateSettings(false, 120d, 0d)));
        Assert.Equal(0d, limiter.MaxFramesPerSecond);
    }

    [Theory]
    [InlineData(1.5d, 0d)]
    [InlineData(60d, 1.5d)]
    public void ARateSlowerThanTheLongestStep_IsRefused_AndNothingChanges(double fixedStepsPerSecond, double cap)
    {
        var (controller, loop, limiter) = Create();
        var before = new DisplayRateSettings(false, 60d, 90d);
        controller.Apply(before);
        int writes = loop.Writes;

        var slow = new DisplayRateSettings(true, fixedStepsPerSecond, cap);
        Assert.False(controller.Fits(slow));
        Assert.Throws<ArgumentOutOfRangeException>(() => controller.Apply(slow));

        Assert.Equal(before, controller.Rate);
        Assert.False(loop.IsFixedTimeStep);
        Assert.Equal(writes, loop.Writes);
        Assert.Equal(90d, limiter.MaxFramesPerSecond);
    }

    [Fact]
    public void TheLongestStepItself_Fits()
    {
        var (controller, loop, _) = Create();

        Assert.True(controller.Fits(new DisplayRateSettings(true, 2d, 2d)));
        Assert.True(controller.Apply(new DisplayRateSettings(true, 2d)));
        Assert.Equal(TimeSpan.FromMilliseconds(500), loop.TargetElapsedTime);
    }

    [Fact]
    public void FittingOrDefault_KeepsARateTheLoopRuns_AndReplacesAnotherByTheDefault()
    {
        var (controller, _, _) = Create();
        var rate = new DisplayRateSettings(true, 30d, 50d);

        Assert.Equal(rate, controller.FittingOrDefault(rate, "test"));
        Assert.Equal(new DisplayRateSettings(true, DisplayRateSettings.DefaultFixedStepsPerSecond),
            controller.FittingOrDefault(new DisplayRateSettings(true, 1d), "test"));
        Assert.Equal(new DisplayRateSettings(false, DisplayRateSettings.DefaultFixedStepsPerSecond),
            controller.FittingOrDefault(new DisplayRateSettings(false, 60d, 1d), "test"));
    }
}
