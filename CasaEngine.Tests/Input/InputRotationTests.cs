using CasaEngine.Framework.Input;
using Microsoft.Xna.Framework.Input;
using Xunit;
using static CasaEngine.Tests.Input.InputSequenceRig;

namespace CasaEngine.Tests.Input;

/// <summary>Rotations of the four directions (ADR-0400), each rule at 30, 60 and 144 updates per second.</summary>
public class InputRotationTests
{
    private static readonly InputSequence Spin = Rotation("Spin", InputRotationSense.Clockwise, 180, 0.4f);
    private static readonly InputSequence BackSpin = Rotation("BackSpin", InputRotationSense.CounterClockwise, 180, 0.4f);
    private static readonly InputSequence FullTurn = Rotation("FullTurn", InputRotationSense.Clockwise, 360, 1f);

    private static readonly InputSequence SpinAttack = new("SpinAttack", new[]
    {
        InputSequenceStep.Rotate(InputRotationSense.Clockwise, 180, 0.4f), InputSequenceStep.Press("Attack", 0.15f),
    });

    private static InputSequence Rotation(string name, InputRotationSense sense, int degrees, float duration)
        => new(name, new[] { InputSequenceStep.Rotate(sense, degrees, duration) });

    private static void AssertPlays(string expected, params (double, Buttons)[] changes)
    {
        var sequences = new[] { Spin, BackSpin, FullTurn, SpinAttack };
        Assert.All(Rates, rate => Assert.Equal((rate, expected), (rate, new InputSequenceRig(rate, sequences).Play(sequences.Select(sequence => sequence.Name).ToArray(), changes))));
    }

    [Fact]
    public void AHalfTurnThenAPress_CompletesTheSequence()
        => AssertPlays("Spin SpinAttack", (0, Up), (0.07, Up | Right), (0.14, Right), (0.21, Down | Right), (0.3, Down), (0.4, Down | Attack), (0.5, 0));

    [Fact]
    public void AHalfTurnThenALatePress_DoesNot()
        => AssertPlays("Spin", (0, Up), (0.07, Up | Right), (0.14, Right), (0.21, Down | Right), (0.3, Down), (0.6, Down | Attack), (0.7, 0));

    [Fact]
    public void TheOtherSense_IsAnotherRotation()
        => AssertPlays("BackSpin", (0, Up), (0.07, Up | Left), (0.14, Left), (0.21, Down | Left), (0.3, Down), (0.4, Down | Attack), (0.5, 0));

    [Fact]
    public void TurnsOf90Degrees_Count()
        => AssertPlays("Spin", (0, Up), (0.1, Right), (0.2, Down), (0.3, 0));

    [Fact]
    public void ATurnOfMoreThan90Degrees_StartsAgain()
    {
        AssertPlays("", (0, Up), (0.1, Down), (0.2, 0));
        AssertPlays("", (0, Up), (0.1, Right), (0.2, Up | Left), (0.3, Up | Right), (0.4, 0));
    }

    [Fact]
    public void AChangeOfSense_StartsAgain()
    {
        AssertPlays("", (0, Up), (0.07, Right), (0.14, Up | Right), (0.21, Right), (0.28, Down | Right), (0.35, 0));
        AssertPlays("Spin", (0, Up), (0.07, Up | Left), (0.14, Up), (0.21, Right), (0.28, Down), (0.35, 0));
    }

    [Fact]
    public void NoDirectionBetweenTwo_IsSkipped()
        => AssertPlays("Spin", (0, Up), (0.05, 0), (0.1, Right), (0.17, 0), (0.24, Down), (0.31, 0));

    [Fact]
    public void ATurnThatIsTooSlow_DoesNotCount()
        => AssertPlays("", (0, Up), (0.2, Right), (0.7, Down), (0.8, 0));

    /// <summary>The first direction may be held for long: the time starts when it is left.</summary>
    [Fact]
    public void TheTimeStarts_WhenTheFirstDirectionIsLeft()
    {
        AssertPlays("Spin", (0, Up), (1, Right), (1.2, Down), (1.3, 0));
        AssertPlays("", (0, Up), (0.1, 0), (0.6, Right), (0.7, Down), (0.8, 0));
    }

    /// <summary>A reported rotation used its turns; another one needs new turns. The full turn counts on its own.</summary>
    [Fact]
    public void AFullTurn_IsTwoHalfTurns()
        => AssertPlays("Spin Spin FullTurn", (0, Up), (0.1, Right), (0.2, Down), (0.3, Left), (0.4, Up), (0.5, 0));

    /// <summary>The press that ends the rotation is not the next step too, whether the diagonal before it is read or not.</summary>
    [Fact]
    public void ThePressThatEndsTheRotation_IsNotTheNextStep()
    {
        var spinDown = new InputSequence("SpinDown", new[] { InputSequenceStep.Rotate(InputRotationSense.Clockwise, 180, 0.4f), InputSequenceStep.Press("Down", 0.2f) });

        AssertPlaysSpinDown("", (0, Up), (0.1, Right), (0.2, Down), (0.3, 0));
        AssertPlaysSpinDown("", (0, Up), (0.1, Right), (0.15, Down | Right), (0.2, Down), (0.3, 0));
        AssertPlaysSpinDown("SpinDown", (0, Up), (0.1, Right), (0.2, Down), (0.25, 0), (0.3, Down), (0.4, 0));

        void AssertPlaysSpinDown(string expected, params (double, Buttons)[] changes)
            => Assert.All(Rates, rate => Assert.Equal((rate, expected), (rate, new InputSequenceRig(rate, spinDown).Play(new[] { "SpinDown" }, changes))));
    }

    [Fact]
    public void ARotationAlone_IsPressedForOneUpdate()
    {
        var rig = new InputSequenceRig(60, Spin);
        rig.Hold(Up, 0.05);
        rig.Hold(Right, 0.05);
        rig.Hold(Down, 1d / 60d);
        Assert.True(rig.Input.IsActionJustPressed("Spin"));
        Assert.True(rig.Input.IsActionPressed("Spin"));

        rig.Hold(Down, 1d / 60d);
        Assert.False(rig.Input.IsActionPressed("Spin"));
    }

    [Fact]
    public void TheLongestRotation_IsRecognized()
    {
        var twoTurns = Rotation("TwoTurns", InputRotationSense.Clockwise, 720, 2f);
        var rig = new InputSequenceRig(60, twoTurns);
        var circle = new[] { Up, Up | Right, Right, Down | Right, Down, Down | Left, Left, Up | Left };

        Assert.Equal("TwoTurns", rig.Play(new[] { "TwoTurns" }, Enumerable.Range(0, 17).Select(i => (i * 0.1, circle[i % 8])).ToArray()));
    }

    [Fact]
    public void Rotating_AllocatesNothing()
    {
        var rig = new InputSequenceRig(60, Spin, BackSpin, FullTurn, SpinAttack, new InputSequence("Dash", new[] { InputSequenceStep.Repeat("Right", 2, 1f) }),
            new InputSequence("Fireball", new[] { InputSequenceStep.Press("Down"), InputSequenceStep.Press("Right", 0.5f) }));
        var pattern = new Buttons[] { Up, Up | Right, Right, Down, Down | Attack, Left, Up, Left, Down, 0, Right };
        InputSequenceTests.Measure(rig, pattern, 100);

        Assert.Equal(0, InputSequenceTests.Measure(rig, pattern, 1000));
    }
}
