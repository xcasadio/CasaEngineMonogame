using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.EditorServices;
using CasaEngine.Framework.AI.Messaging;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Audio.Spatial;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Audio.Spatial;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Application;

/// <summary>
/// ADR-0173: every way an entity leaves a world detaches the components of its tree once, and the same objects
/// coming back are attached again and initialised with the world once. The tests place a counting component at the
/// four places a component can be (the root component, a scene child of the root, a component of the entity's list,
/// a component of a child entity), on the model of <see cref="WorldEntityTeardownTests"/>.
/// </summary>
public class EntityLeavesWorldDetachTests
{
    internal const string Detached = "Detach";
    internal const string Attached = "Attach";
    internal const string Entered = "InitializeWithWorld";

    /// <summary>Counts the calls of the life cycle of a scene component (root or scene child).</summary>
    internal sealed class RecordingSceneComponent : TransformComponent, IMessageable
    {
        public List<string> Calls { get; } = [];
        public int Messages { get; private set; }

        public override void Attach(Entity actor)
        {
            Calls.Add(Attached);
            base.Attach(actor);
        }

        public override void InitializeWithWorld(World world)
        {
            Calls.Add(Entered);
            base.InitializeWithWorld(world);
        }

        public override void Detach()
        {
            Calls.Add(Detached);
            base.Detach();
        }

        public bool HandleMessage(Message message)
        {
            Messages++;
            return true;
        }
    }

    /// <summary>Counts the calls of the life cycle of a scene component that takes no message of the bus, so the
    /// component of the child entity that does keeps receiving them.</summary>
    internal sealed class QuietSceneComponent : TransformComponent
    {
        public List<string> Calls { get; } = [];

        public override void Attach(Entity actor)
        {
            Calls.Add(Attached);
            base.Attach(actor);
        }

        public override void InitializeWithWorld(World world)
        {
            Calls.Add(Entered);
            base.InitializeWithWorld(world);
        }

        public override void Detach()
        {
            Calls.Add(Detached);
            base.Detach();
        }
    }

    /// <summary>Counts the calls of the life cycle of a component that is not a scene component.</summary>
    internal sealed class RecordingComponent : EntityComponent, IMessageable
    {
        public List<string> Calls { get; } = [];
        public int Messages { get; private set; }
        public int Updates { get; private set; }

        public override void Attach(Entity actor)
        {
            Calls.Add(Attached);
            base.Attach(actor);
        }

        public override void InitializeWithWorld(World world)
        {
            Calls.Add(Entered);
            base.InitializeWithWorld(world);
        }

        public override void Detach()
        {
            Calls.Add(Detached);
            base.Detach();
        }

        public override void Update(float elapsedTime)
        {
            Updates++;
            base.Update(elapsedTime);
        }

        public bool HandleMessage(Message message)
        {
            Messages++;
            return true;
        }

        public override EntityComponent Clone() => new RecordingComponent();
    }

    internal sealed class Tree
    {
        public World World;
        public Entity Entity;
        public Entity Child;
        public RecordingSceneComponent Root;
        public RecordingSceneComponent SceneChild;
        public QuietSceneComponent ChildRoot;
        public QuietSceneComponent ChildSceneChild;
        public RecordingComponent Listed;
        public RecordingComponent OnChild;

        public void ClearCalls()
        {
            Root.Calls.Clear();
            SceneChild.Calls.Clear();
            ChildRoot.Calls.Clear();
            ChildSceneChild.Calls.Clear();
            Listed.Calls.Clear();
            OnChild.Calls.Clear();
        }

        public void AssertEveryPlaceSaw(params string[] expected)
        {
            Assert.Equal(expected, Root.Calls);
            Assert.Equal(expected, SceneChild.Calls);
            Assert.Equal(expected, ChildRoot.Calls);
            Assert.Equal(expected, ChildSceneChild.Calls);
            Assert.Equal(expected, Listed.Calls);
            Assert.Equal(expected, OnChild.Calls);
        }

        public void AssertOwnersAre(bool attached)
        {
            Assert.Same(attached ? Entity : null, Root.Owner);
            Assert.Same(attached ? Entity : null, SceneChild.Owner);
            Assert.Same(attached ? Child : null, ChildRoot.Owner);
            Assert.Same(attached ? Child : null, ChildSceneChild.Owner);
            Assert.Same(attached ? Entity : null, Listed.Owner);
            Assert.Same(attached ? Child : null, OnChild.Owner);
        }
    }

