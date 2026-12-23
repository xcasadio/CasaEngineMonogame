using System;
using System.Collections.Generic;
using CasaEngine.Editor.History;
using CasaEngine.EditorServices.History;

namespace CasaEngine.Editor.Inspector;

/// <summary>What <see cref="DocumentInspectorHistory"/> did with a change.</summary>
internal enum DocumentChangeOutcome
{
    /// <summary>The value is the one the document already had: no history entry, nothing to mark.</summary>
    Unchanged,

    /// <summary>The change is an entry of the editor history; the modified state and the undo of the document follow it.</summary>
    Recorded,

    /// <summary>The change was made but cannot be undone (no history context, or the history is suspended by a play
    /// session): the owner marks its own modified flag, as before the history existed.</summary>
    Untracked,
}

/// <summary>
/// Runs a change made from the Inspector of a document as one entry of the editor history, in the history context of that
/// document (ADR-0315, D2). It is the pattern of <c>ParticleAssetInspectorPanel.ApplyChange</c> made shared: a serialized
/// snapshot of the document before and after the change, no entry when both are equal, and a command that puts the snapshot
/// back; or, when a snapshot costs too much, the value before and after.
/// </summary>
/// <remarks>
/// The owner (the panel of the document) gives the history context id, the way to take and restore a snapshot, and
/// <c>changed</c>, which brings its preview, its status and (when asked) its Inspector rows up to date after a change, an undo
/// or a redo. The modified state is not kept here: it is the one of <see cref="EditorDirtyStateService"/> for the context, which
/// follows the history, so an undo back to the saved state leaves the document unmodified. Only an
/// <see cref="DocumentChangeOutcome.Untracked"/> change needs the owner to mark its own flag.
/// </remarks>
internal sealed class DocumentInspectorHistory
{
    private readonly EditorHistoryContextKind _kind;
    private readonly Func<string> _capture;
    private readonly Action<string> _restore;
    private readonly Action<bool> _changed;
    private readonly EditorHistoryService _history;

    /// <param name="kind">The kind of the history context of the document.</param>
    /// <param name="changed">Brings the owner up to date after a change; the argument says whether the Inspector rows must be rebuilt
    /// (always true for an undo and a redo).</param>
    /// <param name="capture">Serializes the document; null when only the value form of <c>Apply</c> is used.</param>
    /// <param name="restore">Replaces the document by a snapshot of <paramref name="capture"/>; null when only the value form is used.</param>
    /// <param name="history">The history to write to; the editor's by default.</param>
    public DocumentInspectorHistory(
        EditorHistoryContextKind kind,
        Action<bool> changed,
        Func<string> capture = null,
        Action<string> restore = null,
        EditorHistoryService history = null)
    {
        _kind = kind;
        _changed = changed ?? throw new ArgumentNullException(nameof(changed));
        _capture = capture;
        _restore = restore;
        _history = history ?? EditorHistoryService.Current;

        // The modified state follows the history from the moment the history exists: the service listens to it once created.
        _ = EditorDirtyStateService.Current;
    }

    /// <summary>The id of the history context of the document (the id of its panel); empty until the editor sets it.</summary>
    public string ContextId { get; set; }

    /// <summary>The history context of the document; <see cref="EditorHistoryContext.Empty"/> without a <see cref="ContextId"/>.</summary>
    public EditorHistoryContext Context
        => string.IsNullOrWhiteSpace(ContextId) ? EditorHistoryContext.Empty : new EditorHistoryContext(_kind, ContextId);

    /// <summary>True when the document has a history context: its changes are entries of the history.</summary>
    public bool HasContext => !Context.IsEmpty;

    /// <summary>True when the editor history holds changes to undo for this document.</summary>
    public bool CanUndo => _history.TryGet(Context, out var stack) && stack.CanUndo;

    /// <summary>True when the editor history holds changes to redo for this document.</summary>
    public bool CanRedo => _history.TryGet(Context, out var stack) && stack.CanRedo;

    /// <summary>True when the editor says the document differs from its last save (the history, not the owner's flag).</summary>
    public bool IsModified => HasContext && EditorDirtyStateService.Current.IsDirty(Context);

