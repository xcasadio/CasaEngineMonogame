using System.Reflection;
using CasaEngine.EditorServices;
using CasaEngine.Framework.AI.Messaging;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Application;

/// <summary>
/// ADR-0176: an entity that fails to enter a world leaves the world as it was (not listed, not indexed, no bus
/// endpoint, no listing, no entity reference), its whole tree is detached, the exception goes up as before, and the
/// entities queued after a script type that does not resolve stay queued.
/// </summary>
public class FailedEntryRollbackTests
{
    private const string UnresolvedProxy = "NoSuchNamespace.NoSuchProxy";

    /// <summary>Takes something in <c>InitializeWithWorld</c> and gives it back in <c>Detach</c>.</summary>
    private sealed class AcquiringComponent : EntityComponent
    {
        public int Held { get; private set; }
        public int Entries { get; private set; }
        public int Attaches { get; private set; }
        public int Detaches { get; private set; }

        public override void Attach(Entity actor)
        {
            Attaches++;
            base.Attach(actor);
        }

        public override void InitializeWithWorld(World world)
        {
            Held++;
            Entries++;
            base.InitializeWithWorld(world);
        }

        public override void Detach()
        {
            Detaches++;
            Held = 0;
            base.Detach();
        }

        public override EntityComponent Clone() => new AcquiringComponent();
    }

    /// <summary>Acquires, then throws from <c>InitializeWithWorld</c> while <see cref="ShouldThrow"/> is set.</summary>
    private sealed class ThrowingEntryComponent : EntityComponent
    {
        public bool ShouldThrow { get; set; } = true;
        public int Held { get; private set; }
        public int Detaches { get; private set; }

        public override void InitializeWithWorld(World world)
        {
            Held++;
            base.InitializeWithWorld(world);

            if (ShouldThrow)
            {
                throw new InvalidOperationException("entry failure");
            }
        }

        public override void Detach()
        {
            Detaches++;
            Held = 0;
            base.Detach();
        }

        public override EntityComponent Clone() => new ThrowingEntryComponent();
    }

    private sealed class FailingEntity
    {
        public Entity Entity;
        public EntityLeavesWorldDetachTests.RecordingSceneComponent Root;
        public AcquiringComponent BeforeTheThrow;
        public ThrowingEntryComponent Thrower;
        public AcquiringComponent AfterTheThrow;
        public AcquiringComponent OnChild;
        public EntityLeavesWorldDetachTests.RecordingComponent Messageable;
    }

    /// <summary>An entity that throws from the <c>InitializeWithWorld</c> of its second component: the root and the
    /// first component were entered, the third component and the child entity never were.</summary>
    private static FailingEntity BuildFailingEntity(string name = "Failing")
    {
        var failing = new FailingEntity
        {
            Root = new EntityLeavesWorldDetachTests.RecordingSceneComponent(),
            BeforeTheThrow = new AcquiringComponent(),
            Thrower = new ThrowingEntryComponent(),
            AfterTheThrow = new AcquiringComponent(),
            OnChild = new AcquiringComponent(),
            Messageable = new EntityLeavesWorldDetachTests.RecordingComponent(),
        };

        failing.Entity = new Entity { Name = name, RootComponent = failing.Root };
        failing.Entity.AddComponent(failing.Messageable);
        // Driven by the motion system once active (ADR-0182): a failed entry must leave it unregistered.
        failing.Entity.AddComponent(new CharacterControllerComponent());
        failing.Entity.AddComponent(failing.BeforeTheThrow);
        failing.Entity.AddComponent(failing.Thrower);
        failing.Entity.AddComponent(failing.AfterTheThrow);
        var child = new Entity { Name = name + "Child", RootComponent = new LightComponent() };
        child.AddComponent(failing.OnChild);
        failing.Entity.AddChild(child);
        return failing;
    }

    private static Entity NewEntity(string name)
    {
        return new Entity { Name = name, RootComponent = new EntityLeavesWorldDetachTests.RecordingSceneComponent() };
    }

