using CasaEngine.Engine.Input.Providers;
using CasaEngine.Framework.Gameplay;
using CasaEngine.Framework.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Xunit;
using static CasaEngine.Tests.Input.InputSequenceRig;

namespace CasaEngine.Tests.Input;

/// <summary>Presses and repeated presses (ADR-0400), each rule at 30, 60 and 144 updates per second.</summary>
public class InputSequenceTests
{
    private static readonly InputSequence Dash = new("Dash", new[] { InputSequenceStep.Repeat("Right", 2, 0.25f) });
    private static readonly InputSequence DashAttack = new("DashAttack", new[] { InputSequenceStep.Repeat("Right", 2, 0.25f), InputSequenceStep.Press("Attack", 0.2f) });

    private static readonly InputSequence Fireball = new("Fireball", new[]
    {
        InputSequenceStep.Press("Down"), InputSequenceStep.Press("Right", 0.2f), InputSequenceStep.Press("Attack", 0.2f),
    });

    private static readonly InputSequence FireballLeft = new("FireballLeft", new[]
    {
        InputSequenceStep.Press("Down"), InputSequenceStep.Press("Left", 0.2f), InputSequenceStep.Press("Attack", 0.2f),
    });

    private static readonly InputSequence RightAttack = new("RightAttack", new[] { InputSequenceStep.Press("Right"), InputSequenceStep.Press("Attack", 0.2f) });

    internal sealed class NoKeyboard : IKeyboardStateProvider
    {
        public KeyboardState GetState() => new();
    }

    internal sealed class NoMouse : IMouseStateProvider
    {
        public MouseState GetState() => new();
    }

    private static void AssertPlays(string expected, InputSequence[] sequences, params (double, Buttons)[] changes)
        => Assert.All(Rates, rate => Assert.Equal((rate, expected), (rate, new InputSequenceRig(rate, sequences).Play(sequences.Select(sequence => sequence.Name).ToArray(), changes))));

    [Fact]
    public void PressesInOrderAndInTime_CompleteTheSequence()
        => AssertPlays("Fireball", new[] { Fireball }, Taps((0, Down), (0.1, Right), (0.2, Attack)));

    [Fact]
    public void ADirectionRolledWithItsDiagonal_CompletesTheSequence()
        => AssertPlays("Fireball", new[] { Fireball }, (0, Down), (0.1, Down | Right), (0.2, Right), (0.27, Right | Attack), (0.35, 0));

    [Fact]
    public void OtherPresses_AreIgnored()
        => AssertPlays("Fireball", new[] { Fireball }, Taps((0, Down), (0.07, Guard), (0.14, Right), (0.21, Up), (0.28, Attack)));

    [Fact]
    public void ALatePress_DoesNotCompleteIt()
        => AssertPlays("", new[] { Fireball }, Taps((0, Down), (0.1, Right), (0.5, Attack)));

    [Fact]
    public void PressesOutOfOrder_DoNotCompleteIt()
        => AssertPlays("", new[] { Fireball }, Taps((0, Right), (0.1, Down), (0.2, Attack)));

    [Fact]
    public void AnActionHeldAllAlong_DoesOneStepOnly()
        => AssertPlays("", new[] { Dash }, (0, Right), (0.6, 0));

    [Fact]
    public void ANewTryRightAfterAFailedOne_CompletesIt()
        => AssertPlays("Fireball", new[] { Fireball }, Taps((0, Down), (0.5, Down), (0.6, Right), (0.7, Attack)));

    /// <summary>The second B is too far from A, but the first one is still good for C.</summary>
    [Fact]
    public void OverlappingTries_KeepTheOneThatIsGood()
    {
        var sequence = new InputSequence("ABC", new[] { InputSequenceStep.Press("Up"), InputSequenceStep.Press("Guard", 0.27f), InputSequenceStep.Press("Attack", 0.27f) });

        AssertPlays("ABC", new[] { sequence }, Taps((0, Up), (0.1, Guard), (0.3, Guard), (0.36, Attack)));
    }

    [Fact]
    public void ADoubleTap_IsReportedOnTheSecondPress_AndAThirdOneIsNotAnother()
    {
        AssertPlays("Dash", new[] { Dash }, Taps((0, Right), (0.2, Right)));
        AssertPlays("Dash", new[] { Dash }, Taps((0, Right), (0.1, Right), (0.2, Right)));
        AssertPlays("Dash Dash", new[] { Dash }, Taps((0, Right), (0.1, Right), (0.2, Right), (0.3, Right)));
        AssertPlays("", new[] { Dash }, Taps((0, Right), (0.35, Right)));
        AssertPlays("Dash", new[] { Dash }, Taps((0, Right), (0.35, Right), (0.5, Right)));
    }