    /// <summary>
    /// Runs <paramref name="change"/> on the document and records it with a snapshot of the document before and after. Nothing
    /// is recorded when both snapshots are equal. The change runs once, here; the command only puts a snapshot back on undo and
    /// redo.
    /// </summary>
    public DocumentChangeOutcome Apply(string label, Action change, bool rebuildInspector = false)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (_capture == null || _restore == null)
        {
            throw new InvalidOperationException("This history was built without a snapshot: use the value form of Apply.");
        }

        return ApplySnapshot(label, change, _capture, _restore, StringComparer.Ordinal, rebuildInspector);
    }

    internal DocumentChangeOutcome ApplySnapshot<T>(
        string label, Action change, Func<T> capture, Action<T> restore, IEqualityComparer<T> comparer, bool rebuildInspector)
    {
        T before = capture();
        change();
        T after = capture();
        if (comparer.Equals(before, after))
        {
            return DocumentChangeOutcome.Unchanged;
        }

        if (!CanRecord())
        {
            _changed(rebuildInspector);
            return DocumentChangeOutcome.Untracked;
        }

        bool applied = false;
        _history.Execute(
            Context,
            new EditorDelegateCommand(
                DescribeChange(label),
                () =>
                {
                    if (!applied)
                    {
                        // The change is already on the document: the first run only brings the owner up to date.
                        applied = true;
                        _changed(rebuildInspector);
                        return;
                    }

                    restore(after);
                    _changed(true);
                },
                () =>
                {
                    restore(before);
                    _changed(true);
                }));
        return DocumentChangeOutcome.Recorded;
    }

    /// <summary>
    /// Sets a value of the document and records it with the value before and after, for a change whose snapshot would cost too
    /// much. Nothing happens when the two values are equal. <paramref name="set"/> writes the value on the document; it runs
    /// here, then again on every redo (with <paramref name="after"/>) and undo (with <paramref name="before"/>).
    /// </summary>
    public DocumentChangeOutcome Apply<T>(string label, T before, T after, Action<T> set, bool rebuildInspector = false)
    {
        ArgumentNullException.ThrowIfNull(set);
        if (EqualityComparer<T>.Default.Equals(before, after))
        {
            return DocumentChangeOutcome.Unchanged;
        }

        if (!CanRecord())
        {
            set(after);
            _changed(rebuildInspector);
            return DocumentChangeOutcome.Untracked;
        }

        bool applied = false;
        _history.Execute(
            Context,
            new EditorDelegateCommand(
                DescribeChange(label),
                () =>
                {
                    set(after);
                    _changed(applied || rebuildInspector);
                    applied = true;
                },
                () =>
                {
                    set(before);
                    _changed(true);
                }));
        return DocumentChangeOutcome.Recorded;
    }

    /// <summary>Forgets the undo and redo entries of the document; its modified state is unchanged (see <see cref="EditorDirtyStateService"/>).</summary>
    public void Clear()
    {
        _history.Clear(Context);
    }

    /// <summary>Forgets the history of the document and marks it saved, as a reload from disk does.</summary>
    public void ClearAndMarkSaved()
    {
        if (!HasContext)
        {
            return;
        }

        _history.Clear(Context);
        EditorDirtyStateService.Current.MarkSaved(Context);
    }

    /// <summary>Marks the document saved in the editor's modified state.</summary>
    public void MarkSaved()
    {
        if (HasContext)
        {
            EditorDirtyStateService.Current.MarkSaved(Context);
        }
    }

    private bool CanRecord() => HasContext && !_history.IsSuspended;

    private static string DescribeChange(string label)
    {
        if (string.IsNullOrWhiteSpace(label))
        {
            return "Edit";
        }

        return label.StartsWith("Add ", StringComparison.OrdinalIgnoreCase)
               || label.StartsWith("Remove ", StringComparison.OrdinalIgnoreCase)
               || label.StartsWith("Set ", StringComparison.OrdinalIgnoreCase)
            ? label
            : $"Set {label}";
    }
}
