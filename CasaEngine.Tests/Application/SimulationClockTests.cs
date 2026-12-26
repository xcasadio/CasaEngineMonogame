using CasaEngine.Framework.Application;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Application;

/// <summary>The four states of the simulation clock (design D2 of add-debug-tools-foundation).</summary>
public class SimulationClockTests
{
    private const float Step = 1f / 60f;

    // A step is the fixed step rounded up to the tick: one frame of MonoGame at 60 Hz.
    private static readonly TimeSpan Fixed = TimeSpan.FromTicks(166667);

    private readonly SimulationClock _clock = new();
    private TimeSpan _realTotal;

    /// <summary>A frame of the game of MonoGame, whose total time includes the elapsed one.</summary>
    private GameTime Real(double milliseconds = 20)
    {
        var elapsed = TimeSpan.FromMilliseconds(milliseconds);
        _realTotal += elapsed;
        return new GameTime(_realTotal, elapsed);
    }

    [Fact]
    public void RunningAtFullSpeed_GivesTheTimeOfMonoGameItself()
    {
        var real = Real();

        Assert.Same(real, _clock.BeginFrame(real, Step));
        Assert.False(_clock.IsFrameHalted);
        Assert.False(_clock.IsStepFrame);
        Assert.Equal(0.02f, _clock.RealElapsedSeconds, 5);
    }

    [Fact]
    public void Paused_NoTimeGoesByAndTheTotalStays()
    {
        _clock.BeginFrame(Real(), Step);
        _clock.Pause();
        Assert.True(_clock.IsNextFrameHalted);

        var frame = _clock.BeginFrame(Real(), Step);
        var next = _clock.BeginFrame(Real(), Step);

        Assert.True(_clock.IsFrameHalted);
        Assert.Equal(TimeSpan.Zero, next.ElapsedGameTime);
        Assert.Equal(TimeSpan.FromMilliseconds(20), next.TotalGameTime);
        Assert.Equal(0.02f, _clock.RealElapsedSeconds, 5);
        Assert.Same(frame, next);
    }

    [Fact]
    public void RunningAfterAPause_GoesOnFromTheSimulatedTotalWithoutAJump()
    {
        _clock.BeginFrame(Real(), Step);
        _clock.Pause();
        _clock.BeginFrame(Real(5000), Step);
        _clock.Resume();

        var frame = _clock.BeginFrame(Real(), Step);

        Assert.Equal(TimeSpan.FromMilliseconds(20), frame.ElapsedGameTime);
        Assert.Equal(TimeSpan.FromMilliseconds(40), frame.TotalGameTime);
    }

    [Fact]
    public void Slowed_TheRealTimeIsMultiplied()
    {
        _clock.BeginFrame(Real(), Step);
        _clock.Speed = 0.25f;

        var frame = _clock.BeginFrame(Real(), Step);

        Assert.Equal(TimeSpan.FromMilliseconds(5), frame.ElapsedGameTime);
        Assert.Equal(TimeSpan.FromMilliseconds(25), frame.TotalGameTime);
        Assert.False(_clock.IsFrameHalted);
    }

    [Theory]
    [InlineData(1000d / 30d)]
    [InlineData(1000d / 144d)]
    public void AStep_LastsTheFixedStepWhateverTheFrameRate(double frameMilliseconds)
    {
        _clock.BeginFrame(Real(frameMilliseconds), Step);
        _clock.Speed = 0.5f;
        _clock.RequestSteps(2);
        Assert.True(_clock.IsPaused);
        Assert.Equal(2, _clock.PendingSteps);
        Assert.False(_clock.IsNextFrameHalted);

        var first = _clock.BeginFrame(Real(frameMilliseconds), Step);
        Assert.True(_clock.IsStepFrame);
        Assert.False(_clock.IsFrameHalted);
        Assert.Equal(Fixed, first.ElapsedGameTime);
        var total = first.TotalGameTime;

        var second = _clock.BeginFrame(Real(frameMilliseconds), Step);
        Assert.Equal(total + Fixed, second.TotalGameTime);
        Assert.Equal(0, _clock.PendingSteps);

        var third = _clock.BeginFrame(Real(frameMilliseconds), Step);
        Assert.True(_clock.IsFrameHalted);
        Assert.False(_clock.IsStepFrame);
        Assert.Equal(TimeSpan.Zero, third.ElapsedGameTime);
    }