    private static bool HasBusEndpoint(World world, Entity entity)
    {
        return world.MessageBus.SendMessage(Guid.NewGuid(), entity.Id, 0.0, 1, null);
    }

    private static bool IsIndexed(World world, Entity entity)
    {
        var results = new List<Entity>();
        world.QueryEntities(new BoundingBox(new Vector3(-1e6f), new Vector3(1e6f)), results);
        return results.Contains(entity);
    }

    private static int ReferenceCount(World world)
    {
        var field = typeof(World).GetField("_entityReferences", BindingFlags.Instance | BindingFlags.NonPublic)!;
        return ((List<EntityReference>)field.GetValue(world)!).Count;
    }

    private static void AssertWorldIsAsBefore(World world, Entity entity)
    {
        Assert.DoesNotContain(entity, world.Entities);
        Assert.Null(entity.ListingWorld);
        Assert.False(HasBusEndpoint(world, entity));
        Assert.False(IsIndexed(world, entity));
    }

    private static void AssertTreeWasDetachedOnce(FailingEntity failing)
    {
        Assert.Equal(1, failing.BeforeTheThrow.Detaches);
        Assert.Equal(0, failing.BeforeTheThrow.Held);
        Assert.Equal(1, failing.Thrower.Detaches);
        Assert.Equal(0, failing.Thrower.Held);
        Assert.Equal(1, failing.AfterTheThrow.Detaches);
        Assert.Equal(1, failing.OnChild.Detaches);
        Assert.Equal(1, failing.Root.Calls.Count(call => call == EntityLeavesWorldDetachTests.Detached));
        Assert.Equal(1, failing.Messageable.Calls.Count(call => call == EntityLeavesWorldDetachTests.Detached));
        Assert.Null(failing.Root.Owner);
        Assert.Null(failing.BeforeTheThrow.Owner);
        Assert.Null(failing.Thrower.Owner);
        Assert.Null(failing.AfterTheThrow.Owner);
        Assert.Null(failing.OnChild.Owner);
    }

    // ---- the queue: a script type that does not resolve (L19) ----

    [Fact]
    public void AScriptTypeThatDoesNotResolve_InTheMiddleOfAQueueOfThree_RollsTheFailingEntityBack_AndKeepsTheThirdQueued()
    {
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var first = NewEntity("First");
        var failing = BuildFailingEntity();
        failing.Entity.GameplayProxyClassName = UnresolvedProxy;
        var third = NewEntity("Third");
        world.AddEntity(first);
        world.AddEntity(failing.Entity);
        world.AddEntity(third);

        Assert.Throws<ScriptTypeResolutionException>(() => world.Update(1f / 60f));

        // The first entered, whole.
        Assert.Contains(first, world.Entities);
        Assert.Same(world, first.ListingWorld);
        Assert.True(HasBusEndpoint(world, first));
        Assert.True(IsIndexed(world, first));

        // The failing one is in no list, has no listing, and its components were told.
        AssertWorldIsAsBefore(world, failing.Entity);
        Assert.Equal(1, failing.BeforeTheThrow.Detaches);
        Assert.Equal(1, failing.AfterTheThrow.Detaches);
        Assert.Equal(1, failing.OnChild.Detaches);
        Assert.Null(failing.Root.Owner);

        // The third was not tried: still queued, so not listed yet but with its listing.
        Assert.DoesNotContain(third, world.Entities);
        Assert.Same(world, third.ListingWorld);

        world.Update(1f / 60f);

        Assert.Equal(new[] { first, third }, world.Entities);
        Assert.True(HasBusEndpoint(world, third));
        AssertWorldIsAsBefore(world, failing.Entity);
    }

