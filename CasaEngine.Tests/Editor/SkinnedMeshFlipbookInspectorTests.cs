#nullable enable
using CasaEngine.Editor.Controls.ComponentEditors;
using CasaEngine.Editor.History;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.Animations;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Cutscenes;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;
using static CasaEngine.Tests.Effects.VisualEffectRenderClockBaselineTests;

namespace CasaEngine.Tests.Editor;

/// <summary>The texture flipbooks of the inspector of a Skinned Mesh, and a saved asset reaching the worlds (ADR-0649).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class SkinnedMeshFlipbookInspectorTests : IDisposable
{
    public SkinnedMeshFlipbookInspectorTests() => EditorHistoryService.Current.ClearAll();

    public void Dispose() => EditorHistoryService.Current.ClearAll();

    [Fact]
    public void ChoosingAnAsset_DropsTheListOfTheComponent_AndUndoGivesItBack()
    {
        var fixture = new BaselineFixture();
        var asset = Asset("Eyes", "Mouth");
        Guid id = fixture.Add(asset, "faces");
        SkinnedMeshComponent component = Component("Eyes");
        var own = Flipbook("Eyes");
        component.AddTextureFlipbook(own);
        Enter(fixture.World, component);
        var editor = Editor(component);

        Assert.True(editor.ChooseAsset(id));
        Assert.Equal(id, component.TextureFlipbooksAssetId);
        Assert.Equal(2, component.TextureFlipbooks.Count);

        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Equal(Guid.Empty, component.TextureFlipbooksAssetId);
        Assert.Same(own, Assert.Single(component.TextureFlipbooks));

        Assert.True(EditorHistoryService.Current.Redo());
        Assert.Equal(id, component.TextureFlipbooksAssetId);
        Assert.Equal(2, component.TextureFlipbooks.Count);
    }

    [Fact]
    public void AnAssetThatCannotBeLoaded_IsRefused_WithoutAHistoryEntry()
    {
        var fixture = new BaselineFixture();
        fixture.Add(Asset("Eyes"), "faces");
        SkinnedMeshComponent component = Component("Eyes");
        component.AddTextureFlipbook(Flipbook("Eyes"));
        Enter(fixture.World, component);
        var editor = Editor(component);

        Assert.False(editor.ChooseAsset(Guid.NewGuid()));

        Assert.Equal(Guid.Empty, component.TextureFlipbooksAssetId);
        Assert.Single(component.TextureFlipbooks);
        Assert.False(EditorHistoryService.Current.Undo());
    }

    [Fact]
    public void TheList_DoesNotComeBack_OnAModelThatLacksOneOfItsTextures()
    {
        var component = Component("Eyes");
        component.AddTextureFlipbook(Flipbook("Eyes"));
        var command = new TextureFlipbooksSourceCommand(component, Guid.NewGuid(), "choose");
        Assert.True(command.TryRedo(out _));
        component.SkinnedMesh!.RiggedModel!.Meshes = new[] { new RiggedModel.RiggedModelMesh { TextureName = "Body" } };

        Assert.False(command.TryUndo(out string? refusal));

        Assert.Contains("'Eyes'", refusal);
        Assert.Equal(refusal, command.PermanentRefusal);
        Assert.NotEqual(Guid.Empty, component.TextureFlipbooksAssetId);
    }

    [Fact]
    public void AReloadedAsset_ReachesTheOpenWorlds_AndThoseOpenedAfterwards_WithoutAnUpdate()
    {
        var fixture = new BaselineFixture();
        Guid id = fixture.Add(Asset("Eyes"), "faces");
        SkinnedMeshComponent open = Component("Eyes");
        open.TextureFlipbooksAssetId = id;
        Enter(fixture.World, open);
        SkinnedMeshTextureFlipbook before = Assert.Single(open.TextureFlipbooks);
        var node = new JObject();
        SkinnedMeshTextureFlipbookJsonWriter.Save(Asset("Eyes", "Mouth"), node);
        node["id"] = id.ToString();
        var saved = new TextureFlipbooksAsset();
        saved.Load(node);

        TextureFlipbooksReloader.Reload(fixture.Manager, id, saved, new[] { fixture.World });

        Assert.Equal(2, open.TextureFlipbooks.Count);
        Assert.NotSame(before, open.TextureFlipbooks[0]);

        var later = new World();
        typeof(World).GetField($"<{nameof(World.Game)}>k__BackingField", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .SetValue(later, fixture.Game);
        SkinnedMeshComponent opened = Component("Eyes");
        opened.TextureFlipbooksAssetId = id;
        Enter(later, opened);
        Assert.Same(saved.Flipbooks[0], opened.TextureFlipbooks[0]);
    }

    [Fact]
    public void AListOfAWorld_BecomesAnAssetOfTheProject_AndTheComponentCitesIt()
    {
        string? previousProjectPath = EngineEnvironment.ProjectPath;
        string directory = Path.Combine(Path.GetTempPath(), "CasaEngineMonogame", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        EngineEnvironment.ProjectPath = directory;
        EditorAssetCatalogService.Clear();
        try
        {
            SkinnedMeshComponent component = Component("Eyes");
            var own = Flipbook("Eyes");
            component.AddTextureFlipbook(own);

            Assert.True(Editor(component).SaveListAsAsset());

            AssetInfo info = AssetCatalog.Get(component.TextureFlipbooksAssetId);
            Assert.NotNull(info);
            Assert.Contains("Eyes", File.ReadAllText(Path.Combine(directory, info.FileName)));
            Assert.True(EditorHistoryService.Current.Undo());
            Assert.Same(own, Assert.Single(component.TextureFlipbooks));
            Assert.True(File.Exists(Path.Combine(directory, info.FileName)));
        }
        finally
        {
            EditorAssetCatalogService.Clear();
            EngineEnvironment.ProjectPath = previousProjectPath;
            Directory.Delete(directory, recursive: true);
        }
    }

    private static SkinnedMeshComponentEditor Editor(SkinnedMeshComponent component)
    {
        var editor = new SkinnedMeshComponentEditor(null!, component);
        EditorHistoryService.Current.SetActiveContext(editor.HistoryContext);
        return editor;
    }

    private static TextureFlipbooksAsset Asset(params string[] textures)
    {
        var asset = new TextureFlipbooksAsset();
        asset.SetFlipbooks(textures.Select(Flipbook).ToArray());
        return asset;
    }

    private static SkinnedMeshTextureFlipbook Flipbook(string texture)
        => new(texture, new Rectangle(0, 0, 4, 4), Array.Empty<TextureFlipbookFrame>(),
            images: new TextureFlipbookImage[] { new("closed", new Point(4, 0)) });

    private static SkinnedMeshComponent Component(string meshTexture)
    {
        SkinnedMesh mesh = PlaySoundAtEntityCutsceneActionTests.CreateSkinnedMesh();
        mesh.RiggedModel!.Meshes = new[] { new RiggedModel.RiggedModelMesh { TextureName = meshTexture } };
        return new SkinnedMeshComponent { SkinnedMesh = mesh };
    }

    private static void Enter(World world, SkinnedMeshComponent component)
        => world.AddRuntimeEntityImmediate(new Entity { Name = "Hero", RootComponent = component });
}
