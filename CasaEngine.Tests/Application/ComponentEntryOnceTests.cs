using System.Collections;
using System.Reflection;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Application;

/// <summary>
/// ADR-0250: the engine enters a component once. A root set, or a scene child added, on an entity that is already
/// initialized is initialized and, in a world, initialized with the world, once; the same root set again does
/// nothing; cloning never enters; a scene child has its <c>Initialize</c> guard set by the cascade.
/// </summary>
public class ComponentEntryOnceTests
{
    /// <summary>Counts the entry calls of a scene component. <see cref="Initializations"/> counts the runs of
    /// <c>InitializePrivate</c>, that is the calls of <c>Initialize</c> that went through its guard.</summary>
    internal sealed class CountingScene : SceneComponent
    {
        public int Initializations { get; private set; }
        public int Entries { get; private set; }
        public int Attaches { get; private set; }
        public int Detaches { get; private set; }

        public CountingScene()
        {
        }

        private CountingScene(CountingScene other) : base(other)
        {
        }

        protected override void InitializePrivate()
        {
            Initializations++;
            base.InitializePrivate();
        }

        public override void InitializeWithWorld(World world)
        {
            Entries++;
            base.InitializeWithWorld(world);
        }

        public override void Attach(Entity actor)
        {
            Attaches++;
            base.Attach(actor);
        }

        public override void Detach()
        {
            Detaches++;
            base.Detach();
        }

        public override CountingScene Clone() => new(this);
    }

    /// <summary>Counts the entry calls of a component that is not a scene component.</summary>
    internal sealed class CountingComponent : EntityComponent
    {
        public int Initializations { get; private set; }
        public int Entries { get; private set; }

        protected override void InitializePrivate()
        {
            Initializations++;
            base.InitializePrivate();
        }

        public override void InitializeWithWorld(World world)
        {
            Entries++;
            base.InitializeWithWorld(world);
        }

        public override EntityComponent Clone() => new CountingComponent();
    }

    private static Entity EnterWorld(World world, Entity entity)
    {
        EditorWorldEditingService.AddEntityReference(world, new EntityReference { AssetId = Guid.Empty, Entity = entity });
        return entity;
    }

    private static void AssertEnteredOnce(CountingScene component)
    {
        Assert.Equal(1, component.Initializations);
        Assert.Equal(1, component.Entries);
    }

    // ---- root component ----

    [Fact]
    public void RootSetOnAnEntityOfTheWorld_IsInitializedAndEnteredOnce()
    {
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var entity = EnterWorld(world, new Entity { Name = "Entity" });
        var root = new CountingScene();

        entity.RootComponent = root;

        AssertEnteredOnce(root);
        Assert.Same(entity, root.Owner);
    }

    [Fact]
    public void TheSameRootAssignedAgain_DoesNothing()
    {
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var root = new CountingScene();
        var entity = EnterWorld(world, new Entity { Name = "Entity", RootComponent = root });
        Assert.Equal(1, root.Attaches);
        AssertEnteredOnce(root);

        entity.RootComponent = root;

        Assert.Equal(1, root.Attaches);
        Assert.Equal(0, root.Detaches);
        AssertEnteredOnce(root);
        Assert.Same(entity, root.Owner);
    }

    [Fact]
    public void ARootReplacedByAnotherOne_DetachesTheOldAndEntersTheNewOnce()
    {
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var first = new CountingScene();
        var entity = EnterWorld(world, new Entity { Name = "Entity", RootComponent = first });

        var second = new CountingScene();
        entity.RootComponent = second;

        Assert.Equal(1, first.Detaches);
        Assert.Null(first.Owner);
        AssertEnteredOnce(first);
        AssertEnteredOnce(second);
    }

    [Fact]
    public void RootSetOnAnInitializedEntityOutsideAWorld_IsInitializedButNotEntered_ThenEntersOnceWithTheEntity()
    {
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var entity = new Entity { Name = "Entity" };
        entity.Initialize();
        var root = new CountingScene();

        entity.RootComponent = root;

        Assert.Equal(1, root.Initializations);
        Assert.Equal(0, root.Entries);

        EnterWorld(world, entity);

        AssertEnteredOnce(root);
    }

