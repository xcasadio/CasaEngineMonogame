using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Inspector;
using CasaEngine.Editor.Runtime;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Scene;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Inspector;
using Xunit;

namespace CasaEngine.Tests.Editor.Inspector;

/// <summary>A model read again rebuilds its sub meshes: the component tree and the Inspector follow (ADR-0515, ADR-0538).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class EntityDetailsModelReloadTests
{
    private const string FirstSlot = "Materials/Slot0/Material";

    [Fact]
    public void AfterAReload_TheTreeShowsTheNewSubMeshes_AndTheirMaterialsCanBeChosen()
    {
        var model = NewModel(NewAsset("Wheel"));
        var view = Show(model.Owner, null);
        var before = Child(model, "Wheel");

        Reload(model, NewAsset("Wheel"));
        view.Panel.RefreshAfterModelReload();
        view.Click(0);
        view.Click(0, 0, 0);

        Assert.NotSame(before, Child(model, "Wheel"));
        Assert.Same(Child(model, "Wheel"), view.Selected);
        Assert.True(InspectorAdoptionAssert.HasNode(view.Panel.ComponentInspector, FirstSlot));
    }

    [Fact]
    public void ASubMeshWhoseNameIsGone_GivesTheSelectionToTheModel()
    {
        var model = NewModel(NewAsset("Body", "Glass"));
        var view = Show(model.Owner, Child(model, "Glass"));

        Reload(model, NewAsset("Door", "Window"));
        view.Panel.RefreshAfterModelReload();

        Assert.Same(model, view.Selected);
        Assert.True(view.Panel.IsShowingComponentInspector);
    }

    [Fact]
    public void ASubMeshWhoseNameStays_KeepsTheSelection_WhereverItNowIs()
    {
        var model = NewModel(NewAsset("Body", "Glass"));
        var view = Show(model.Owner, Child(model, "Glass"));

        Reload(model, NewAsset("Glass", "Body"));
        view.Panel.RefreshAfterModelReload();

        Assert.Same(Child(model, "Glass"), view.Selected);
        Assert.Equal("Glass", InspectorAdoptionAssert.Property<string>(view.Panel.ComponentInspector, "Mesh/Mesh").GetValue());
    }

    [Fact]
    public void TheMaterialsOfTheSelectedModel_AreReadAgain()
    {
        var model = NewModel(NewAsset("Body"));
        var view = Show(model.Owner, model);
        Assert.False(InspectorAdoptionAssert.HasNode(view.Panel.ComponentInspector, "Materials/Slot1/Material"));

        Reload(model, NewAsset("Body", "Glass"));
        view.Panel.RefreshAfterModelReload();

        Assert.True(InspectorAdoptionAssert.HasNode(view.Panel.ComponentInspector, "Materials/Slot1/Material"));
    }

    [Fact]
    public void WithoutAShownModelReadAgain_NothingIsRebuilt()
    {
        var model = NewModel(NewAsset("Body"));
        var view = Show(model.Owner, model);
        var inspector = view.Panel.ComponentInspector.Tree;
        var item = view.Tree.Items[0];

        view.Panel.RefreshAfterModelReload();
        view.Panel.RefreshAfterModelReload();

        Assert.Same(inspector, view.Panel.ComponentInspector.Tree);
        Assert.Same(item, view.Tree.Items[0]);
    }

    [Fact]
    public void AChildAddedToTheShownEntity_AppearsWhenItIsSelected()
    {
        var model = NewModel(NewAsset("Body"));
        var view = Show(model.Owner, model);
        var added = new StaticModelSubMeshComponent { Name = "Added" };
        model.AddChildComponent(added);

        view.Panel.SyncSelection(model.Owner, added);

        Assert.True(view.Panel.IsShowingComponentInspector);
        Assert.Equal(2, view.Tree.Items[0].Items.Count);
    }

    [Theory]
    [InlineData("Body", "Glass", "Body", "Glass")]
    [InlineData("Door", "Window", "Body", null)]
    public void TheEntityEditor_SelectsAgainWhatAReloadRebuilt(string first, string second, string other, string? kept)
    {
        var model = NewModel(NewAsset(other, "Glass"));
        var panel = NewEntityEditor(model.Owner);
        var before = Child(model, "Glass");
        panel.SetSelectedComponent(before);
        var selections = new List<EntityComponent>();
        panel.SelectedComponentChanged += selections.Add;

        Reload(model, NewAsset(first, second));
        panel.RestoreSelectionAfterModelReload();

        var expected = kept == null ? (EntityComponent)model : Child(model, kept);
        Assert.NotSame(before, panel.SelectedComponent);
        Assert.Same(expected, panel.SelectedComponent);
        Assert.Same(expected, Assert.Single(selections));
    }

    // Without a view: the adapter is only kept by the preview world, and loading a file would build that world.
    private static EntityAssetEditorPanel NewEntityEditor(Entity entity)
    {
        var adapter = (HostedEditorGameAdapter)RuntimeHelpers.GetUninitializedObject(typeof(HostedEditorGameAdapter));
        var panel = new EntityAssetEditorPanel(null!, null!, adapter, null!);
        typeof(EntityAssetEditorPanel).GetField("_entity", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(panel, entity);
        return panel;
    }

    private static StaticModel NewAsset(params string[] meshNames)
    {
        var asset = new StaticModel { Name = "Car", RootNode = new StaticModelNode { Name = "root", MeshIndex = -1 } };
        for (int i = 0; i < meshNames.Length; i++)
        {
            var mesh = new StaticModelMesh { Name = meshNames[i] };
            mesh.SubMeshes.Add(new SubMesh { SlotName = meshNames[i], MaterialSlotIndex = i });
            asset.Meshes.Add(mesh);
            asset.RootNode.Children.Add(new StaticModelNode { Name = meshNames[i], MeshIndex = i });
        }

        return asset;
    }

    private static StaticModelComponent NewModel(StaticModel asset)
        => AssetChosenInWorldTests.Enter(AssetChosenInWorldTests.NewManager(), new StaticModelComponent { StaticModel = asset });

    // What a reimport does to the component: another instance of the model, and its parts built again.
    private static void Reload(StaticModelComponent model, StaticModel asset)
    {
        model.StaticModel = asset;
        model.InitializeWithWorld(model.Owner.World);
    }

    // The sub mesh of a node, under the sub mesh of the root node.
    private static EntityComponent Child(StaticModelComponent model, string name)
        => ((SceneComponent)Assert.Single(model.Children)).Children.Single(c => c.Name == name);

    private static View Show(Entity entity, EntityComponent? component)
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 480, 640);
        desktop.Windows.Add(window);
        var panel = new EntityDetailsPanel(window) { HistoryContext = new EditorHistoryContext(EditorHistoryContextKind.World, "model-reload-tests") };
        var content = panel.CreateContent();
        var view = new View(panel, content.TraverseVisualTree(IncludeSelf: true).OfType<MGTreeView>().First(), component);
        panel.SelectedComponentChanged += selected => view.Selected = selected;
        panel.SyncSelection(entity, component);
        return view;
    }

    private sealed class View(EntityDetailsPanel panel, MGTreeView tree, EntityComponent? selected)
    {
        public EntityDetailsPanel Panel { get; } = panel;
        public MGTreeView Tree { get; } = tree;
        public EntityComponent? Selected { get; set; } = selected;

        // Selects the row at this path, as a click does.
        public void Click(params int[] path)
        {
            var item = Tree.Items[path[0]];
            for (int i = 1; i < path.Length; i++)
            {
                item = item.Items[path[i]];
            }

            Tree.SelectItem(item);
        }
    }
}