    [Fact]
    public void TheEntitiesQueuedAfterTheFailureAreEnteredBeforeTheOnesQueuedMeanwhile()
    {
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var failing = BuildFailingEntity();
        failing.Entity.GameplayProxyClassName = UnresolvedProxy;
        var third = NewEntity("Third");
        var fourth = NewEntity("Fourth");
        world.AddEntity(failing.Entity);
        world.AddEntity(third);
        Assert.Throws<ScriptTypeResolutionException>(() => world.Update(1f / 60f));

        world.AddEntity(fourth);
        world.Update(1f / 60f);

        Assert.Equal(new[] { third, fourth }, world.Entities);
    }

    [Fact]
    public void AScriptTypeThatDoesNotResolve_AfterTheFailingEntityIsFixed_CanBeAddedAgain()
    {
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var failing = BuildFailingEntity();
        failing.Thrower.ShouldThrow = false;
        failing.Entity.GameplayProxyClassName = UnresolvedProxy;
        world.AddEntity(failing.Entity);
        Assert.Throws<ScriptTypeResolutionException>(() => world.Update(1f / 60f));

        failing.Entity.GameplayProxyClassName = null;
        world.AddEntity(failing.Entity);
        world.Update(1f / 60f);

        Assert.Contains(failing.Entity, world.Entities);
        Assert.True(HasBusEndpoint(world, failing.Entity));
        Assert.Equal(1, failing.BeforeTheThrow.Held);
        Assert.Same(failing.Entity, failing.BeforeTheThrow.Owner);
        Assert.Same(failing.Entity, failing.OnChild.Owner?.Parent);
    }

    // ---- the queue: an exception in a component (L20, L43) ----

    [Fact]
    public void AnExceptionInInitializeWithWorld_InTheQueue_DetachesTheTree_AndLeavesNoEndpointNorIndexEntry()
    {
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var first = NewEntity("First");
        var failing = BuildFailingEntity();
        var third = NewEntity("Third");
        world.AddEntity(first);
        world.AddEntity(failing.Entity);
        world.AddEntity(third);

        // The generic path keeps its behaviour: the failure is logged and the drain goes on.
        world.Update(1f / 60f);

        // It acquired before the throw, then gave back; the one after the throw was never entered.
        Assert.Equal(1, failing.BeforeTheThrow.Entries);
        Assert.Equal(0, failing.AfterTheThrow.Entries);
        AssertTreeWasDetachedOnce(failing);
        AssertWorldIsAsBefore(world, failing.Entity);
        Assert.Equal(new[] { first, third }, world.Entities);
        Assert.True(HasBusEndpoint(world, third));
    }

    [Fact]
    public void AnExceptionInAnEntityAddedHandler_InTheQueue_LeavesNoBusEndpoint()
    {
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var failing = BuildFailingEntity();
        failing.Thrower.ShouldThrow = false;
        var next = NewEntity("Next");
        world.EntityAdded += (_, added) =>
        {
            if (ReferenceEquals(added, failing.Entity))
            {
                // The registration on the bus and the spatial index come before this notification.
                Assert.True(HasBusEndpoint(world, added));
                throw new InvalidOperationException("handler failure");
            }
        };
        world.AddEntity(failing.Entity);
        world.AddEntity(next);

        world.Update(1f / 60f);

        AssertWorldIsAsBefore(world, failing.Entity);
        AssertTreeWasDetachedOnce(failing);
        Assert.Equal(new[] { next }, world.Entities);
    }

    // ---- the editor: AddEntityReferenceImmediate (L43) ----

    [Fact]
    public void AnExceptionInInitializeWithWorld_ThroughTheEditorService_LeavesTheWorldUnchanged_AndPropagates()
    {
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var failing = BuildFailingEntity();
        var reference = new EntityReference { AssetId = Guid.Empty, Entity = failing.Entity };

        var exception = Assert.Throws<InvalidOperationException>(
            () => EditorWorldEditingService.AddEntityReference(world, reference));

        Assert.Equal("entry failure", exception.Message);
        Assert.Equal(0, ReferenceCount(world));
        AssertWorldIsAsBefore(world, failing.Entity);
        AssertTreeWasDetachedOnce(failing);
    }

