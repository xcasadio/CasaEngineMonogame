#pragma warning disable CS0618, CS0672 // the legacy OnEnabledValueChange hook is exercised on purpose (obsolete since ADR-0257)
using System.Reflection;
using CasaEngine.EditorServices;
using CasaEngine.Engine.Geometry;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Physics;

/// <summary>
/// ADR-0257 for the physics components: the bodies of a <see cref="CollisionComponent"/> are built by <c>OnEnable</c> and
/// removed by <c>OnDisable</c>, so they follow the enabled state the entity inherits from its parents, on every path in and
/// out of a world (task B5, group G2). Real world, real physics world, no GPU.
/// </summary>
public class CollisionComponentLifecycleTests
{
    private sealed class Rig : IDisposable
    {
        public Rig()
        {
            Physics = new PhysicsWorld(useExternalViewManagement: false);
            World = Application.EntityLeavesWorldDetachTests.CreateWorld();
            World.Game.ExecutionPolicy = GameplayExecutionPolicies.Runtime;
            var property = typeof(World).GetProperty(nameof(World.PhysicsWorld), BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            Assert.NotNull(property);
            property!.SetValue(World, Physics);
        }

        public PhysicsWorld Physics { get; }
        public World World { get; }
        public int Bodies => Physics.CollisionObjectCount;

        public void Enter(Entity entity)
        {
            EditorWorldEditingService.AddEntityReference(World, new EntityReference { AssetId = Guid.Empty, Entity = entity });
        }

        public void Dispose() => Physics.Dispose();
    }

    private sealed class TestSceneComponent : SceneComponent
    {
        public TestSceneComponent()
        {
        }

        private TestSceneComponent(TestSceneComponent other) : base(other)
        {
        }

        public override TestSceneComponent Clone() => new(this);
    }

    /// <summary>Two fixtures on two profiles: two bodies, so a doubled set shows as four.</summary>
    private static CollisionComponent CreateCollision()
    {
        var collision = new CollisionComponent();
        collision.PhysicsDefinition.PhysicsType = PhysicsType.Static;
        collision.Fixtures.Add(new ColliderFixture(new Box()));
        collision.Fixtures.Add(new ColliderFixture(new Sphere()) { ProfileName = CollisionProfileNames.Trigger });
        return collision;
    }

    private const int BodiesOfOneCollision = 2;

    private static Entity CreateEntity(string name, CollisionComponent? collision = null)
    {
        var entity = new Entity { Name = name, RootComponent = new TestSceneComponent() };
        if (collision != null)
        {
            entity.RootComponent.AddChildComponent(collision);
        }

        return entity;
    }

    /// <summary>A grandparent entity, a parent entity and a child entity that carries the collision: the child is two levels down.</summary>
    private static (Entity Grandparent, Entity Parent, Entity Child, CollisionComponent Collision) CreateFamily()
    {
        var collision = CreateCollision();
        var child = CreateEntity("child", collision);
        var parent = CreateEntity("parent");
        var grandparent = CreateEntity("grandparent");
        parent.AddChild(child);
        grandparent.AddChild(parent);
        return (grandparent, parent, child, collision);
    }

    // ---- entry ----

    [Fact]
    public void Entry_BuildsOneSetOfBodies()
    {
        using var rig = new Rig();
        var collision = CreateCollision();
        var entity = CreateEntity("entity", collision);

        rig.Enter(entity);

        Assert.Equal(BodiesOfOneCollision, collision.Bodies.Count);
        Assert.Equal(BodiesOfOneCollision, rig.Bodies);
    }

    [Fact]
    public void EntryAsAChildOfAnEntityOfTheWorld_BuildsOneSetOfBodies()
    {
        using var rig = new Rig();
        var parent = CreateEntity("parent");
        rig.Enter(parent);
        var collision = CreateCollision();
        var child = CreateEntity("child", collision);

        parent.AddChild(child);

        Assert.Equal(BodiesOfOneCollision, collision.Bodies.Count);
        Assert.Equal(BodiesOfOneCollision, rig.Bodies);
    }