    [Fact]
    public void RootSetOnAnEntityThatIsNotInitialized_EntersNothingUntilTheEntityEnters()
    {
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var entity = new Entity { Name = "Entity" };
        var root = new CountingScene();

        entity.RootComponent = root;

        Assert.Equal(0, root.Initializations);
        Assert.Equal(0, root.Entries);

        EnterWorld(world, entity);

        AssertEnteredOnce(root);
    }

    // ---- scene child ----

    [Fact]
    public void SceneChildAddedOnAnEntityOfTheWorld_IsInitializedAndEnteredOnce_AndItsChildToo()
    {
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var root = new CountingScene();
        EnterWorld(world, new Entity { Name = "Entity", RootComponent = root });

        var child = new CountingScene();
        var grandChild = new CountingScene();
        child.AddChildComponent(grandChild);
        root.AddChildComponent(child);

        AssertEnteredOnce(child);
        AssertEnteredOnce(grandChild);
        AssertEnteredOnce(root);
    }

    [Fact]
    public void SceneChildAddedOutOfAWorld_IsEnteredOnceWithItsEntity()
    {
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var root = new CountingScene();
        var entity = new Entity { Name = "Entity", RootComponent = root };
        var child = new CountingScene();

        root.AddChildComponent(child);

        Assert.Equal(0, child.Initializations);
        Assert.Equal(0, child.Entries);

        EnterWorld(world, entity);

        AssertEnteredOnce(child);
        AssertEnteredOnce(root);
    }

    [Fact]
    public void SceneChildAddedToAComponentWithNoOwner_IsNotEntered()
    {
        var root = new CountingScene();
        var child = new CountingScene();

        root.AddChildComponent(child);

        Assert.Equal(0, child.Initializations);
        Assert.Equal(0, child.Entries);
        Assert.Null(child.Owner);
    }

    [Fact]
    public void SceneChildRemovedThenAddedAgain_IsEnteredAgainButInitializedOnce()
    {
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var root = new CountingScene();
        var child = new CountingScene();
        root.AddChildComponent(child);
        EnterWorld(world, new Entity { Name = "Entity", RootComponent = root });

        root.RemoveChildComponent(child);
        root.AddChildComponent(child);

        Assert.Equal(1, child.Initializations);
        Assert.Equal(2, child.Entries);
    }

    [Fact]
    public void ListComponentAddedOnAnEntityOfTheWorld_IsEnteredOnce()
    {
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var entity = EnterWorld(world, new Entity { Name = "Entity", RootComponent = new CountingScene() });
        var listed = new CountingComponent();

        entity.AddComponent(listed);

        Assert.Equal(1, listed.Initializations);
        Assert.Equal(1, listed.Entries);
    }

    // ---- L14 ----

    [Fact]
    public void ASceneChild_HasItsInitializeGuardSetByTheCascade()
    {
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var root = new CountingScene();
        var child = new CountingScene();
        root.AddChildComponent(child);
        EnterWorld(world, new Entity { Name = "Entity", RootComponent = root });
        Assert.Equal(1, child.Initializations);

        // A later Initialize (the editor puts a removed child back) does not run InitializePrivate again.
        child.Initialize();
        root.Initialize();

        Assert.Equal(1, child.Initializations);
        Assert.Equal(1, root.Initializations);
    }

    // ---- clone ----

    [Fact]
    public void CloneOfAnEntityOfTheWorld_EntersNothingOnItsClonedChild_UntilTheDuplicateEnters()
    {
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var root = new CountingScene { Name = "Root" };
        var child = new CountingScene { Name = "Child" };
        root.AddChildComponent(child);
        var original = EnterWorld(world, new Entity { Name = "Original", RootComponent = root });
        AssertEnteredOnce(child);

        var duplicate = original.Clone();

        var clonedRoot = Assert.IsType<CountingScene>(duplicate.RootComponent);
        var clonedChild = Assert.IsType<CountingScene>(Assert.Single(clonedRoot.Children));
        Assert.NotSame(child, clonedChild);
        foreach (var cloned in new[] { clonedRoot, clonedChild })
        {
            Assert.Equal(0, cloned.Initializations);
            Assert.Equal(0, cloned.Entries);
        }

        // The original is untouched by the cloning, and the clone is attached to its own entity.
        AssertEnteredOnce(child);
        AssertEnteredOnce(root);
        Assert.Same(duplicate, clonedRoot.Owner);
        Assert.Same(duplicate, clonedChild.Owner);

        EditorWorldEditingService.AttachEntity(world, duplicate, null);

        AssertEnteredOnce(clonedRoot);
        AssertEnteredOnce(clonedChild);
        AssertEnteredOnce(child);
        AssertEnteredOnce(root);
    }

