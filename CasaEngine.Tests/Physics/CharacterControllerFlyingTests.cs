using System.Reflection;
using CasaEngine.Core.Time;
using CasaEngine.Engine.Geometry;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Physics;
using CasaEngine.Framework.Scene.CharacterMotion;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Physics;

/// <summary>ADR-0418: the free motion of <see cref="CharacterMovementMode.Flying"/>: mode, intent, acceleration, stops and update rate.</summary>
public sealed partial class CharacterControllerFlyingTests
{
    private static readonly int[] Rates = { 30, 60, 144 };

    [Fact]
    public void Taking_off_leaves_the_ground_and_landing_falls()
    {
        using var rig = new Rig();
        rig.AddBox(new Vector3(0f, -1f, 0f), new Vector3(20f, 2f, 20f));
        rig.Entity.RootComponent!.Position = new Vector3(0f, 0.95f, 0f);
        rig.Run(60, 0.5f);
        Assert.True(rig.Controller.IsGrounded);
        var landings = 0;
        rig.Controller.Landed += (_, _) => landings++;

        rig.Controller.SetMovementMode(CharacterMovementMode.Flying);
        Assert.False(rig.Controller.IsGrounded);
        Assert.Equal(CharacterMovementState.Flying, rig.Controller.MovementState);

        rig.Controller.SetMoveIntent(Vector3.Up);
        rig.Run(60, 1f);
        rig.Controller.Stop();
        var height = rig.Position.Y;
        rig.Run(60, 10f);
        Assert.Equal(height, rig.Position.Y);
        Assert.True(height > 3f);

        rig.Controller.SetMovementMode(CharacterMovementMode.Walking);
        Assert.Equal(CharacterMovementState.Falling, rig.Controller.MovementState);
        rig.Run(60, 1f / 60f);
        Assert.True(rig.Controller.Velocity.Y < 0f);
        rig.Run(60, 3f);
        Assert.True(rig.Controller.IsGrounded);
        Assert.Equal(1, landings);
    }

    [Fact]
    public void A_mode_change_keeps_the_velocity_the_control_mode_and_the_intent()
    {
        using var rig = new Rig();
        rig.Controller.SetControlMode(CharacterControlMode.AI);
        rig.Controller.SetMoveIntent(new Vector3(0.6f, 0f, 0.8f));
        rig.Run(60, 0.5f);
        var velocity = rig.Controller.Velocity;

        rig.Controller.SetMovementMode(CharacterMovementMode.Flying);

        Assert.Equal(velocity, rig.Controller.Velocity);
        Assert.Equal(CharacterControlMode.AI, rig.Controller.ControlMode);
        AssertNear(new Vector3(0.6f, 0f, 0.8f), rig.Controller.WorldMoveIntent, 1e-6f);
    }

    [Fact]
    public void Disabled_then_enabled_flies_again()
    {
        using var rig = Flying();
        rig.Controller.SetMoveIntent(Vector3.Right);
        rig.Run(60, 0.5f);

        rig.Controller.SetControlMode(CharacterControlMode.Disabled);
        var position = rig.Position;
        rig.Controller.SetMoveIntent(Vector3.Up);
        rig.Run(60, 1f);
        Assert.Equal(position, rig.Position);
        Assert.Equal(CharacterMovementState.Disabled, rig.Controller.MovementState);

        rig.Controller.SetControlMode(CharacterControlMode.Player);
        Assert.Equal(CharacterMovementState.Flying, rig.Controller.MovementState);
        Assert.Equal(Vector3.Zero, rig.Controller.WorldMoveIntent);
    }

    [Fact]
    public void Flying_cancels_a_jump_move_and_refuses_another()
    {
        using var rig = new Rig();
        rig.World.CollisionField = new TriangleMeshCollisionField(TriangleMeshTestData.RectangleZUp(0f, 0f, 10f, 10f));
        rig.Controller.Settings.FieldMoveMode = CharacterFieldMoveMode.HeadingDeflect;
        rig.Entity.RootComponent!.Position = new Vector3(2f, 1f, 0f);
        var jump = new JumpMove(new Vector3(2f, 1f, 0f), new Vector3(8f, 1f, 0f), 0, 6, 3f);
        rig.Controller.BeginExternalMove(jump);
        rig.Run(60, 2f / 60f);
        var position = rig.Position;

        rig.Controller.SetMovementMode(CharacterMovementMode.Flying);
        Assert.Equal(position, rig.Position);
        rig.Controller.Stop();
        rig.Run(60, 1f);

        Assert.Null(rig.Controller.ExternalMove);
        Assert.False(jump.IsCompleted);
        Assert.Equal(position, rig.Position);
        Assert.Equal(-1, rig.Controller.CurrentTriangleId);
        Assert.Throws<InvalidOperationException>(() => rig.Controller.BeginExternalMove(new JumpMove(Vector3.Zero, Vector3.One, 0, 2, 0f)));

        rig.Controller.SetMovementMode(CharacterMovementMode.Walking);
        rig.Run(60, 1f / 60f);
        Assert.True(rig.Controller.CurrentTriangleId >= 0);
    }