    /// <summary>A world with a game that has no device, and a root entity in its list carrying a counting component at
    /// each of the four places. The counters are cleared once the entity is in.</summary>
    internal static Tree BuildTree(string name = "Parent")
    {
        var tree = new Tree
        {
            World = CreateWorld(),
            Root = new RecordingSceneComponent(),
            SceneChild = new RecordingSceneComponent(),
            ChildRoot = new QuietSceneComponent(),
            ChildSceneChild = new QuietSceneComponent(),
            Listed = new RecordingComponent(),
            OnChild = new RecordingComponent(),
        };

        tree.Root.AddChildComponent(tree.SceneChild);
        tree.Entity = new Entity { Name = name, RootComponent = tree.Root };
        tree.Entity.AddComponent(tree.Listed);
        tree.ChildRoot.AddChildComponent(tree.ChildSceneChild);
        tree.Child = new Entity { Name = name + "Child", RootComponent = tree.ChildRoot };
        tree.Child.AddComponent(tree.OnChild);
        tree.Entity.AddChild(tree.Child);

        EditorWorldEditingService.AddEntityReference(tree.World, new EntityReference { AssetId = Guid.Empty, Entity = tree.Entity });
        tree.ClearCalls();
        return tree;
    }

    /// <summary>An entity in the world's list, with a recording component of its own.</summary>
    private static (Entity Entity, RecordingSceneComponent Root) AddRootEntity(World world, string name)
    {
        var root = new RecordingSceneComponent();
        var entity = new Entity { Name = name, RootComponent = root };
        EditorWorldEditingService.AddEntityReference(world, new EntityReference { AssetId = Guid.Empty, Entity = entity });
        return (entity, root);
    }

    private static void MakeUpdatedEveryFrame(Entity entity)
    {
        entity.PolicySourceMode = EntityPolicySourceMode.Explicit;
        entity.TickPolicy = TickPolicy.EveryFrame;
    }

    // ---- RemoveEntityImmediate ----

    [Fact]
    public void RemoveEntityImmediate_DetachesTheWholeTreeOnce()
    {
        var tree = BuildTree();

        EditorWorldEditingService.RemoveEntity(tree.World, tree.Entity);

        tree.AssertEveryPlaceSaw(Detached);
        tree.AssertOwnersAre(attached: false);
        Assert.DoesNotContain(tree.Entity, tree.World.Entities);

        // Nothing detaches it a second time.
        tree.World.Update(1f / 60f);
        tree.World.ClearEntities();
        tree.AssertEveryPlaceSaw(Detached);
    }

    [Fact]
    public void EditorDeleteThenUndo_DetachesThenAttachesAndInitializesWithTheWorld_OnceEach()
    {
        var tree = BuildTree();

        EditorWorldEditingService.RemoveEntity(tree.World, tree.Entity);
        EditorWorldEditingService.AddEntity(tree.World, tree.Entity);

        tree.AssertEveryPlaceSaw(Detached, Attached, Entered);
        tree.AssertOwnersAre(attached: true);
        Assert.Contains(tree.Entity, tree.World.Entities);
    }

    [Fact]
    public void EditorDeleteThenUndoByReference_AttachesAndInitializesWithTheWorldOnce()
    {
        var tree = BuildTree();
        var reference = new EntityReference { AssetId = Guid.Empty, Entity = tree.Entity };

        EditorWorldEditingService.RemoveEntity(tree.World, tree.Entity);
        EditorWorldEditingService.AddEntityReference(tree.World, reference);

        tree.AssertEveryPlaceSaw(Detached, Attached, Entered);
        tree.AssertOwnersAre(attached: true);
    }

    [Fact]
    public void ADeletedEntityThatCameBack_IsDetachedAgainWhenItIsDeletedAgain()
    {
        var tree = BuildTree();

        EditorWorldEditingService.RemoveEntity(tree.World, tree.Entity);
        EditorWorldEditingService.AddEntity(tree.World, tree.Entity);
        EditorWorldEditingService.RemoveEntity(tree.World, tree.Entity);

        tree.AssertEveryPlaceSaw(Detached, Attached, Entered, Detached);
    }

