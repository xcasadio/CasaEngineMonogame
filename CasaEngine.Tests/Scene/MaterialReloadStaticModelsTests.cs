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
using Microsoft.Xna.Framework;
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
        var manager = new GameManager(null);
        Set(typeof(GameManager), manager, "_currentWorld", _world);
        SetProperty(_game, nameof(CasaEngineGame.AssetContentManager), new AssetContentManager { RuntimeContext = context });
        SetProperty(_game, nameof(CasaEngineGame.GameManager), manager);
        SetProperty(_game, nameof(CasaEngineGame.RuntimeContext), context);
        SetProperty(_game, nameof(CasaEngineGame.MaterialCache), new MaterialCache());
        Set(typeof(CasaEngineGame), _game, "_materialDependencyIndex", Activator.CreateInstance(
            typeof(CasaEngineGame).Assembly.GetType("CasaEngine.Framework.Materials.Authoring.MaterialDependencyIndex")!, true));
        SetProperty(_world, nameof(World.Game), _game);
        Set(typeof(GameManager), manager, "_game", _game);
    }

    private static void Set(Type type, object instance, string field, object value)
        => type.GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(instance, value);

    private static void SetProperty(object instance, string property, object value)
        => Set(instance.GetType(), instance, $"<{property}>k__BackingField", value);

    private static Dictionary<int, MaterialBase> Mark(StaticModelComponent component)
        => (Dictionary<int, MaterialBase>)(Part(component).MaterialOverridesBySlotIndex = new Dictionary<int, MaterialBase>());

    [Fact]
    public void AnEditedMaterial_RedrawsTheWorldsOfTheViews_WithoutACurrentWorld()
    {
        var component = NewModel(Edited);
        AddToWorld(component);
        Set(typeof(GameManager), _game.GameManager, "_currentWorld", null);
        _game.GameManager.ViewManager.Add(new RenderView(_world, new PerspectiveCameraComponent(), new BackBufferSurface(new Rectangle(0, 0, 320, 200))));
        // Two views of one world: it is refreshed once.
        _game.GameManager.ViewManager.Add(new RenderView(_world, new PerspectiveCameraComponent(), new BackBufferSurface(new Rectangle(0, 0, 320, 200))));
        var drawn = Mark(component);

        var metrics = _game.ReloadMaterialAsset(Edited);

        Assert.NotSame(drawn, Part(component).MaterialOverridesBySlotIndex);
        Assert.Equal(1, metrics.RefreshedStaticModelComponentCount);
    }

    [Fact]
    public void AnEditedMaterial_IsTakenByACachedModelTheWorldDoesNotUseYet()
    {
        var model = NewModel(Other).StaticModel;
        model.Meshes[0].MaterialAssetId = Edited;
        var before = model.Meshes[0].Material;
        _game.AssetContentManager.Replace(Guid.NewGuid(), model);

        _game.ReloadMaterialAsset(Edited);

        Assert.NotSame(before, model.Meshes[0].Material);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AMaterialEditedWhileAWorldSleeps_IsDrawnWhenItComesBack(bool resumed)
    {
        var component = NewModel(Edited);
        AddToWorld(component);
        var unused = NewModel(Other);
        AddToWorld(unused);
        var drawn = Mark(component);
        var untouched = Mark(unused);
        _world.Sleep();
        Set(typeof(GameManager), _game.GameManager, "_currentWorld", new World());

        _game.ReloadMaterialAsset(Edited);
        Assert.Same(drawn, Part(component).MaterialOverridesBySlotIndex);
        if (resumed)
        {
            _game.GameManager.ApplyWorldResume(_world, GameplayExecutionPolicies.EditorPreview, _ => { }, 320, 200, (_, _) => { }, () => { });
        }
        else
        {
            _world.Wake();
            _game.GameManager.RestoreWorld(_world);
        }

        Assert.NotSame(drawn, Part(component).MaterialOverridesBySlotIndex);
        Assert.Same(untouched, Part(unused).MaterialOverridesBySlotIndex);
    }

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