    [Fact]
    public void AnEntityThatEntersDisabled_BuildsNothing_AndEnablingItBuildsOneSet()
    {
        using var rig = new Rig();
        var collision = CreateCollision();
        var entity = CreateEntity("entity", collision);
        entity.IsEnabled = false;

        rig.Enter(entity);

        Assert.Empty(collision.Bodies);
        Assert.Equal(0, rig.Bodies);

        entity.IsEnabled = true;

        Assert.Equal(BodiesOfOneCollision, collision.Bodies.Count);
        Assert.Equal(BodiesOfOneCollision, rig.Bodies);
    }

    [Fact]
    public void AnEntityThatEntersUnderADisabledParent_BuildsNothing_UntilTheParentIsEnabled()
    {
        using var rig = new Rig();
        var (grandparent, parent, _, collision) = CreateFamily();
        parent.IsEnabled = false;

        rig.Enter(grandparent);

        Assert.Empty(collision.Bodies);
        Assert.Equal(0, rig.Bodies);

        parent.IsEnabled = true;

        Assert.Equal(BodiesOfOneCollision, rig.Bodies);
    }

    // ---- activity: self, parent, grandparent ----

    [Fact]
    public void DisablingTheEntity_RemovesTheBodies_AndEnablingItBuildsOneSetAgain()
    {
        using var rig = new Rig();
        var (grandparent, _, child, collision) = CreateFamily();
        rig.Enter(grandparent);
        Assert.Equal(BodiesOfOneCollision, rig.Bodies);

        child.IsEnabled = false;

        Assert.Empty(collision.Bodies);
        Assert.Equal(0, rig.Bodies);

        child.IsEnabled = true;

        Assert.Equal(BodiesOfOneCollision, collision.Bodies.Count);
        Assert.Equal(BodiesOfOneCollision, rig.Bodies);
    }

    [Fact]
    public void DisablingTheParent_RemovesTheBodiesOfItsChild_AndEnablingItBuildsOneSetAgain()
    {
        using var rig = new Rig();
        var (grandparent, parent, child, collision) = CreateFamily();
        rig.Enter(grandparent);

        parent.IsEnabled = false;

        // The child keeps its own flag: only what it inherits changes (audit L10: it used to get its bodies back).
        Assert.True(child.IsEnabled);
        Assert.Empty(collision.Bodies);
        Assert.Equal(0, rig.Bodies);

        parent.IsEnabled = true;

        Assert.Equal(BodiesOfOneCollision, collision.Bodies.Count);
        Assert.Equal(BodiesOfOneCollision, rig.Bodies);
    }

    [Fact]
    public void DisablingTheGrandparent_RemovesTheBodies_AndEnablingItBuildsOneSetAgain()
    {
        using var rig = new Rig();
        var (grandparent, _, _, collision) = CreateFamily();
        rig.Enter(grandparent);

        grandparent.IsEnabled = false;

        Assert.Empty(collision.Bodies);
        Assert.Equal(0, rig.Bodies);

        grandparent.IsEnabled = true;

        Assert.Equal(BodiesOfOneCollision, collision.Bodies.Count);
        Assert.Equal(BodiesOfOneCollision, rig.Bodies);
    }

    [Fact]
    public void ReEnablingAChildWhoseParentIsStillDisabled_BuildsNothing()
    {
        using var rig = new Rig();
        var (grandparent, parent, child, collision) = CreateFamily();
        rig.Enter(grandparent);

        child.IsEnabled = false;
        parent.IsEnabled = false;
        child.IsEnabled = true;

        Assert.Empty(collision.Bodies);
        Assert.Equal(0, rig.Bodies);

        parent.IsEnabled = true;

        Assert.Equal(BodiesOfOneCollision, rig.Bodies);
    }