    // ---- a child leaving an entity of the world ----

    [Fact]
    public void RemoveChild_OfAnEntityOfTheWorld_DetachesTheChildTreeOnce_AndTheChildGetsNoMoreMessages()
    {
        var tree = BuildTree();
        Assert.True(tree.World.MessageBus.SendMessage(Guid.NewGuid(), tree.Child.Id, 0.0, 1, null));
        Assert.Equal(1, tree.OnChild.Messages);

        tree.Entity.RemoveChild(tree.Child);

        Assert.Equal([Detached], tree.OnChild.Calls);
        Assert.Equal([Detached], tree.ChildRoot.Calls);
        Assert.Equal([Detached], tree.ChildSceneChild.Calls);
        Assert.Null(tree.OnChild.Owner);
        Assert.Null(tree.ChildSceneChild.Owner);
        Assert.Empty(tree.Root.Calls);
        Assert.Empty(tree.SceneChild.Calls);
        Assert.Empty(tree.Listed.Calls);
        Assert.False(tree.World.MessageBus.SendMessage(Guid.NewGuid(), tree.Child.Id, 0.0, 1, null));
        Assert.Equal(1, tree.OnChild.Messages);

        // The world does not detach it again when it is cleared: the child is no longer in the tree.
        tree.World.ClearEntities();
        Assert.Equal([Detached], tree.OnChild.Calls);
        Assert.Equal([Detached], tree.ChildSceneChild.Calls);
    }

    [Fact]
    public void RemoveChild_ThenAddChildAgain_AttachesAndInitializesWithTheWorldOnce()
    {
        var tree = BuildTree();

        tree.Entity.RemoveChild(tree.Child);
        tree.Entity.AddChild(tree.Child);

        Assert.Equal([Detached, Attached, Entered], tree.OnChild.Calls);
        Assert.Equal([Detached, Attached, Entered], tree.ChildSceneChild.Calls);
        Assert.Same(tree.Child, tree.OnChild.Owner);
        Assert.Same(tree.Child, tree.ChildSceneChild.Owner);
        Assert.True(tree.World.MessageBus.SendMessage(Guid.NewGuid(), tree.Child.Id, 0.0, 1, null));
    }

    [Fact]
    public void AChildAddedWithAddChild_ToAnEntityOfTheWorld_ReceivesMessagesOfTheBus()
    {
        var tree = BuildTree();
        var component = new RecordingComponent();
        var newChild = new Entity { Name = "Sword", RootComponent = new LightComponent() };
        newChild.AddComponent(component);

        tree.Entity.AddChild(newChild);

        Assert.True(tree.World.MessageBus.SendMessage(Guid.NewGuid(), newChild.Id, 0.0, 1, null));
        Assert.Equal(1, component.Messages);
    }

    // ---- Destroy on a child entity ----

    [Fact]
    public void DestroyOfAChild_ThenWorldUpdate_RemovesItFromItsParent_DetachesItOnce_AndItIsNoLongerUpdated()
    {
        var tree = BuildTree();
        MakeUpdatedEveryFrame(tree.Entity);
        MakeUpdatedEveryFrame(tree.Child);
        tree.World.Update(1f / 60f);
        var updatesBefore = tree.OnChild.Updates;
        Assert.True(updatesBefore > 0);

        tree.Child.Destroy();

        // Destroy only raises flags: the child is removed by the next update of the world.
        Assert.Same(tree.Entity, tree.Child.Parent);
        Assert.Empty(tree.OnChild.Calls);

        tree.World.Update(1f / 60f);

        Assert.Null(tree.Child.Parent);
        Assert.DoesNotContain(tree.Child, tree.Entity.Children);
        Assert.Equal([Detached], tree.OnChild.Calls);
        Assert.Equal([Detached], tree.ChildSceneChild.Calls);
        Assert.Null(tree.OnChild.Owner);
        Assert.Null(tree.ChildSceneChild.Owner);
        var updatesAfterRemoval = tree.OnChild.Updates;

        tree.World.Update(1f / 60f);
        tree.World.Update(1f / 60f);

        Assert.Equal(updatesAfterRemoval, tree.OnChild.Updates);
        Assert.Equal([Detached], tree.OnChild.Calls);
        Assert.Equal([Detached], tree.ChildSceneChild.Calls);
        Assert.Empty(tree.Root.Calls);
        Assert.Empty(tree.Listed.Calls);
        Assert.False(tree.World.MessageBus.SendMessage(Guid.NewGuid(), tree.Child.Id, 0.0, 1, null));
    }