    [Fact]
    public void SixPresses_AreCountedInTheirWholeDuration()
    {
        var struggle = new InputSequence("Struggle", new[] { InputSequenceStep.Repeat("Attack", 6, 1f) });

        AssertPlays("Struggle", new[] { struggle }, Taps(Enumerable.Range(0, 6).Select(i => (i * 0.16, Attack)).ToArray()));
        AssertPlays("", new[] { struggle }, Taps(Enumerable.Range(0, 6).Select(i => (i * 0.24, Attack)).ToArray()));
    }

    [Fact]
    public void TheSamePressAsTwoSteps_NeedsTwoPresses()
    {
        var twice = new InputSequence("Twice", new[] { InputSequenceStep.Press("Right"), InputSequenceStep.Press("Right", 0.25f), InputSequenceStep.Press("Attack", 0.25f) });

        AssertPlays("Twice", new[] { twice }, Taps((0, Right), (0.1, Right), (0.2, Attack)));
        AssertPlays("", new[] { twice }, Taps((0, Right), (0.1, Attack)));
        AssertPlays("", new[] { twice }, (0, Right | Attack), (0.1, 0));
    }

    [Fact]
    public void SequencesThatStartTheSame_AreReportedEachAtItsEnd()
        => AssertPlays("Dash DashAttack", new[] { Dash, DashAttack }, Taps((0, Right), (0.1, Right), (0.2, Attack)));

    [Fact]
    public void SequencesThatEndOnTheSamePress_AreAllReported()
        => AssertPlays("Fireball RightAttack", new[] { Fireball, RightAttack }, Taps((0, Down), (0.1, Right), (0.2, Attack)));

    [Fact]
    public void EachSide_IsItsOwnSequence()
    {
        AssertPlays("FireballLeft", new[] { Fireball, FireballLeft }, Taps((0, Down), (0.1, Left), (0.2, Attack)));
        AssertPlays("Fireball", new[] { Fireball, FireballLeft }, Taps((0, Down), (0.1, Right), (0.2, Attack)));
    }

    /// <summary>Two different presses seen by one update follow each other, whatever their order.</summary>
    [Fact]
    public void DifferentPressesOfOneUpdate_MayBeTwoSteps()
    {
        var rig = new InputSequenceRig(30, RightAttack, Fireball);

        rig.Hold(Right | Attack, 1d / 30d);
        Assert.True(rig.Input.IsActionJustPressed("RightAttack"));
        Assert.False(rig.Input.IsActionJustPressed("Fireball"));

        rig.Hold(0, 0.5);
        rig.Hold(Down | Right | Attack, 1d / 30d);
        Assert.True(rig.Input.IsActionJustPressed("Fireball"));
    }

    [Fact]
    public void ASequence_StaysPressedWhileItsLastActionIsHeld()
    {
        var rig = new InputSequenceRig(60, Dash);
        rig.Hold(Right, 0.05);
        Assert.False(rig.Input.IsActionPressed("Dash"));
        rig.Hold(0, 0.05);

        rig.Hold(Right, 1d / 60d);
        Assert.True(rig.Input.IsActionJustPressed("Dash"));
        Assert.True(rig.Input.IsActionPressed("Dash"));
        var state = rig.Input.GetButtonState("Dash");
        Assert.True(state.IsKeyPressed && state.IsKeyJustPressed);
        Assert.Equal(0f, state.Value);
        Assert.Equal(0f, rig.Input.GetActionValue("Dash"));
        Assert.True(rig.Input.IsActionJustPressed("Right"));

        rig.Hold(Right, 1);
        Assert.False(rig.Input.IsActionJustPressed("Dash"));
        Assert.True(rig.Input.IsActionPressed("Dash"));

        rig.Hold(0, 1d / 60d);
        Assert.False(rig.Input.IsActionPressed("Dash"));
        rig.Hold(Right, 1d / 60d);
        Assert.False(rig.Input.IsActionPressed("Dash"));
    }

    [Fact]
    public void EachPlayer_HasItsOwnProgress()
    {
        var rig = new InputSequenceRig(60, Fireball, Dash);
        foreach (var (first, second) in new (Buttons, Buttons)[] { (Down, 0), (0, Right), (0, 0), (0, Attack) })
        {
            rig.Held[1] = second;
            rig.Hold(first, 0.05);
            Assert.All(rig.Players, player => Assert.False(player.IsActionPressed("Fireball")));
        }

        rig.Held[1] = 0;
        rig.Hold(0, 0.5);
        foreach (var held in new Buttons[] { Down, 0, Right, 0, Attack })
        {
            rig.Held[2] = held;
            rig.Step();
        }

        Assert.Equal(new[] { false, false, true, false }, rig.Players.Select(player => player.IsActionJustPressed("Fireball")));
    }

