using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Physics;

/// <summary>ADR-0402: the dash in three dimensions of a flying character.</summary>
public sealed partial class CharacterControllerFlyingTests
{
    [Fact]
    public void A_dash_upward_covers_its_distance_then_stops_at_every_rate()
    {
        foreach (var rate in Rates)
        {
            using var rig = Dasher();
            Assert.True(rig.Controller.RequestDash(new Vector3(0f, 0.2f, 0f)));
            rig.Run(rate, 0.3f);
            Assert.True(rig.Controller.IsDashing);
            Assert.Equal(100f, rig.Controller.Velocity.Y, 1e-3f);
            rig.Run(rate, 0.7f);

            Assert.False(rig.Controller.IsDashing);
            AssertNear(new Vector3(0f, 50f, 0f), rig.Position, 0.01f);
            Assert.Equal(Vector3.Zero, rig.Controller.Velocity);
        }
    }

    [Fact]
    public void The_rest_of_the_update_that_ends_a_dash_accelerates_from_the_exit_speed()
    {
        using var rig = Dasher(exitSpeed: 4f);
        rig.Controller.Settings.DashCooldownSeconds = 1f;
        rig.Controller.SetMoveIntent(Vector3.Right);
        Assert.True(rig.Controller.RequestDash(Vector3.Up));

        // 0.5 s of dash, then 0.1 s from (0, 4, 0) to (10, 0, 0) at 20 units per second squared.
        rig.Controller.Update(0.6f);

        var exit = new Vector3(0f, 4f, 0f);
        var direction = Vector3.Normalize(new Vector3(10f, 0f, 0f) - exit);
        AssertNear(new Vector3(0f, 50f, 0f) + exit * 0.1f + direction * (0.5f * 20f * 0.01f), rig.Position, 1e-3f);
        AssertNear(exit + direction * 2f, rig.Controller.Velocity, 1e-4f);
        Assert.Equal(0.9f, rig.Controller.DashCooldownRemainingSeconds, 1e-5f);
    }

    [Fact]
    public void A_flight_with_a_dash_gives_the_same_path_at_every_rate()
    {
        var ends = new Vector3[Rates.Length];
        for (var i = 0; i < Rates.Length; i++)
        {
            using var rig = Dasher(exitSpeed: 15f);
            rig.Controller.Settings.DashDurationSeconds = 0.23f;
            rig.Controller.SetMoveIntent(new Vector3(0.5f, 0.1f, 0f));
            rig.Run(Rates[i], 0.5f);
            Assert.True(rig.Controller.RequestDash(new Vector3(-1f, 1f, 2f)));
            rig.Run(Rates[i], 1.5f);
            ends[i] = rig.Position;
        }

        AssertNear(ends[0], ends[1], 0.001f * ends[0].Length());
        AssertNear(ends[0], ends[2], 0.001f * ends[0].Length());
    }

    [Fact]
    public void The_direction_of_a_dash_is_fixed()
    {
        using var rig = Dasher();
        Assert.True(rig.Controller.RequestDash(Vector3.Right));
        rig.Run(60, 0.1f);
        rig.Controller.SetMoveIntent(Vector3.Up);
        rig.Run(60, 0.3f);
        Assert.Equal(0f, rig.Position.Y);
        Assert.Equal(40f, rig.Position.X, 1e-2f);
    }

    [Fact]
    public void A_dash_without_direction_takes_the_intent_then_the_velocity()
    {
        using var rig = Dasher();
        Assert.False(rig.Controller.RequestDash(Vector3.Zero));

        rig.Controller.SetMoveIntent(new Vector3(0f, -0.5f, 0f));
        rig.Run(60, 0.5f);
        rig.Controller.SetMoveIntent(Vector3.Zero);
        Assert.True(rig.Controller.RequestDash(Vector2.Zero));
        rig.Run(60, 0.1f);
        AssertNear(new Vector3(0f, -100f, 0f), rig.Controller.Velocity, 1e-3f);
    }

