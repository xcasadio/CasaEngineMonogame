using System.Reflection;
using CasaEngine.Engine.Geometry;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Physics;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Application;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Physics;

/// <summary>
/// The physics bodies of a shifted group (<c>World.ShiftEntities</c>, ADR-0323, decision D10): the pose of each body is translated
/// whatever its mobility, the velocity is kept, the position a locked axis is held at moves with the pose, the broad phase bounds
/// are refreshed, and the bodies of the entities that are not in the group stay where they are.
/// </summary>
public sealed class EntityShiftPhysicsTests
{
    private const float Tolerance = 1e-3f;
    private static readonly Vector3 Offset = new(100f, 0f, -40f);

    private sealed class Rig : IDisposable
    {
        public Rig(GameplayExecutionPolicy? policy = null)
        {
            policy ??= GameplayExecutionPolicies.Runtime;
            Physics = new PhysicsWorld(useExternalViewManagement: policy.UseExternalViewManagement);
            World = EntityLeavesWorldDetachTests.CreateWorld();
            World.Game.ExecutionPolicy = policy;
            var property = typeof(World).GetProperty(nameof(World.PhysicsWorld), BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            Assert.NotNull(property);
            property!.SetValue(World, Physics);
        }

        public PhysicsWorld Physics { get; }
        public World World { get; }

        public void Dispose() => Physics.Dispose();

        /// <summary>An entity that is a plain root with a collision body of the given mobility under it, entered in the world.</summary>
        public (Entity Entity, CollisionComponent Body) AddBody(Vector3 position, PhysicsType type, Vector3? linearFactor = null)
        {
            var body = new CollisionComponent();
            body.Fixtures.Add(new ColliderFixture(new Box { Size = Vector3.One }));
            body.PhysicsDefinition.PhysicsType = type;
            body.PhysicsDefinition.Mass = type == PhysicsType.Dynamic ? 1f : 0f;
            body.PhysicsDefinition.ApplyGravity = false;
            body.PhysicsDefinition.LinearFactor = linearFactor ?? Vector3.One;

            var entity = new Entity { Name = $"{type} body", RootComponent = new TransformComponent { LocalPosition = position } };
            entity.RootComponent.AddChildComponent(body);
            World.AddEntity(entity);
            World.Update(1f / 60f);
            Assert.Single(body.Bodies);
            return (entity, body);
        }

        /// <summary>Whether a small sphere swept through a box-sized slice of space around <paramref name="position"/> hits something.</summary>
        public bool SweepHits(Vector3 position, bool hitTriggers = false)
        {
            using var shape = Physics.CreateQueryShape(new Sphere { Radius = 0.1f }, Vector3.One);
            return Physics.ShapeSweep(shape, Matrix.CreateTranslation(position + new Vector3(-3f, 0f, 0f)), Matrix.CreateTranslation(position + new Vector3(3f, 0f, 0f)), out _, hitTriggers: hitTriggers);
        }
    }

    private static void AssertNear(Vector3 expected, Vector3 actual)
    {
        Assert.Equal(expected.X, actual.X, Tolerance);
        Assert.Equal(expected.Y, actual.Y, Tolerance);
        Assert.Equal(expected.Z, actual.Z, Tolerance);
    }

    [Fact]
    public void ADynamicBody_IsTranslatedWithItsEntity_AndKeepsItsVelocity()
    {
        using var rig = new Rig();
        var start = new Vector3(5f, 10f, 0f);
        var (entity, body) = rig.AddBody(start, PhysicsType.Dynamic);
        body.Velocity = new Vector3(3f, 0f, 1f);

        rig.World.ShiftEntities([entity], Offset);

        AssertNear(start + Offset, body.Bodies[0].WorldTransform.Translation);
        AssertNear(new Vector3(3f, 0f, 1f), body.Bodies[0].LinearVelocity);
        AssertNear(new Vector3(3f, 0f, 1f), body.Velocity);

        // The next steps carry on from the new place: the scene is not written back with the old pose.
        rig.Physics.Update(0.5f);
        rig.World.Update(1f / 60f);
        Vector3 position = entity.RootComponent.Position;
        Assert.True(position.X > 105f && position.X < 108f, $"The body carried on from the shifted place, it is at {position}.");
        Assert.Equal(10f, position.Y, Tolerance);
        Assert.True(position.Z < -39f && position.Z > -41f, $"The body carried on from the shifted place, it is at {position}.");
    }

    [Fact]
    public void ADynamicBody_IsFoundByASweepAtTheNewPlace_AndNoLongerAtTheOldOne()
    {
        using var rig = new Rig();
        var start = new Vector3(5f, 10f, 0f);
        var (entity, _) = rig.AddBody(start, PhysicsType.Dynamic);
        Assert.True(rig.SweepHits(start));

        rig.World.ShiftEntities([entity], Offset);

        Assert.True(rig.SweepHits(start + Offset));
        Assert.False(rig.SweepHits(start));
    }

    [Fact]
    public void AStaticBody_IsFoundByASweepAtTheNewPlace_AndNoLongerAtTheOldOne()
    {
        using var rig = new Rig();
        var start = new Vector3(5f, 1f, 0f);
        var (entity, body) = rig.AddBody(start, PhysicsType.Static);
        Assert.True(rig.SweepHits(start));

        rig.World.ShiftEntities([entity], Offset);

        AssertNear(start + Offset, body.Bodies[0].WorldTransform.Translation);
        Assert.True(rig.SweepHits(start + Offset));
        Assert.False(rig.SweepHits(start));
    }

