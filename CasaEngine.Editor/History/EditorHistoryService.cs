using System;
using System.Collections.Generic;
using CasaEngine.Core.Logging;
using CasaEngine.EditorServices.History;

namespace CasaEngine.Editor.History;

public sealed class EditorHistoryService
{
    public static EditorHistoryService Current { get; } = new();

    private readonly Dictionary<EditorHistoryContext, EditorHistoryStack> _stacks = new();
    private readonly Dictionary<EditorHistoryStack, EditorHistoryContext> _stackContexts = new();
    private EditorHistoryContext _activeContext = EditorHistoryContext.Empty;
    private EditorHistoryStack _activeStack;
    private readonly List<EditorHistoryStack> _gestureStacks = new();
    private string _gestureDescription;
    private IEditorInteractiveEdit _interactiveEdit;
    private bool _isSuspended;

    public event Action<EditorHistoryContext> ActiveContextChanged;

    public event Action ActiveHistoryChanged;

    public event EventHandler<EditorHistoryChangedEventArgs> HistoryChanged;

    public EditorHistoryContext ActiveContext => _activeContext;

    public bool HasActiveContext => !_activeContext.IsEmpty;

    public bool CanUndo => _activeStack?.CanUndo == true;

    public bool CanRedo => _activeStack?.CanRedo == true;

    public string UndoDescription => _activeStack?.UndoDescription;

    public string RedoDescription => _activeStack?.RedoDescription;

    /// <summary>Internal for the tests, which need a history of their own; the editor uses <see cref="Current"/>.</summary>
    internal EditorHistoryService()
    {
    }

    public EditorHistoryStack GetOrCreate(EditorHistoryContext context)
    {
        if (context.IsEmpty)
        {
            throw new ArgumentException("History context cannot be empty.", nameof(context));
        }

        if (_stacks.TryGetValue(context, out var existingStack))
        {
            return existingStack;
        }

        var stack = new EditorHistoryStack();
        _stacks.Add(context, stack);
        _stackContexts.Add(stack, context);
        stack.StackChanged += OnStackChanged;
        return stack;
    }

    public bool TryGet(EditorHistoryContext context, out EditorHistoryStack stack)
    {
        if (context.IsEmpty)
        {
            stack = null;
            return false;
        }

        return _stacks.TryGetValue(context, out stack);
    }

    public void SetActiveContext(EditorHistoryContext context)
    {
        if (context.IsEmpty)
        {
            Deactivate();
            return;
        }

        if (_activeContext.Equals(context) && _activeStack != null)
        {
            return;
        }

        DetachActiveStack();

        _activeContext = context;
        _activeStack = GetOrCreate(context);

        ActiveContextChanged?.Invoke(_activeContext);
        ActiveHistoryChanged?.Invoke();
    }

    public void Deactivate()
    {
        if (_activeContext.IsEmpty && _activeStack == null)
        {
            return;
        }

        DetachActiveStack();
        _activeContext = EditorHistoryContext.Empty;

        ActiveContextChanged?.Invoke(_activeContext);
        ActiveHistoryChanged?.Invoke();
    }

    /// <summary>
    /// While suspended (play-in-editor session), commands are refused instead of being
    /// executed: runtime state must not enter the undo stacks nor mutate the documents.
    /// Suspending cancels the open interactive edit first.
    /// </summary>
    public bool IsSuspended
    {
        get => _isSuspended;
        set
        {
            if (value)
            {
                CancelInteractiveEdit();
            }

            _isSuspended = value;
        }
    }

    /// <summary>True between <see cref="BeginInteractiveEdit"/> and the end or the cancellation of the edit.</summary>
    public bool HasInteractiveEdit => _interactiveEdit != null;

    /// <summary>
    /// Declares an edit in progress that has no entry yet, such as a handle being dragged (ADR-0398). Another command, undo, redo,
    /// a clear or a suspension cancels it first; undo and redo then do nothing else. An edit already open is cancelled.
    /// Returns false, after a warning in the log, when the history is suspended.
    /// </summary>
    public bool BeginInteractiveEdit(IEditorInteractiveEdit edit)
    {
        ArgumentNullException.ThrowIfNull(edit);

        if (RefuseWhileSuspended(edit.Description))
        {
            return false;
        }

        CancelInteractiveEdit();
        _interactiveEdit = edit;
        return true;
    }

