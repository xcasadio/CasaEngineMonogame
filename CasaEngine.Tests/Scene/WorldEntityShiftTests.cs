using System.Reflection;
using CasaEngine.Engine.Geometry;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Physics;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scripting;
using CasaEngine.Tests.Application;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Scene;

/// <summary>
/// <c>World.ShiftEntities</c> (ADR-0323): a group of entities moves by a vector as a change of origin. Outside an update the
/// shift is applied at once; during an update it is queued and applied at the end of the update; during a physics step it is
/// refused. The root of each entity of the group is translated and the spatial index follows, whatever the policy of the entity.
/// </summary>
public sealed class WorldEntityShiftTests
{
    private static readonly Vector3 Offset = new(100f, 0f, -40f);

    /// <summary>A root that runs a callback from its update, as gameplay code does inside <c>World.Update</c>.</summary>
    private sealed class UpdateCallbackComponent : TransformComponent
    {
        public Action? OnUpdate { get; set; }

        public override void Update(float elapsedTime)
        {
            base.Update(elapsedTime);
            OnUpdate?.Invoke();
        }
    }

    /// <summary>A root that remembers where it was each time it was updated.</summary>
    private sealed class PositionRecorderComponent : TransformComponent
    {
        public List<Vector3> Positions { get; } = [];

        public override void Update(float elapsedTime)
        {
            base.Update(elapsedTime);
            Positions.Add(Position);
        }
    }

    private static World CreateWorld() => EntityLeavesWorldDetachTests.CreateWorld();

    /// <summary>Adds an entity that is updated every frame at <paramref name="position"/> and enters it in the world.</summary>
    private static Entity AddEntity(World world, string name, Vector3 position, SceneComponent? root = null, bool isStatic = false)
    {
        var entity = new Entity { Name = name, RootComponent = root ?? new TransformComponent() };
        entity.RootComponent.LocalPosition = position;
        if (isStatic)
        {
            entity.Policies.ApplyExplicitPolicies(EntityPolicySet.StaticDecoration);
        }

        world.AddEntity(entity);
        world.Update(1f / 60f);
        return entity;
    }

    private static bool IsInIndex(World world, Entity entity, Vector3 position)
    {
        var results = new List<Entity>();
        world.QueryEntities(new BoundingBox(position - Vector3.One, position + Vector3.One), results);
        return results.Contains(entity);
    }

