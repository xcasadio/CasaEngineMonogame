using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Materials;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Xunit;

namespace CasaEngine.Tests.Scene;

/// <summary>An edited material redraws every static model of the current world that uses it, each once, with its own choices.</summary>
public class MaterialReloadStaticModelsTests
{
    private static readonly Guid Edited = Guid.Parse("c2222222-2222-2222-2222-222222222222");
    private static readonly Guid Other = Guid.Parse("c3333333-3333-3333-3333-333333333333");

    private readonly World _world = new();
    private readonly CasaEngineGame _game;

    public MaterialReloadStaticModelsTests()
    {
        _game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
        Set(typeof(Microsoft.Xna.Framework.Game), _game, "_components", new Microsoft.Xna.Framework.GameComponentCollection());
        var context = new EngineRuntimeContext(null, Path.GetTempPath(), _ => null);
        var manager = (GameManager)RuntimeHelpers.GetUninitializedObject(typeof(GameManager));
        SetProperty(manager, nameof(GameManager.ViewManager), new ViewManager());
        Set(typeof(GameManager), manager, "_currentWorld", _world);
        SetProperty(_game, nameof(CasaEngineGame.AssetContentManager), new AssetContentManager { RuntimeContext = context });
        SetProperty(_game, nameof(CasaEngineGame.GameManager), manager);
        SetProperty(_game, nameof(CasaEngineGame.RuntimeContext), context);
        SetProperty(_game, nameof(CasaEngineGame.MaterialCache), new MaterialCache());
        Set(typeof(CasaEngineGame), _game, "_materialDependencyIndex", Activator.CreateInstance(
            typeof(CasaEngineGame).Assembly.GetType("CasaEngine.Framework.Materials.Authoring.MaterialDependencyIndex")!, true));
        SetProperty(_world, nameof(World.Game), _game);
    }

    private static void Set(Type type, object instance, string field, object value)
        => type.GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(instance, value);

    private static void SetProperty(object instance, string property, object value)
        => Set(instance.GetType(), instance, $"<{property}>k__BackingField", value);

    private static StaticModelComponent NewModel(Guid chosen)
    {
        var model = new StaticModel { RootNode = new StaticModelNode { Name = "root", MeshIndex = 0 } };
        model.Meshes.Add(new StaticModelMesh { Name = "Body", SlotName = "Body", MaterialSlotIndex = 0 });
        // Buffers need a GraphicsDevice, and the parts of this model draw nothing.
        Set(typeof(StaticModel), model, "_isInitialized", true);
        var component = new StaticModelComponent { StaticModel = model };
        component.MaterialOverrides.Add(new MaterialSlotOverride { SlotName = "Body", SlotIndex = 0, MaterialAssetId = chosen });
        return component;
    }

    private Entity AddToWorld(SceneComponent root)
    {
        var entity = new Entity { RootComponent = root };
        entity.InitializeWithWorld(_world);
        _world.Entities.Add(entity);
        return entity;
    }

    private static StaticModelSubMeshComponent Part(StaticModelComponent component)
        => component.Children.OfType<StaticModelSubMeshComponent>().Single(part => part.IsGeneratedFromModel);

    private void Attach(SceneComponent parent, StaticModelComponent model)
    {
        parent.AddChildComponent(model);
        model.InitializeWithWorld(_world);
    }

    [Fact]
    public void AnEditedMaterial_RedrawsEveryStaticModelThatUsesIt_Once()
    {
        var root = NewModel(Edited);
        var entity = AddToWorld(root);
        var sibling = NewModel(Edited);
        Attach(root, sibling);
        var underAPart = NewModel(Edited);
        Attach(Part(root), underAPart);
        var nestedDeeper = NewModel(Edited);
        Attach(Part(underAPart), nestedDeeper);
        var notTheRoot = NewModel(Edited);
        entity.AddComponent(notTheRoot);
        notTheRoot.InitializeWithWorld(_world);
        var ofAChild = NewModel(Edited);
        var child = new Entity { RootComponent = ofAChild };
        entity.AddChild(child);
        child.InitializeWithWorld(_world);
        var withAnotherChoice = NewModel(Other);
        Attach(root, withAnotherChoice);

        StaticModelComponent[] users = [root, sibling, underAPart, nestedDeeper, notTheRoot, ofAChild];
        var drawn = users.Select(user => Part(user).MaterialOverridesBySlotIndex = new Dictionary<int, MaterialBase>()).ToArray();
        var untouched = Part(withAnotherChoice).MaterialOverridesBySlotIndex = new Dictionary<int, MaterialBase>();

        var metrics = _game.ReloadMaterialAsset(Edited);

        Assert.All(users.Zip(drawn), pair => Assert.NotSame(pair.Second, Part(pair.First).MaterialOverridesBySlotIndex));
        Assert.Same(untouched, Part(withAnotherChoice).MaterialOverridesBySlotIndex);
        Assert.Equal(users.Length, metrics.RefreshedStaticModelComponentCount);
    }
}
