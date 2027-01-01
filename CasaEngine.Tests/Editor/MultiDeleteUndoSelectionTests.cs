#nullable enable
using System.Reflection;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Workspaces;
using CasaEngine.EditorServices.History;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Transform;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Tests.ContentBrowser;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// Ctrl+Z of a deletion or of a duplication of several entities selects them all again, and Ctrl+Y gives the selection of the
/// action. The real viewport panel and gizmo, without a graphics device; the hierarchy panel wired as the editor wires it.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class MultiDeleteUndoSelectionTests : IDisposable
{
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.World, EditorPanelIds.WorldViewport);

    private readonly ContentBrowserViewTestHarness _harness = ContentBrowserViewTestHarness.Create(800, 600, surfaceHeight: 600, surfaceWidth: 800);
    private readonly World _world = new() { Name = "TestWorld" };
    private readonly ViewportSelectionRig _rig;
    private readonly EntitiesPanel _hierarchy;
    private readonly Entity _first = ViewportSelectionRig.NewEntity("first");
    private readonly Entity _second = ViewportSelectionRig.NewEntity("second", new(3f, 0f, 0f));
    private readonly Entity _third = ViewportSelectionRig.NewEntity("third", new(6f, 0f, 0f));

    public MultiDeleteUndoSelectionTests()
    {
        EditorHistoryService.Current.IsSuspended = false;
        EditorHistoryService.Current.Remove(Context);
        _rig = new ViewportSelectionRig(_world);
        ViewportSelectionRig.Set(_rig.Panel, "_renderView", new RenderView(_world, null!, null!));
        _rig.Add(_first);
        _rig.Add(_second);
        _rig.Add(_third);
        _hierarchy = new EntitiesPanel(_harness.Window, () => _world, _rig.Controller.FillSelectedEntities, () => _rig.Panel.CaptureSelection());
        _hierarchy.SelectedEntityChanged += _rig.Panel.SetSelectedEntity;
        _harness.Window.SetContent(_hierarchy.CreateContent());
    }

    private static EditorHistoryStack History => EditorHistoryService.Current.GetOrCreate(Context);

    private Entity[] Selected => _rig.Selection.Select(item => ((CasaEngine.Framework.Scene.Entities.Components.EntityComponent)item).Owner!).ToArray();

    [Fact]
    public void UndoingTheDeleteKeyOfTheView_SelectsThemAllAgain_AndRedoingSelectsNone()
    {
        Select();

        ViewportSelectionRig.Call(_rig.Panel, "DeleteEntities", (IReadOnlyList<Entity>)[_first, _third]);
        Assert.Equal([_second], _world.Entities);

        Undo();
        Assert.Equal([_first, _third], Selected);

        Redo();
        Assert.Empty(Selected);

        Undo();
        Assert.Equal([_first, _third], Selected);
    }

    [Fact]
    public void UndoingADeleteOfTheHierarchy_SelectsThemAllAgain()
    {
        Select();

        Invoke("DeleteSelectedEntity");
        Undo();

        Assert.Equal([_first, _third], Selected);
        Redo();
        Assert.Empty(Selected);
    }

    [Fact]
    public void UndoingADuplicationOfSeveral_SelectsTheOriginals_AndRedoingTheCopyTheActionSelected()
    {
        Select();

        Invoke("DuplicateSelectedEntity");
        Entity[] afterTheAction = Selected;
        Assert.Equal("first Copy", Assert.Single(afterTheAction).Name);

        Undo();
        Assert.Equal([_first, _third], Selected);

        Redo();
        Assert.Equal(afterTheAction, Selected);
    }

    // The first and the third, as a click and a Ctrl+click, shown by the hierarchy.
    private void Select()
    {
        _rig.Select(_first, _third);
        _hierarchy.SetSelectionState(null, _first, 1);
    }

    private void Invoke(string method)
        => typeof(EntitiesPanel).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(_hierarchy, null);

    private void Undo()
    {
        History.Undo();
        _rig.Panel.ApplyRestoredSelection();
    }

    private void Redo()
    {
        History.Redo();
        _rig.Panel.ApplyRestoredSelection();
    }

    public void Dispose()
    {
        _rig.Dispose();
        EditorHistoryService.Current.Remove(Context);
    }
}