    [Fact]
    public void ADisabledThenEnabledCollision_AppliesItsTransformToTheNewBodies()
    {
        using var rig = new Rig();
        var collision = CreateCollision();
        var entity = CreateEntity("entity", collision);
        rig.Enter(entity);

        entity.IsEnabled = false;
        entity.RootComponent!.LocalTransform.Position = new Microsoft.Xna.Framework.Vector3(5f, 0f, 0f);
        entity.IsEnabled = true;

        // The bodies are built from the pose of the moment, not the one they had when they were removed.
        Assert.Equal(5f, collision.Bodies[0].WorldTransform.Translation.X, 3);
    }

    // ---- every exit path removes the bodies ----

    [Fact]
    public void RemoveEntityImmediate_RemovesTheBodies()
    {
        using var rig = new Rig();
        var (grandparent, _, _, collision) = CreateFamily();
        rig.Enter(grandparent);

        EditorWorldEditingService.RemoveEntity(rig.World, grandparent);

        Assert.Empty(collision.Bodies);
        Assert.Equal(0, rig.Bodies);
    }

    [Fact]
    public void ClearEntities_RemovesTheBodies()
    {
        using var rig = new Rig();
        var (grandparent, _, _, collision) = CreateFamily();
        rig.Enter(grandparent);

        rig.World.ClearEntities();

        Assert.Empty(collision.Bodies);
        Assert.Equal(0, rig.Bodies);
    }

    [Fact]
    public void Clear_RemovesTheBodies()
    {
        using var rig = new Rig();
        var (grandparent, _, _, collision) = CreateFamily();
        rig.Enter(grandparent);

        // Clear is ClearEntities(true) followed by the release of the world's own resources, which needs the physics system
        // of a real game: the part that concerns the components is run on its own.
        rig.World.ClearEntities(clearReferences: true);

        Assert.Empty(collision.Bodies);
        Assert.Equal(0, rig.Bodies);
    }

    [Fact]
    public void ADestroyedRoot_RemovesTheBodiesAtOnce_AndTheWorldUpdateDoesNotBuildThemBack()
    {
        using var rig = new Rig();
        var (grandparent, _, _, collision) = CreateFamily();
        rig.Enter(grandparent);

        grandparent.Destroy();

        Assert.Empty(collision.Bodies);
        Assert.Equal(0, rig.Bodies);

        rig.World.Update(1f / 60f);

        Assert.Empty(collision.Bodies);
        Assert.Equal(0, rig.Bodies);
    }

    [Fact]
    public void ADestroyedChildEntity_RemovesTheBodies()
    {
        using var rig = new Rig();
        var (grandparent, _, child, collision) = CreateFamily();
        rig.Enter(grandparent);

        child.Destroy();
        rig.World.Update(1f / 60f);

        Assert.Empty(collision.Bodies);
        Assert.Equal(0, rig.Bodies);
    }

    [Fact]
    public void RemovingTheChildEntityFromItsParent_RemovesTheBodies()
    {
        using var rig = new Rig();
        var (grandparent, parent, child, collision) = CreateFamily();
        rig.Enter(grandparent);

        parent.RemoveChild(child);

        Assert.Empty(collision.Bodies);
        Assert.Equal(0, rig.Bodies);
    }

    [Fact]
    public void RemovingTheCollisionComponentFromItsEntity_RemovesTheBodies()
    {
        using var rig = new Rig();
        var collision = CreateCollision();
        var entity = CreateEntity("entity", collision);
        rig.Enter(entity);

        entity.RootComponent!.RemoveChildComponent(collision);

        Assert.Empty(collision.Bodies);
        Assert.Equal(0, rig.Bodies);
    }

    [Fact]
    public void TheEditorDeleteThenUndo_RemovesTheBodies_ThenBuildsOneSetAgain()
    {
        using var rig = new Rig();
        var (grandparent, _, _, collision) = CreateFamily();
        rig.Enter(grandparent);

        for (int round = 0; round < 2; round++)
        {
            var flags = EditorWorldEditingService.LeaveWorld(rig.World, grandparent);
            Assert.Empty(collision.Bodies);
            Assert.Equal(0, rig.Bodies);

            EditorWorldEditingService.EnterWorld(rig.World, grandparent, null, flags);
            Assert.Equal(BodiesOfOneCollision, collision.Bodies.Count);
            Assert.Equal(BodiesOfOneCollision, rig.Bodies);
        }
    }

