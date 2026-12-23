using CasaEngine.Framework.Cutscenes;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>
/// <see cref="CutsceneDirector.StepsFor"/> with the tolerance of the seconds-only durations (ADR-0392 D7): a duration of N steps
/// written as the float N / R gives back N steps up to 3 000 000 steps at every rate, and up to a measured bound that depends
/// on the rate; just above that bound it can give one step fewer, never more. Before, the bound was 25 613 steps at 25 and 50
/// per second, and one step more just above it.
/// </summary>
public sealed class StepsForPrecisionTests
{
    [Theory]
    [InlineData(15, 3731367)]
    [InlineData(24, 3665821)]
    [InlineData(25, 3403682)]
    [InlineData(30, 3731367)]
    [InlineData(50, 3403682)]
    [InlineData(60, 3731367)]
    public void AFloatDurationOfNSteps_GivesNSteps_UpToTheBoundOfItsRate_AndOneFewerJustAbove(int rate, int lastExact)
    {
        CutsceneDirector director = new World().RuntimeSystems.CreateCutsceneDirector(rate);

        Assert.Equal(3000000, director.StepsFor(FloatSeconds(3000000, rate)));
        Assert.Equal(lastExact, director.StepsFor(FloatSeconds(lastExact, rate)));
        Assert.Equal(lastExact, director.StepsFor(FloatSeconds(lastExact + 1, rate)));
    }

    [Theory]
    [InlineData(15)]
    [InlineData(24)]
    [InlineData(25)]
    [InlineData(30)]
    [InlineData(50)]
    [InlineData(60)]
    public void EveryFloatDurationUpToThreeMillionSteps_GivesItsSteps(int rate)
    {
        CutsceneDirector director = new World().RuntimeSystems.CreateCutsceneDirector(rate);

        for (int steps = 1; steps <= 3000000; steps++)
        {
            int actual = director.StepsFor(FloatSeconds(steps, rate));
            if (actual != steps)
            {
                Assert.Fail($"{steps} steps at {rate} per second gave {actual}.");
            }
        }
    }

    [Theory]
    [InlineData(15)]
    [InlineData(60)]
    public void ADoubleDurationOfNSteps_GivesNSteps(int rate)
    {
        CutsceneDirector director = new World().RuntimeSystems.CreateCutsceneDirector(rate);

        Assert.Equal(1, director.StepsFor(1d / rate));
        Assert.Equal(10, director.StepsFor(10d / rate));
        Assert.Equal(25614, director.StepsFor(25614d / rate));
        Assert.Equal(3000000, director.StepsFor(3000000d / rate));
    }

    [Theory]
    [InlineData(15)]
    [InlineData(60)]
    public void ADurationJustAboveAStep_LastsTheNextStep(int rate)
    {
        CutsceneDirector director = new World().RuntimeSystems.CreateCutsceneDirector(rate);

        Assert.Equal(11, director.StepsFor(10.01d / rate));
        Assert.Equal(10, director.StepsFor(10.0005d / rate));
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
