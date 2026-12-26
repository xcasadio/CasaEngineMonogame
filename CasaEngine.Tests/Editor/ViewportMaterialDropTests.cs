using CasaEngine.Editor.History;
using CasaEngine.Editor.Runtime;
using CasaEngine.EditorServices;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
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
        mesh.SetData(vertices, new uint[] { 0, 1, 2 });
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

    private bool Apply(EditorHistoryContext context, Guid material) => _drop.Apply(context, material, _selected, entity => _selected = entity);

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
            Assert.False(_drop.ApplyTexture(WorldContext, AssetCatalog.Get(textureId)!, _selected, entity => _selected = entity));
            Assert.Empty(root.GetFiles("*.material"));

            Hover();
            Assert.True(_drop.ApplyTexture(WorldContext, AssetCatalog.Get(textureId)!, _selected, entity => _selected = entity));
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
