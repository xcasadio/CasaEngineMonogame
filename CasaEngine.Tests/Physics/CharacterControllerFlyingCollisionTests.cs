using CasaEngine.Core.Logging;
using CasaEngine.Engine.Geometry;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Physics;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Physics;

/// <summary>ADR-0418: the collisions of a flying character, with the real physics backend.</summary>
public sealed partial class CharacterControllerFlyingTests
{
    private const float Radius = 0.35f;
    private const float Skin = 0.03f;

    [Theory]
    [InlineData(1f, 0f, 0f, 4f - Radius)]
    [InlineData(-1f, 0f, 0f, 4f - Radius)]
    [InlineData(0f, 0f, 1f, 4f - Radius)]
    [InlineData(0f, 1f, 0f, 4f - 0.9f)]
    [InlineData(0f, -1f, 0f, 4f - 0.9f)]
    public void A_wall_a_floor_or_a_ceiling_stops_the_flight_at_every_rate(float x, float y, float z, float distance)
    {
        var direction = new Vector3(x, y, z);
        foreach (var rate in Rates)
        {
            using var rig = Flying(speed: 9f);
            rig.AddBox(direction * 5f, new Vector3(2f) + (Vector3.One - new Vector3(MathF.Abs(x), MathF.Abs(y), MathF.Abs(z))) * 18f);
            var landings = 0;
            rig.Controller.Landed += (_, _) => landings++;
            rig.Controller.SetMoveIntent(direction);
            rig.Run(rate, 2f);

            Assert.InRange(Vector3.Dot(rig.Position, direction), distance - Skin, distance + Skin);
            Assert.Equal(Vector3.Zero, rig.Controller.Velocity);
            Assert.Equal(CharacterMovementState.Flying, rig.Controller.MovementState);
            Assert.False(rig.Controller.IsGrounded);
            Assert.Equal(0, landings);
        }
    }

    [Fact]
    public void The_contact_is_given_at_every_update_that_pushes()
    {
        foreach (var rate in Rates)
        {
            using var rig = Flying();
            rig.AddBox(new Vector3(3f, 0f, 0f), new Vector3(2f, 20f, 20f));
            rig.Controller.SetMoveIntent(Vector3.Right);
            var touched = false;
            for (var i = 0; i < rate * 2; i++)
            {
                rig.Run(rate, 1f / rate);
                var contact = rig.Controller.LastContact;
                touched |= contact.SweepHit;
                Assert.Equal(touched, contact.SweepHit);
                AssertNear(touched ? new Vector3(-1f, 0f, 0f) : Vector3.Zero, contact.ContactNormal, 1e-3f);
                if (touched)
                {
                    Assert.True(rig.Controller.Velocity.Length() < 1e-3f);
                    Assert.True(rig.Controller.LastCollisionHit.Succeeded);
                }
            }

            Assert.True(touched);
            rig.Controller.SetMoveIntent(Vector3.Left);
            rig.Run(rate, 2f / rate);
            Assert.False(rig.Controller.LastContact.SweepHit);
            Assert.Equal(Vector3.Zero, rig.Controller.LastContact.ContactNormal);
        }
    }

    [Theory]
    [InlineData(1f, 1f)]
    [InlineData(1f, 0.2f)]
    [InlineData(0.2f, 1f)]
    public void The_contact_of_an_oblique_push_is_never_lost(float x, float y)
    {
        foreach (var rate in Rates)
        {
            using var rig = Flying(speed: 8f);
            rig.AddBox(new Vector3(0f, 4f, 0f), new Vector3(200f, 2f, 60f));
            rig.Controller.SetMoveIntent(new Vector3(x, y, 0f));
            var touched = false;
            for (var i = 0; i < rate * 4; i++)
            {
                rig.Run(rate, 1f / rate);
                var contact = rig.Controller.LastContact;
                touched |= contact.SweepHit;
                Assert.Equal(touched, contact.SweepHit);
                if (touched)
                {
                    AssertNear(Vector3.Down, contact.ContactNormal, 1e-3f);
                    Assert.Equal(0f, rig.Controller.Velocity.Y, 1e-3f);
                    Assert.InRange(rig.Position.Y, 3f - 0.9f - Skin, 3f - 0.9f + Skin);
                }
            }

            Assert.True(touched);

            // A state restored during the slide keeps the contact too, and pushing away leaves it at once.
            using var other = Flying(speed: 8f);
            other.AddBox(new Vector3(0f, 4f, 0f), new Vector3(200f, 2f, 60f));
            other.Controller.RestoreStateSnapshot(CharacterControllerStateSnapshot.Load(rig.Controller.CaptureStateSnapshot().Save()));
            other.Run(rate, 1f / rate);
            Assert.True(other.Controller.LastContact.SweepHit);
            other.Controller.SetMoveIntent(new Vector3(x, -y, 0f));
            other.Run(rate, 1f / rate);
            Assert.False(other.Controller.LastContact.SweepHit);
        }
    }