    [Fact]
    public void AnEntityDisabledThenRemoved_HoldsNoBody_AtAnyTime()
    {
        using var rig = new Rig();
        var (grandparent, parent, _, collision) = CreateFamily();
        rig.Enter(grandparent);

        parent.IsEnabled = false;
        Assert.Equal(0, rig.Bodies);

        rig.World.ClearEntities(clearReferences: true);

        Assert.Empty(collision.Bodies);
        Assert.Equal(0, rig.Bodies);
    }

    // ---- what is left of the old registration ----

    [Fact]
    public void TheLegacyEnabledNotification_DoesNotTouchTheBodies()
    {
        using var rig = new Rig();
        var collision = CreateCollision();
        var entity = CreateEntity("entity", collision);
        rig.Enter(entity);
        var bodies = collision.Bodies.ToArray();

        collision.OnEnabledValueChange();
        entity.IsEnabled = false;
        collision.OnEnabledValueChange();

        // The component does not override the legacy notification any more: it answers to the pair only.
        Assert.Empty(collision.Bodies);
        Assert.Equal(0, rig.Bodies);
        entity.IsEnabled = true;
        Assert.Equal(BodiesOfOneCollision, collision.Bodies.Count);
        Assert.NotEqual(bodies, collision.Bodies);
    }

    [Fact]
    public void ADisabledEntity_ThatAGameInitializesAgain_StillHasNoBody()
    {
        using var rig = new Rig();
        var collision = CreateCollision();
        var entity = CreateEntity("entity", collision);
        rig.Enter(entity);
        entity.IsEnabled = false;

        collision.InitializeWithWorld(rig.World);

        Assert.Empty(collision.Bodies);
        Assert.Equal(0, rig.Bodies);
    }

    // ---- the velocity given before the bodies exist ----

    /// <summary>A component initialized with the entity that gives the velocity of the dynamic collision, as RPGDemo's thrown rock does.</summary>
    // ---- Simulate Physics changed during play (ADR-0585) ----

    [Fact]
    public void SimulatePhysicsChangedDuringPlay_RemovesAndBuildsTheBodies()
    {
        using var rig = new Rig();
        var collision = CreateCollision();
        rig.Enter(CreateEntity("entity", collision));

        collision.SimulatePhysics = false;
        Assert.Empty(collision.Bodies);
        Assert.Equal(0, rig.Bodies);

        collision.SimulatePhysics = true;
        Assert.Equal(BodiesOfOneCollision, collision.Bodies.Count);
        Assert.Equal(BodiesOfOneCollision, rig.Bodies);
    }

    [Fact]
    public void SimulatePhysicsTurnedOnForALoadedOffBody_BuildsItWithTheVelocityAsked_AndItFalls()
    {
        using var rig = new Rig();
        var collision = CreateDynamicCollision();
        collision.PhysicsDefinition.ApplyGravity = true;
        collision.SimulatePhysics = false;
        var entity = CreateEntity("entity", collision);
        rig.Enter(entity);
        Assert.Empty(collision.Bodies);

        collision.Velocity = new Microsoft.Xna.Framework.Vector3(3f, 0f, 0f);
        collision.SimulatePhysics = true;
        var body = Assert.Single(collision.Bodies);
        Assert.Equal(3f, body.LinearVelocity.X);
        float height = body.WorldTransform.Translation.Y;
        rig.Physics.Update(1f / 30f);

        Assert.True(body.WorldTransform.Translation.Y < height);
    }

