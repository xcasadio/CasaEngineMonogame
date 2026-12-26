using CasaEngine.Editor.History;
using CasaEngine.Editor.Runtime;
using CasaEngine.EditorServices;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Framework.Scene.Transform;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>A material dropped on a model part (improve-asset-picking, task 3.2).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class ViewportMaterialDropTests : IDisposable
{
    private static readonly EditorHistoryContext WorldContext = new(EditorHistoryContextKind.World, "material-drop-tests");
    private static readonly EditorHistoryContext EntityContext = new(EditorHistoryContextKind.Entity, "material-drop-tests");

    private readonly World _world = new();
    private readonly ViewportMaterialDrop _drop = new();
    private Entity? _selected;

    public ViewportMaterialDropTests()
    {
        EditorHistoryService.Current.IsSuspended = false;
        Dispose();
    }

    public void Dispose()
    {
        EditorHistoryService.Current.Remove(WorldContext);
        EditorHistoryService.Current.Remove(EntityContext);
    }

    private (Entity Entity, StaticModelComponent Model) AddModel(string name = "Crate")
    {
        var mesh = new StaticModelMesh { SlotName = "Lid" };
        var vertices = new[] { new Vector3(-1f, -1f, 0f), new Vector3(1f, -1f, 0f), new Vector3(0f, 1f, 0f) }
            .Select(position => new VertexPositionNormalTexture(position, Vector3.UnitZ, Vector2.Zero)).ToArray();
        mesh.SetData(vertices, new uint[] { 0, 2, 1 });
        var entity = new Entity { Name = name };
        var model = new StaticModelComponent { StaticModel = new StaticModel() };
        model.StaticModel.Meshes.Add(mesh);
        entity.RootComponent = model;
        model.AddChildComponent(new StaticModelSubMeshComponent { ModelMesh = mesh, IsGeneratedFromModel = true });
        _world.Entities.Add(entity);
        return (entity, model);
    }

    private static Ray Down(float x = 0f) => new(new Vector3(x, 0f, 10f), -Vector3.UnitZ);

    private void Hover(float x = 0f, int materials = 1)
    {
        var ray = Down(x);
        _drop.Update(_world, in ray, true, materials);
    }

    private bool Apply(EditorHistoryContext context, Guid material)
    {
        var previous = _selected;
        return _drop.Apply(context, material, entity => _selected = entity, () => _selected = previous);
    }

    private static Guid OverrideOf(StaticModelComponent model) => model.GetMaterialOverrideAssetId(model.GetMaterialSlots()[0]);

    [Fact]
    public void TheTarget_IsNamed_AndBoxed()
    {
        AddModel();

        Hover();

        Assert.True(_drop.IsAccepted);
        Assert.Equal("Crate, Lid", _drop.Text);
        Assert.Equal(new Vector3(1f, 1f, 0f), Assert.Single(_drop.Bounds).Max);
    }

    [Fact]
    public void ADrop_IsOneEntry_UndoneWithTheSelection()
    {
        var (entity, model) = AddModel();
        var before = new Entity();
        _selected = before;
        var material = Guid.NewGuid();
        Hover();

        Assert.True(Apply(WorldContext, material));

        Assert.Equal(material, OverrideOf(model));
        Assert.Same(entity, _selected);
        var history = EditorHistoryService.Current.GetOrCreate(WorldContext);
        history.Undo();
        Assert.Equal(Guid.Empty, OverrideOf(model));
        Assert.Same(before, _selected);
        Assert.False(history.CanUndo);
        history.Redo();
        Assert.Equal(material, OverrideOf(model));
        Assert.Same(entity, _selected);
    }

    [Fact]
    public void AnUndoneDrop_GivesBackTheSettingsOfThePart()
    {
        var (_, model) = AddModel();
        var mine = Guid.NewGuid();
        model.SetMaterialOverride(model.GetMaterialSlots()[0], mine);
        model.MaterialOverrides[0].MaterialInstanceData.SetPropertyOverride("roughness", MaterialPropertyType.Float, 0.25f);
        Hover();

        Assert.True(Apply(WorldContext, Guid.NewGuid()));
        EditorHistoryService.Current.GetOrCreate(WorldContext).Undo();

        Assert.Equal(mine, OverrideOf(model));
        Assert.True(Assert.Single(model.MaterialOverrides).MaterialInstanceData.TryGetPropertyOverride("roughness", out _));
    }

    [Fact]
    public void TheSameMaterial_ChangesNothing()
    {
        AddModel();
        var material = Guid.NewGuid();
        Hover();
        Apply(WorldContext, material);
        EditorHistoryService.Current.Remove(WorldContext);

        Assert.False(Apply(WorldContext, material));
        Assert.False(EditorHistoryService.Current.GetOrCreate(WorldContext).CanUndo);
    }

    [Fact]
    public void ADropInTheViewOfAnEntity_GoesToItsHistory()
    {
        AddModel();
        Hover();

        Apply(EntityContext, Guid.NewGuid());

        Assert.True(EditorHistoryService.Current.GetOrCreate(EntityContext).CanUndo);
        Assert.False(EditorHistoryService.Current.GetOrCreate(WorldContext).CanUndo);
    }

    [Fact]
    public void Refusals_SayWhy_AndChangeNothing()
    {
        var (_, model) = AddModel();
        var animated = new Entity { Name = "Hero" };
        animated.RootComponent = new SceneComponentStub { Position = new Vector3(5f, 0f, 0f) };
        _world.Entities.Add(animated);

        Hover(x: -8f);
        Assert.Equal(ViewportMaterialDrop.NoObjectReason, _drop.Text);
        Hover(x: 5f);
        Assert.Equal("'Hero' does not take a material.", _drop.Text);
        Hover(materials: 2);
        Assert.Equal(ViewportMaterialDrop.SeveralReason, _drop.Text);

        Assert.False(_drop.IsAccepted);
        Assert.Empty(_drop.Bounds);
        Assert.False(Apply(WorldContext, Guid.NewGuid()));
        Assert.Equal(Guid.Empty, OverrideOf(model));
    }

    private Entity AddOther<T>(T component, float z) where T : SceneComponent
    {
        var entity = new Entity { Name = "Hero" };
        component.Position = new Vector3(0f, 0f, z);
        entity.RootComponent = component;
        _world.Entities.Add(entity);
        return entity;
    }

    [Fact]
    public void WhatDrawsInFrontOfAPart_TakesThePointer()
    {
        var (_, model) = AddModel();
        AddOther(new SceneComponentStub(), 3f);

        Hover();

        Assert.False(_drop.IsAccepted);
        Assert.Equal("'Hero' does not take a material.", _drop.Text);
        Assert.False(Apply(WorldContext, Guid.NewGuid()));
        Assert.Equal(Guid.Empty, OverrideOf(model));
    }

    [Fact]
    public void ParticlesWithAnAsset_TakeThePointer()
    {
        AddModel();
        var particles = new ParticleSystemComponent();
        particles.SetParticleEffectAsset(new ParticleEffectAsset());
        AddOther(particles, 3f);

        Hover();

        Assert.Equal("'Hero' does not take a material.", _drop.Text);
    }

    [Theory]
    [InlineData("behind")]
    [InlineData("holds the origin of the ray")]
    [InlineData("light")]
    [InlineData("camera")]
    [InlineData("sound")]
    [InlineData("volume")]
    [InlineData("hidden")]
    [InlineData("sprite without a sprite")]
    [InlineData("animated sprite without an animation")]
    [InlineData("tile map without a map")]
    [InlineData("particles without an asset")]
    [InlineData("video without a video")]
    [InlineData("lens flare")]
    public void WhatIsNotSeenInFrontOfAPart_LeavesItThePointer(string other)
    {
        AddModel();
        switch (other)
        {
            case "behind":
                AddOther(new SceneComponentStub(), -3f);
                break;
            case "holds the origin of the ray":
                AddOther(new SceneComponentStub(), 10f);
                break;
            case "light":
                AddOther(new LightComponent(), 3f);
                break;
            case "camera":
                AddOther(new PerspectiveCameraComponent(), 3f);
                break;
            case "sound":
                AddOther(new SoundEmitterComponent(), 3f);
                break;
            case "sprite without a sprite":
                AddOther(new StaticSpriteComponent(), 3f);
                break;
            case "animated sprite without an animation":
                AddOther(new AnimatedSpriteComponent(), 3f);
                break;
            case "tile map without a map":
                AddOther(new TileMapComponent(), 3f);
                break;
            case "particles without an asset":
                AddOther(new ParticleSystemComponent(), 3f);
                break;
            case "video without a video":
                AddOther(new VideoSpriteComponent(), 3f);
                break;
            case "lens flare":
                AddOther(new LensFlareComponent(), 3f);
                break;
            case "volume":
                AddOther(new CollisionComponent(), 3f);
                break;
            default:
                AddOther(new SceneComponentStub(), 3f).IsVisible = false;
                break;
        }

        var ray = Down();
        _drop.Update(_world, in ray, includeHiddenEntities: false, materialCount: 1);

        Assert.Equal("Crate, Lid", _drop.Text);
    }

    [Theory]
    [InlineData("nothing")]
    [InlineData("a part")]
    [InlineData("an object in front")]
    public void AWarmHoverOnTheSameTarget_AllocatesNothing(string under)
    {
        AddModel();
        if (under == "an object in front")
        {
            AddOther(new SceneComponentStub(), 3f);
        }

        var ray = Down(under == "nothing" ? -8f : 0f);
        _drop.Update(_world, in ray, true, 1);
        _drop.Update(_world, in ray, true, 1);

        long before = AllocationWindow.Start();
        for (int i = 0; i < 100; i++)
        {
            _drop.Update(_world, in ray, true, 1);
        }

        Assert.Equal(0L, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [Fact]
    public void ASkinnedMesh_IsMetByItsJointBoxes_NotByTheirUnion()
    {
        var boxes = new[]
        {
            new SkinnedMeshBounds.JointBox(0, new BoundingBox(new Vector3(-3f, -1f, -1f), new Vector3(-2f, 1f, 1f))),
            new SkinnedMeshBounds.JointBox(0, new BoundingBox(new Vector3(2f, -1f, -1f), new Vector3(3f, 1f, 1f))),
        };
        float between = float.MaxValue;
        float arm = float.MaxValue;
        float inside = float.MaxValue;
        Matrix[] palette = [Matrix.Identity];

        var middle = Down();
        SkinnedMeshBounds.Intersect(boxes, palette, Matrix.Identity, in middle, ref between);
        var left = Down(-2.5f);
        SkinnedMeshBounds.Intersect(boxes, palette, Matrix.Identity, in left, ref arm);
        var within = new Ray(new Vector3(2.5f, 0f, 0f), -Vector3.UnitZ);
        SkinnedMeshBounds.Intersect(boxes, palette, Matrix.Identity, in within, ref inside);

        Assert.Equal(float.MaxValue, between);
        Assert.Equal(9f, arm, 3);
        Assert.Equal(float.MaxValue, inside);
    }

    [Fact]
    public void TheSelectionBeforeADrop_IsGivenBackWhole()
    {
        var entity = new Entity();
        var component = new SceneComponentStub();
        var items = new List<ITransformableObject> { component, new SceneComponentStub() };
        var calls = new List<object?>();

        var restore = ViewportSelectionSnapshot.Capture(entity, component, items,
            calls.Add, calls.Add, all => calls.AddRange(all));
        var captured = items.ToArray();
        items.Clear();
        restore();

        // The list last: selecting the entity or the component leaves one item in the gizmo.
        Assert.Equal(new object?[] { entity, component, captured[0], captured[1] }, calls);
    }

    [Fact]
    public void ATextureDrop_IsUndone_AndKeepsTheMaterialFile()
    {
        var root = Directory.CreateTempSubdirectory("casa-texture-drop-");
        string? previousProjectPath = EngineEnvironment.ProjectPath;
        try
        {
            EngineEnvironment.ProjectPath = root.FullName;
            EditorAssetCatalogService.Clear();
            var textureId = Guid.NewGuid();
            EditorAssetCatalogService.Add(textureId, "wood", "wood.texture");
            var (_, model) = AddModel();

            // Without a target nothing is made.
            Hover(x: -8f);
            Assert.False(_drop.ApplyTexture(WorldContext, AssetCatalog.Get(textureId)!, entity => _selected = entity, () => { }));
            Assert.Empty(root.GetFiles("*.material"));

            Hover();
            Assert.True(_drop.ApplyTexture(WorldContext, AssetCatalog.Get(textureId)!, entity => _selected = entity, () => { }));
            Assert.NotEqual(Guid.Empty, OverrideOf(model));

            EditorHistoryService.Current.GetOrCreate(WorldContext).Undo();

            Assert.Equal(Guid.Empty, OverrideOf(model));
            Assert.True(File.Exists(Path.Combine(root.FullName, "wood.material")));
        }
        finally
        {
            EditorAssetCatalogService.Clear();
            EngineEnvironment.ProjectPath = previousProjectPath;
            root.Delete(recursive: true);
        }
    }

    [Theory]
    // placeable, materials, preview, accepts a material, playing
    [InlineData(true, 0, false, true, false, ViewportDropKind.Place)]
    [InlineData(true, 1, false, true, false, ViewportDropKind.Place)]
    [InlineData(false, 1, false, true, false, ViewportDropKind.Material)]
    [InlineData(false, 1, true, true, false, ViewportDropKind.Material)]
    [InlineData(false, 1, true, false, false, ViewportDropKind.None)]
    [InlineData(true, 0, true, false, false, ViewportDropKind.None)]
    [InlineData(false, 0, false, true, false, ViewportDropKind.None)]
    [InlineData(true, 0, false, true, true, ViewportDropKind.RefusedPlaying)]
    [InlineData(false, 1, false, true, true, ViewportDropKind.RefusedPlaying)]
    [InlineData(false, 1, true, false, true, ViewportDropKind.None)]
    public void WhatADropDoes(bool placeable, int materials, bool preview, bool accepts, bool playing, ViewportDropKind expected)
        => Assert.Equal(expected, ViewportMaterialDrop.ResolveKind(placeable, materials, preview, accepts, playing));

    private sealed class SceneComponentStub : SceneComponent
    {
        public override SceneComponentStub Clone() => new();
    }
}
