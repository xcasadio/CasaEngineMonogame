#nullable enable
using System;
using CasaEngine.Core.Logging;
using CasaEngine.Editor.History;
using CasaEngine.EditorServices.ViewportHandles;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor.ViewportHandles;

/// <summary>
/// The only way to edit through handles (ADR-0398), for the mouse, the actions, the inspector and the remote commands. A gesture
/// is <see cref="Arm"/>, any number of <see cref="Move"/>, then <see cref="Commit"/> or <see cref="Cancel"/>; it gives one history
/// entry, or none when the content is the starting one. An exception of the provider cancels the edit, writes one line in the log
/// and raises <see cref="ProviderFailed"/>.
/// </summary>
internal sealed class ViewportHandleEditSession : IEditorInteractiveEdit
{
    private readonly EditorHistoryService _history;
    private readonly PendingSharedAssetEdits _pendingAssets;
    private readonly ViewportHandleSelection _selection;

    private IViewportHandleContent? _target;
    private IViewportHandleState? _startState;
    private ViewportSharedAsset? _sharedAsset;
    private ViewportHandleId? _handle;
    private Vector3 _lastDelta;

    public ViewportHandleEditSession(
        EditorHistoryService history,
        EditorHistoryContext context,
        PendingSharedAssetEdits pendingAssets,
        ViewportHandleSelection selection)
    {
        _history = history;
        Context = context;
        _pendingAssets = pendingAssets;
        _selection = selection;
    }

    /// <summary>Raised with the target whose provider threw, after the edit was cancelled.</summary>
    public event Action<IViewportHandleContent>? ProviderFailed;

    public EditorHistoryContext Context { get; set; }

    public string Description { get; private set; } = string.Empty;

    /// <summary>The target of the gesture, armed or open; null without a gesture.</summary>
    public IViewportHandleContent? Target => _target;

    public ViewportHandleId? Handle => _handle;

    /// <summary>A gesture was armed and is not finished; it may not have moved yet.</summary>
    public bool IsActive => _target != null;

    /// <summary>The target is being edited: <see cref="IViewportHandleContent.BeginEdit"/> was called.</summary>
    public bool IsEditing { get; private set; }

    /// <summary>The position of the handle when the gesture was armed.</summary>
    public Vector3 StartPosition { get; private set; }

    /// <summary>
    /// Prepares a drag of <paramref name="handle"/> and takes the starting content. No consumer is notified until the first move,
    /// but the history knows the gesture: an undo before that move ends it, and does not change the content under it.
    /// Cancels a gesture still open, of any session. Returns false when the handle cannot move or when the history refuses edits.
    /// </summary>
    public bool Arm(IViewportHandleContent target, ViewportHandleId handle)
    {
        ArgumentNullException.ThrowIfNull(target);

        CancelOpenEdit();
        try
        {
            if (!target.TryGetHandle(handle, out var current) || !current.CanMove)
            {
                return false;
            }

            Prepare(target, $"Move {target.Describe(handle)}", handle);
            if (!_history.BeginInteractiveEdit(this))
            {
                Reset();
                return false;
            }

            StartPosition = current.WorldPosition;
            return true;
        }
        catch (Exception exception)
        {
            Fail(target, exception);
            return false;
        }
    }

    /// <summary>
    /// Moves the armed handle to its starting position plus <paramref name="totalWorldDelta"/>. The first non-zero move opens the
    /// edit; the same total twice in a row notifies nobody. Returns false when nothing changed.
    /// </summary>
    public bool Move(Vector3 totalWorldDelta)
    {
        if (_target == null || !_handle.HasValue || totalWorldDelta == _lastDelta)
        {
            return false;
        }

        var target = _target;
        try
        {
            if (!IsEditing)
            {
                Open();
            }

            if (!target.MoveHandle(_handle.Value, totalWorldDelta))
            {
                return false;
            }

            _lastDelta = totalWorldDelta;
            return true;
        }
        catch (Exception exception)
        {
            Fail(target, exception);
            return false;
        }
    }

    /// <summary>Ends the gesture and records its entry. Returns true when the content changed.</summary>
    public bool Commit()
    {
        if (!IsEditing)
        {
            Reset();
            return false;
        }

        return Close(_handle);
    }

    /// <summary>Puts the starting content back and ends the gesture, without any entry. Does nothing without a gesture.</summary>
    public void Cancel()
    {
        if (!IsEditing)
        {
            Reset();
            return;
        }

        var target = _target!;
        try
        {
            RestoreAndEnd();
        }
        catch (Exception exception)
        {
            LogFailure(target, exception);
            ProviderFailed?.Invoke(target);
        }
    }

    /// <summary>
    /// Runs an action of the target as one complete edit and selects the handle it asks for. Returns false when it changed
    /// nothing; <paramref name="reason"/> then tells why, or is empty when the content is simply the same.
    /// </summary>
    public bool ExecuteAction(IViewportHandleContent target, string actionId, ViewportHandleId? selected, out string reason)
    {
        ArgumentNullException.ThrowIfNull(target);

        CancelOpenEdit();
        try
        {
            if (!target.CanExecute(actionId, selected, out reason))
            {
                return false;
            }

            ViewportHandleId? newSelection = selected;
            if (!RunOnce(target, GetActionLabel(target, actionId), selected, () => target.Execute(actionId, selected, out newSelection), out reason, ref newSelection))
            {
                return false;
            }

            _selection.SelectResult(target, newSelection);
            return true;
        }
        catch (Exception exception)
        {
            reason = exception.Message;
            Fail(target, exception);
            return false;
        }
    }