    [Fact]
    public void AShiftOutsideAnUpdate_TranslatesTheGroupAtOnce_AndNothingElse()
    {
        var world = CreateWorld();
        var first = AddEntity(world, "First", new Vector3(1f, 2f, 3f));
        var second = AddEntity(world, "Second", new Vector3(-5f, 0f, 8f));
        var bystander = AddEntity(world, "Bystander", new Vector3(10f, 10f, 10f));

        world.ShiftEntities([first, second], Offset);

        Assert.Equal(new Vector3(1f, 2f, 3f) + Offset, first.RootComponent.Position);
        Assert.Equal(new Vector3(-5f, 0f, 8f) + Offset, second.RootComponent.Position);
        Assert.Equal(new Vector3(10f, 10f, 10f), bystander.RootComponent.Position);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AShift_MovesTheEntityInTheSpatialIndex_StaticOrDynamic(bool isStatic)
    {
        var world = CreateWorld();
        var start = new Vector3(4f, 1f, 4f);
        var entity = AddEntity(world, "Mover", start, isStatic: isStatic);
        Assert.True(IsInIndex(world, entity, start));

        world.ShiftEntities([entity], Offset);

        Assert.True(IsInIndex(world, entity, start + Offset));
        Assert.False(IsInIndex(world, entity, start));

        // The next update has nothing left to correct: the entity stays where the shift put it.
        world.Update(1f / 60f);
        Assert.True(IsInIndex(world, entity, start + Offset));
        Assert.False(IsInIndex(world, entity, start));
    }

    [Fact]
    public void ABystander_StaysInTheSpatialIndexWhereItWas()
    {
        var world = CreateWorld();
        var member = AddEntity(world, "Member", new Vector3(4f, 1f, 4f));
        var bystander = AddEntity(world, "Bystander", new Vector3(-30f, 1f, 4f));

        world.ShiftEntities([member], Offset);

        Assert.True(IsInIndex(world, bystander, new Vector3(-30f, 1f, 4f)));
    }

    [Fact]
    public void AChildEntity_FollowsItsParent_AndIsNotShiftedTwiceWhenListedWithIt()
    {
        var world = CreateWorld();
        var parent = AddEntity(world, "Parent", new Vector3(10f, 0f, 0f));
        var child = new Entity { Name = "Child", RootComponent = new TransformComponent { LocalPosition = new Vector3(0f, 3f, 0f) } };
        parent.AddChild(child);
        world.Update(1f / 60f);
        Vector3 childBefore = child.RootComponent.Position;
        Assert.Equal(new Vector3(10f, 3f, 0f), childBefore);

        world.ShiftEntities([parent, child], Offset);
        Assert.Equal(new Vector3(10f, 0f, 0f) + Offset, parent.RootComponent.Position);
        Assert.Equal(childBefore + Offset, child.RootComponent.Position);

        // Listed alone, a child moves with the group it belongs to and the parent stays.
        world.ShiftEntities([child], Offset);
        Assert.Equal(new Vector3(10f, 0f, 0f) + Offset, parent.RootComponent.Position);
        Assert.Equal(childBefore + Offset + Offset, child.RootComponent.Position);
    }

    [Fact]
    public void AnEntityListedTwice_IsShiftedOnce()
    {
        var world = CreateWorld();
        var entity = AddEntity(world, "Twice", new Vector3(1f, 1f, 1f));

        world.ShiftEntities([entity, entity], Offset);

        Assert.Equal(new Vector3(1f, 1f, 1f) + Offset, entity.RootComponent.Position);
    }

    [Fact]
    public void AShiftAskedDuringAnUpdate_IsAppliedAtTheEndOfTheUpdate_NotInTheMiddle()
    {
        var world = CreateWorld();
        var start = new Vector3(7f, 0f, 7f);
        var shifter = new UpdateCallbackComponent();
        AddEntity(world, "Shifter", Vector3.Zero, shifter);
        var recorder = new PositionRecorderComponent();
        var member = AddEntity(world, "Member", start, recorder);
        recorder.Positions.Clear();

        Vector3 seenByTheCaller = default;
        shifter.OnUpdate = () =>
        {
            world.ShiftEntities([member], Offset);
            seenByTheCaller = member.RootComponent.Position;
            shifter.OnUpdate = null;
        };

        world.Update(1f / 60f);

        // The caller, and the member updated after it in the same loop, still saw the old place...
        Assert.Equal(start, seenByTheCaller);
        Assert.Equal([start], recorder.Positions);
        // ...and the update left the group at the new one, in the index too.
        Assert.Equal(start + Offset, member.RootComponent.Position);
        Assert.True(IsInIndex(world, member, start + Offset));
        Assert.False(IsInIndex(world, member, start));

        recorder.Positions.Clear();
        world.Update(1f / 60f);
        Assert.Equal([start + Offset], recorder.Positions);
    }

    [Fact]
    public void ShiftsAskedDuringAnUpdate_AreAppliedInTheOrderTheyWereAsked()
    {
        var world = CreateWorld();
        var shifter = new UpdateCallbackComponent();
        AddEntity(world, "Shifter", Vector3.Zero, shifter);
        var member = AddEntity(world, "Member", new Vector3(1f, 1f, 1f));
        var up = new Vector3(0f, 25f, 0f);

        shifter.OnUpdate = () =>
        {
            world.ShiftEntities([member], Offset);
            world.ShiftEntities([member], up);
            shifter.OnUpdate = null;
        };

        world.Update(1f / 60f);

        Assert.Equal(new Vector3(1f, 1f, 1f) + Offset + up, member.RootComponent.Position);
    }

    [Fact]
    public void AShiftAskedByAMemberOfTheGroupItself_MovesItAfterItsUpdate()
    {
        var world = CreateWorld();
        var start = new Vector3(3f, 0f, 3f);
        var self = new UpdateCallbackComponent();
        var entity = AddEntity(world, "Self", start, self);
        Vector3 seen = default;
        self.OnUpdate = () =>
        {
            world.ShiftEntities([entity], Offset);
            seen = self.Position;
            self.OnUpdate = null;
        };

        world.Update(1f / 60f);

        Assert.Equal(start, seen);
        Assert.Equal(start + Offset, self.Position);
    }

    [Fact]
    public void ARequestThatHoldsNothingToMove_ChangesNothing()
    {
        var world = CreateWorld();
        var entity = AddEntity(world, "Still", new Vector3(2f, 2f, 2f));

        world.ShiftEntities([], Offset);
        world.ShiftEntities([entity], Vector3.Zero);

        Assert.Equal(new Vector3(2f, 2f, 2f), entity.RootComponent.Position);
    }

    [Fact]
    public void ABadRequest_IsRefused()
    {
        var world = CreateWorld();
        var entity = AddEntity(world, "Member", Vector3.Zero);
        var otherWorld = CreateWorld();
        var stranger = AddEntity(otherWorld, "Stranger", Vector3.Zero);

        Assert.Throws<ArgumentNullException>(() => world.ShiftEntities(null!, Offset));
        Assert.Throws<ArgumentNullException>(() => world.ShiftEntities([entity, null!], Offset));
        Assert.Throws<ArgumentException>(() => world.ShiftEntities([entity], new Vector3(float.NaN, 0f, 0f)));
        Assert.Throws<ArgumentException>(() => world.ShiftEntities([entity], new Vector3(0f, float.PositiveInfinity, 0f)));
        Assert.Throws<ArgumentException>(() => world.ShiftEntities([entity, stranger], Offset));

        // Nothing of a refused request was applied.
        Assert.Equal(Vector3.Zero, entity.RootComponent.Position);
        Assert.Equal(Vector3.Zero, stranger.RootComponent.Position);
    }

    [Fact]
    public void TheGroupIsCopied_SoTheCallerMayChangeItAfterwards()
    {
        var world = CreateWorld();
        var shifter = new UpdateCallbackComponent();
        AddEntity(world, "Shifter", Vector3.Zero, shifter);
        var member = AddEntity(world, "Member", Vector3.Zero);
        var other = AddEntity(world, "Other", Vector3.Zero);
        var group = new List<Entity> { member };

        shifter.OnUpdate = () =>
        {
            world.ShiftEntities(group, Offset);
            group.Clear();
            group.Add(other);
            shifter.OnUpdate = null;
        };

        world.Update(1f / 60f);

        Assert.Equal(Offset, member.RootComponent.Position);
        Assert.Equal(Vector3.Zero, other.RootComponent.Position);
    }

    // ---- The physics step ----

    private sealed class FakeCollideableComponent : ICollideableComponent
    {
        public FakeCollideableComponent(Entity owner)
        {
            Owner = owner;
        }

        public Entity Owner { get; }
        public PhysicsType PhysicsType { get; set; }
        public HashSet<Collision> Collisions { get; } = new();
    }

    /// <summary>Asks for a shift from the physics callback of a hit, the way a gameplay script could.</summary>
    private sealed class ShiftOnHitProxy : GameplayProxy
    {
        public World? World;
        public Entity? Member;
        public int Hits;
        public Exception? Refusal;

        public override void InitializeWithWorld(World world)
        {
        }

        public override void Update(float elapsedTime)
        {
        }

        public override void Draw()
        {
        }

        public override void OnHit(Collision collision)
        {
            Hits++;
            Refusal = Record.Exception(() => World!.ShiftEntities([Member!], Offset));
        }

        public override void OnHitEnded(Collision collision)
        {
        }

        public override void OnBeginPlay(World world)
        {
        }

        public override void OnEndPlay(World world)
        {
        }

        public override IGameplayProxy Clone() => throw new NotSupportedException();
    }

    [Fact]
    public void AShiftAskedFromAPhysicsCallback_IsRefused_AndAllowedOnceTheStepIsOver()
    {
        var world = CreateWorld();
        var member = AddEntity(world, "Member", new Vector3(5f, 0f, 5f));

        // A world with a physics context of its own, as the game gives it, with a hit that happens at the first step.
        var physicsWorld = new PhysicsWorld(useExternalViewManagement: true);
        typeof(World).GetProperty(nameof(World.PhysicsWorld), BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
            .SetValue(world, physicsWorld);

        var tileComponent = new FakeCollideableComponent(new Entity()) { PhysicsType = PhysicsType.Static };
        var tileMatrix = Matrix.Identity;
        physicsWorld.AddStaticObject(new Box(), Vector3.One, ref tileMatrix, tileComponent,
            new PhysicsDefinition { PhysicsType = PhysicsType.Static }, CollisionProfileIds.Trigger);

        var proxy = new ShiftOnHitProxy { World = world, Member = member };
        var ghostEntity = new Entity();
        typeof(Entity).GetProperty(nameof(Entity.GameplayProxy), BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
            .SetValue(ghostEntity, proxy);
        proxy.Initialize(ghostEntity);
        var ghostComponent = new FakeCollideableComponent(ghostEntity) { PhysicsType = PhysicsType.Kinetic };
        var ghostMatrix = Matrix.CreateTranslation(0.4f, 0f, 0f);
        physicsWorld.AddGhostObject(new Box(), Vector3.One, ref ghostMatrix, ghostComponent, CollisionProfileIds.Pawn);

        physicsWorld.Update(1f / 60f);

        Assert.True(proxy.Hits > 0, "The overlapping pair should have raised a hit during the step.");
        Assert.IsType<InvalidOperationException>(proxy.Refusal);
        Assert.Equal(new Vector3(5f, 0f, 5f), member.RootComponent.Position);

        // The step is over: the same call is accepted.
        world.ShiftEntities([member], Offset);
        Assert.Equal(new Vector3(5f, 0f, 5f) + Offset, member.RootComponent.Position);

        physicsWorld.Dispose();
    }
}