    [Fact]
    public void A_diagonal_climb_flies_at_the_maximum_speed()
    {
        using var rig = Flying(speed: 10f);
        rig.Controller.SetMoveIntent(new Vector3(1f, 1f, 0f));
        rig.Run(60, 2f);

        AssertNear(Vector3.Normalize(new Vector3(1f, 1f, 0f)) * 10f, rig.Controller.Velocity, 1e-4f);
        Assert.Equal(rig.Position.X, rig.Position.Y, 1e-3f);
    }

    [Fact]
    public void A_flat_intent_keeps_the_height_and_a_walking_character_ignores_the_vertical_part()
    {
        using var rig = Flying();
        rig.Controller.SetMoveIntent(Vector3.Up);
        rig.Controller.SetMoveIntent(new Vector2(0f, 1f));
        rig.Run(60, 1f);
        Assert.Equal(0f, rig.Position.Y);
        Assert.True(rig.Position.Z < -1f);

        using var walker = new Rig();
        walker.Controller.Settings.Gravity = 0f;
        walker.Controller.SetMoveIntent(new Vector3(1f, 1f, 0f));
        walker.Run(60, 1f);
        Assert.True(walker.Position.X > 1f);
        Assert.Equal(0f, walker.Position.Y);
        Assert.Equal(0f, walker.Position.Z);
    }

    [Fact]
    public void The_intent_follows_the_up_axis_of_the_world()
    {
        using var rig = new Rig(new TopDownElevationSimulationSpacePolicy());
        rig.Controller.SetMovementMode(CharacterMovementMode.Flying);
        rig.Controller.SetMoveIntent(new Vector3(0.1f, 0.2f, 0.3f));
        AssertNear(new Vector3(0.1f, 0.2f, 0.3f), rig.Controller.WorldMoveIntent, 1e-6f);
        rig.Run(60, 1f);
        Assert.Equal(3f * rig.Position.X, rig.Position.Z, 1e-3f);
        Assert.Equal(2f * rig.Position.X, rig.Position.Y, 1e-3f);
    }

    [Fact]
    public void Acceleration_and_braking_take_the_exact_time_and_distance_at_every_rate()
    {
        foreach (var rate in Rates)
        {
            using var rig = Flying(speed: 10f, acceleration: 20f, deceleration: 40f);
            rig.Controller.SetMoveIntent(Vector3.Up);
            rig.Run(rate, 0.5f);
            Assert.Equal(2.5f, rig.Position.Y, 1e-3f);
            Assert.Equal(10f, rig.Controller.Velocity.Y, 1e-3f);

            rig.Controller.SetMoveIntent(Vector3.Zero);
            rig.Run(rate, 0.5f);
            Assert.Equal(3.75f, rig.Position.Y, 1e-3f);
            Assert.Equal(Vector3.Zero, rig.Controller.Velocity);
        }
    }

    [Fact]
    public void Constant_orders_give_the_same_path_at_every_rate()
    {
        var ends = new Vector3[Rates.Length];
        for (var i = 0; i < Rates.Length; i++)
        {
            using var rig = Flying(speed: 12f, acceleration: 7f, deceleration: 9f);
            rig.Controller.SetMoveIntent(new Vector3(1f, 0.5f, -0.3f));
            rig.Run(Rates[i], 2.5f);
            rig.Controller.SetMoveIntent(new Vector3(-0.2f, 0.9f, 0.4f));
            rig.Run(Rates[i], 1.5f);
            ends[i] = rig.Position;
        }

        AssertNear(ends[0], ends[1], 0.001f * ends[0].Length());
        AssertNear(ends[0], ends[2], 0.001f * ends[0].Length());
    }

    [Fact]
    public void A_curve_made_by_the_intent_is_identical_at_the_fixed_step()
    {
        Vector3 Fly(int rate)
        {
            using var rig = Flying(speed: 40f, acceleration: 400f);
            rig.World.CharacterMotion.FixedTimeStep = 1f / 60f;
            rig.Entity.RootComponent!.Position = new Vector3(8f, 0f, 0f);
            rig.World.CharacterMotion.BeforeStep += _ =>
            {
                var radius = rig.Position with { Y = 0f };
                var tangent = Vector3.Normalize(new Vector3(-radius.Z, 0f, radius.X));
                rig.Controller.SetMoveIntent(Vector3.Normalize(tangent + 0.3f * Vector3.Up - 0.1f * radius));
            };
            while (rig.World.CharacterMotion.ExecutedFixedStepCount < 60)
            {
                rig.Run(rate, 1f / rate);
            }

            return rig.Position;
        }

        var reference = Fly(60);
        Assert.True(reference.Y > 1f);
        Assert.Equal(reference, Fly(30));
        Assert.Equal(reference, Fly(144));
    }

