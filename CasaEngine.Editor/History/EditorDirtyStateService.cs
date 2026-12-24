using System;
using System.Collections.Generic;
using CasaEngine.EditorServices.History;

namespace CasaEngine.Editor.History;

public sealed class EditorDirtyStateService
{
    public static EditorDirtyStateService Current { get; } = new(EditorHistoryService.Current);

    // Below every history revision (an empty history is revision 0): only a save makes the document unmodified again.
    private const long UnsavedRevision = -1;

    private readonly Dictionary<EditorHistoryContext, DirtyStateEntry> _states = new();

    public event EventHandler<EditorDirtyStateChangedEventArgs> DirtyStateChanged;

    private EditorDirtyStateService(EditorHistoryService historyService)
    {
        historyService.HistoryChanged += OnHistoryChanged;
    }

    public bool IsDirty(EditorHistoryContext context)
    {
        if (context.IsEmpty)
        {
            return false;
        }

        return GetOrCreateState(context).IsDirty;
    }

    public void MarkSaved(EditorHistoryContext context)
    {
        if (context.IsEmpty)
        {
            return;
        }

        var state = GetOrCreateState(context);
        state.SavedRevision = state.CurrentRevision;
        UpdateDirtyState(context, state, EditorDirtyStateChangeKind.Save, forceNotification: true);
    }

    /// <summary>
    /// Makes a document modified until its next save, whatever its history: an undo back to the revision it was opened at
    /// leaves it modified. Used for a document opened from a file that only a save rewrites, such as a cutscene upgraded from
    /// an older version.
    /// </summary>
    public void MarkUnsaved(EditorHistoryContext context)
    {
        if (context.IsEmpty)
        {
            return;
        }

        var state = GetOrCreateState(context);
        state.SavedRevision = UnsavedRevision;
        UpdateDirtyState(context, state, EditorDirtyStateChangeKind.Reset, forceNotification: true);
    }

    public void Remove(EditorHistoryContext context)
    {
        if (context.IsEmpty || !_states.Remove(context, out _))
        {
            return;
        }

        DirtyStateChanged?.Invoke(this, new EditorDirtyStateChangedEventArgs(context, false, EditorDirtyStateChangeKind.Reset));
    }

    public void ClearAll()
    {
        if (_states.Count == 0)
        {
            return;
        }

        var contexts = new List<EditorHistoryContext>(_states.Keys);
        _states.Clear();

        foreach (var context in contexts)
        {
            DirtyStateChanged?.Invoke(this, new EditorDirtyStateChangedEventArgs(context, false, EditorDirtyStateChangeKind.Reset));
        }
    }

    private void OnHistoryChanged(object sender, EditorHistoryChangedEventArgs e)
    {
        var state = GetOrCreateState(e.Context);
        if (e.ChangeKind == EditorHistoryStackChangeKind.Cleared)
        {
            // Clearing the undo history leaves the document as it is (the script reload clears the World history and keeps
            // the world's edits): a modified document stays modified until its next save, an unmodified one stays unmodified.
            state.SavedRevision = state.IsDirty ? UnsavedRevision : e.CurrentRevision;
        }

        state.CurrentRevision = e.CurrentRevision;
        UpdateDirtyState(e.Context, state, MapChangeKind(e.ChangeKind), forceNotification: true);
    }

    private DirtyStateEntry GetOrCreateState(EditorHistoryContext context)
    {
        if (_states.TryGetValue(context, out var state))
        {
            return state;
        }

        state = new DirtyStateEntry();
        _states.Add(context, state);
        return state;
    }

    private void UpdateDirtyState(EditorHistoryContext context, DirtyStateEntry state, EditorDirtyStateChangeKind changeKind, bool forceNotification)
    {
        bool isDirty = state.CurrentRevision != state.SavedRevision;
        bool changed = isDirty != state.IsDirty;
        state.IsDirty = isDirty;

        if (!changed && !forceNotification)
        {
            return;
        }

        DirtyStateChanged?.Invoke(this, new EditorDirtyStateChangedEventArgs(context, isDirty, changeKind));
    }

    private static EditorDirtyStateChangeKind MapChangeKind(EditorHistoryStackChangeKind changeKind)
    {
        return changeKind switch
        {
            EditorHistoryStackChangeKind.Executed => EditorDirtyStateChangeKind.Execute,
            EditorHistoryStackChangeKind.Undone => EditorDirtyStateChangeKind.Undo,
            EditorHistoryStackChangeKind.Redone => EditorDirtyStateChangeKind.Redo,
            EditorHistoryStackChangeKind.Cleared => EditorDirtyStateChangeKind.Clear,
            _ => EditorDirtyStateChangeKind.Reset,
        };
    }

    private sealed class DirtyStateEntry
    {
        public long CurrentRevision { get; set; }

        public long SavedRevision { get; set; }

        public bool IsDirty { get; set; }
    }
}