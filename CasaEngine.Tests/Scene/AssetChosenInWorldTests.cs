using System.Runtime.CompilerServices;
using System.Reflection;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Scene;

/// <summary>
/// ADR-0533: a mesh or model asset chosen on a component that is already in a world is loaded at once, so the editor and a
/// running game show it without the world being entered again.
/// </summary>
public class AssetChosenInWorldTests
{
    internal static readonly Guid FirstId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid SecondId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid UnknownId = Guid.Parse("33333333-3333-3333-3333-333333333333");

    private sealed class SkinnedMeshLoader : IAssetLoader
    {
        public object LoadAsset(string fileName, AssetContentManager assetContentManager) => new SkinnedMesh();

        public bool IsFileSupported(string fileName) => true;
    }

    // A root node and one child, both without a mesh: two generated parts and no GraphicsDevice.
    private sealed class StaticModelLoader : IAssetLoader
    {
        public object LoadAsset(string fileName, AssetContentManager assetContentManager)
        {
            var root = new StaticModelNode { Name = "root " + fileName };
            root.Children.Add(new StaticModelNode { Name = "child" });
            return new StaticModel { RootNode = root };
        }

        public bool IsFileSupported(string fileName) => true;
    }

    internal static AssetContentManager NewManager()
    {
        var infos = new Dictionary<Guid, AssetInfo>
        {
            [FirstId] = new AssetInfo(FirstId) { Name = "first", FileName = "first.asset" },
            [SecondId] = new AssetInfo(SecondId) { Name = "second", FileName = "second.asset" },
        };

        var manager = new AssetContentManager
        {
            RuntimeContext = new EngineRuntimeContext(null, Path.GetTempPath(), id => infos.GetValueOrDefault(id)),
        };

        manager.RegisterAssetLoader(typeof(SkinnedMesh), new SkinnedMeshLoader());
        manager.RegisterAssetLoader(typeof(StaticModel), new StaticModelLoader());
        return manager;
    }

    internal static T Enter<T>(AssetContentManager assets, T component) where T : SceneComponent
    {
        var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
        var componentsField = typeof(Microsoft.Xna.Framework.Game).GetField("_components", BindingFlags.Instance | BindingFlags.NonPublic)!;
        componentsField.SetValue(game, new Microsoft.Xna.Framework.GameComponentCollection());
        SetBackingField(game, nameof(CasaEngineGame.AssetContentManager), assets);

        var world = new World();
        SetBackingField(world, nameof(World.Game), game);

        var entity = new Entity { RootComponent = component };
        entity.InitializeWithWorld(world);
        return component;
    }

    private static void SetBackingField(object instance, string propertyName, object value)
        => instance.GetType().GetField($"<{propertyName}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(instance, value);

    [Fact]
    public void SkinnedMesh_ChosenInAWorld_IsLoadedChangedClearedAndPutBack()
    {
        var assets = NewManager();
        var component = Enter(assets, new SkinnedMeshComponent());

        component.SkinnedMeshAssetId = FirstId;
        var first = component.SkinnedMesh;
        Assert.NotNull(first);
        Assert.Equal(0, assets.CollectUnreferenced());

        component.SkinnedMeshAssetId = SecondId;
        Assert.NotNull(component.SkinnedMesh);
        Assert.NotSame(first, component.SkinnedMesh);
        Assert.Equal(1, assets.CollectUnreferenced());

        component.SkinnedMeshAssetId = Guid.Empty;
        Assert.Null(component.SkinnedMesh);
        Assert.Equal(1, assets.CollectUnreferenced());

        component.SkinnedMeshAssetId = FirstId;
        Assert.NotNull(component.SkinnedMesh);

        component.Detach();
        Assert.Equal(1, assets.CollectUnreferenced());
    }

    [Fact]
    public void SkinnedMesh_AnAssetThatCannotBeLoaded_KeepsTheCurrentOne()
    {
        var component = Enter(NewManager(), new SkinnedMeshComponent());
        component.SkinnedMeshAssetId = FirstId;
        var first = component.SkinnedMesh;

        component.SkinnedMeshAssetId = UnknownId;

        Assert.Equal(FirstId, component.SkinnedMeshAssetId);
        Assert.Same(first, component.SkinnedMesh);
    }

    [Fact]
    public void SkinnedMesh_OutsideAWorld_OnlyTheIdIsKept()
    {
        var component = new SkinnedMeshComponent { SkinnedMeshAssetId = FirstId };

        Assert.Equal(FirstId, component.SkinnedMeshAssetId);
        Assert.Null(component.SkinnedMesh);
    }

    [Fact]
    public void StaticModel_ChosenInAWorld_BuildsItsPartsAndReplacesThem()
    {
        var assets = NewManager();
        var component = Enter(assets, new StaticModelComponent());

        component.StaticModelAssetId = FirstId;
        var first = component.StaticModel;
        Assert.NotNull(first);
        Assert.EndsWith("first.asset", Assert.Single(component.Children).Name);
        Assert.Equal(0, assets.CollectUnreferenced());

        component.StaticModelAssetId = SecondId;
        Assert.NotSame(first, component.StaticModel);
        Assert.EndsWith("second.asset", Assert.Single(component.Children).Name);
        Assert.Equal(1, assets.CollectUnreferenced());

        component.StaticModelAssetId = Guid.Empty;
        Assert.Null(component.StaticModel);
        Assert.Empty(component.Children);
        Assert.Equal(1, assets.CollectUnreferenced());

        component.StaticModelAssetId = FirstId;
        Assert.Single(component.Children);

        component.StaticModelAssetId = UnknownId;
        Assert.Equal(FirstId, component.StaticModelAssetId);
        Assert.Single(component.Children);
    }

    [Fact]
    public void ChoosingTheSameAssetAgain_AllocatesNothing()
    {
        var component = Enter(NewManager(), new SkinnedMeshComponent());
        component.SkinnedMeshAssetId = FirstId;

        long before = AllocationWindow.Start();
        for (var index = 0; index < 1000; index++)
        {
            component.SkinnedMeshAssetId = FirstId;
        }

        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
    }
}