    [Fact]
    public void ARagdollPreparedSwitchedOff_HasItsBodiesWhenEntered()
    {
        using var rig = new Rig();
        var collision = CreateDynamicCollision();
        collision.SimulatePhysics = false;
        var entity = CreateEntity("entity", collision);
        entity.AddComponent(new CharacterControllerComponent());
        var bridge = new CharacterControllerRagdollBridgeComponent();
        entity.AddComponent(bridge);
        rig.Enter(entity);
        bridge.RegisterRagdollBody(collision);

        bridge.EnterRagdoll();

        Assert.Single(collision.Bodies);
        Assert.Equal(1, rig.Bodies);
    }

    [Fact]
    public void SimulatePhysicsChangedDuringAPhysicsStep_IsAppliedAtItsEnd()
    {
        using var rig = new Rig();
        var collision = CreateCollision();
        rig.Enter(CreateEntity("entity", collision));
        var isStepping = typeof(PhysicsWorld).GetProperty("IsStepping", BindingFlags.Instance | BindingFlags.NonPublic)!;

        isStepping.SetValue(rig.Physics, true);
        collision.SimulatePhysics = false;
        collision.SimulatePhysics = true;
        collision.SimulatePhysics = false;
        Assert.Equal(BodiesOfOneCollision, rig.Bodies);
        isStepping.SetValue(rig.Physics, false);
        rig.Physics.Update(1f / 30f);

        Assert.Empty(collision.Bodies);
        Assert.Equal(0, rig.Bodies);
    }

    private sealed class VelocityGivingComponent : EntityComponent
    {
        public VelocityGivingComponent(CollisionComponent target, Microsoft.Xna.Framework.Vector3 velocity)
        {
            Target = target;
            Velocity = velocity;
        }

        public CollisionComponent Target { get; }
        public Microsoft.Xna.Framework.Vector3 Velocity { get; }

        public override void InitializeWithWorld(World world)
        {
            base.InitializeWithWorld(world);
            Target.Velocity = Velocity;
        }

        public override EntityComponent Clone() => throw new NotSupportedException();
    }

    private static CollisionComponent CreateDynamicCollision()
    {
        var collision = new CollisionComponent();
        collision.PhysicsDefinition.PhysicsType = PhysicsType.Dynamic;
        collision.PhysicsDefinition.Mass = 1f;
        collision.PhysicsDefinition.ApplyGravity = false;
        collision.Fixtures.Add(new ColliderFixture(new Box()));
        return collision;
    }

    [Fact]
    public void TheVelocityOfADynamicCollisionGivenWhileTheEntityEnters_ReachesItsBodyWhenItIsBuilt()
    {
        using var rig = new Rig();
        var collision = CreateDynamicCollision();
        var entity = CreateEntity("entity", collision);
        var velocity = new Microsoft.Xna.Framework.Vector3(3f, 0f, 0f);
        entity.AddComponent(new VelocityGivingComponent(collision, velocity));

        rig.Enter(entity);

        // The bodies come with OnEnable, after the components are initialized with the world: the value was kept for them.
        var body = Assert.Single(collision.Bodies);
        Assert.Equal(velocity, body.LinearVelocity);
        Assert.Equal(velocity, collision.Velocity);
    }

    [Fact]
    public void TheVelocityOfADynamicCollisionGivenBeforeTheEntry_ReachesItsBody_AndIsNotReappliedAfterARebuild()
    {
        using var rig = new Rig();
        var collision = CreateDynamicCollision();
        var entity = CreateEntity("entity", collision);
        var velocity = new Microsoft.Xna.Framework.Vector3(0f, 2f, 0f);
        collision.Velocity = velocity;
        Assert.Equal(velocity, collision.Velocity);

        rig.Enter(entity);
        Assert.Equal(velocity, collision.Bodies[0].LinearVelocity);

        entity.IsEnabled = false;
        entity.IsEnabled = true;

        // The new body starts at rest, as every rebuilt body did before.
        Assert.Equal(Microsoft.Xna.Framework.Vector3.Zero, collision.Bodies[0].LinearVelocity);
    }
}
