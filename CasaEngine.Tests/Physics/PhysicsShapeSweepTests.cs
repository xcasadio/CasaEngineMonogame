using CasaEngine.Engine.Geometry;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Physics;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Physics;

public class PhysicsShapeSweepTests
{
    [Fact]
    public void ShapeSweep_ReturnsClosestHit_WhenConvexShapeReachesStaticBody()
    {
        using var physicsWorldContext = new PhysicsWorld(useExternalViewManagement: true);
        var obstacleShape = new Box();
        Matrix obstacleTransform = Matrix.Identity;
        using PhysicsBody rigidBody = physicsWorldContext.AddStaticObject(
            obstacleShape,
            Vector3.One,
            ref obstacleTransform,
            new object(),
            CreateStaticPhysicsDefinition(),
            CollisionProfileIds.WorldStatic);
        using var sweepShape = physicsWorldContext.CreateQueryShape(new Sphere { Radius = 0.25f }, Vector3.One);

        Matrix from = Matrix.CreateTranslation(-3f, 0f, 0f);
        Matrix to = Matrix.CreateTranslation(3f, 0f, 0f);

        bool hit = physicsWorldContext.ShapeSweep(sweepShape, from, to, out HitResult result);

        Assert.True(hit);
        Assert.True(result.Succeeded);
        Assert.InRange(result.HitFraction, 0f, 1f);
        Assert.True(result.Normal.X < -0.5f);
    }

    [Fact]
    public void ShapeSweep_ReturnsNoHit_WhenPathMissesStaticBody()
    {
        using var physicsWorldContext = new PhysicsWorld(useExternalViewManagement: true);
        var obstacleShape = new Box();
        Matrix obstacleTransform = Matrix.Identity;
        using PhysicsBody rigidBody = physicsWorldContext.AddStaticObject(
            obstacleShape,
            Vector3.One,
            ref obstacleTransform,
            new object(),
            CreateStaticPhysicsDefinition(),
            CollisionProfileIds.WorldStatic);
        using var sweepShape = physicsWorldContext.CreateQueryShape(new Sphere { Radius = 0.25f }, Vector3.One);

        Matrix from = Matrix.CreateTranslation(-3f, 3f, 0f);
        Matrix to = Matrix.CreateTranslation(3f, 3f, 0f);

        bool hit = physicsWorldContext.ShapeSweep(sweepShape, from, to, out HitResult result);

        Assert.False(hit);
        Assert.False(result.Succeeded);
    }

    [Fact]
    public void ShapeSweep_RespectsTriggerFiltering()
    {
        using var physicsWorldContext = new PhysicsWorld(useExternalViewManagement: true);
        var triggerShape = new Box();
        var triggerComponent = new TestCollideableComponent(PhysicsType.Kinetic);
        Matrix triggerTransform = Matrix.Identity;
        using var triggerBody = physicsWorldContext.AddGhostObject(triggerShape, Vector3.One, ref triggerTransform, triggerComponent, CollisionProfileIds.Trigger);
        using var sweepShape = physicsWorldContext.CreateQueryShape(new Sphere { Radius = 0.25f }, Vector3.One);

        Matrix from = Matrix.CreateTranslation(-3f, 0f, 0f);
        Matrix to = Matrix.CreateTranslation(3f, 0f, 0f);

        bool defaultHit = physicsWorldContext.ShapeSweep(sweepShape, from, to, out HitResult defaultResult);
        bool triggerHit = physicsWorldContext.ShapeSweep(sweepShape, from, to, out HitResult triggerResult, hitTriggers: true);

        Assert.False(defaultHit);
        Assert.False(defaultResult.Succeeded);
        Assert.True(triggerHit);
        Assert.True(triggerResult.Succeeded);
    }

    [Fact]
    public void ShapeSweep_IgnoresRequestedComponent()
    {
        using var physicsWorldContext = new PhysicsWorld(useExternalViewManagement: true);
        var obstacleShape = new Box();
        var ignoredComponent = new TestCollideableComponent(PhysicsType.Static);
        Matrix obstacleTransform = Matrix.Identity;
        using PhysicsBody rigidBody = physicsWorldContext.AddStaticObject(
            obstacleShape,
            Vector3.One,
            ref obstacleTransform,
            ignoredComponent,
            CreateStaticPhysicsDefinition(),
            CollisionProfileIds.WorldStatic);
        using var sweepShape = physicsWorldContext.CreateQueryShape(new Sphere { Radius = 0.25f }, Vector3.One);

        Matrix from = Matrix.CreateTranslation(-3f, 0f, 0f);
        Matrix to = Matrix.CreateTranslation(3f, 0f, 0f);

        bool hit = physicsWorldContext.ShapeSweep(sweepShape, from, to, out HitResult result, ignoredComponent: ignoredComponent);

        Assert.False(hit);
        Assert.False(result.Succeeded);
    }

    [Fact]
    public void ASweepThatStartsInContact_ReturnsItsStartPosition()
    {
        using var physicsWorldContext = new PhysicsWorld(useExternalViewManagement: true);
        Matrix wallTransform = Matrix.CreateTranslation(20f, 0f, 0f);
        using PhysicsBody wall = physicsWorldContext.AddStaticObject(
            new Box { Size = new Vector3(4f, 4f, 4f) },
            Vector3.One,
            ref wallTransform,
            new object(),
            CreateStaticPhysicsDefinition(),
            CollisionProfileIds.WorldStatic);
        using var sweepShape = physicsWorldContext.CreateQueryShape(new Sphere { Radius = 0.25f }, Vector3.One);
        Matrix from = Matrix.CreateTranslation(20f, 1f, 0f);
        Matrix to = Matrix.CreateTranslation(30f, 1f, 0f);

        Assert.True(physicsWorldContext.ShapeSweep(sweepShape, from, to, out HitResult closest));
        var all = new List<HitResult>();
        physicsWorldContext.ShapeSweepPenetrating(sweepShape, from, to, all);

        Assert.Equal(0f, closest.HitFraction);
        Assert.Equal(from.Translation, closest.Point);
        HitResult hit = Assert.Single(all);
        Assert.Equal(0f, hit.HitFraction);
        Assert.Equal(from.Translation, hit.Point);
    }

    private static PhysicsDefinition CreateStaticPhysicsDefinition()
    {
        return new PhysicsDefinition
        {
            Mass = 0f,
            PhysicsType = PhysicsType.Static,
        };
    }

    private sealed class TestCollideableComponent : ICollideableComponent
    {
        public TestCollideableComponent(PhysicsType physicsType)
        {
            PhysicsType = physicsType;
        }

        public Entity? Owner => null;

        public PhysicsType PhysicsType { get; }

        public HashSet<Collision> Collisions { get; } = [];
    }
}