    [Fact]
    public void A_move_between_two_updates_keeps_the_contact_and_a_parallel_flight_has_none()
    {
        using var rig = Flying(speed: 8f);
        rig.AddBox(new Vector3(0f, 4f, 0f), new Vector3(200f, 2f, 60f));
        rig.Controller.SetMoveIntent(new Vector3(1f, 1f, 0f));
        while (!rig.Controller.LastContact.SweepHit)
        {
            rig.Run(144, 1f / 144f);
            Assert.True(rig.Position.X < 20f);
        }

        for (var i = 0; i < 144; i++)
        {
            rig.Controller.Move(new Vector3(0.01f, 0f, 0f));
            rig.Run(144, 1f / 144f);
            Assert.True(rig.Controller.LastContact.SweepHit);
            Assert.Equal(0f, rig.Controller.Velocity.Y, 1e-3f);
        }

        rig.Controller.SetMoveIntent(Vector3.Right);
        for (var i = 0; i < 144; i++)
        {
            rig.Run(144, 1f / 144f);
            Assert.False(rig.Controller.LastContact.SweepHit);
        }
    }

    [Fact]
    public void The_edge_of_a_volume_ends_its_contact()
    {
        using var rig = Flying(speed: 8f);
        rig.AddBox(new Vector3(0f, 4f, 0f), new Vector3(10f, 2f, 10f));
        rig.Controller.SetMoveIntent(new Vector3(1f, 1f, 0f));
        rig.Run(60, 3f);

        Assert.True(rig.Position.Y > 6f);
        Assert.False(rig.Controller.LastContact.SweepHit);
    }

    [Fact]
    public void A_dash_is_cancelled_against_a_wall()
    {
        using var rig = Dasher(exitSpeed: 3f);
        rig.AddBox(new Vector3(6f, 0f, 0f), new Vector3(2f, 20f, 20f));
        rig.Controller.RequestDash(Vector3.Right);
        var updates = 0;
        while (!rig.Controller.LastContact.SweepHit && updates++ < 60)
        {
            rig.Run(60, 1f / 60f);
        }

        Assert.True(rig.Controller.IsDashing);
        AssertNear(Vector3.Left, rig.Controller.LastContact.ContactNormal, 1e-3f);
        Assert.True(rig.Controller.CancelDash());
        Assert.False(rig.Controller.IsDashing);
        AssertNear(Vector3.Zero, rig.Controller.Velocity, 1e-3f);
    }

    [Fact]
    public void A_diagonal_flight_slides_under_a_ceiling()
    {
        using var rig = Flying(speed: 8f);
        rig.AddBox(new Vector3(0f, 4f, 0f), new Vector3(60f, 2f, 60f));
        rig.Controller.SetMoveIntent(new Vector3(1f, 1f, 0f));
        rig.Run(60, 2f);

        Assert.InRange(rig.Position.Y, 3f - 0.9f - Skin, 3f - 0.9f + Skin);
        Assert.True(rig.Position.X > 9f);
        Assert.Equal(8f * MathF.Sqrt(0.5f), rig.Controller.Velocity.X, 1e-2f);
        AssertNear(Vector3.Down, rig.Controller.LastContact.ContactNormal, 1e-3f);
    }

    [Fact]
    public void A_slope_turns_the_flight_along_it()
    {
        using var rig = Flying(speed: 6f);
        rig.AddBox(new Vector3(6f, 0f, 0f), new Vector3(2f, 30f, 30f), Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -MathHelper.PiOver4));
        rig.Controller.SetMoveIntent(Vector3.Right);
        rig.Run(60, 3f);