    [Fact]
    public void AStepThatIsNotPositive_IsOneSixtiethOfASecond()
    {
        _clock.RequestSteps(1);

        Assert.Equal(Fixed, _clock.BeginFrame(Real(), 0f).ElapsedGameTime);
    }

    [Fact]
    public void Resume_DropsThePendingSteps()
    {
        _clock.RequestSteps(5);

        _clock.Resume();

        Assert.False(_clock.IsPaused);
        Assert.Equal(0, _clock.PendingSteps);
    }

    [Theory]
    [InlineData(0.04f)]
    [InlineData(1.5f)]
    [InlineData(float.NaN)]
    public void ASpeedOutOfItsBounds_IsRefused(float speed)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => _clock.Speed = speed);
        Assert.Equal(1f, _clock.Speed);
    }

    [Fact]
    public void RequestingNoStep_IsRefused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => _clock.RequestSteps(0));
        Assert.False(_clock.IsPaused);
    }

    [Fact]
    public void PausedChanged_IsRaisedOnEachChangeOnly()
    {
        int changes = 0;
        _clock.PausedChanged += () => changes++;

        _clock.Pause();
        _clock.Pause();
        _clock.RequestSteps(1);
        _clock.Resume();
        _clock.Resume();
        _clock.Pause();
        _clock.Reset();

        Assert.Equal(4, changes);
    }

    [Fact]
    public void Reset_GivesTheTimeOfMonoGameAgain()
    {
        _clock.BeginFrame(Real(), Step);
        _clock.Speed = 0.5f;
        _clock.RequestSteps(3);
        _clock.BeginFrame(Real(), Step);

        _clock.Reset();
        var real = Real();

        Assert.False(_clock.IsPaused);
        Assert.Equal(1f, _clock.Speed);
        Assert.Equal(0, _clock.PendingSteps);
        Assert.Same(real, _clock.BeginFrame(real, Step));
    }

    [Fact]
    public void TheDrawTime_IsTheRealOneUntilTheClockIsUsedThenTheSimulatedOne()
    {
        _clock.BeginFrame(Real(), Step);
        Assert.Equal(0.5f, _clock.TakeDrawElapsedSeconds(0.5f));

        _clock.Speed = 0.5f;
        _clock.BeginFrame(Real(), Step);
        _clock.BeginFrame(Real(), Step);
        Assert.Equal(0.02f, _clock.TakeDrawElapsedSeconds(0.04f), 5);

        _clock.Pause();
        _clock.BeginFrame(Real(), Step);
        Assert.Equal(0f, _clock.TakeDrawElapsedSeconds(0.02f));
    }

    [Fact]
    public void DroppingTheTimeOfAFrame_LeavesTheTotalAlone()
    {
        _clock.BeginFrame(Real(), Step);
        _clock.Speed = 0.5f;
        var frame = _clock.BeginFrame(Real(), Step);
        var total = frame.TotalGameTime;

        _clock.DropFrameTime();

        Assert.Equal(TimeSpan.Zero, frame.ElapsedGameTime);
        Assert.Equal(total, frame.TotalGameTime);
        Assert.Equal(0f, _clock.TakeDrawElapsedSeconds(0.02f));
    }

    [Fact]
    public void AFrame_AllocatesNothing()
    {
        var real = Real();
        _clock.BeginFrame(real, Step);
        _clock.Speed = 0.5f;
        _clock.BeginFrame(real, Step);

        long before = AllocationWindow.Start();
        for (int i = 0; i < 1000; i++)
        {
            _clock.BeginFrame(real, Step);
            _clock.TakeDrawElapsedSeconds(Step);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}
