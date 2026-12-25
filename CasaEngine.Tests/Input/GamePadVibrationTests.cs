using CasaEngine.Engine.Input;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Input;

/// <summary>The rumble of the pads while a debug tool pauses the game.</summary>
public class GamePadVibrationTests
{
    private static (GamePad Pad, List<(float Left, float Right)> Output) NewPad()
    {
        var output = new List<(float, float)>();
        var pad = new GamePad(PlayerIndex.One) { VibrationOutput = (_, left, right) => output.Add((left, right)) };
        return (pad, output);
    }

    [Fact]
    public void Suspended_TheMotorsStopAndTakeBackWhatTheGameAskedLast()
    {
        var (pad, output) = NewPad();
        pad.SetVibration(0.5f, 0.25f);

        pad.SetVibrationSuspended(true);
        pad.SetVibration(1f, 0.75f);
        pad.SetVibrationSuspended(true);
        pad.SetVibrationSuspended(false);

        Assert.Equal([(0.5f, 0.25f), (0f, 0f), (1f, 0.75f)], output);
    }

    [Fact]
    public void APadThatDoesNotVibrate_IsLeftAlone()
    {
        var (pad, output) = NewPad();

        pad.SetVibrationSuspended(true);
        pad.SetVibrationSuspended(false);

        Assert.Empty(output);
    }

    [Fact]
    public void ForgottenByTheEndOfASession_NothingStartsAgain()
    {
        var (pad, output) = NewPad();
        pad.SetVibration(0.5f, 0.5f);
        pad.SetVibrationSuspended(true);

        pad.ForgetVibration();
        pad.SetVibrationSuspended(false);

        Assert.Equal([(0.5f, 0.5f), (0f, 0f)], output);
    }
}
