using System.Runtime.CompilerServices;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Runtime;
using CasaEngine.EditorServices.Animations;
using CasaEngine.EditorServices.History;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// The clip document owns the working list of its events and the selection (ADR-0557): one edit is one entry of the editor
/// history, and undo and redo put both back. The editor history is global state, hence the serialized collection.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class AnimationClipEventEditingTests : IDisposable
{
    private const float Duration = 2f;
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.AnimationClip, "animation-clip-event-tests");

    public AnimationClipEventEditingTests()
    {
        EditorHistoryService.Current.Remove(Context);
    }

    public void Dispose()
    {
        EditorHistoryService.Current.Remove(Context);
        EditorHistoryService.Current.Deactivate();
    }

    private static AnimationClipPreviewPanel Open()
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 480, 640);
        desktop.Windows.Add(window);

        var runtime = (HostedEditorGameAdapter)RuntimeHelpers.GetUninitializedObject(typeof(HostedEditorGameAdapter));
        var document = new AnimationClipPreviewPanel(window, null, runtime);
        document.SetHistoryContextId(Context.Id);
        document.ShowClipEvents(new[]
        {
            new AnimationEventAsset(0.3f, "Step"),
            new AnimationEventAsset(0.6f, "Hit"),
            new AnimationEventAsset(1.2f, "Land"),
        });
        EditorHistoryService.Current.SetActiveContext(Context);
        return document;
    }

    private static string[] Names(AnimationClipPreviewPanel document)
        => document.ClipEvents.Select(item => item.EventName).ToArray();

    [Fact]
    public void AGroupDeletionIsOneEntryThatPutsTheListAndTheSelectionBack()
    {
        var document = Open();
        int[] ids = document.EditableEvents.Take(2).Select(item => item.Id).ToArray();
        document.SelectEvents(ids);

        document.ApplyEventEdit("Remove events", AnimationEventListEdits.Delete(document.EditableEvents, ids));
        Assert.Equal(new[] { "Land" }, Names(document));
        Assert.Empty(document.SelectedEventIds);

        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Equal(new[] { "Step", "Hit", "Land" }, Names(document));
        Assert.Equal(ids, document.SelectedEventIds);
        Assert.False(EditorHistoryService.Current.Undo());

        Assert.True(EditorHistoryService.Current.Redo());
        Assert.Equal(new[] { "Land" }, Names(document));
        Assert.Empty(document.SelectedEventIds);
    }

    [Fact]
    public void ASelectionAddsNoEntry()
    {
        var document = Open();

        document.SelectEvents(new[] { document.EditableEvents[1].Id });

        Assert.False(EditorHistoryService.Current.Undo());
    }

    [Fact]
    public void ARefusedEditAddsNoEntryAndSelectsTheEventAlreadyThere()
    {
        var document = Open();
        var copy = new[] { document.EditableEvents[1].Event };

        document.ApplyEventEdit("Add event", AnimationEventListEdits.Insert(document.EditableEvents, copy, 0.6f, Duration));

        Assert.Equal(new[] { document.EditableEvents[1].Id }, document.SelectedEventIds);
        Assert.False(EditorHistoryService.Current.Undo());
    }

    [Fact]
    public void AnAddedEventIsSeenByThePlaybackUntilItIsUndone()
    {
        var document = Open();

        document.ApplyEventEdit("Add event", AnimationEventListEdits.Add(document.EditableEvents, 0.9f, Duration));

        Assert.Equal(AnimationEventListEdits.DefaultName,
            AnimationClipPreviewPanel.FindLastCrossedEvent(document.PlaybackEvents, 0.8f, 1f));
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Null(AnimationClipPreviewPanel.FindLastCrossedEvent(document.PlaybackEvents, 0.8f, 1f));
    }
}