    [Fact]
    public void Stop_holds_the_position_and_keeps_flying()
    {
        using var rig = Flying(speed: 50f);
        rig.Controller.SetMoveIntent(new Vector3(0.5f, 0.5f, 0.5f));
        rig.Run(60, 3f);
        rig.Controller.Stop();
        var position = rig.Position;
        rig.Run(60, 1f);

        Assert.Equal(position, rig.Position);
        Assert.Equal(Vector3.Zero, rig.Controller.WorldMoveIntent);
        Assert.Equal(CharacterMovementMode.Flying, rig.Controller.MovementMode);
        Assert.Equal(CharacterMovementState.Flying, rig.Controller.MovementState);
    }

    [Fact]
    public void A_jump_asked_in_flight_never_starts()
    {
        using var rig = Flying();
        rig.Controller.Settings.JumpBufferSeconds = 5f;
        var jumps = 0;
        rig.Controller.JumpStarted += (_, _) => jumps++;
        rig.AddBox(new Vector3(0f, -2f, 0f), new Vector3(20f, 2f, 20f));
        rig.Controller.RequestJump();
        rig.Run(60, 0.5f);
        Assert.Equal(Vector3.Zero, rig.Position);

        rig.Controller.SetMovementMode(CharacterMovementMode.Walking);
        rig.Run(60, 2f);
        Assert.True(rig.Controller.IsGrounded);
        Assert.Equal(0, jumps);
    }

    [Fact]
    public void A_copy_keeps_the_flight()
    {
        using var rig = Flying();
        rig.Controller.SetMoveIntent(new Vector3(0f, 0.5f, 0f));
        var copy = rig.Controller.Clone();
        Assert.Equal(CharacterMovementMode.Flying, copy.MovementMode);
        Assert.Equal(0.5f, copy.WorldMoveIntent.Y);
    }

    [Fact]
    public void Flying_allocates_nothing()
    {
        using var rig = Flying();
        rig.AddBox(new Vector3(6f, 0f, 0f), new Vector3(2f, 20f, 20f));
        rig.Controller.SetMoveIntent(new Vector3(1f, 0.1f, 0f));
        for (var i = 0; i < 200; i++)
        {
            rig.Controller.Update(1f / 60f);
        }

        var before = AllocationWindow.Start();
        for (var i = 0; i < 200; i++)
        {
            rig.Controller.SetMoveIntent(new Vector3(1f, i % 2 == 0 ? 0.1f : -0.1f, 0f));
            rig.Controller.Update(1f / 60f);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    private static Rig Flying(float speed = 5f, float acceleration = 30f, float deceleration = 35f)
    {
        var rig = new Rig();
        rig.Controller.Settings.MaxFlyingSpeed = speed;
        rig.Controller.Settings.FlyingAcceleration = acceleration;
        rig.Controller.Settings.FlyingDeceleration = deceleration;
        rig.Controller.SetMovementMode(CharacterMovementMode.Flying);
        return rig;
    }

    private static void AssertNear(Vector3 expected, Vector3 actual, float tolerance)
        => Assert.True(Vector3.Distance(expected, actual) <= tolerance, $"Expected {expected}, got {actual} (tolerance {tolerance}).");

    /// <summary>A capsule character (radius 0.35, height 1.8, skin 0.03) in a world with the real physics backend.</summary>
    private sealed class Rig : IDisposable
    {
        private readonly PhysicsWorld _physics;
        private int _frame;

        public Rig(SimulationSpacePolicy? policy = null, Shape3d? shape = null)
        {
            _physics = new PhysicsWorld(useExternalViewManagement: true, spacePolicy: policy);
            typeof(World).GetProperty(nameof(World.PhysicsWorld), BindingFlags.Instance | BindingFlags.Public)!.SetValue(World, _physics);
            Entity.RootComponent = new RootOnlyComponent();
            var collision = new CollisionComponent();
            collision.Fixtures.Add(new ColliderFixture(shape ?? new Capsule { Radius = 0.35f, Length = 1.1f }));
            Entity.AddComponent(collision);
            Entity.AddComponent(Controller);
            typeof(Entity).GetProperty(nameof(Entity.World), BindingFlags.Instance | BindingFlags.Public)!.SetValue(Entity, World);
            World.CharacterMotion.Register(Controller);
        }

        public World World { get; } = new();

        public Entity Entity { get; } = new();

        public CharacterControllerComponent Controller { get; } = new();

        public Vector3 Position => Entity.RootComponent!.Position;

        public void AddBox(Vector3 center, Vector3 size, Quaternion? rotation = null)
        {
            var transform = Matrix.CreateFromQuaternion(rotation ?? Quaternion.Identity) * Matrix.CreateTranslation(center);
            _physics.AddStaticObject(new Box { Size = size }, Vector3.One, ref transform, new object(), new PhysicsDefinition { PhysicsType = PhysicsType.Static }, CollisionProfileIds.WorldStatic);
        }

        public void Run(int rate, float seconds)
        {
            var updates = (int)MathF.Round(rate * seconds);
            for (var i = 0; i < updates; i++)
            {
                World.CharacterMotion.Update(FrameTime.FromElapsedTime(1f / rate, ++_frame));
            }
        }

        public void Dispose() => _physics.Dispose();
    }

    private sealed class RootOnlyComponent : SceneComponent
    {
        public override EntityComponent Clone() => new RootOnlyComponent();
    }
}
