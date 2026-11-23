using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Xunit;
using Component = CasaEngine.Framework.Scene.Entities.Components.StaticModelComponent;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Scene;

/// <summary>
/// ADR-0037: StaticModelComponent holds its StaticModel through a counted handle and gives it back in
/// Detach.
/// </summary>
public class StaticModelComponentAssetHandleTests
{
    private static readonly Guid StaticModelId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");

    private sealed class StaticModelLoader : IAssetLoader
    {
        public int Loads;

        /// <summary>A root node with one child node, both without a mesh: two generated children, still no GraphicsDevice.</summary>
        public bool WithNodeHierarchy;

        public object LoadAsset(string fileName, AssetContentManager assetContentManager)
        {
            Loads++;
            // By default no RootNode and no meshes: Initialize/NormalizeMaterialOverrides stay pure data and the
            // generated-hierarchy build is skipped, so the test needs no GraphicsDevice.
            var model = new StaticModel();
            if (WithNodeHierarchy)
            {
                var root = new StaticModelNode { Name = "root" };
                root.Children.Add(new StaticModelNode { Name = "child" });
                model.RootNode = root;
            }

            return model;
        }

        public bool IsFileSupported(string fileName) => true;
    }

    private static int CountGeneratedChildren(SceneComponent parent)
    {
        var count = 0;
        for (var index = 0; index < parent.Children.Count; index++)
        {
            if (parent.Children[index] is StaticModelSubMeshComponent { IsGeneratedFromModel: true })
            {
                count++;
            }
        }

        return count;
    }

    private static AssetContentManager NewManager(out StaticModelLoader loader, bool withNodeHierarchy = false)
    {
        var infos = new Dictionary<Guid, AssetInfo>
        {
            [StaticModelId] = new AssetInfo(StaticModelId) { Name = "prop", FileName = "prop.static_model" },
        };

        var manager = new AssetContentManager
        {
            RuntimeContext = new EngineRuntimeContext(null, Path.GetTempPath(), id => infos.GetValueOrDefault(id)),
        };

        loader = new StaticModelLoader { WithNodeHierarchy = withNodeHierarchy };
        manager.RegisterAssetLoader(typeof(StaticModel), loader);
        return manager;
    }