    [Fact]
    public void AKineticBody_IsTranslatedWithItsEntity_AndKeepsItsVelocity()
    {
        using var rig = new Rig();
        var start = new Vector3(5f, 1f, 0f);
        var (entity, body) = rig.AddBody(start, PhysicsType.Kinetic);
        body.Velocity = new Vector3(0f, 0f, 2f);

        rig.World.ShiftEntities([entity], Offset);

        AssertNear(start + Offset, body.Bodies[0].WorldTransform.Translation);
        AssertNear(new Vector3(0f, 0f, 2f), body.Velocity);
        // A kinetic body is a ghost: only a sweep that hits triggers finds it.
        Assert.True(rig.SweepHits(start + Offset, hitTriggers: true));
        Assert.False(rig.SweepHits(start, hitTriggers: true));

        // The update that resynchronizes a kinetic body from its scene keeps it at the shifted place.
        rig.World.Update(1f / 60f);
        AssertNear(entity.RootComponent.Position, body.Bodies[0].WorldTransform.Translation);
    }

    [Fact]
    public void ABodyLockedOnAnAxis_StaysAtItsShiftedPositionAfterAStep()
    {
        using var rig = new Rig();
        var start = new Vector3(5f, 10f, 0f);
        // Locked on X: the solver holds the body at the X it was given, and brings it back to it after every step.
        var (entity, body) = rig.AddBody(start, PhysicsType.Dynamic, linearFactor: new Vector3(0f, 1f, 1f));

        rig.World.ShiftEntities([entity], Offset);
        rig.Physics.Update(0.5f);

        Vector3 position = body.Bodies[0].WorldTransform.Translation;
        Assert.Equal(start.X + Offset.X, position.X, Tolerance);
        Assert.Equal(start.Y + Offset.Y, position.Y, Tolerance);
        Assert.Equal(start.Z + Offset.Z, position.Z, Tolerance);
    }

    [Fact]
    public void ABodyOutsideTheGroup_IsNotMoved()
    {
        using var rig = new Rig();
        var (member, _) = rig.AddBody(new Vector3(5f, 1f, 0f), PhysicsType.Static);
        var bystanderPosition = new Vector3(-20f, 1f, 7f);
        var (bystander, bystanderBody) = rig.AddBody(bystanderPosition, PhysicsType.Static);

        rig.World.ShiftEntities([member], Offset);

        AssertNear(bystanderPosition, bystanderBody.Bodies[0].WorldTransform.Translation);
        Assert.True(rig.SweepHits(bystanderPosition));
        Assert.Equal(bystanderPosition, bystander.RootComponent.Position);
    }

    [Fact]
    public void ABodyOfAChildEntity_FollowsTheEntityOfTheGroupItsParentBelongsTo()
    {
        using var rig = new Rig();
        var (parent, _) = rig.AddBody(new Vector3(5f, 1f, 0f), PhysicsType.Static);
        var childBody = new CollisionComponent();
        childBody.Fixtures.Add(new ColliderFixture(new Box { Size = Vector3.One }));
        childBody.PhysicsDefinition.PhysicsType = PhysicsType.Static;
        var child = new Entity { Name = "Child", RootComponent = new TransformComponent { LocalPosition = new Vector3(0f, 4f, 0f) } };
        child.RootComponent.AddChildComponent(childBody);
        parent.AddChild(child);
        rig.World.Update(1f / 60f);
        Vector3 childStart = child.RootComponent.Position;
        Assert.Single(childBody.Bodies);
        Vector3 bodyStart = childBody.Bodies[0].WorldTransform.Translation;

        rig.World.ShiftEntities([parent], Offset);

        AssertNear(childStart + Offset, child.RootComponent.Position);
        // The body moves by the offset, wherever it was put.
        AssertNear(bodyStart + Offset, childBody.Bodies[0].WorldTransform.Translation);
    }

    [Fact]
    public void AShiftWhoseRootIsTheBody_UnderAPolicyThatManagesTheViews_MovesThePoseOnce()
    {
        using var rig = new Rig(GameplayExecutionPolicies.EditorPreview);
        var body = new CollisionComponent();
        body.Fixtures.Add(new ColliderFixture(new Box { Size = Vector3.One }));
        body.PhysicsDefinition.PhysicsType = PhysicsType.Static;
        body.LocalPosition = new Vector3(5f, 1f, 0f);
        var entity = new Entity { Name = "Root body", RootComponent = body };
        rig.World.AddEntity(entity);
        rig.World.Update(1f / 60f);
        Assert.Single(body.Bodies);

        rig.World.ShiftEntities([entity], Offset);

        // The transform handler of the root already pushed the pose of the scene: the notification does not add the offset again.
        AssertNear(new Vector3(5f, 1f, 0f) + Offset, body.Bodies[0].WorldTransform.Translation);
        Assert.True(rig.SweepHits(new Vector3(5f, 1f, 0f) + Offset));
        Assert.False(rig.SweepHits(new Vector3(5f, 1f, 0f)));
    }
}