    [Fact]
    public void AnExceptionInInitializeWithWorld_ThroughAddEntity_LeavesTheWorldUnchanged_AndTheEntityCanBeAddedOnceFixed()
    {
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var failing = BuildFailingEntity();

        Assert.Throws<InvalidOperationException>(() => EditorWorldEditingService.AddEntity(world, failing.Entity));

        Assert.Equal(0, ReferenceCount(world));
        AssertWorldIsAsBefore(world, failing.Entity);

        // The same objects come back: attached again, entered once, nothing left over from the failed try.
        failing.Thrower.ShouldThrow = false;
        EditorWorldEditingService.AddEntity(world, failing.Entity);

        Assert.Equal(1, ReferenceCount(world));
        Assert.Contains(failing.Entity, world.Entities);
        Assert.True(HasBusEndpoint(world, failing.Entity));
        Assert.True(IsIndexed(world, failing.Entity));
        Assert.Same(failing.Entity, failing.BeforeTheThrow.Owner);
        Assert.Equal(1, failing.BeforeTheThrow.Held);
        Assert.Equal(2, failing.BeforeTheThrow.Attaches);
        Assert.Equal(1, failing.BeforeTheThrow.Detaches);
    }

    [Fact]
    public void AScriptTypeThatDoesNotResolve_ThroughTheEditorService_LeavesTheWorldUnchanged_AndPropagates()
    {
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var failing = BuildFailingEntity();
        failing.Entity.GameplayProxyClassName = UnresolvedProxy;
        var reference = new EntityReference { AssetId = Guid.Empty, Entity = failing.Entity };

        Assert.Throws<ScriptTypeResolutionException>(() => EditorWorldEditingService.AddEntityReference(world, reference));

        Assert.Equal(0, ReferenceCount(world));
        AssertWorldIsAsBefore(world, failing.Entity);
        Assert.Equal(1, failing.BeforeTheThrow.Detaches);
        Assert.Equal(1, failing.OnChild.Detaches);
    }

    [Fact]
    public void AnExceptionInAnEntityAddedHandler_ThroughTheEditorService_LeavesTheWorldUnchanged_AndPropagates()
    {
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var failing = BuildFailingEntity();
        failing.Thrower.ShouldThrow = false;
        world.EntityAdded += (_, _) => throw new InvalidOperationException("handler failure");
        var reference = new EntityReference { AssetId = Guid.Empty, Entity = failing.Entity };

        var exception = Assert.Throws<InvalidOperationException>(
            () => EditorWorldEditingService.AddEntityReference(world, reference));

        Assert.Equal("handler failure", exception.Message);
        Assert.Equal(0, ReferenceCount(world));
        AssertWorldIsAsBefore(world, failing.Entity);
        AssertTreeWasDetachedOnce(failing);
    }

    [Fact]
    public void AFailedEntry_DoesNotChangeTheOtherEntitiesOfTheWorld()
    {
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var present = NewEntity("Present");
        EditorWorldEditingService.AddEntityReference(world, new EntityReference { AssetId = Guid.Empty, Entity = present });
        var failing = BuildFailingEntity();

        Assert.Throws<InvalidOperationException>(() => EditorWorldEditingService.AddEntity(world, failing.Entity));

        Assert.Equal(new[] { present }, world.Entities);
        Assert.Equal(1, ReferenceCount(world));
        Assert.Same(world, present.ListingWorld);
        Assert.True(HasBusEndpoint(world, present));
        Assert.True(IsIndexed(world, present));
    }

    // ---- EntityRemoved for the handlers that saw EntityAdded ----

    private sealed class AddRemoveRecorder
    {
        public List<Entity> Added { get; } = [];
        public List<Entity> Removed { get; } = [];

        public void Subscribe(World world)
        {
            world.EntityAdded += (_, entity) => Added.Add(entity);
            world.EntityRemoved += (_, entity) => Removed.Add(entity);
        }
    }