    /// <summary>
    /// Ends the edit without cancelling it. Its owner calls this before it executes its command. Does nothing when
    /// <paramref name="edit"/> is not the open one.
    /// </summary>
    public void EndInteractiveEdit(IEditorInteractiveEdit edit)
    {
        if (ReferenceEquals(_interactiveEdit, edit))
        {
            _interactiveEdit = null;
        }
    }

    /// <summary>Cancels the open edit. Returns false when there is none.</summary>
    public bool CancelInteractiveEdit()
    {
        var edit = _interactiveEdit;
        if (edit == null)
        {
            return false;
        }

        // Forgotten first: what the cancellation calls must not cancel it again.
        _interactiveEdit = null;
        edit.Cancel();
        return true;
    }

    /// <summary>
    /// Takes the provisional content of the open edit out of the way when the pointer holds it, before something reads the
    /// document. Returns that edit, to be given to <see cref="SettlePointerGesture"/>, or null.
    /// </summary>
    internal IEditorPointerGesture SuspendPointerGesture()
    {
        var gesture = _interactiveEdit as IEditorPointerGesture;
        gesture?.Suspend();
        return gesture;
    }

    /// <summary>
    /// Resumes a suspended gesture when nothing was done, else cancels it. Does nothing when it was cancelled meanwhile.
    /// </summary>
    internal void SettlePointerGesture(IEditorPointerGesture gesture, bool resume)
    {
        if (gesture == null || !ReferenceEquals(_interactiveEdit, gesture))
        {
            return;
        }

        if (resume)
        {
            gesture.Resume();
        }
        else
        {
            CancelInteractiveEdit();
        }
    }

    public void Execute(EditorHistoryContext context, IEditorCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (RefuseWhileSuspended(command.Description))
        {
            return;
        }

        CancelInteractiveEdit();
        var stack = GetOrCreate(context);
        if (_gestureDescription != null && !stack.IsTransactionOpen)
        {
            // The first change of the gesture on this context opens its transaction; the next ones join it.
            stack.BeginTransaction(string.IsNullOrWhiteSpace(command.Description) ? _gestureDescription : command.Description);
            _gestureStacks.Add(stack);
        }

        stack.Execute(command);
    }

    /// <summary>
    /// True, after a warning in the log, when the history is suspended by a play session: the caller then refuses the edit described
    /// by <paramref name="description"/>. For an Inspector write that is refused before it reaches <see cref="Execute"/>, so that
    /// every refusal tells the user why (ADR-0318, D5). Called for a user action, never once per frame.
    /// </summary>
    public bool RefuseWhileSuspended(string description)
    {
        if (!IsSuspended)
        {
            return false;
        }

        Logs.WriteWarning($"Edit command '{description}' ignored: the editor history is suspended during a play session.");
        return true;
    }

    /// <summary>True between <see cref="BeginGesture"/> and <see cref="EndGesture"/>.</summary>
    public bool IsGestureOpen => _gestureDescription != null;