        Assert.True(MathF.Abs(rig.Position.Y) > 3f);
        Assert.Equal(MathF.Abs(rig.Controller.Velocity.X), MathF.Abs(rig.Controller.Velocity.Y), 1e-2f);
    }

    [Fact]
    public void An_edge_is_followed_and_a_corner_stops()
    {
        using var rig = Flying(speed: 6f);
        rig.AddBox(new Vector3(4f, 0f, 0f), new Vector3(2f, 40f, 40f));
        rig.AddBox(new Vector3(0f, 0f, 4f), new Vector3(40f, 40f, 2f));
        rig.Controller.SetMoveIntent(new Vector3(1f, 0.5f, 1f));
        rig.Run(60, 2f);
        Assert.InRange(rig.Position.X, 3f - Radius - Skin, 3f - Radius + Skin);
        Assert.InRange(rig.Position.Z, 3f - Radius - Skin, 3f - Radius + Skin);
        AssertNear(new Vector3(0f, 6f / 1.5f * 0.5f, 0f), rig.Controller.Velocity, 0.02f);

        rig.AddBox(new Vector3(0f, 10f, 0f), new Vector3(40f, 2f, 40f));
        rig.Run(60, 5f);
        var corner = rig.Position;
        rig.Run(60, 1f);
        AssertNear(corner, rig.Position, 1e-3f);
        AssertNear(Vector3.Zero, rig.Controller.Velocity, 1e-3f);
    }

    [Fact]
    public void An_acute_corner_holds_the_character_without_trembling()
    {
        using var rig = Flying(speed: 6f);
        rig.AddBox(new Vector3(6f, 0f, 2f), new Vector3(20f, 20f, 1f), Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathHelper.ToRadians(20f)));
        rig.AddBox(new Vector3(6f, 0f, -2f), new Vector3(20f, 20f, 1f), Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathHelper.ToRadians(-20f)));
        rig.Controller.SetMoveIntent(Vector3.Right);
        rig.Run(60, 3f);
        var held = rig.Position;
        Assert.InRange(held.X, 6f, 11f);
        for (var i = 0; i < 60; i++)
        {
            rig.Run(60, 1f / 60f);
            AssertNear(held, rig.Position, 1e-3f);
        }
    }

    [Fact]
    public void A_dash_does_not_cross_a_thin_wall()
    {
        foreach (var rate in Rates)
        {
            using var rig = Dasher();
            rig.AddBox(new Vector3(0f, 0f, 7f), new Vector3(20f, 20f, 0.05f));
            rig.Controller.RequestDash(Vector3.Backward);
            rig.Run(rate, 1f);
            Assert.InRange(rig.Position.Z, 6.975f - Radius - Skin, 6.975f - Radius + Skin);
        }
    }

    [Fact]
    public void A_leaning_body_stops_at_the_same_distance()
    {
        float Fly(Quaternion orientation)
        {
            using var rig = Flying();
            rig.Entity.RootComponent!.Orientation = orientation;
            rig.AddBox(new Vector3(4f, 0f, 0f), new Vector3(2f, 20f, 20f));
            rig.Controller.SetMoveIntent(Vector3.Right);
            rig.Run(60, 2f);
            return rig.Position.X;
        }

        Assert.Equal(Fly(Quaternion.Identity), Fly(Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathHelper.PiOver2)));
    }

    [Fact]
    public void A_box_character_flies_and_stops_too()
    {
        using var rig = new Rig(shape: new Box { Size = new Vector3(2f, 1f, 1f) });
        rig.Controller.SetMovementMode(CharacterMovementMode.Flying);
        rig.AddBox(new Vector3(5f, 0f, 0f), new Vector3(2f, 20f, 20f));
        rig.Controller.SetMoveIntent(Vector3.Right);
        rig.Run(60, 2f);
        Assert.InRange(rig.Position.X, 3f - Skin, 3f + Skin);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(1000f)]
    public void A_long_grazing_flight_never_gets_stuck(float offset)
    {
        foreach (var skin in new[] { Skin, 0f })
        {
            foreach (var slope in new[] { 0.5f, 0.05f, 0.005f, 0.0005f })
            {
                using var rig = Flying(speed: 10f);
                rig.Controller.Settings.SkinWidth = skin;
                rig.Entity.RootComponent!.Position = new Vector3(offset, 0f, offset);
                rig.AddBox(new Vector3(offset, 0f, offset + 2f), new Vector3(2000f, 20f, 2f));
                rig.Controller.SetMoveIntent(Vector3.Normalize(new Vector3(1f, 0f, slope)));
                rig.Run(60, 20f);
                Assert.True(rig.Position.X - offset > 175f, $"skin {skin}, slope {slope}: {rig.Position.X - offset}");
                Assert.True(rig.Position.Z - offset < 1f - Radius + skin, $"skin {skin}, slope {slope}: {rig.Position.Z - offset}");

                rig.Controller.SetMoveIntent(Vector3.Forward);
                rig.Run(60, 1f);
                Assert.True(rig.Position.Z - offset < -5f);
            }
        }
    }

    [Fact]
    public void A_character_placed_inside_a_volume_stays_there_and_says_it()
    {
        using var rig = Flying();
        rig.AddBox(Vector3.Zero, new Vector3(4f));
        rig.Controller.SetMoveIntent(Vector3.Right);
        rig.Run(60, 1f);
        Assert.Equal(Vector3.Zero, rig.Position);
        Assert.True(rig.Controller.LastContact.SweepHit);
        Assert.Equal(Vector3.Zero, rig.Controller.LastContact.ContactNormal);
    }

    [Fact]
    public void The_obstacle_probe_blocks_an_axis_and_its_velocity()
    {
        using var rig = Flying();
        var obstacle = new Entity();
        rig.World.MovementObstacleProbe = new HalfSpaceProbe(2f, obstacle);
        rig.Controller.SetMoveIntent(new Vector3(1f, 0.5f, 0f));
        rig.Run(60, 2f);

        Assert.InRange(rig.Position.X, 1.99f, 2f);
        Assert.Equal(0f, rig.Controller.Velocity.X, 1e-3f);
        Assert.True(rig.Controller.Velocity.Y > 1f);
        Assert.Same(obstacle, rig.Controller.LastContact.H1Obstacle);
        Assert.Equal(Vector3.Zero, rig.Controller.LastContact.ContactNormal);
    }

    [Fact]
    public void The_collision_field_is_ignored()
    {
        using var rig = Flying();
        rig.World.CollisionField = new TriangleMeshCollisionField(TriangleMeshTestData.RectangleZUp(0f, 0f, 2f, 2f));
        rig.Controller.SetMoveIntent(new Vector3(1f, -1f, 0f));
        rig.Run(60, 3f);

        Assert.True(rig.Position.X > 5f);
        Assert.True(rig.Position.Y < -5f);
    }

    [Fact]
    public void Move_slides_in_flight_and_keeps_the_velocity()
    {
        using var rig = Flying();
        rig.AddBox(new Vector3(3f, 0f, 0f), new Vector3(2f, 40f, 40f));
        var moved = rig.Controller.Move(new Vector3(4f, 3f, 0f));

        Assert.InRange(moved.X, 2f - Radius - Skin, 2f - Radius + Skin);
        Assert.Equal(3f, moved.Y, 1e-3f);
        AssertNear(new Vector3(-1f, 0f, 0f), rig.Controller.LastContact.ContactNormal, 1e-3f);
        Assert.Equal(Vector3.Zero, rig.Controller.Velocity);
        Assert.Equal(0.0005f, rig.Controller.Move(new Vector3(0f, 0.0005f, 0f)).Y, 1e-6f);
    }

    /// <summary>Uses the loggers of the process, so it runs alone.</summary>
    [Collection(ProjectEnvironmentCollection.Name)]
    public sealed class FieldNotice
    {
        [Fact]
        public void The_log_says_once_that_the_collision_field_is_ignored()
        {
            using var rig = Flying();
            rig.Entity.Name = "FlyingFieldNotice";
            rig.World.CollisionField = new TriangleMeshCollisionField(TriangleMeshTestData.RectangleZUp(0f, 0f, 2f, 2f));
            var log = new CountingLogger("FlyingFieldNotice");
            Logs.AddLogger(log);
            try
            {
                rig.Run(60, 0.5f);
            }
            finally
            {
                Logs.Close();
            }

            Assert.Equal(1, log.Count);
        }
    }

    private sealed class CountingLogger(string text) : ILogger
    {
        private int _count;

        public int Count => _count;

        public void Close()
        {
        }

        public void WriteTrace(string msg) => Add(msg);

        public void WriteDebug(string msg) => Add(msg);

        public void WriteInfo(string msg) => Add(msg);

        public void WriteWarning(string msg) => Add(msg);

        public void WriteError(string msg) => Add(msg);

        private void Add(string msg)
        {
            if (msg.Contains(text, StringComparison.Ordinal))
            {
                Interlocked.Increment(ref _count);
            }
        }
    }

    private sealed class HalfSpaceProbe(float limit, Entity obstacle) : IMovementObstacleProbe
    {
        public bool TryFindObstacle(Entity mover, in Vector3 candidateRootPosition, out Entity found)
        {
            found = candidateRootPosition.X > limit ? obstacle : null!;
            return found != null;
        }
    }
}