    [Fact]
    public void ADestroyedChildWhoseParentLeavesTheWorldBeforeTheUpdate_IsDetachedOnce()
    {
        var tree = BuildTree();

        tree.Child.Destroy();
        EditorWorldEditingService.RemoveEntity(tree.World, tree.Entity);
        tree.World.Update(1f / 60f);

        tree.AssertEveryPlaceSaw(Detached);
        Assert.Same(tree.Entity, tree.Child.Parent);
    }

    [Fact]
    public void ADestroyedChildThatIsReActivatedBeforeTheUpdate_StaysUnderItsParent()
    {
        var tree = BuildTree();

        tree.Child.Destroy();
        tree.Child.ReActivate();
        tree.World.Update(1f / 60f);

        Assert.Same(tree.Entity, tree.Child.Parent);
        Assert.Empty(tree.OnChild.Calls);
    }

    [Fact]
    public void EditorDeleteOfAChildThenUndo_DetachesOnceThenAttachesAndInitializesOnce_AndTheUpdateDoesNotDetachItAgain()
    {
        var tree = BuildTree();

        EditorWorldEditingService.DetachEntity(tree.World, tree.Child);
        Assert.Equal([Detached], tree.OnChild.Calls);

        Assert.Equal([Detached], tree.ChildSceneChild.Calls);
        tree.World.Update(1f / 60f);
        Assert.Equal([Detached], tree.OnChild.Calls);
        Assert.Equal([Detached], tree.ChildSceneChild.Calls);

        EditorWorldEditingService.AttachEntity(tree.World, tree.Child, tree.Entity);
        tree.World.Update(1f / 60f);

        Assert.Equal([Detached, Attached, Entered], tree.OnChild.Calls);
        Assert.Equal([Detached, Attached, Entered], tree.ChildSceneChild.Calls);
        Assert.Same(tree.Entity, tree.Child.Parent);
        Assert.Same(tree.Child, tree.OnChild.Owner);
        Assert.Same(tree.Child, tree.ChildSceneChild.Owner);
        Assert.Empty(tree.Root.Calls);
    }

    // ---- moves ----

    [Fact]
    public void ARootMovedUnderAnotherEntityAndBack_IsDetachedAttachedAndInitializedOnceAtEachStep_AndKeepsItsBusEndpoint()
    {
        var tree = BuildTree();
        var (newParent, _) = AddRootEntity(tree.World, "NewParent");
        Assert.True(tree.World.MessageBus.SendMessage(Guid.NewGuid(), tree.Child.Id, 0.0, 1, null));
        Assert.Equal(1, tree.OnChild.Messages);
        Assert.True(tree.World.MessageBus.SendMessage(Guid.NewGuid(), tree.Entity.Id, 0.0, 1, null));
        Assert.Equal(1, tree.Root.Messages);

        // Under the other entity.
        EditorWorldEditingService.DetachEntity(tree.World, tree.Entity);
        EditorWorldEditingService.AttachEntity(tree.World, tree.Entity, newParent);

        tree.AssertEveryPlaceSaw(Detached, Attached, Entered);
        tree.AssertOwnersAre(attached: true);
        Assert.Same(newParent, tree.Entity.Parent);
        Assert.True(tree.World.MessageBus.SendMessage(Guid.NewGuid(), tree.Entity.Id, 0.0, 1, null));
        Assert.True(tree.World.MessageBus.SendMessage(Guid.NewGuid(), tree.Child.Id, 0.0, 1, null));
        Assert.Equal(2, tree.Root.Messages);
        Assert.Equal(2, tree.OnChild.Messages);

        // And back to the world's list.
        EditorWorldEditingService.DetachEntity(tree.World, tree.Entity);
        EditorWorldEditingService.AttachEntity(tree.World, tree.Entity, null);

        tree.AssertEveryPlaceSaw(Detached, Attached, Entered, Detached, Attached, Entered);
        tree.AssertOwnersAre(attached: true);
        Assert.Null(tree.Entity.Parent);
        Assert.Contains(tree.Entity, tree.World.Entities);
        Assert.True(tree.World.MessageBus.SendMessage(Guid.NewGuid(), tree.Entity.Id, 0.0, 1, null));
        Assert.True(tree.World.MessageBus.SendMessage(Guid.NewGuid(), tree.Child.Id, 0.0, 1, null));
        Assert.Equal(3, tree.Root.Messages);
        Assert.Equal(3, tree.OnChild.Messages);

        tree.World.Update(1f / 60f);
        tree.AssertEveryPlaceSaw(Detached, Attached, Entered, Detached, Attached, Entered);
    }

