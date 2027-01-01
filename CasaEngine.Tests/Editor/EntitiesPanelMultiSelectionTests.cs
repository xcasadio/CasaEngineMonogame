#nullable enable

using System.Reflection;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Workspaces;
using CasaEngine.EditorServices.History;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Tests.ContentBrowser;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Text;
using MGUI.Shared.Input.Mouse;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>The hierarchy shows every entity the view holds selected, not only the one the editor edits.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class EntitiesPanelMultiSelectionTests : IDisposable
{
    private static readonly EditorHistoryContext HistoryContext = new(EditorHistoryContextKind.World, EditorPanelIds.WorldViewport);

    private readonly ContentBrowserViewTestHarness _harness = ContentBrowserViewTestHarness.Create(800, 600, surfaceHeight: 600, surfaceWidth: 800);
    private readonly World _world = new() { Name = "TestWorld" };
    private readonly List<Entity> _viewSelection = [];
    private readonly EntitiesPanel _panel;
    private readonly Entity _first;
    private readonly Entity _second;
    private readonly Entity _third;
    private int _clock;

    public EntitiesPanelMultiSelectionTests()
    {
        EditorHistoryService.Current.IsSuspended = false;
        EditorHistoryService.Current.Remove(HistoryContext);
        _panel = new EntitiesPanel(_harness.Window, () => _world, target => target.UnionWith(_viewSelection));
        _first = Add("first");
        _second = Add("second");
        _third = Add("third");
        _harness.Window.SetContent(_panel.CreateContent());
        Frame();
    }

    [Fact]
    public void TheOtherSelectedEntities_AreHighlighted_AndCounted()
    {
        Select(_first, _second, _third);

        Assert.Same(ItemOf(_first), Tree.SelectedItem);
        Assert.Equal([_second, _third], Highlighted());
        Assert.Equal("3 entities - 3 selected", Summary);
    }

    [Fact]
    public void AnEntityLeavingTheSelection_LosesItsHighlight()
    {
        Select(_first, _second, _third);

        Select(_first, _third);

        Assert.Equal([_third], Highlighted());
        Assert.Equal("3 entities - 2 selected", Summary);
    }

    [Fact]
    public void ASelectionOfOne_HighlightsNothingElse()
    {
        Select(_first, _second);

        Select(_second);

        Assert.Same(ItemOf(_second), Tree.SelectedItem);
        Assert.Empty(Highlighted());
        Assert.Equal("3 entities - 1 selected", Summary);
    }

    [Fact]
    public void AViewSelectionThatDoesNotHoldTheEditedEntity_IsIgnored()
    {
        Select(_first, _second);

        _panel.SetSelectionState(null, _third, 1);
        Frame();

        Assert.Empty(Highlighted());
        Assert.Equal("3 entities - 1 selected", Summary);
    }

    [Fact]
    public void ARebuiltTree_KeepsTheHighlight()
    {
        Select(_first, _second);

        _panel.Refresh();
        _panel.SetSelectionState(null, _first, 1);
        Frame();

        Assert.Equal([_second], Highlighted());
        Assert.Equal("3 entities - 2 selected", Summary);
    }

    public void Dispose() => EditorHistoryService.Current.Remove(HistoryContext);

    [Fact]
    public void Delete_TakesEverySelectedEntity_InOneUndo()
    {
        Select(_second, _third);

        Invoke("DeleteSelectedEntity");

        Assert.Equal([_first], _world.Entities);
        History.Undo();
        Assert.Equal([_first, _second, _third], _world.Entities);
        Assert.False(History.CanUndo);
    }

    [Fact]
    public void Duplicate_CopiesEverySelectedEntity_InOneUndo()
    {
        Select(_third, _first);

        Invoke("DuplicateSelectedEntity");

        Assert.Equal(["first", "second", "third", "first Copy", "third Copy"], _world.Entities.Select(entity => entity.Name));
        History.Undo();
        Assert.Equal([_first, _second, _third], _world.Entities);
        Assert.False(History.CanUndo);
    }

    [Fact]
    public void AChildSelectedWithItsParent_IsNotCopiedTwice()
    {
        var child = new Entity { Name = "child" };
        _first.AddChild(child);
        Select(_first, child);

        Invoke("DuplicateSelectedEntity");

        Assert.Equal(["first", "second", "third", "first Copy"], _world.Entities.Select(entity => entity.Name));
    }

    [Fact]
    public void ARightClickOnARowThatIsNotSelected_SelectsItBeforeTheMenuOpens()
    {
        RightClick(_second);

        Assert.Same(ItemOf(_second), Tree.SelectedItem);
        // Add, Rename, Duplicate, separator, Delete, separator, Refresh.
        Assert.Equal(7, _harness.Desktop.ActiveContextMenu!.Items.Count);
    }

    [Fact]
    public void ARightClickOnAnotherSelectedRow_KeepsTheSelection()
    {
        Select(_first, _second);

        RightClick(_second);

        Assert.Same(ItemOf(_first), Tree.SelectedItem);
        Assert.Equal([_second], Highlighted());
        Assert.NotNull(_harness.Desktop.ActiveContextMenu);
    }

    private void RightClick(Entity entity)
    {
        var bounds = ItemOf(entity).ActualLayoutBounds;
        var position = new Point(bounds.X + 40, bounds.Center.Y);
        _harness.AdvanceFrame(_clock += 16, position);
        _harness.AdvanceFrame(_clock += 16, position, MouseButton.Right);
        _harness.AdvanceFrame(_clock += 16, position);
        _harness.AdvanceFrame(_clock += 16, position);
    }

    private static EditorHistoryStack History => EditorHistoryService.Current.GetOrCreate(HistoryContext);

    private void Invoke(string method)
        => typeof(EntitiesPanel).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(_panel, null);

    private void Select(params Entity[] entities)
    {
        _viewSelection.Clear();
        _viewSelection.AddRange(entities);
        _panel.SetSelectionState(null, entities[0], 1);
        Frame();
    }

    private void Frame()
    {
        _panel.Update();
        _harness.AdvanceFrame(_clock += 16);
        _harness.AdvanceFrame(_clock += 16);
    }

    private Entity Add(string name)
    {
        var entity = new Entity { Name = name };
        EditorWorldEditingService.AddEntity(_world, entity);
        return entity;
    }

    private MGTreeView Tree => (MGTreeView)Field("_treeView");

    private MGTreeViewItem ItemOf(Entity entity) => ((Dictionary<Entity, MGTreeViewItem>)Field("_entityToItem"))[entity];

    private Entity[] Highlighted() => new[] { _first, _second, _third }.Where(entity => ItemOf(entity).IsExtraSelected).ToArray();

    private string Summary => ((MGTextBlock)Field("_summaryText")).Text;

    private object Field(string name) => typeof(EntitiesPanel).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(_panel)!;
}