    private static World CreateWorld(AssetContentManager assetContentManager)
    {
        var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
        // The generated sub-mesh components look up the renderer among the game components.
        var componentsField = typeof(Microsoft.Xna.Framework.Game).GetField("_components", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(componentsField);
        componentsField.SetValue(game, new Microsoft.Xna.Framework.GameComponentCollection());
        SetBackingField(game, nameof(CasaEngineGame.AssetContentManager), assetContentManager);

        var world = new World();
        SetBackingField(world, nameof(World.Game), game);
        return world;
    }

    private static Component CreateAttachedComponent(AssetContentManager assetContentManager, Guid staticModelAssetId, out Entity entity)
    {
        var world = CreateWorld(assetContentManager);

        entity = new Entity();
        var component = new Component { StaticModelAssetId = staticModelAssetId };
        entity.RootComponent = component;
        entity.InitializeWithWorld(world);

        return component;
    }

    private static void SetBackingField(object instance, string propertyName, object value)
    {
        var field = instance.GetType().GetField($"<{propertyName}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        field!.SetValue(instance, value);
    }

    [Fact]
    public void InitializeWithWorld_AcquiresTheStaticModel_HeldUntilDetach()
    {
        var manager = NewManager(out var loader);
        var component = CreateAttachedComponent(manager, StaticModelId, out _);

        Assert.NotNull(component.StaticModel);
        Assert.Equal(1, loader.Loads);
        Assert.Equal(0, manager.CollectUnreferenced());

        component.Detach();

        Assert.Equal(1, manager.CollectUnreferenced());
    }

    [Fact]
    public void SecondInitializeWithWorld_ReleasesThePreviousStaticModelHandle()
    {
        var manager = NewManager(out var loader);
        var component = CreateAttachedComponent(manager, StaticModelId, out var entity);

        // A component that already holds a model for this asset id does not reacquire it.
        component.InitializeWithWorld(entity.World);

        Assert.Equal(1, loader.Loads);
        Assert.Equal(0, manager.CollectUnreferenced());

        component.Detach();
        Assert.Equal(1, manager.CollectUnreferenced());
    }

    [Fact]
    public void ClearingTheAssetId_ReleasesTheHandle()
    {
        var manager = NewManager(out _);
        var component = CreateAttachedComponent(manager, StaticModelId, out var entity);

        component.StaticModelAssetId = Guid.Empty;
        component.InitializeWithWorld(entity.World);

        Assert.Null(component.StaticModel);
        Assert.Equal(1, manager.CollectUnreferenced());
    }

    [Fact]
    public void Detach_ForgetsTheModelTakenFromTheHandle_AndAReEntryAcquiresItOnce()
    {
        var manager = NewManager(out var loader);
        var component = CreateAttachedComponent(manager, StaticModelId, out var entity);
        var world = entity.World;

        component.Detach();

        // The hold is given back and the model forgotten: nothing keeps an unloaded asset.
        Assert.Null(component.StaticModel);
        Assert.Equal(1, manager.CollectUnreferenced());

        entity.AttachDetachedComponents();
        entity.InitializeWithWorld(world);

        Assert.NotNull(component.StaticModel);
        Assert.Equal(2, loader.Loads);
        // Held once again: a collection frees nothing, and one Detach gives the single hold back.
        Assert.Equal(0, manager.CollectUnreferenced());

        component.Detach();

        Assert.Equal(1, manager.CollectUnreferenced());
    }

    [Fact]
    public void Detach_AReEntryBeforeAnyCollection_TakesTheModelAgainWithoutLoadingItTwice()
    {
        var manager = NewManager(out var loader);
        var component = CreateAttachedComponent(manager, StaticModelId, out var entity);
        var world = entity.World;

        component.Detach();
        entity.AttachDetachedComponents();
        entity.InitializeWithWorld(world);

        Assert.NotNull(component.StaticModel);
        Assert.Equal(1, loader.Loads);
        Assert.Equal(0, manager.CollectUnreferenced());

        component.Detach();
        Assert.Equal(1, manager.CollectUnreferenced());
    }

    [Fact]
    public void Detach_KeepsAModelSetByCode()
    {
        var manager = NewManager(out _);
        var component = CreateAttachedComponent(manager, Guid.Empty, out var entity);
        var world = entity.World;
        var model = new StaticModel();
        component.StaticModel = model;

        component.Detach();

        Assert.Same(model, component.StaticModel);

        entity.AttachDetachedComponents();
        entity.InitializeWithWorld(world);

        Assert.Same(model, component.StaticModel);
    }

    [Fact]
    public void Detach_KeepsAModelSetByCode_EvenWithAnAssetId()
    {
        var manager = NewManager(out var loader);
        var entity = new Entity();
        var component = new Component { StaticModelAssetId = StaticModelId };
        var model = new StaticModel();
        component.StaticModel = model;
        entity.RootComponent = component;
        entity.InitializeWithWorld(CreateWorld(manager));

        // The model set by code is not replaced by the asset, so no hold was taken and none is given back.
        Assert.Equal(0, loader.Loads);

        component.Detach();

        Assert.Same(model, component.StaticModel);
        Assert.Equal(0, loader.Loads);
    }

    [Fact]
    public void ReEntryAfterDetach_RebuildsTheGeneratedChildrenOnce()
    {
        var manager = NewManager(out _, withNodeHierarchy: true);
        var component = CreateAttachedComponent(manager, StaticModelId, out var entity);
        var world = entity.World;
        var firstChild = component.Children[0];

        Assert.Single(component.Children);
        Assert.Equal(1, CountGeneratedChildren(component));
        Assert.Equal(1, CountGeneratedChildren(firstChild));

        component.Detach();
        entity.AttachDetachedComponents();
        entity.InitializeWithWorld(world);

        Assert.NotNull(component.StaticModel);
        Assert.Single(component.Children);
        Assert.NotSame(firstChild, component.Children[0]);
        Assert.Equal(1, CountGeneratedChildren(component));
        Assert.Equal(1, CountGeneratedChildren(component.Children[0]));
        Assert.Single(component.Children[0].Children);
        Assert.Equal(0, manager.CollectUnreferenced());
    }

    [Fact]
    public void ADoubleDetach_AsAGeneratorDoesOnItsChildren_GivesTheHoldBackOnce()
    {
        // RacingGame (RaceTrackGeneratorComponent.Detach) detaches its generated children through the base Detach and
        // again when it removes them: the second call finds nothing to give back and nothing to forget.
        var manager = NewManager(out _);
        var component = CreateAttachedComponent(manager, StaticModelId, out _);

        component.Detach();
        var exception = Record.Exception(component.Detach);

        Assert.Null(exception);
        Assert.Null(component.StaticModel);
        Assert.Equal(1, manager.CollectUnreferenced());
    }
}