    [Fact]
    public void AChildMovedToAnotherParent_IsDetachedAttachedAndInitializedOnce()
    {
        var tree = BuildTree();
        var (newParent, _) = AddRootEntity(tree.World, "NewParent");

        EditorWorldEditingService.DetachEntity(tree.World, tree.Child);
        EditorWorldEditingService.AttachEntity(tree.World, tree.Child, newParent);
        tree.World.Update(1f / 60f);

        Assert.Equal([Detached, Attached, Entered], tree.OnChild.Calls);
        Assert.Same(newParent, tree.Child.Parent);
        Assert.Same(tree.Child, tree.OnChild.Owner);
        Assert.Equal([Detached, Attached, Entered], tree.ChildSceneChild.Calls);
        Assert.Same(tree.Child, tree.ChildSceneChild.Owner);
        Assert.Empty(tree.Root.Calls);
        Assert.True(tree.World.MessageBus.SendMessage(Guid.NewGuid(), tree.Child.Id, 0.0, 1, null));
    }

    // ---- real components ----

    public enum RealSprite
    {
        Animated,
        Static,
    }

    private sealed class CountingAnimatedSprite : AnimatedSpriteComponent
    {
        public List<string> Calls { get; } = [];

        public override void Attach(Entity actor)
        {
            Calls.Add(Attached);
            base.Attach(actor);
        }

        public override void InitializeWithWorld(World world)
        {
            Calls.Add(Entered);
            base.InitializeWithWorld(world);
        }

        public override void Detach()
        {
            Calls.Add(Detached);
            base.Detach();
        }
    }

    private sealed class CountingStaticSprite : StaticSpriteComponent
    {
        public List<string> Calls { get; } = [];

        public override void Attach(Entity actor)
        {
            Calls.Add(Attached);
            base.Attach(actor);
        }

        public override void InitializeWithWorld(World world)
        {
            Calls.Add(Entered);
            base.InitializeWithWorld(world);
        }

        public override void Detach()
        {
            Calls.Add(Detached);
            base.Detach();
        }
    }

    private static (SceneComponent Component, List<string> Calls) CreateSprite(RealSprite kind)
    {
        if (kind == RealSprite.Animated)
        {
            var animated = new CountingAnimatedSprite();
            return (animated, animated.Calls);
        }

        var sprite = new CountingStaticSprite();
        return (sprite, sprite.Calls);
    }

    /// <summary>A world holding a root entity "Holder" and a root entity "Sprite" whose root component is the real sprite.</summary>
    private static (World World, Entity Holder, Entity SpriteEntity, SceneComponent Sprite, List<string> Calls) BuildSpriteWorld(RealSprite kind)
    {
        var world = CreateWorld();
        var (sprite, calls) = CreateSprite(kind);
        var spriteEntity = new Entity { Name = "SpriteEntity", RootComponent = sprite };
        EditorWorldEditingService.AddEntityReference(world, new EntityReference { AssetId = Guid.Empty, Entity = spriteEntity });
        var (holder, _) = AddRootEntity(world, "Holder");
        calls.Clear();
        return (world, holder, spriteEntity, sprite, calls);
    }

    [Theory]
    [InlineData(RealSprite.Animated)]
    [InlineData(RealSprite.Static)]
    public void ARealSpriteOnARoot_SurvivesEditorDeleteAndUndo(RealSprite kind)
    {
        var (world, _, entity, sprite, calls) = BuildSpriteWorld(kind);

        var exception = Record.Exception(() =>
        {
            EditorWorldEditingService.RemoveEntity(world, entity);
            Assert.Null(sprite.Owner);
            EditorWorldEditingService.AddEntity(world, entity);
            world.Update(1f / 60f);
        });

        Assert.Null(exception);
        Assert.Equal([Detached, Attached, Entered], calls);
        Assert.Same(entity, sprite.Owner);
    }