    /// <summary>
    /// Applies one change of the edited content, such as a field of the inspector, as one complete edit. An
    /// <see cref="ArgumentException"/> of <paramref name="change"/> is a refused value: the content is put back and
    /// <paramref name="error"/> tells why. Returns true when the content changed.
    /// </summary>
    public bool ApplyChange(IViewportHandleContent target, string description, Action change, out string error)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(change);

        CancelOpenEdit();
        try
        {
            ViewportHandleId? handle = _selection.GetHandle(target);
            string refusal = string.Empty;
            bool changed = RunOnce(
                target,
                description,
                handle,
                () =>
                {
                    try
                    {
                        change();
                        return true;
                    }
                    catch (ArgumentException exception)
                    {
                        refusal = exception.Message;
                        return false;
                    }
                },
                out error,
                ref handle);
            if (refusal.Length > 0)
            {
                error = refusal;
            }

            return changed;
        }
        catch (Exception exception)
        {
            error = exception.Message;
            Fail(target, exception);
            return false;
        }
    }

    private bool RunOnce(
        IViewportHandleContent target,
        string description,
        ViewportHandleId? handle,
        Func<bool> change,
        out string reason,
        ref ViewportHandleId? handleAfter)
    {
        Prepare(target, description, handle);
        if (!_history.BeginInteractiveEdit(this))
        {
            Reset();
            reason = "the editor history is suspended during a play session";
            return false;
        }

        reason = string.Empty;
        Open();
        if (!change())
        {
            RestoreAndEnd();
            return false;
        }

        return Close(handleAfter);
    }

    // Before anything is read: the content must not be the one of a drag in progress, in this session or in another one.
    private void CancelOpenEdit()
    {
        Cancel();
        _history.CancelInteractiveEdit();
    }

    private void Prepare(IViewportHandleContent target, string description, ViewportHandleId? handle)
    {
        _startState = target.CaptureState();
        _sharedAsset = target.SharedAsset;
        _target = target;
        _handle = handle;
        _lastDelta = Vector3.Zero;
        Description = description;
    }

    private void Open()
    {
        if (_sharedAsset != null)
        {
            _pendingAssets.Record(_sharedAsset, _startState!);
        }

        // Set first: a BeginEdit that throws half-way is ended and restored like any open edit.
        IsEditing = true;
        _target!.BeginEdit();
    }

    // One synchronous call: the consumers are notified by EndEdit, then the entry is recorded, before any tick of the world.
    private bool Close(ViewportHandleId? handleAfter)
    {
        var target = _target!;
        var startState = _startState!;
        var sharedAsset = _sharedAsset;
        ViewportHandleId? handleBefore = _handle;

        // From here the edit cannot be cancelled by the history, which is about to receive its entry.
        _history.EndInteractiveEdit(this);
        IViewportHandleState endState;
        try
        {
            IsEditing = false;
            target.EndEdit(ViewportHandleEditOutcome.Committed);
            endState = target.CaptureState();
        }
        catch (Exception exception)
        {
            Reset();
            LogFailure(target, exception);
            TryRestore(startState, target);
            ProviderFailed?.Invoke(target);
            return false;
        }

        Reset();
        if (endState.ContentEquals(startState))
        {
            return false;
        }

        if (sharedAsset != null)
        {
            _pendingAssets.NoteCommitted(sharedAsset.AssetId, endState);
        }

        _history.Execute(
            Context,
            new ViewportHandleEditCommand(
                Description, (target as IViewportHandleTarget)?.Component, sharedAsset, startState, endState, handleBefore, handleAfter, _pendingAssets, _selection));
        return true;
    }

    private void RestoreAndEnd()
    {
        var target = _target!;
        var startState = _startState!;
        Reset();
        try
        {
            startState.Restore();
        }
        finally
        {
            // BeginEdit is always followed by one EndEdit.
            target.EndEdit(ViewportHandleEditOutcome.Cancelled);
        }
    }

    private void Reset()
    {
        _history.EndInteractiveEdit(this);
        _target = null;
        _startState = null;
        _sharedAsset = null;
        _handle = null;
        _lastDelta = Vector3.Zero;
        IsEditing = false;
    }

    private void Fail(IViewportHandleContent target, Exception exception)
    {
        LogFailure(target, exception);
        if (IsEditing)
        {
            try
            {
                RestoreAndEnd();
            }
            catch (Exception)
            {
                // The provider already failed and its line is in the log: a second failure while cleaning up adds nothing.
            }
        }

        Reset();
        ProviderFailed?.Invoke(target);
    }

    private static void TryRestore(IViewportHandleState state, IViewportHandleContent target)
    {
        try
        {
            state.Restore();
        }
        catch (Exception)
        {
            // Same as in Fail: the first failure is in the log.
        }
    }

    private static void LogFailure(IViewportHandleContent target, Exception exception)
        => LogFailure(ViewportHandleSelection.KeyOf(target), exception);

    /// <param name="owner">The component of the handles, or the content itself when no component owns it.</param>
    internal static void LogFailure(object owner, Exception exception)
        => Logs.WriteError($"The viewport handles of '{owner.GetType().Name}' failed and are removed until the selection changes: {exception.Message}");

    private static string GetActionLabel(IViewportHandleContent target, string actionId)
    {
        var actions = target.Actions;
        for (int index = 0; index < actions.Count; index++)
        {
            if (actions[index].Id == actionId)
            {
                return actions[index].Label;
            }
        }

        return actionId;
    }
}