    [Fact]
    public void CloneOfASceneComponentWithChildren_EntersNothing()
    {
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var root = new CountingScene();
        root.AddChildComponent(new CountingScene());
        EnterWorld(world, new Entity { Name = "Entity", RootComponent = root });

        var clone = (CountingScene)root.Clone();

        var clonedChild = Assert.IsType<CountingScene>(Assert.Single(clone.Children));
        Assert.Equal(0, clonedChild.Initializations);
        Assert.Equal(0, clonedChild.Entries);
    }

    // ---- StaticModelComponent ----

    private sealed class ModelLoader : IAssetLoader
    {
        public object LoadAsset(string fileName, AssetContentManager assetContentManager)
        {
            // A root node with one child node, both without a mesh: two generated sub-components, no GraphicsDevice.
            var model = new StaticModel();
            var root = new StaticModelNode { Name = "root" };
            root.Children.Add(new StaticModelNode { Name = "child" });
            model.RootNode = root;
            return model;
        }

        public bool IsFileSupported(string fileName) => true;
    }

    /// <summary>The game components, whose enumeration each generated sub-component does once when it is entered.</summary>
    private sealed class CountingComponentList : List<IGameComponent>, IEnumerable<IGameComponent>
    {
        public int Enumerations { get; private set; }

        IEnumerator<IGameComponent> IEnumerable<IGameComponent>.GetEnumerator()
        {
            Enumerations++;
            return GetEnumerator();
        }
    }

    private static void CollectGenerated(SceneComponent parent, List<StaticModelSubMeshComponent> generated)
    {
        foreach (var child in parent.Children)
        {
            if (child is StaticModelSubMeshComponent { IsGeneratedFromModel: true } sub)
            {
                generated.Add(sub);
            }

            CollectGenerated(child, generated);
        }
    }

    private static readonly Guid ModelAssetId = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee");

    [Fact]
    public void StaticModelComponent_EntersItsGeneratedSubComponentsOnce()
    {
        var infos = new Dictionary<Guid, AssetInfo>
        {
            [ModelAssetId] = new AssetInfo(ModelAssetId) { Name = "prop", FileName = "prop.static_model" },
        };
        var manager = new AssetContentManager
        {
            RuntimeContext = new EngineRuntimeContext(null, Path.GetTempPath(), id => infos.GetValueOrDefault(id)),
        };
        manager.RegisterAssetLoader(typeof(StaticModel), new ModelLoader());

        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var game = world.Game;
        var backingField = typeof(CasaEngineGame).GetField("<AssetContentManager>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(backingField);
        backingField!.SetValue(game, manager);

        // The components of the game, enumerated once by each sub-component entered.
        var counting = new CountingComponentList();
        var itemsField = typeof(System.Collections.ObjectModel.Collection<IGameComponent>).GetField("items", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(itemsField);
        itemsField!.SetValue(game.Components, counting);

        var model = new StaticModelComponent { StaticModelAssetId = ModelAssetId };
        EnterWorld(world, new Entity { Name = "Prop", RootComponent = model });

        var generated = new List<StaticModelSubMeshComponent>();
        CollectGenerated(model, generated);
        Assert.Equal(2, generated.Count);
        Assert.Equal(generated.Count, counting.Enumerations);
        var guard = typeof(CasaEngine.Framework.Common.ObjectBase).GetField("_isInitialized", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(guard);
        foreach (var sub in generated)
        {
            Assert.True((bool)guard!.GetValue(sub)!);
            Assert.Same(model.Owner, sub.Owner);
        }
    }
}
