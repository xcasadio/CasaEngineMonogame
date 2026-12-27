#nullable enable

using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Runtime;
using CasaEngine.EditorServices.History;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.ContentBrowser;
using CasaEngine.Tests.Scene;
using MGUI.Core.UI;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>A Sub Mesh built by a model is not saved: nothing is added under it.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class ComponentUnderGeneratedPartTests : IDisposable
{
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.World, "component-under-generated-tests");

    private readonly ContentBrowserViewTestHarness _harness = ContentBrowserViewTestHarness.Create(800, 600, surfaceHeight: 600, surfaceWidth: 800);
    private readonly EditorMessageBoxes _messageBoxes;
    private readonly EntityDetailsPanel _panel;
    private readonly StaticModelComponent _model;
    private readonly StaticModelSubMeshComponent _part;
    private readonly StaticModelSubMeshComponent _deepPart;
    private int _clock;

    public ComponentUnderGeneratedPartTests()
    {
        EditorHistoryService.Current.Remove(Context);
        _model = AssetChosenInWorldTests.Enter(AssetChosenInWorldTests.NewManager(), NestedStaticModelOverrideTests.NewModel());
        _model.Name = "Car";
        _part = _model.Children.OfType<StaticModelSubMeshComponent>().Single();
        _deepPart = _part.Children.OfType<StaticModelSubMeshComponent>().Single();
        _messageBoxes = new EditorMessageBoxes(_harness.Desktop);
        _panel = new EntityDetailsPanel(_harness.Window, includeComponentTree: false) { HistoryContext = Context, MessageBoxes = _messageBoxes };
        _harness.Window.SetContent(_panel.CreateContent());
        _panel.SetSelectedEntity(_model.Owner);
    }

    public void Dispose()
    {
        EditorHistoryService.Current.Remove(Context);
        EditorHistoryService.Current.Deactivate();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AComponent_IsNotAttachedUnderAGeneratedPart(bool deep)
    {
        var parent = deep ? _deepPart : _part;
        int children = parent.Children.Count;

        Assert.Throws<ArgumentException>(() => EditorWorldOperations.AddComponent(
            Context, _model.Owner, new LightComponent(), ComponentPlacement.Child, parent, selectionAfterUndo: null));

        Assert.Equal(children, parent.Children.Count);
        Assert.False(EditorHistoryService.Current.GetOrCreate(Context).CanUndo);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheInspector_NamesTheStaticModel_AndAddsToItOnOneClick(bool deep)
    {
        var selected = deep ? _deepPart : _part;
        int partChildren = selected.Children.Count;
        _panel.SetSelectedComponent(selected);

        AddFromDialog("light");

        Assert.Contains("'Car'", BoxText());
        Assert.Empty(Added());
        Assert.Equal(partChildren, selected.Children.Count);

        Press("Add to Static Model");

        Assert.Single(Added());
        var history = EditorHistoryService.Current.GetOrCreate(Context);
        history.Undo();
        Assert.Empty(Added());
        Assert.False(history.CanUndo);
    }

    [Fact]
    public void TheInspector_AddsNothing_WhenTheBoxIsCancelled()
    {
        _panel.SetSelectedComponent(_part);
        AddFromDialog("light");

        Press("Cancel");

        Assert.Empty(Added());
        Assert.Single(_part.Children);
        Assert.False(EditorHistoryService.Current.GetOrCreate(Context).CanUndo);
    }

    private IEnumerable<SceneComponent> Added() => _model.Children.Where(child => child is not StaticModelSubMeshComponent);

    private void AddFromDialog(string filter)
    {
        _panel.ShowAddComponentDialog();
        Frames(3);
        MGWindow opened = Assert.IsType<MGWindow>(_harness.Window.ModalWindow);
        opened.TraverseVisualTree<MGTextBox>().Single().SetText(filter);
        Frames(3);
        _harness.AdvanceFrame(_clock += 16, pressedKeys: [Keys.Enter]);
        Frames(3);
    }

    private MGOverlay Box() => Assert.IsType<MGOverlay>(_harness.Desktop.OverlayHost.ActiveOverlay);

    private string BoxText() => string.Join("\n", Box().TraverseVisualTree<MGTextBlock>().Select(block => block.Text));

    private void Press(string label)
    {
        MGButton button = Box().TraverseVisualTree<MGButton>()
            .Single(candidate => candidate.TraverseVisualTree<MGTextBlock>().Any(block => block.Text == label));
        _clock = _harness.Click(_clock + 16, button.ActualLayoutBounds.Center);
        Frames(2);
    }

    private void Frames(int count)
    {
        for (int frame = 0; frame < count; frame++)
        {
            _harness.AdvanceFrame(_clock += 16);
        }
    }
}