    // The motion system keeps no entity any more: the controller of the entity registers when it becomes active and
    // withdraws when it stops being (ADR-0182).
    private static bool IsRegisteredInTheMotionSystem(World world, Entity entity)
    {
        var controller = entity.GetComponent<CharacterControllerComponent>()!;
        var field = typeof(CasaEngine.Framework.Scene.CharacterMotion.CharacterMotionSystem)
            .GetField("_controllers", BindingFlags.Instance | BindingFlags.NonPublic)!;
        return ((List<CharacterControllerComponent>)field.GetValue(world.CharacterMotion)!).Contains(controller);
    }

    private static void ThrowOnAddedOf(World world, Entity target)
    {
        world.EntityAdded += (_, added) =>
        {
            if (ReferenceEquals(added, target))
            {
                throw new InvalidOperationException("handler failure");
            }
        };
    }

    [Fact]
    public void AnExceptionInASecondEntityAddedHandler_InTheQueue_TellsTheFirstHandlerAndTheMotionSystemTheEntityLeft()
    {
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var failing = BuildFailingEntity();
        failing.Thrower.ShouldThrow = false;
        var recorder = new AddRemoveRecorder();
        recorder.Subscribe(world);
        ThrowOnAddedOf(world, failing.Entity);
        var next = NewEntity("Next");
        next.AddComponent(new CharacterControllerComponent());
        world.AddEntity(failing.Entity);
        world.AddEntity(next);

        world.Update(1f / 60f);

        Assert.Equal(1, recorder.Added.Count(entity => ReferenceEquals(entity, failing.Entity)));
        Assert.Equal(1, recorder.Removed.Count(entity => ReferenceEquals(entity, failing.Entity)));
        Assert.False(IsRegisteredInTheMotionSystem(world, failing.Entity));
        AssertWorldIsAsBefore(world, failing.Entity);

        // The control: an entity that entered is seen once by the handlers and registered by the motion system.
        Assert.Equal(1, recorder.Added.Count(entity => ReferenceEquals(entity, next)));
        Assert.Empty(recorder.Removed.Where(entity => ReferenceEquals(entity, next)));
        Assert.True(IsRegisteredInTheMotionSystem(world, next));
    }

    [Fact]
    public void AnExceptionInASecondEntityAddedHandler_ThroughTheEditorService_TellsTheFirstHandlerAndTheMotionSystemTheEntityLeft()
    {
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var failing = BuildFailingEntity();
        failing.Thrower.ShouldThrow = false;
        var recorder = new AddRemoveRecorder();
        recorder.Subscribe(world);
        ThrowOnAddedOf(world, failing.Entity);

        Assert.Throws<InvalidOperationException>(() => EditorWorldEditingService.AddEntity(world, failing.Entity));

        Assert.Equal(1, recorder.Added.Count(entity => ReferenceEquals(entity, failing.Entity)));
        Assert.Equal(1, recorder.Removed.Count(entity => ReferenceEquals(entity, failing.Entity)));
        Assert.False(IsRegisteredInTheMotionSystem(world, failing.Entity));
        Assert.Equal(0, ReferenceCount(world));
        AssertWorldIsAsBefore(world, failing.Entity);
    }

    [Fact]
    public void AnEntityRemovedHandler_ThatThrowsDuringTheRollback_DoesNotReplaceTheOriginalException()
    {
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var failing = BuildFailingEntity();
        failing.Thrower.ShouldThrow = false;
        ThrowOnAddedOf(world, failing.Entity);
        world.EntityRemoved += (_, _) => throw new ArgumentException("removal handler failure");

        var exception = Assert.Throws<InvalidOperationException>(() => EditorWorldEditingService.AddEntity(world, failing.Entity));

        Assert.Equal("handler failure", exception.Message);
        AssertWorldIsAsBefore(world, failing.Entity);
        AssertTreeWasDetachedOnce(failing);
    }

