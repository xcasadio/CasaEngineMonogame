using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Physics;

/// <summary>ADR-0402: the animation data and the snapshots of a flying character.</summary>
public sealed partial class CharacterControllerFlyingTests
{
    [Fact]
    public void A_vertical_climb_is_a_movement_at_full_speed_for_the_animations()
    {
        using var rig = Flying(speed: 8f);
        rig.Controller.SetMoveIntent(Vector3.Up);
        rig.Run(60, 1f);

        var data = CharacterControllerLocomotionAnimationData.From(rig.Controller);

        Assert.True(data.IsFlying);
        Assert.True(data.IsMoving);
        Assert.False(data.IsStopping);
        Assert.False(data.IsFalling);
        Assert.False(data.IsDashing);
        Assert.Equal(1f, data.NormalizedSpeed, 1e-5f);
        Assert.Equal(8f, data.Speed, 1e-4f);
        Assert.Equal(8f, data.VerticalSpeed, 1e-4f);
        Assert.Equal(0f, data.HorizontalSpeed, 1e-2f);
        AssertNear(Vector3.Up, data.MoveDirection, 1e-5f);

        rig.Controller.SetMoveIntent(Vector3.Zero);
        rig.Run(60, 0.05f);
        Assert.True(CharacterControllerLocomotionAnimationData.From(rig.Controller).IsStopping);
        rig.Run(60, 1f);
        Assert.False(CharacterControllerLocomotionAnimationData.From(rig.Controller).IsMoving);
    }

    [Fact]
    public void A_dash_is_visible_and_the_walk_keeps_its_data()
    {
        using var rig = Dasher();
        rig.Controller.RequestDash(new Vector3(3f, -4f, 0f));
        rig.Run(60, 0.1f);
        var data = CharacterControllerLocomotionAnimationData.From(rig.Controller);
        Assert.True(data.IsDashing);
        Assert.Equal(60f, data.HorizontalSpeed, 1e-2f);
        Assert.Equal(-80f, data.VerticalSpeed, 1e-2f);
        AssertNear(new Vector3(0.6f, -0.8f, 0f), data.MoveDirection, 1e-5f);

        using var walker = new Rig();
        walker.Controller.SetMoveIntent(new Vector2(1f, 0f));
        walker.Run(60, 1f);
        var walk = CharacterControllerLocomotionAnimationData.From(walker.Controller);
        Assert.False(walk.IsFlying);
        Assert.True(walk.IsFalling);
        Assert.Equal(5f, walk.HorizontalSpeed, 1e-3f);
        Assert.Equal(1f, walk.NormalizedSpeed, 1e-5f);
        AssertNear(Vector3.Right, walk.MoveDirection, 1e-5f);
        Assert.True(walk.VerticalSpeed < -5f);
    }

    [Fact]
    public void A_state_captured_during_a_dash_goes_on_after_a_save()
    {
        using var rig = Dasher(exitSpeed: 3f);
        rig.Controller.SetMoveIntent(new Vector3(0.1f, 0.6f, 0.2f));
        rig.Run(60, 0.2f);
        rig.Controller.RequestDash(new Vector3(1f, 2f, -3f));
        rig.Run(60, 0.2f);
        var saved = rig.Controller.CaptureStateSnapshot();
        var loaded = CharacterControllerStateSnapshot.Load(JObject.Parse(saved.Save().ToString()));
        Assert.Equal(CharacterMovementMode.Flying, loaded.MovementMode);
        rig.Run(60, 1f);

        using var other = Dasher(exitSpeed: 3f);
        other.Controller.SetMovementMode(CharacterMovementMode.Walking);
        other.Controller.RestoreStateSnapshot(loaded);
        Assert.Equal(CharacterMovementMode.Flying, other.Controller.MovementMode);
        Assert.Equal(CharacterMovementState.Flying, other.Controller.MovementState);
        Assert.Equal(saved.DashRemainingSeconds, other.Controller.DashRemainingSeconds, 1e-6f);
        other.Run(60, 1f);

        AssertNear(rig.Position, other.Position, 1e-3f);
        AssertNear(rig.Controller.Velocity, other.Controller.Velocity, 1e-4f);
    }

    [Fact]
    public void An_old_snapshot_loads_as_a_walk()
    {
        var old = new CharacterControllerStateSnapshot().Save();
        foreach (var key in new[] { "movement_mode", "move_intent_up", "dash_requested_direction_up", "dash_direction_up" })
        {
            Assert.True(old.Remove(key));
        }

        using var rig = Flying();
        rig.Controller.RestoreStateSnapshot(CharacterControllerStateSnapshot.Load(old));
        Assert.Equal(CharacterMovementMode.Walking, rig.Controller.MovementMode);
        Assert.Equal(Vector3.Zero, rig.Controller.WorldMoveIntent);
    }

    [Fact]
    public void An_input_snapshot_replays_the_flight()
    {
        using var rig = Dasher();
        using var replay = Dasher();
        rig.Controller.SetMoveIntent(new Vector3(0.2f, -0.7f, 0.1f));
        rig.Controller.RequestDash(new Vector3(-1f, 1f, 1f));
        var input = CharacterControllerInputSnapshot.Load(JObject.Parse(rig.Controller.CaptureInputSnapshot().Save().ToString()));
        replay.Controller.ApplyInputSnapshot(input);
        AssertNear(rig.Controller.WorldMoveIntent, replay.Controller.WorldMoveIntent, 1e-6f);
        rig.Run(60, 1f);
        replay.Run(60, 1f);
        AssertNear(rig.Position, replay.Position, 1e-3f);
        Assert.True(rig.Position.Y > 10f);
    }
}