    [Fact]
    public void A_dash_is_refused_while_dashing_cooling_down_disabled_or_without_duration()
    {
        using var rig = Dasher();
        rig.Controller.Settings.DashCooldownSeconds = 0.5f;
        Assert.True(rig.Controller.RequestDash(Vector3.Up));
        rig.Run(60, 0.1f);
        Assert.False(rig.Controller.RequestDash(Vector3.Up));
        rig.Run(60, 0.6f);
        Assert.False(rig.Controller.IsDashing);
        Assert.False(rig.Controller.RequestDash(Vector3.Up));
        rig.Run(60, 0.5f);
        Assert.True(rig.Controller.RequestDash(Vector3.Up));

        rig.Controller.Stop();
        rig.Controller.Settings.DashDurationSeconds = 0f;
        Assert.False(rig.Controller.RequestDash(Vector3.Up));
        rig.Controller.Settings.DashDurationSeconds = 0.5f;
        rig.Controller.SetControlMode(CharacterControlMode.Disabled);
        Assert.False(rig.Controller.RequestDash(Vector3.Up));
    }

    [Fact]
    public void Cancelling_a_dash_applies_the_exit_speed_and_starts_the_cooldown()
    {
        using var rig = Dasher(exitSpeed: 6f);
        rig.Controller.Settings.DashCooldownSeconds = 0.5f;
        Assert.False(rig.Controller.CancelDash());

        Assert.True(rig.Controller.RequestDash(Vector3.Up));
        rig.Run(60, 0.1f);
        Assert.True(rig.Controller.CancelDash());
        Assert.False(rig.Controller.IsDashing);
        Assert.Equal(0.5f, rig.Controller.DashCooldownRemainingSeconds);
        AssertNear(new Vector3(0f, 6f, 0f), rig.Controller.Velocity, 1e-4f);
        Assert.False(rig.Controller.CancelDash());

        rig.Run(60, 1f);
        Assert.True(rig.Controller.RequestDash(Vector3.Up));
        Assert.True(rig.Controller.CancelDash());
        rig.Run(60, 1f / 60f);
        Assert.False(rig.Controller.IsDashing);
        Assert.Equal(0f, rig.Controller.DashCooldownRemainingSeconds);
    }

    [Fact]
    public void Walking_dashes_with_the_horizontal_part_and_cannot_be_cancelled()
    {
        using var rig = Dasher();
        rig.Controller.SetMovementMode(CharacterMovementMode.Walking);
        rig.Controller.Settings.Gravity = 0f;
        Assert.False(rig.Controller.RequestDash(Vector3.Up));
        Assert.True(rig.Controller.RequestDash(new Vector3(0f, 5f, 1f)));
        rig.Run(60, 0.1f);
        Assert.False(rig.Controller.CancelDash());
        Assert.Equal(0f, rig.Position.Y);
        Assert.Equal(10f, rig.Position.Z, 1e-2f);
    }

    [Fact]
    public void Leaving_the_flight_ends_the_dash_and_starts_the_cooldown()
    {
        using var rig = Dasher();
        rig.Controller.Settings.DashCooldownSeconds = 0.5f;
        rig.Controller.RequestDash(Vector3.Up);
        rig.Run(60, 0.1f);
        rig.Controller.SetMovementMode(CharacterMovementMode.Walking);
        Assert.False(rig.Controller.IsDashing);
        Assert.Equal(0.5f, rig.Controller.DashCooldownRemainingSeconds);
    }

    // Dash of 50 units: 100 units per second for 0.5 second.
    private static Rig Dasher(float exitSpeed = 0f)
    {
        var rig = Flying(speed: 10f, acceleration: 20f, deceleration: 40f);
        rig.Controller.Settings.DashSpeed = 100f;
        rig.Controller.Settings.DashDurationSeconds = 0.5f;
        rig.Controller.Settings.FlyingDashExitSpeed = exitSpeed;
        return rig;
    }
}