    [Fact]
    public void AFailureBeforeTheAddNotification_RaisesNeitherEntityAddedNorEntityRemoved()
    {
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var failing = BuildFailingEntity();
        var recorder = new AddRemoveRecorder();
        recorder.Subscribe(world);

        Assert.Throws<InvalidOperationException>(
            () => EditorWorldEditingService.AddEntityReference(world, new EntityReference { AssetId = Guid.Empty, Entity = failing.Entity }));

        Assert.Empty(recorder.Added);
        Assert.Empty(recorder.Removed);
        Assert.False(IsRegisteredInTheMotionSystem(world, failing.Entity));
    }

    // ---- a child entity added with AddChild to an entity of the world ----

    /// <summary>A parent entered in the world, and a failing entity, with its own child, not added to it yet.</summary>
    private static (World World, Entity Parent, FailingEntity Failing, Entity Grandchild, int[] ChildRemovedCount) BuildParentAndFailingChild()
    {
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var parent = NewEntity("Parent");
        EditorWorldEditingService.AddEntity(world, parent);
        var failing = BuildFailingEntity();
        var childRemovedCount = new int[1];
        parent.ChildRemoved += (_, _) => childRemovedCount[0]++;
        return (world, parent, failing, failing.Entity.Children.First(), childRemovedCount);
    }

    private static void AssertChildEntryWasRolledBack(
        World world, Entity parent, FailingEntity failing, Entity grandchild, int[] childRemovedCount)
    {
        Assert.DoesNotContain(failing.Entity, parent.Children);
        Assert.Null(failing.Entity.Parent);
        Assert.Equal(0, childRemovedCount[0]);
        AssertWorldIsAsBefore(world, failing.Entity);
        Assert.False(HasBusEndpoint(world, grandchild));
        AssertTreeWasDetachedOnce(failing);

        // The parent is untouched: still in the world, registered, indexed, and without children.
        Assert.Empty(parent.Children);
        Assert.Contains(parent, world.Entities);
        Assert.True(HasBusEndpoint(world, parent));
        Assert.True(IsIndexed(world, parent));
        Assert.NotNull(parent.RootComponent.Owner);
    }

    [Fact]
    public void AnExceptionInInitializeWithWorld_OfAChildAddedWithAddChild_LeavesTheWorldAsItWas_AndPropagates()
    {
        var (world, parent, failing, grandchild, childRemovedCount) = BuildParentAndFailingChild();

        var exception = Assert.Throws<InvalidOperationException>(() => parent.AddChild(failing.Entity));

        Assert.Equal("entry failure", exception.Message);
        AssertChildEntryWasRolledBack(world, parent, failing, grandchild, childRemovedCount);
    }

    [Fact]
    public void AnExceptionInAnEntityAddedHandler_OfAChildAddedWithAddChild_LeavesTheWorldAsItWas_AndTellsTheHandlersTheChildLeft()
    {
        var (world, parent, failing, grandchild, childRemovedCount) = BuildParentAndFailingChild();
        failing.Thrower.ShouldThrow = false;
        var recorder = new AddRemoveRecorder();
        recorder.Subscribe(world);
        ThrowOnAddedOf(world, failing.Entity);

        var exception = Assert.Throws<InvalidOperationException>(() => parent.AddChild(failing.Entity));

        Assert.Equal("handler failure", exception.Message);
        Assert.Equal(1, recorder.Added.Count(entity => ReferenceEquals(entity, failing.Entity)));
        Assert.Equal(1, recorder.Removed.Count(entity => ReferenceEquals(entity, failing.Entity)));
        Assert.False(IsRegisteredInTheMotionSystem(world, failing.Entity));
        AssertChildEntryWasRolledBack(world, parent, failing, grandchild, childRemovedCount);
    }

    [Fact]
    public void AFailureBeforeTheAddNotification_OfAChildAddedWithAddChild_RaisesNeitherEntityAddedNorEntityRemoved()
    {
        var (world, parent, failing, _, _) = BuildParentAndFailingChild();
        var recorder = new AddRemoveRecorder();
        recorder.Subscribe(world);

        Assert.Throws<InvalidOperationException>(() => parent.AddChild(failing.Entity));

        Assert.Empty(recorder.Added.Where(entity => ReferenceEquals(entity, failing.Entity)));
        Assert.Empty(recorder.Removed);
    }

