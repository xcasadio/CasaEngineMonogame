using CasaEngine.Demos.Demos;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>The 2D layers demo scrolls by 60 ticks per second of elapsed time, whatever the frame rate.</summary>
public sealed class Layers2dTickClockTests
{
    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(144)]
    public void OneSecond_MakesSixtyTicksAtEveryRate(int updatesPerSecond)
    {
        var clock = new Layers2dTickClock();
        int ticks = 0;

        for (int update = 0; update < updatesPerSecond; update++)
        {
            ticks += clock.Advance(1f / updatesPerSecond);
        }

        Assert.Equal(Layers2dTickClock.TicksPerSecond, ticks);
    }

    [Fact]
    public void AVeryLongUpdate_MakesFourTicksAtMost()
    {
        var clock = new Layers2dTickClock();

        Assert.Equal(4, clock.Advance(2f));
        // The time beyond the four ticks is dropped.
        Assert.Equal(0, clock.Advance(0f));
    }

    [Fact]
    public void WithoutElapsedTime_NoTickGoesBy()
    {
        Assert.Equal(0, new Layers2dTickClock().Advance(0f));
    }
}
