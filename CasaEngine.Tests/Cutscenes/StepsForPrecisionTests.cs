using CasaEngine.Framework.Cutscenes;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>
/// Characterization of <see cref="CutsceneDirector.StepsFor"/> before the seconds-only durations: a duration of N steps written
/// as the float N / R gives back N steps up to a bound that depends on the rate, and one step more just above it, because the
/// tolerance of a thousandth of a step is smaller than the rounding of the float at that size. These are the values of today;
/// the tolerance of the seconds-only durations moves the bound to 3 000 000 steps.
/// </summary>
public sealed class StepsForPrecisionTests
{
    [Theory]
    [InlineData(15, 30727)]
    [InlineData(24, 49152)]
    [InlineData(25, 25613)]
    [InlineData(30, 30727)]
    [InlineData(50, 25613)]
    [InlineData(60, 30727)]
    public void AFloatDurationOfNSteps_GivesNSteps_UpToTheBoundOfItsRate_AndOneMoreJustAbove(int rate, int lastExact)
    {
        CutsceneDirector director = new World().RuntimeSystems.CreateCutsceneDirector(rate);

        Assert.Equal(lastExact, director.StepsFor(FloatSeconds(lastExact, rate)));
        Assert.Equal(lastExact + 2, director.StepsFor(FloatSeconds(lastExact + 1, rate)));
    }

    [Theory]
    [InlineData(15)]
    [InlineData(24)]
    [InlineData(25)]
    [InlineData(30)]
    [InlineData(50)]
    [InlineData(60)]
    public void EveryFloatDurationBelowTheSmallestBound_GivesItsSteps(int rate)
    {
        CutsceneDirector director = new World().RuntimeSystems.CreateCutsceneDirector(rate);

        for (int steps = 1; steps <= 25613; steps++)
        {
            Assert.Equal(steps, director.StepsFor(FloatSeconds(steps, rate)));
        }
    }

    [Theory]
    [InlineData(15)]
    [InlineData(60)]
    public void ADurationOfZeroOrLess_StillLastsOneStep(int rate)
    {
        CutsceneDirector director = new World().RuntimeSystems.CreateCutsceneDirector(rate);

        Assert.Equal(1, director.StepsFor(0d));
        Assert.Equal(1, director.StepsFor(-1d));
        Assert.Equal(1, director.StepsFor(0.0001d));
    }

    /// <summary>The seconds a Wait action stores for N steps at <paramref name="rate"/> steps per second: the float N / rate.</summary>
    private static float FloatSeconds(int steps, int rate) => (float)steps / rate;
}
