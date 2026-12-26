#nullable enable

using System.Collections;
using CasaEngine.Editor;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Workspaces;
using CasaEngine.EditorServices.History;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>Closing the document of a 2D animation drops its history, as for the other documents.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class Animation2dDocumentCloseTests : IDisposable
{
    private const string PanelId = EditorPanelIds.Animation2dAssetDocumentPrefix + "close-tests";
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.Animation2d, PanelId);
    private readonly UninitializedGameEditor _editor = new();

    public void Dispose()
    {
        EditorHistoryService.Current.Remove(Context);
        EditorHistoryService.Current.Deactivate();
        _editor.Dispose();
    }

    [Fact]
    public void Closing_The_Document_Drops_Its_History()
    {
        _editor.PrepareUpdate();
        _editor.Set("_editorDirtyState", EditorDirtyStateService.Current);
        var panels = (IDictionary)_editor.Get("_animation2dInspectorPanels")!;
        panels.Add(PanelId, new Animation2dAssetInspectorPanel(null, null, null, null));
        var stack = EditorHistoryService.Current.GetOrCreate(Context);

        _editor.Call("ReleaseDocumentPanel", PanelId);

        Assert.Empty(panels);
        Assert.False(EditorHistoryService.Current.TryGet(Context, out _));
        Assert.NotSame(stack, EditorHistoryService.Current.GetOrCreate(Context));
    }
}