    [Fact]
    public void AChildThatFailedToEnter_CanBeAddedAgainOnceFixed()
    {
        var (world, parent, failing, _, _) = BuildParentAndFailingChild();
        Assert.Throws<InvalidOperationException>(() => parent.AddChild(failing.Entity));

        failing.Thrower.ShouldThrow = false;
        parent.AddChild(failing.Entity);

        Assert.Same(parent, failing.Entity.Parent);
        Assert.Contains(failing.Entity, parent.Children);
        Assert.True(HasBusEndpoint(world, failing.Entity));
        Assert.Same(failing.Entity, failing.BeforeTheThrow.Owner);
        Assert.Equal(1, failing.BeforeTheThrow.Held);
    }

    [Fact]
    public void AnExceptionInInitializeWithWorld_OfAChild_ThroughEnterWorldWithAParent_LeavesTheWorldUnchanged_AndPropagates()
    {
        var (world, parent, failing, grandchild, childRemovedCount) = BuildParentAndFailingChild();
        failing.Entity.Destroy();

        var exception = Assert.Throws<InvalidOperationException>(
            () => EditorWorldEditingService.EnterWorld(world, failing.Entity, parent, EntityActivationFlags.Active));

        Assert.Equal("entry failure", exception.Message);
        AssertChildEntryWasRolledBack(world, parent, failing, grandchild, childRemovedCount);
        Assert.Equal(1, ReferenceCount(world)); // the parent's own: the child adds none

        // The destroyed mark was cleared before the entry; the flags were not given back, the exception going up.
        Assert.False(failing.Entity.ToBeRemoved);
        Assert.False(failing.Entity.IsEnabled);
    }

    // ---- a Detach on components that never reached InitializeWithWorld ----

    private static EntityComponent[] NewComponentsOfTheEngine()
    {
        return
        [
            new StaticSpriteComponent(),
            new AnimatedSpriteComponent(),
            new TileMapComponent(),
            new VideoSpriteComponent(),
            new ParticleSystemComponent(),
            new SoundEmitterComponent(),
            new AudioListenerComponent(),
            new StaticModelComponent(),
            new SkinnedMeshComponent(),
            new CharacterControllerComponent(),
            new CharacterControllerRagdollBridgeComponent(),
            new CollisionComponent(),
        ];
    }

    [Fact]
    public void TheComponentsOfTheEngine_ToleratesADetachBeforeTheirEntry()
    {
        var entity = new Entity { Name = "NeverEntered" };
        var components = NewComponentsOfTheEngine();
        foreach (var component in components)
        {
            entity.AddComponent(component);
        }

        foreach (var component in components)
        {
            var exception = Record.Exception(component.Detach);
            Assert.True(exception == null, $"{component.GetType().Name}.Detach threw: {exception}");
            Assert.Null(component.Owner);
        }
    }

    [Fact]
    public void AFailedEntry_DetachesTheComponentsOfTheEngineThatWereNeverEntered()
    {
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var thrower = new ThrowingEntryComponent();
        var entity = new Entity { Name = "HalfEntered", RootComponent = new LightComponent() };
        entity.AddComponent(thrower);
        var components = NewComponentsOfTheEngine();
        foreach (var component in components)
        {
            entity.AddComponent(component);
        }

        var exception = Assert.Throws<InvalidOperationException>(
            () => EditorWorldEditingService.AddEntityReference(world, new EntityReference { AssetId = Guid.Empty, Entity = entity }));

        Assert.Equal("entry failure", exception.Message);
        Assert.Equal(1, thrower.Detaches);
        foreach (var component in components)
        {
            Assert.True(component.Owner == null, $"{component.GetType().Name} is still attached");
        }

        AssertWorldIsAsBefore(world, entity);
    }
}