    /// <summary>
    /// Starts a gesture of the user (a slider drag): until <see cref="EndGesture"/>, the changes executed on each context are
    /// gathered in one transaction of that context, so the whole gesture is one undo entry per context (ADR-0318). A gesture
    /// already open is ended first.
    /// </summary>
    /// <param name="description">The entry description when the first command of a context has none.</param>
    public void BeginGesture(string description)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(description);
        EndGesture();
        _gestureDescription = description;
    }

    /// <summary>Ends the gesture: commits the transactions it opened, one entry per context that changed. Does nothing without a gesture.</summary>
    public void EndGesture()
    {
        if (_gestureDescription == null)
        {
            return;
        }

        _gestureDescription = null;
        for (int index = 0; index < _gestureStacks.Count; index++)
        {
            // A stack cleared or removed during the gesture has already dropped its transaction: committing it does nothing.
            _gestureStacks[index].CommitTransaction();
        }

        _gestureStacks.Clear();
    }

    /// <summary>Ends the gesture and takes back what it changed, without any entry. Does nothing without a gesture.</summary>
    public void CancelGesture()
    {
        if (_gestureDescription == null)
        {
            return;
        }

        _gestureDescription = null;
        for (int index = 0; index < _gestureStacks.Count; index++)
        {
            _gestureStacks[index].CancelTransaction();
        }

        _gestureStacks.Clear();
    }

    public EditorHistoryTransactionScope OpenTransaction(EditorHistoryContext context, string description)
        => GetOrCreate(context).OpenTransaction(description);

    public void BeginTransaction(EditorHistoryContext context, string description)
        => GetOrCreate(context).BeginTransaction(description);

    public void CommitTransaction(EditorHistoryContext context, string description = null)
    {
        if (TryGet(context, out var stack))
        {
            stack!.CommitTransaction(description);
        }
    }

    public void CancelTransaction(EditorHistoryContext context)
    {
        if (TryGet(context, out var stack))
        {
            stack!.CancelTransaction();
        }
    }

    /// <summary>
    /// Returns true when something was done: an entry was undone (not one whose command refused), or the open interactive edit was cancelled, in which case the
    /// entries stay as they are.
    /// </summary>
    public bool Undo()
    {
        if (CancelInteractiveEdit())
        {
            return true;
        }

        if (IsSuspended || _activeStack?.CanUndo != true)
        {
            return false;
        }

        return _activeStack.TryUndo(out _);
    }

    /// <summary>
    /// Returns true when something was done: an entry was redone (not one whose command refused), or the open interactive edit was cancelled, in which case the
    /// entries stay as they are.
    /// </summary>
    public bool Redo()
    {
        if (CancelInteractiveEdit())
        {
            return true;
        }

        if (IsSuspended || _activeStack?.CanRedo != true)
        {
            return false;
        }

        return _activeStack.TryRedo(out _);
    }

    public void Clear(EditorHistoryContext context)
    {
        CancelInteractiveEdit();
        if (TryGet(context, out var stack))
        {
            stack!.Clear();
        }
    }

    /// <summary>
    /// Empties every history, whose commands may hold objects that are about to go. The documents stay open, and modified when they
    /// were: unlike <see cref="ClearAll"/>, their contexts are kept.
    /// </summary>
    public void ClearCommands()
    {
        EndGesture();
        foreach (var stack in new List<EditorHistoryStack>(_stacks.Values))
        {
            stack.Clear();
        }
    }

    public void Remove(EditorHistoryContext context)
    {
        if (context.IsEmpty)
        {
            return;
        }

        CancelInteractiveEdit();
        if (!_stacks.Remove(context, out var removedStack))
        {
            return;
        }

        removedStack.StackChanged -= OnStackChanged;
        _stackContexts.Remove(removedStack);
        removedStack.Abandon();

        if (ReferenceEquals(removedStack, _activeStack))
        {
            DetachActiveStack();
            _activeContext = EditorHistoryContext.Empty;
            ActiveContextChanged?.Invoke(_activeContext);
            ActiveHistoryChanged?.Invoke();
        }
    }

    public void ClearAll()
    {
        CancelInteractiveEdit();
        DetachActiveStack();

        foreach (var stack in _stackContexts.Keys)
        {
            stack.StackChanged -= OnStackChanged;
            stack.Abandon();
        }

        _stacks.Clear();
        _stackContexts.Clear();
        _activeContext = EditorHistoryContext.Empty;

        ActiveContextChanged?.Invoke(_activeContext);
        ActiveHistoryChanged?.Invoke();
    }

    private void DetachActiveStack()
    {
        _activeStack = null;
    }

    private void OnStackChanged(object sender, EditorHistoryStackChangedEventArgs e)
    {
        if (sender is not EditorHistoryStack stack || !_stackContexts.TryGetValue(stack, out var context))
        {
            return;
        }

        if (_activeContext.Equals(context))
        {
            ActiveHistoryChanged?.Invoke();
        }

        HistoryChanged?.Invoke(this, new EditorHistoryChangedEventArgs(context, e.ChangeKind, e.CurrentRevision));
    }
}