    [Theory]
    [InlineData(RealSprite.Animated)]
    [InlineData(RealSprite.Static)]
    public void ARealSpriteOnAChild_SurvivesEditorDeleteAndUndo_FollowedByWorldUpdates(RealSprite kind)
    {
        var (world, holder, _, _, _) = BuildSpriteWorld(kind);
        var (sprite, calls) = CreateSprite(kind);
        var child = new Entity { Name = "SpriteChild", RootComponent = sprite };
        holder.AddChild(child);
        calls.Clear();

        var exception = Record.Exception(() =>
        {
            EditorWorldEditingService.DetachEntity(world, child);
            world.Update(1f / 60f);
            Assert.Equal([Detached], calls);
            EditorWorldEditingService.AttachEntity(world, child, holder);
            world.Update(1f / 60f);
        });

        Assert.Null(exception);
        Assert.Equal([Detached, Attached, Entered], calls);
        Assert.Same(child, sprite.Owner);
        Assert.Same(holder, child.Parent);
        Assert.Contains(child, holder.Children);
    }

    [Theory]
    [InlineData(RealSprite.Animated)]
    [InlineData(RealSprite.Static)]
    public void ARealSpriteOnARoot_SurvivesBeingMovedUnderAnotherEntityAndBack(RealSprite kind)
    {
        var (world, holder, entity, sprite, calls) = BuildSpriteWorld(kind);

        var exception = Record.Exception(() =>
        {
            EditorWorldEditingService.DetachEntity(world, entity);
            EditorWorldEditingService.AttachEntity(world, entity, holder);
            world.Update(1f / 60f);
            Assert.Equal([Detached, Attached, Entered], calls);
            Assert.Same(entity, sprite.Owner);

            EditorWorldEditingService.DetachEntity(world, entity);
            EditorWorldEditingService.AttachEntity(world, entity, null);
            world.Update(1f / 60f);
        });

        Assert.Null(exception);
        Assert.Equal([Detached, Attached, Entered, Detached, Attached, Entered], calls);
        Assert.Same(entity, sprite.Owner);
        Assert.Contains(entity, world.Entities);
    }

    [Theory]
    [InlineData(RealSprite.Animated)]
    [InlineData(RealSprite.Static)]
    public void ARealSpriteOnAChild_SurvivesBeingMovedToAnotherParent(RealSprite kind)
    {
        var (world, holder, spriteEntity, _, _) = BuildSpriteWorld(kind);
        var (sprite, calls) = CreateSprite(kind);
        var child = new Entity { Name = "SpriteChild", RootComponent = sprite };
        holder.AddChild(child);
        calls.Clear();

        var exception = Record.Exception(() =>
        {
            EditorWorldEditingService.DetachEntity(world, child);
            EditorWorldEditingService.AttachEntity(world, child, spriteEntity);
            world.Update(1f / 60f);
        });

        Assert.Null(exception);
        Assert.Equal([Detached, Attached, Entered], calls);
        Assert.Same(child, sprite.Owner);
        Assert.Same(spriteEntity, child.Parent);
    }

    // ---- helpers ----

