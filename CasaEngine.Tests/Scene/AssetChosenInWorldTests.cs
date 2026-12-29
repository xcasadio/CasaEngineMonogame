using System.Runtime.CompilerServices;
using System.Reflection;
using CasaEngine.Framework.Application;
using Microsoft.Xna.Framework;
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
    internal static readonly Guid FirstModelId = Guid.Parse("44444444-4444-4444-4444-444444444444");
    private static readonly Guid SecondModelId = Guid.Parse("55555555-5555-5555-5555-555555555555");
    private static readonly Guid BrokenModelId = Guid.Parse("66666666-6666-6666-6666-666666666666");
    private static readonly Guid NamelessId = Guid.Parse("77777777-7777-7777-7777-777777777777");
    private static readonly Guid UnknownId = Guid.Parse("33333333-3333-3333-3333-333333333333");

    private sealed class SkinnedMeshLoader : IAssetLoader
    {
        // A file named after a texture gives a model with one mesh that has it.
        public object LoadAsset(string fileName, AssetContentManager assetContentManager)
        {
            var mesh = new SkinnedMesh();
            var texture = Path.GetFileNameWithoutExtension(fileName);
            mesh.SetRiggedModel(new RiggedModel { Meshes = [new RiggedModel.RiggedModelMesh { TextureName = texture }] });
            return mesh;
        }

        public bool IsFileSupported(string fileName) => true;
    }

    // A root node and one child, both without a mesh: two generated parts and no GraphicsDevice.
    private sealed class StaticModelLoader : IAssetLoader
    {
        public object LoadAsset(string fileName, AssetContentManager assetContentManager)
        {
            var root = new StaticModelNode { Name = "root " + fileName };
            // "broken" stands for a model whose content cannot be built into parts.
            root.Children.Add(fileName.Contains("broken") ? null : new StaticModelNode { Name = "child" });
            return new StaticModel { RootNode = root };
        }

        public bool IsFileSupported(string fileName) => true;
    }

    internal static AssetContentManager NewManager()
    {
        var infos = new Dictionary<Guid, AssetInfo>
        {
            [FirstId] = new AssetInfo(FirstId) { Name = "first", FileName = "Body.model" },
            [SecondId] = new AssetInfo(SecondId) { Name = "second", FileName = "Face.model" },
            [FirstModelId] = new AssetInfo(FirstModelId) { Name = "car", FileName = "first.staticModel" },
            [SecondModelId] = new AssetInfo(SecondModelId) { Name = "van", FileName = "second.staticModel" },
            [BrokenModelId] = new AssetInfo(BrokenModelId) { Name = "wreck", FileName = "broken.staticModel" },
            // A catalog entry that states a null file name.
            [NamelessId] = new AssetInfo(NamelessId) { Name = "nameless", FileName = null },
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
        var world = new World();
        GiveGame(world, assets);

        var entity = new Entity { RootComponent = component };
        entity.InitializeWithWorld(world);
        return component;
    }

    /// <summary>A game with no game component, enough for the components that look for one when they enter the world.</summary>
    internal static void GiveGame(World world, AssetContentManager assets)
    {
        var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
        var componentsField = typeof(Microsoft.Xna.Framework.Game).GetField("_components", BindingFlags.Instance | BindingFlags.NonPublic)!;
        componentsField.SetValue(game, new Microsoft.Xna.Framework.GameComponentCollection());
        SetBackingField(game, nameof(CasaEngineGame.AssetContentManager), assets);
        SetBackingField(world, nameof(World.Game), game);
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

        component.StaticModelAssetId = FirstModelId;
        var first = component.StaticModel;
        Assert.NotNull(first);
        Assert.EndsWith("first.staticModel", Assert.Single(component.Children).Name);
        Assert.Equal(0, assets.CollectUnreferenced());

        component.StaticModelAssetId = SecondModelId;
        Assert.NotSame(first, component.StaticModel);
        Assert.EndsWith("second.staticModel", Assert.Single(component.Children).Name);
        Assert.Equal(1, assets.CollectUnreferenced());

        component.StaticModelAssetId = Guid.Empty;
        Assert.Null(component.StaticModel);
        Assert.Empty(component.Children);
        Assert.Equal(1, assets.CollectUnreferenced());

        component.StaticModelAssetId = FirstModelId;
        Assert.Single(component.Children);

        component.StaticModelAssetId = UnknownId;
        Assert.Equal(FirstModelId, component.StaticModelAssetId);
        Assert.Single(component.Children);
    }

    [Fact]
    public void SkinnedMesh_WithoutTheTextureOfAFlipbook_IsRefused_AndTheCurrentOneStays()
    {
        var component = Enter(NewManager(), new SkinnedMeshComponent());
        component.SkinnedMeshAssetId = SecondId;
        var first = component.SkinnedMesh;
        component.AddTextureFlipbook(new SkinnedMeshTextureFlipbook("Face", new Rectangle(0, 0, 4, 4),
            [new TextureFlipbookFrame(new Point(0, 0), 1f)], TextureFlipbookMode.Loop, 0f, 0f));
        component.Update(0.016f);

        component.SkinnedMeshAssetId = FirstId;

        Assert.Equal(SecondId, component.SkinnedMeshAssetId);
        Assert.Same(first, component.SkinnedMesh);
        component.Update(0.016f);
    }

    [Fact]
    public void SkinnedMesh_GivenAnAssetOfAnotherType_RefusesItAndLeavesItUsable()
    {
        var assets = NewManager();
        var component = Enter(assets, new SkinnedMeshComponent());
        component.SkinnedMeshAssetId = FirstId;
        var first = component.SkinnedMesh;

        component.SkinnedMeshAssetId = FirstModelId;

        Assert.Equal(FirstId, component.SkinnedMeshAssetId);
        Assert.Same(first, component.SkinnedMesh);
        using var model = assets.Acquire<StaticModel>(FirstModelId);
        Assert.NotNull(model.Asset);
    }

    [Fact]
    public void StaticModel_GivenAnAssetOfAnotherType_RefusesItAndLeavesItUsable()
    {
        var assets = NewManager();
        var component = Enter(assets, new StaticModelComponent());
        component.StaticModelAssetId = FirstModelId;
        var first = component.StaticModel;

        component.StaticModelAssetId = FirstId;

        Assert.Equal(FirstModelId, component.StaticModelAssetId);
        Assert.Same(first, component.StaticModel);
        using var mesh = assets.Acquire<SkinnedMesh>(FirstId);
        Assert.NotNull(mesh.Asset);
    }

    [Fact]
    public void StaticModel_WhoseContentCannotBeBuilt_KeepsTheCurrentOneAndItsParts()
    {
        var component = Enter(NewManager(), new StaticModelComponent());
        component.StaticModelAssetId = FirstModelId;
        var first = component.StaticModel;

        component.StaticModelAssetId = BrokenModelId;

        Assert.Equal(FirstModelId, component.StaticModelAssetId);
        Assert.Same(first, component.StaticModel);
        Assert.Single(Assert.Single(component.Children).Children);
    }

    [Fact]
    public void AnAssetWithoutAFileName_IsRefused()
    {
        var assets = NewManager();
        var mesh = Enter(assets, new SkinnedMeshComponent());
        var model = Enter(assets, new StaticModelComponent());

        mesh.SkinnedMeshAssetId = NamelessId;
        model.StaticModelAssetId = NamelessId;

        Assert.Equal(Guid.Empty, mesh.SkinnedMeshAssetId);
        Assert.Equal(Guid.Empty, model.StaticModelAssetId);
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
