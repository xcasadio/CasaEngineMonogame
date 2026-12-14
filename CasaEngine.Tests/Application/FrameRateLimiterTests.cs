using CasaEngine.Framework.Application;
using Xunit;

namespace CasaEngine.Tests.Application;

/// <summary>
/// The frame rate cap of a variable step (ADR-0322, P6 (a)), on a clock of 1 000 000 ticks per second that the limiter
/// advances by sleeping (1 ms, or more when the clock says so) or yielding (10 µs).
/// </summary>
public class FrameRateLimiterTests
{
    private sealed class FakeClock : FrameRateLimiter.IClock
    {
        public long Frequency => 1_000_000;

        public long Timestamp { get; set; }

        public long SleepTicks { get; set; } = 1_000;

        public int Sleeps { get; private set; }

        public int Yields { get; private set; }

        public void Sleep()
        {
            Sleeps++;
            Timestamp += SleepTicks;
        }

        public void Yield()
        {
            Yields++;
            Timestamp += 10;
        }
    }

    [Fact]
    public void WithoutACap_ItNeverWaits()
    {
        var clock = new FakeClock();
        var limiter = new FrameRateLimiter(clock);

        for (var i = 0; i < 10; i++)
        {
            limiter.EndFrame();
        }

        Assert.Equal(0, clock.Timestamp);
        Assert.Equal(0d, limiter.MaxFramesPerSecond);
    }

    [Fact]
    public void FastFrames_AreHeldToTheCap_SleepingThenYieldingForTheLastTwoMilliseconds()
    {
        var clock = new FakeClock();
        var limiter = new FrameRateLimiter(clock);
        limiter.SetMaxFramesPerSecond(100d);

        // The first frame starts the count; then each frame takes 1 ms and waits for the rest of its 10 ms.
        limiter.EndFrame();
        long start = clock.Timestamp;
        for (var i = 0; i < 50; i++)
        {
            clock.Timestamp += 1_000;
            int sleeps = clock.Sleeps;
            int yields = clock.Yields;
            limiter.EndFrame();
            Assert.InRange(clock.Timestamp - start - (i + 1) * 10_000, 0, 10);
            Assert.Equal(8, clock.Sleeps - sleeps); // 9 ms left: a sleep while 2 ms or more remain, as the fixed step of the game
            Assert.True(clock.Yields - yields > 0);
        }
    }

    [Fact]
    public void ALateWake_IsMadeUpByTheNextFrame_SoTheAverageIsTheCap()
    {
        // Sleeps of 3 ms and frames of 1.5 ms: 8.5 ms to wait, two sleeps leave 2.5 ms, the third wakes 0.5 ms late.
        var clock = new FakeClock { SleepTicks = 3_000 };
        var limiter = new FrameRateLimiter(clock);
        limiter.SetMaxFramesPerSecond(100d);
        limiter.EndFrame();
        long start = clock.Timestamp;
        long previous = start;
        var lateWakes = 0;
        var shortFrames = 0;

        for (var i = 1; i <= 100; i++)
        {
            clock.Timestamp += 1_500;
            limiter.EndFrame();
            if (clock.Timestamp - start > i * 10_000)
            {
                lateWakes++;
            }

            if (clock.Timestamp - previous < 10_000)
            {
                shortFrames++;
            }

            // Never more than a sleep past the deadline of frame i: the deadlines do not drift with the late wakes.
            Assert.InRange(clock.Timestamp - start, i * 10_000, i * 10_000 + 3_000);
            previous = clock.Timestamp;
        }

        Assert.True(lateWakes > 0, "No wake was late: the test does not test it.");
        Assert.True(shortFrames > 0, "No frame was shorter than the cap: a late wake was not made up.");
    }

    [Fact]
    public void AFrameLateByLessThanAFrame_DoesNotWait_AndTheNextOneCatchesUp()
    {
        var clock = new FakeClock();
        var limiter = new FrameRateLimiter(clock);
        limiter.SetMaxFramesPerSecond(100d);
        limiter.EndFrame();

        clock.Timestamp += 15_000; // 5 ms past its 10 ms deadline
        limiter.EndFrame();
        Assert.Equal(15_000, clock.Timestamp);

        clock.Timestamp += 1_000; // the next deadline is at 20 ms
        limiter.EndFrame();
        Assert.InRange(clock.Timestamp, 20_000, 20_010);
    }

    [Fact]
    public void AFrameLateByMoreThanAFrame_StartsTheCountAgain_WithoutRushingTheNext()
    {
        var clock = new FakeClock();
        var limiter = new FrameRateLimiter(clock);
        limiter.SetMaxFramesPerSecond(100d);
        limiter.EndFrame();

        clock.Timestamp += 100_000; // a frame of 100 ms
        limiter.EndFrame();
        Assert.Equal(100_000, clock.Timestamp);

        clock.Timestamp += 1_000;
        limiter.EndFrame();
        Assert.InRange(clock.Timestamp, 110_000, 110_010);
    }

    [Fact]
    public void ANewCap_StartsItsCountAtTheNextFrame_AndZeroStopsWaiting()
    {
        var clock = new FakeClock();
        var limiter = new FrameRateLimiter(clock);
        limiter.SetMaxFramesPerSecond(100d);
        limiter.EndFrame();
        clock.Timestamp += 1_000;
        limiter.EndFrame();
        long afterFirstCap = clock.Timestamp;

        limiter.SetMaxFramesPerSecond(50d);
        limiter.EndFrame();
        Assert.Equal(afterFirstCap, clock.Timestamp);
        clock.Timestamp += 1_000;
        limiter.EndFrame();
        Assert.InRange(clock.Timestamp - afterFirstCap, 20_000, 20_010);

        limiter.SetMaxFramesPerSecond(0d);
        long beforeNoCap = clock.Timestamp;
        limiter.EndFrame();
        limiter.EndFrame();
        Assert.Equal(beforeNoCap, clock.Timestamp);
    }

    [Theory]
    [InlineData(-1d)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void AnInvalidCap_IsRefused(double cap)
        => Assert.Throws<ArgumentOutOfRangeException>(() => new FrameRateLimiter(new FakeClock()).SetMaxFramesPerSecond(cap));

    [Fact]
    public void EndFrame_AllocatesNothing()
    {
        var clock = new FakeClock();
        var limiter = new FrameRateLimiter(clock);
        limiter.SetMaxFramesPerSecond(120d);
        limiter.EndFrame();
        limiter.EndFrame();

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 100; i++)
        {
            clock.Timestamp += 500;
            limiter.EndFrame();
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}
