using System;
using System.Collections.Generic;
using System.Linq;

namespace CasaEngine.Editor.ContentBrowser.Services;

public sealed class ReversibleFileOperation
{
    private readonly Func<FileOperationService, bool> _redoAction;
    private readonly Func<FileOperationService, bool> _undoAction;
    private readonly Func<IEnumerable<string>> _redoSources;
    private readonly Func<IEnumerable<string>> _undoSources;
    private long _appliedAt = FileOperationService.NextTick();

    public ReversibleFileOperation(
        Func<FileOperationService, bool> redoAction,
        Func<FileOperationService, bool> undoAction,
        IReadOnlyList<string> selectionAfterExecute = null,
        IReadOnlyList<string> selectionAfterUndo = null,
        Func<IEnumerable<string>> redoSources = null,
        Func<IEnumerable<string>> undoSources = null)
    {
        ArgumentNullException.ThrowIfNull(redoAction);
        ArgumentNullException.ThrowIfNull(undoAction);

        _redoAction = redoAction;
        _undoAction = undoAction;
        // The existing items a redo or an undo moves or removes.
        _redoSources = redoSources ?? Array.Empty<string>;
        _undoSources = undoSources ?? Array.Empty<string>;
        SelectionAfterExecute = selectionAfterExecute ?? Array.Empty<string>();
        SelectionAfterUndo = selectionAfterUndo ?? Array.Empty<string>();
    }

    public IReadOnlyList<string> SelectionAfterExecute { get; }

    public IReadOnlyList<string> SelectionAfterUndo { get; }

    public bool Redo(FileOperationService fileOperationService)
    {
        ArgumentNullException.ThrowIfNull(fileOperationService);
        return Apply(fileOperationService, _redoAction, _redoSources);
    }

    public bool Undo(FileOperationService fileOperationService)
    {
        ArgumentNullException.ThrowIfNull(fileOperationService);
        return Apply(fileOperationService, _undoAction, _undoSources);
    }

    private bool Apply(FileOperationService service, Func<FileOperationService, bool> action, Func<IEnumerable<string>> sources)
    {
        service.IsRefusedForGood = false;
        var needed = sources().ToList();
        if (service.RefusesTakenPaths(needed, _appliedAt))
        {
            return false;
        }

        if (!action(service))
        {
            // An item the step works on is gone, removed or renamed outside this history.
            service.IsRefusedForGood |= FileOperationService.AnyMissing(needed);
            return false;
        }

        // What it just put in place is its own, whatever held that path before.
        _appliedAt = FileOperationService.NextTick();
        return true;
    }
}