    [Fact]
    public void ExchangedButtons_AreFollowed_AndAButtonStillHeldCountsOnceReleased()
    {
        var rig = new InputSequenceRig(60, RightAttack);
        Assert.True(rig.Mappings.TryGet(PlayerIndex.One, "Attack", out var attack));
        Assert.True(rig.Mappings.TryGet(PlayerIndex.One, "Guard", out var guard));
        rig.Hold(Guard, 0.05);

        attack.RebindGamePadButton(Guard);
        guard.RebindGamePadButton(Attack);
        rig.Hold(Guard | Right, 0.05);
        Assert.False(rig.Input.IsActionPressed("RightAttack"));

        rig.Hold(Right, 0.05);
        rig.Hold(Right | Guard, 1d / 60d);
        Assert.True(rig.Input.IsActionJustPressed("RightAttack"));

        foreach (var held in new Buttons[] { Right, 0, Attack })
        {
            rig.Held[1] = held;
            rig.Step();
        }

        Assert.True(rig.Players[1].IsActionJustPressed("RightAttack"));
    }

    [Fact]
    public void AnActionHeldWhenTheMappingLoads_IsNotAPress()
    {
        var rig = new InputSequenceRig(60);
        rig.Hold(Right, 0.05);
        rig.Mappings.Load(() => Mapping(Dash));

        rig.Hold(Right, 0.05);
        rig.Hold(0, 0.05);
        rig.Hold(Right, 1d / 60d);

        Assert.False(rig.Input.IsActionPressed("Dash"));
    }

    [Fact]
    public void ASequenceIsReadAfterTheActionsOfThePlayer_AndBeforeTheSharedList()
    {
        var rig = new InputSequenceRig(60, Dash);
        rig.Shared.AddInputMapping(new InputMapping { Name = "Dash", KeyButton = new(Guard), AlternativeKeyButton = new() });

        rig.Hold(Guard, 0.05);

        Assert.False(rig.Input.IsActionPressed("Dash"));
        Assert.Throws<InvalidOperationException>(() => rig.Input.IsActionPressed("Nope"));
    }

    /// <summary>The whole input component of a game in slow motion, then stopped: the limits stay in real seconds.</summary>
    [Theory]
    [InlineData(1f)]
    [InlineData(0.5f)]
    [InlineData(0f)]
    public void TheTimeScaleOfTheGame_ChangesNoLimit(float timeScale)
    {
        var game = RPGDemo.RpgDemoLifecycleRig.CreateWorld(out var component).Game;
        game.GameManager.TimeScale = timeScale;
        var pads = new PadStates();
        component.SetProviders(new NoKeyboard(), new NoMouse(), pads);
        component.PlayerInputMappings.Load(() => Mapping(Dash));
        var input = new PlayerInput(new PlayerController(), component);

        Assert.True(DoubleTap(12));
        Assert.False(DoubleTap(18));

        // Two presses that many updates apart, at 60 updates per second.
        bool DoubleTap(int updates)
        {
            Run(0, 60);
            Run(Right, 3);
            Run(0, updates - 3);
            Run(Right, 1);
            return input.IsActionJustPressed("Dash");
        }

        void Run(Buttons held, int count)
        {
            pads.Held[0] = held;
            for (int i = 0; i < count; i++)
            {
                component.Update(new GameTime(TimeSpan.Zero, TimeSpan.FromSeconds(1d / 60d)));
            }
        }
    }

    [Fact]
    public void RecognizingAndReading_AllocatesNothing()
    {
        var rig = new InputSequenceRig(60, Dash, DashAttack, Fireball, FireballLeft, RightAttack);
        var pattern = new Buttons[] { Down, Down | Right, Right, 0, Right | Attack, 0, Left, Attack };
        Measure(rig, pattern, 100);

        Assert.Equal(0, Measure(rig, pattern, 1000));
    }

    internal static long Measure(InputSequenceRig rig, Buttons[] pattern, int updates)
    {
        int completed = 0;
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < updates; i++)
        {
            for (int player = 0; player < 4; player++)
            {
                rig.Held[player] = pattern[(i / 3 + player) % pattern.Length];
            }

            rig.Step();
            for (int player = 0; player < 4; player++)
            {
                completed += rig.Players[player].IsActionJustPressed("Dash") ? 1 : 0;
                completed += rig.Players[player].IsActionPressed("Fireball") ? 1 : 0;
            }
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.True(completed > 0 || updates < 1000);
        return allocated;
    }
}
