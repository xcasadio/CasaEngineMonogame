namespace CasaEngine.EditorServices.History;

/// <summary>
/// Maintains a bounded history of reversible editor commands.
/// </summary>
public sealed class EditorHistoryStack
{
    private readonly record struct HistoryEntry(long Revision, IEditorCommand Command);

    private const int DefaultCapacity = 100;

    private readonly LinkedList<HistoryEntry> _undoStack = new();
    private readonly LinkedList<HistoryEntry> _redoStack = new();
    private readonly int _capacity;
    private List<IEditorCommand>? _pendingTransactionCommands;
    private string? _pendingTransactionDescription;
    private long _nextRevision = 1;
    private long _evictedRevision;

    public event EventHandler<EditorHistoryStackChangedEventArgs>? StackChanged;

    public EditorHistoryStack(int capacity = DefaultCapacity)
    {
        if (capacity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(capacity));
        }

        _capacity = capacity;
    }

    public bool CanUndo => _undoStack.Count > 0;

    public bool CanRedo => _redoStack.Count > 0;

    public string? UndoDescription => _undoStack.Last?.Value.Command.Description;

    public string? RedoDescription => _redoStack.Last?.Value.Command.Description;

    // With nothing left to undo, the document is in the state left by the newest entry the capacity dropped, not
    // in its initial one.
    public long CurrentRevision => _undoStack.Last?.Value.Revision ?? _evictedRevision;

    public bool IsTransactionOpen => _pendingTransactionCommands != null;

    public string? PendingTransactionDescription => _pendingTransactionDescription;

    public EditorHistoryTransactionScope OpenTransaction(string description)
    {
        BeginTransaction(description);
        return new EditorHistoryTransactionScope(this);
    }

    public void BeginTransaction(string description)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(description);

        if (IsTransactionOpen)
        {
            throw new InvalidOperationException("A history transaction is already open.");
        }

        _pendingTransactionDescription = description;
        _pendingTransactionCommands = [];
    }

    public void Execute(IEditorCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);

        command.Execute();

        if (IsTransactionOpen)
        {
            _pendingTransactionCommands!.Add(command);
            return;
        }

        PushExecutedCommand(command);
    }

    /// <summary>Undoes the newest entry. It stays in place when the command refuses (<see cref="IRefusableEditorCommand"/>).</summary>
    public void Undo() => TryUndo(out _);

    /// <summary>Redoes the newest undone entry. It stays in place when the command refuses.</summary>
    public void Redo() => TryRedo(out _);

    /// <summary>
    /// False when nothing was undone: there is no entry, a transaction is open, or the command refused, in which case
    /// <paramref name="refusal"/> says why when the command knows it.
    /// </summary>
    public bool TryUndo(out string? refusal)
    {
        refusal = null;
        if (IsTransactionOpen || _undoStack.Last == null)
        {
            return false;
        }

        // Removed first: what the command calls must not run it again.
        var entry = _undoStack.Last.Value;
        _undoStack.RemoveLast();
        if (entry.Command is IRefusableEditorCommand refusable)
        {
            if (!refusable.TryUndo(out refusal))
            {
                _undoStack.AddLast(entry);
                return false;
            }
        }
        else
        {
            entry.Command.Undo();
        }

        _redoStack.AddLast(entry);
        OnStackChanged(EditorHistoryStackChangeKind.Undone);
        return true;
    }

    /// <summary>Same as <see cref="TryUndo"/>, for the newest undone entry.</summary>
    public bool TryRedo(out string? refusal)
    {
        refusal = null;
        if (IsTransactionOpen || _redoStack.Last == null)
        {
            return false;
        }

        var entry = _redoStack.Last.Value;
        _redoStack.RemoveLast();
        if (entry.Command is IRefusableEditorCommand refusable)
        {
            if (!refusable.TryRedo(out refusal))
            {
                _redoStack.AddLast(entry);
                return false;
            }
        }
        else
        {
            entry.Command.Execute();
        }

        _undoStack.AddLast(entry);
        OnStackChanged(EditorHistoryStackChangeKind.Redone);
        return true;
    }

    /// <summary>The entry <see cref="TryUndo"/> would run, when its last refusal is permanent; null otherwise.</summary>
    public IRefusableEditorCommand? UndoRefusedForGood
        => _undoStack.Last?.Value.Command is IRefusableEditorCommand { PermanentRefusal: not null } command ? command : null;

    /// <summary>Same as <see cref="UndoRefusedForGood"/>, for <see cref="TryRedo"/>.</summary>
    public IRefusableEditorCommand? RedoRefusedForGood
        => _redoStack.Last?.Value.Command is IRefusableEditorCommand { PermanentRefusal: not null } command ? command : null;

    /// <summary>
    /// Drops the entry <paramref name="command"/> without running it, so that the one behind it can be reached. Only the
    /// next entry to undo or to redo, and only one refused for good; false otherwise.
    /// </summary>
    public bool Forget(IRefusableEditorCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (IsTransactionOpen)
        {
            return false;
        }

        if (ReferenceEquals(UndoRefusedForGood, command))
        {
            var revision = _undoStack.Last!.Value.Revision;
            _undoStack.RemoveLast();
            // The files keep what the entry did: with nothing left to undo, the document is still in the state it left.
            if (_undoStack.Count == 0)
            {
                _evictedRevision = revision;
            }
        }
        else if (ReferenceEquals(RedoRefusedForGood, command))
        {
            _redoStack.RemoveLast();
        }
        else
        {
            return false;
        }

        (command as IDisposable)?.Dispose();
        OnStackChanged(EditorHistoryStackChangeKind.Forgotten);
        return true;
    }

    public void CommitTransaction(string? description = null)
    {
        if (!IsTransactionOpen)
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(description))
        {
            _pendingTransactionDescription = description;
        }

        var commands = _pendingTransactionCommands!;
        var transactionDescription = _pendingTransactionDescription;
        _pendingTransactionCommands = null;
        _pendingTransactionDescription = null;

        if (commands.Count == 0)
        {
            return;
        }

        IEditorCommand command = commands.Count == 1
            ? commands[0]
            : new EditorCompositeCommand(transactionDescription ?? "Transaction", commands);

        PushExecutedCommand(command);
    }

    public void CancelTransaction()
    {
        if (!IsTransactionOpen)
        {
            return;
        }

        var commands = _pendingTransactionCommands!;
        _pendingTransactionCommands = null;
        _pendingTransactionDescription = null;

        for (int index = commands.Count - 1; index >= 0; index--)
        {
            commands[index].Undo();
        }

        DisposeCommands(commands);
    }

    public void Clear()
    {
        if (IsTransactionOpen)
        {
            CancelTransaction();
        }

        Forget(_undoStack);
        Forget(_redoStack);
        _evictedRevision = 0;
        OnStackChanged(EditorHistoryStackChangeKind.Cleared);
    }

    /// <summary>Forgets every command without running any nor raising <see cref="StackChanged"/>: the stack itself is dropped.</summary>
    public void Abandon()
    {
        Forget(_undoStack);
        Forget(_redoStack);
        if (_pendingTransactionCommands is { } commands)
        {
            _pendingTransactionCommands = null;
            _pendingTransactionDescription = null;
            DisposeCommands(commands);
        }
    }

    private static void Forget(LinkedList<HistoryEntry> entries)
    {
        while (entries.First is { } node)
        {
            entries.RemoveFirst();
            (node.Value.Command as IDisposable)?.Dispose();
        }
    }

    private static void DisposeCommands(List<IEditorCommand> commands)
    {
        for (int index = 0; index < commands.Count; index++)
        {
            (commands[index] as IDisposable)?.Dispose();
        }
    }

    private void PushExecutedCommand(IEditorCommand command)
    {
        var entry = new HistoryEntry(_nextRevision++, command);
        Forget(_redoStack);
        _undoStack.AddLast(entry);

        while (_undoStack.Count > _capacity)
        {
            var oldest = _undoStack.First!.Value.Command;
            _evictedRevision = _undoStack.First!.Value.Revision;
            _undoStack.RemoveFirst();
            (oldest as IDisposable)?.Dispose();
        }

        OnStackChanged(EditorHistoryStackChangeKind.Executed);
    }

    private void OnStackChanged(EditorHistoryStackChangeKind changeKind)
    {
        StackChanged?.Invoke(this, new EditorHistoryStackChangedEventArgs(changeKind, CurrentRevision));
    }
}