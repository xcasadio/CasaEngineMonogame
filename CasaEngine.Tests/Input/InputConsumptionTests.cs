using CasaEngine.Framework.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Xunit;
using static CasaEngine.Tests.Input.InputSequenceRig;

namespace CasaEngine.Tests.Input;

/// <summary><see cref="PlayerInput.TryConsumeAction"/>, and what is forgotten while a player may not play (ADR-0400).</summary>
public class InputConsumptionTests
{
    private const double Update = 1d / 60d;

    private static readonly InputSequence Dash = new("Dash", new[] { InputSequenceStep.Repeat("Right", 2, 0.25f) });
    private static readonly InputSequence DashAttack = new("DashAttack", new[] { InputSequenceStep.Repeat("Right", 2, 0.25f), InputSequenceStep.Press("Attack", 0.5f) });
    private static readonly InputSequence RightAttack = new("RightAttack", new[] { InputSequenceStep.Press("Right"), InputSequenceStep.Press("Attack", 0.5f) });
    private static readonly InputSequence HalfTurn = new("HalfTurn", new[] { InputSequenceStep.Rotate(InputRotationSense.Clockwise, 180, 0.5f) });

    private static InputSequenceRig Create() => new(60, Dash, DashAttack, RightAttack, HalfTurn);

    private static void Tap(InputSequenceRig rig, Buttons button)
    {
        rig.Hold(button, 0.05);
        rig.Hold(0, 0.05);
    }

    [Fact]
    public void ARecentPress_IsTakenOnce()
    {
        var rig = Create();
        rig.Hold(Attack, Update);
        rig.Hold(0, 0.08);

        Assert.False(rig.Input.TryConsumeAction("Attack", 0.05f));
        Assert.True(rig.Input.TryConsumeAction("Attack", 0.1f));
        Assert.False(rig.Input.TryConsumeAction("Attack", 0.1f));
        Assert.False(rig.Players[1].TryConsumeAction("Attack", 0.1f));

        rig.Hold(Attack, Update);
        Assert.True(rig.Input.TryConsumeAction("Attack", 0.1f));
    }

    [Fact]
    public void ATimeOf0_AcceptsTheLastUpdateOnly()
    {
        var rig = Create();
        rig.Hold(Attack, Update);
        rig.Step();
        Assert.False(rig.Input.TryConsumeAction("Attack", 0f));

        rig.Hold(0, 0.05);
        rig.Hold(Attack, Update);
        Assert.True(rig.Input.TryConsumeAction("Attack", 0f));
    }