    /// <summary>A world with a game that has no device: <c>RuntimeHelpers.GetUninitializedObject</c> skips the constructor of the
    /// game, so its component collection and the manager read by <c>World.Update</c> are given by hand
    /// (as <see cref="WorldChildEntityInWorldListTests"/> does).</summary>
    internal static World CreateWorld()
    {
        var world = new World { Name = "EntityLeavesWorldDetachWorld" };

        var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
        var componentsField = typeof(Microsoft.Xna.Framework.Game).GetField("_components", BindingFlags.Instance | BindingFlags.NonPublic)!;
        componentsField.SetValue(game, new Microsoft.Xna.Framework.GameComponentCollection());

        var gameManager = (GameManager)RuntimeHelpers.GetUninitializedObject(typeof(GameManager));
        var viewManagerField = typeof(GameManager).GetField("<ViewManager>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!;
        viewManagerField.SetValue(gameManager, new CasaEngine.Framework.Rendering.ViewManager());
        var gameManagerField = typeof(CasaEngineGame).GetField("<GameManager>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!;
        gameManagerField.SetValue(game, gameManager);

        game.ExecutionPolicy = GameplayExecutionPolicies.Runtime;
        var gameProperty = typeof(World).GetProperty(nameof(World.Game), BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        Assert.NotNull(gameProperty);
        gameProperty!.SetValue(world, game);
        return world;
    }
}

/// <summary>ADR-0173 on the audio components: what a deletion or a removal gives back, through the fallback backend.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public class EntityLeavesWorldAudioTests
{
    [Fact]
    public void ALoopingSoundEmitter_StopsWhenItsEntityIsDeleted()
    {
        using var rig = new SpatialRig(SpatialBackendKind.Fallback);
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var emitter = new SoundEmitterComponent { IsLoopedOverride = true };
        var entity = new Entity { Name = "Speaker", RootComponent = emitter };
        emitter.BindServicesForTests(rig.Service, rig.CreateAsset());
        EditorWorldEditingService.AddEntityReference(world, new EntityReference { AssetId = Guid.Empty, Entity = entity });
        emitter.Play();
        rig.Tick(2);
        var voice = emitter.VoiceForTests;
        Assert.True(rig.Service.IsAlive(voice));

        EditorWorldEditingService.RemoveEntity(world, entity);
        rig.Tick();

        Assert.False(rig.Service.IsAlive(voice));
        Assert.False(emitter.IsPlaying);
    }

    [Fact]
    public void ALoopingSoundEmitterOfAChild_StopsWhenTheChildIsRemoved()
    {
        using var rig = new SpatialRig(SpatialBackendKind.Fallback);
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var parent = new Entity { Name = "Parent", RootComponent = new LightComponent() };
        EditorWorldEditingService.AddEntityReference(world, new EntityReference { AssetId = Guid.Empty, Entity = parent });
        var emitter = new SoundEmitterComponent { IsLoopedOverride = true };
        var child = new Entity { Name = "Speaker", RootComponent = emitter };
        emitter.BindServicesForTests(rig.Service, rig.CreateAsset());
        parent.AddChild(child);
        emitter.Play();
        rig.Tick(2);
        var voice = emitter.VoiceForTests;
        Assert.True(rig.Service.IsAlive(voice));

        parent.RemoveChild(child);
        rig.Tick();

        Assert.False(rig.Service.IsAlive(voice));
    }

    [Fact]
    public void AnAudioListenerOfAChild_IsNoLongerRegisteredOnceTheChildIsRemoved_AndIsAgainWhenItComesBack()
    {
        using var rig = new SpatialRig(SpatialBackendKind.Fallback);
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var parent = new Entity { Name = "Parent", RootComponent = new LightComponent() };
        EditorWorldEditingService.AddEntityReference(world, new EntityReference { AssetId = Guid.Empty, Entity = parent });
        var listener = new AudioListenerComponent();
        var child = new Entity { Name = "Ears", RootComponent = listener };
        parent.AddChild(child);
        listener.BindServiceForTests(rig.Service);
        Assert.True(rig.Service.HasListener);

        parent.RemoveChild(child);

        Assert.False(rig.Service.HasListener);
        Assert.False(listener.IsRegistered);

        parent.AddChild(child);

        Assert.True(rig.Service.HasListener);
        Assert.True(listener.IsRegistered);
    }

    [Fact]
    public void AnAudioListenerOfAChild_IsNoLongerRegisteredOnceTheChildIsDestroyedAndTheWorldUpdated()
    {
        using var rig = new SpatialRig(SpatialBackendKind.Fallback);
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var parent = new Entity { Name = "Parent", RootComponent = new LightComponent() };
        EditorWorldEditingService.AddEntityReference(world, new EntityReference { AssetId = Guid.Empty, Entity = parent });
        var listener = new AudioListenerComponent();
        var child = new Entity { Name = "Ears", RootComponent = listener };
        parent.AddChild(child);
        listener.BindServiceForTests(rig.Service);

        child.Destroy();
        world.Update(1f / 60f);

        Assert.False(rig.Service.HasListener);
        Assert.Null(child.Parent);
    }
}