    [Fact]
    public void AnActionNeverPressed_CannotBeTaken_WhateverTheTime()
    {
        var rig = Create();

        Assert.False(rig.Input.TryConsumeAction("Attack", float.PositiveInfinity));
        Assert.False(rig.Input.TryConsumeAction("Dash", float.PositiveInfinity));
        Assert.Throws<ArgumentOutOfRangeException>(() => rig.Input.TryConsumeAction("Attack", -1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => rig.Input.TryConsumeAction("Attack", float.NaN));
    }

    [Theory]
    [InlineData("DashAttack", "RightAttack", "Attack")]
    [InlineData("RightAttack", "DashAttack", "Attack")]
    [InlineData("Attack", "RightAttack", "DashAttack")]
    public void TheFirstTaken_TakesThePressOfTheOthers(string first, string second, string third)
    {
        var rig = Create();
        Tap(rig, Right);
        Tap(rig, Right);
        rig.Hold(Attack, Update);
        Assert.True(rig.Input.IsActionJustPressed("DashAttack") && rig.Input.IsActionJustPressed("RightAttack"));

        Assert.True(rig.Input.TryConsumeAction(first, 0.1f));
        Assert.False(rig.Input.TryConsumeAction(second, 0.1f));
        Assert.False(rig.Input.TryConsumeAction(third, 0.1f));

        // Another press, and the simple reads, are not touched.
        Assert.True(rig.Input.TryConsumeAction("Dash", 0.2f));
        Assert.True(rig.Input.IsActionJustPressed(second));
    }

    [Fact]
    public void TakingASequence_KeepsTheProgressOfTheOthers()
    {
        var rig = Create();
        Tap(rig, Right);
        rig.Hold(Right, Update);
        Assert.True(rig.Input.TryConsumeAction("Dash", 0f));
        rig.Hold(0, 0.05);

        rig.Hold(Attack, Update);

        Assert.True(rig.Input.TryConsumeAction("DashAttack", 0f));
    }

    [Fact]
    public void ANewerPressOfTheSameAction_CanStillBeTaken()
    {
        var rig = Create();
        Tap(rig, Right);
        Tap(rig, Attack);
        rig.Hold(Attack, Update);

        Assert.True(rig.Input.TryConsumeAction("RightAttack", 0.2f));
        Assert.True(rig.Input.TryConsumeAction("Attack", 0.2f));
    }

    [Fact]
    public void TakingANewerPress_KeepsTheSequenceThatAnOlderOneEnded()
    {
        var rig = Create();
        Tap(rig, Right);
        Tap(rig, Attack);
        rig.Hold(Attack, Update);

        Assert.True(rig.Input.TryConsumeAction("Attack", 0.2f));
        Assert.True(rig.Input.TryConsumeAction("RightAttack", 0.2f));
        Assert.False(rig.Input.TryConsumeAction("RightAttack", 0.2f));
        Assert.False(rig.Input.TryConsumeAction("Attack", 0.2f));
    }

    [Fact]
    public void ASequenceEndedByARotation_TakesNoPress()
    {
        var rig = Create();
        foreach (var held in new[] { Up, Right, Down })
        {
            rig.Hold(held, 0.05);
        }

        Assert.True(rig.Input.TryConsumeAction("HalfTurn", 0.1f));
        Assert.False(rig.Input.TryConsumeAction("HalfTurn", 0.1f));
        Assert.True(rig.Input.TryConsumeAction("Down", 0.1f));
    }

    [Fact]
    public void ANameThePlayerDoesNotHave_IsAnError()
    {
        var rig = Create();
        rig.Shared.AddInputMapping(new InputMapping { Name = "Old", KeyButton = new(), AlternativeKeyButton = new() });

        Assert.Contains("shared list", Assert.Throws<InvalidOperationException>(() => rig.Input.TryConsumeAction("Old", 0.1f)).Message);
        Assert.Contains("'Nope'", Assert.Throws<InvalidOperationException>(() => rig.Input.TryConsumeAction("Nope", 0.1f)).Message);

        rig.Mappings.Clear();
        Assert.Throws<InvalidOperationException>(() => rig.Input.TryConsumeAction("Attack", 0.1f));
    }

    /// <summary>The menu of a pause: the button that validates it is still held when the game gives the input back.</summary>
    [Fact]
    public void ClosingTheInput_ForgetsThePresses_AndAnActionHeldAtTheReturnCountsOnceReleased()
    {
        var rig = Create();
        rig.Hold(Attack, Update);
        rig.Hold(0, Update);
        rig.Controllers[0].IsInputEnable = false;
        rig.Hold(0, Update);
        Assert.False(rig.Input.TryConsumeAction("Attack", 1f));
        rig.Hold(Attack, 0.05);

        rig.Controllers[0].IsInputEnable = true;
        Assert.False(rig.Input.TryConsumeAction("Attack", 1f));
        rig.Hold(Attack, 0.05);
        Assert.False(rig.Input.TryConsumeAction("Attack", 1f));

        rig.Hold(0, Update);
        rig.Hold(Attack, Update);
        Assert.True(rig.Input.TryConsumeAction("Attack", 1f));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ASequenceInProgress_IsForgotten_WhenTheInputClosesOrTheWindowIsInactive(bool isWindow)
    {
        var rig = Create();
        rig.Held[1] = Right;
        rig.Hold(Right, 0.05);
        Close(true);
        rig.Hold(0, Update);
        Close(false);
        rig.Held[1] = 0;
        rig.Hold(0, 0.05);

        rig.Held[1] = Attack;
        rig.Hold(Attack, Update);

        Assert.False(rig.Input.IsActionPressed("RightAttack"));
        Assert.Equal(!isWindow, rig.Players[1].IsActionPressed("RightAttack"));

        void Close(bool isClosed)
        {
            if (isWindow)
            {
                rig.IsWindowActive = !isClosed;
            }
            else
            {
                rig.Controllers[0].IsInputEnable = !isClosed;
            }
        }
    }

    [Fact]
    public void ASequenceHeld_IsReleased_WhenTheInputCloses()
    {
        var rig = Create();
        Tap(rig, Right);
        rig.Hold(Right, 0.05);
        Assert.True(rig.Input.IsActionPressed("Dash"));

        rig.IsWindowActive = false;
        rig.Step();
        rig.IsWindowActive = true;
        rig.Step();

        Assert.False(rig.Input.IsActionPressed("Dash"));
    }

    /// <summary>The direction held at the return is not the start of a rotation, for the same reason.</summary>
    [Fact]
    public void ADirectionHeldAtTheReturn_StartsNoRotation()
    {
        var rig = Create();
        rig.IsWindowActive = false;
        rig.Hold(Up, 0.05);
        rig.IsWindowActive = true;
        rig.Hold(Up, 0.05);
        rig.Hold(Right, 0.05);
        rig.Hold(Down, 0.05);
        Assert.False(rig.Input.TryConsumeAction("HalfTurn", 1f));

        rig.Hold(Left, 0.05);
        Assert.True(rig.Input.TryConsumeAction("HalfTurn", 1f));
    }

    /// <summary>A world that begins play builds a new facade: the one of the world before does not close the input any more.</summary>
    [Fact]
    public void TheLastFacadeOfAPlayer_Decides()
    {
        var rig = Create();
        rig.Controllers[0].IsInputEnable = false;
        rig.Hold(0, Update);
        rig.CreateFacade(0);

        // The first update of an input that opens only takes note of the actions already held.
        rig.Step();
        rig.Hold(Attack, Update);

        Assert.True(rig.Input.TryConsumeAction("Attack", 0f));
    }

    /// <summary>The press that validated a title screen does not make the character of the next world jump.</summary>
    [Fact]
    public void ANewWorld_ForgetsThePressesOfTheOneBefore()
    {
        var rig = Create();
        Tap(rig, Right);
        rig.Hold(Attack, Update);

        rig.CreateFacade(0);
        Assert.False(rig.Input.TryConsumeAction("Attack", 1f));
        rig.Step();
        Assert.False(rig.Input.TryConsumeAction("Attack", 1f));
        Assert.False(rig.Input.TryConsumeAction("RightAttack", 1f));

        rig.Hold(0, Update);
        rig.Hold(Attack, Update);
        Assert.True(rig.Input.TryConsumeAction("Attack", 1f));
        Assert.False(rig.Input.TryConsumeAction("RightAttack", 1f));
    }

    /// <summary>Play, Stop, Play: the second session starts with new copies and nothing of the first one.</summary>
    [Fact]
    public void ASecondSession_KeepsNothingOfTheFirst()
    {
        var rig = Create();
        Tap(rig, Right);
        rig.Controllers[0].IsInputEnable = false;
        rig.Hold(Attack, Update);

        rig.Mappings.Clear();
        rig.Step();
        rig.Mappings.Load(() => Mapping(Dash, RightAttack));
        rig.Step();
        rig.CreateFacade(0);
        Assert.False(rig.Input.TryConsumeAction("Attack", 1f));

        rig.Hold(0, Update);
        Tap(rig, Right);
        rig.Hold(Attack, Update);
        Assert.False(rig.Input.TryConsumeAction("Dash", 1f));
        Assert.True(rig.Input.TryConsumeAction("RightAttack", 0f));
    }

    [Fact]
    public void TheInputComponent_ReadsWhetherTheWindowIsActive()
    {
        RPGDemo.RpgDemoLifecycleRig.CreateWorld(out var component);
        var pads = new PadStates();
        component.SetProviders(new InputSequenceTests.NoKeyboard(), new InputSequenceTests.NoMouse(), pads);
        component.PlayerInputMappings.Load(() => Mapping(Dash));
        var input = new PlayerInput(new CasaEngine.Framework.Gameplay.PlayerController(), component);
        bool isActive = false;
        component.IsWindowActive = () => isActive;

        Assert.False(PressAttack());
        isActive = true;
        Assert.True(PressAttack());

        bool PressAttack()
        {
            foreach (var held in new Buttons[] { 0, 0, Attack })
            {
                pads.Held[0] = held;
                component.Update(new GameTime(TimeSpan.Zero, TimeSpan.FromSeconds(Update)));
            }

            return input.TryConsumeAction("Attack", 0f);
        }
    }

    [Fact]
    public void TakingAndForgetting_AllocatesNothing()
    {
        var rig = Create();
        var pattern = new Buttons[] { Right, 0, Right, 0, Attack, Up, Right, Down };
        Measure(100);

        Assert.Equal(0, Measure(1000));

        long Measure(int updates)
        {
            int taken = 0;
            long before = AllocationWindow.Start();
            for (int i = 0; i < updates; i++)
            {
                rig.Controllers[0].IsInputEnable = i % 100 < 90;
                for (int player = 0; player < 4; player++)
                {
                    rig.Held[player] = pattern[(i / 3 + player) % pattern.Length];
                }

                rig.Step();
                for (int player = 0; player < 4; player++)
                {
                    taken += rig.Players[player].TryConsumeAction("DashAttack", 0.1f) ? 1 : 0;
                    taken += rig.Players[player].TryConsumeAction("Attack", 0.1f) ? 1 : 0;
                    taken += rig.Players[player].TryConsumeAction("HalfTurn", 0.1f) ? 1 : 0;
                }
            }

            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.True(taken > 0);
            return allocated;
        }
    }
}
