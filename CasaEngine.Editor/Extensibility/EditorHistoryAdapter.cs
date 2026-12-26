using System;
using CasaEngine.Editor.History;
using CasaEngine.EditorServices.History;

namespace CasaEngine.Editor.Extensibility;

/// <summary>One history of the editor, as a plugin sees it.</summary>
internal sealed class EditorHistoryAdapter : IEditorHistory
{
    private readonly EditorHistoryService _history;
    private readonly EditorHistoryContext _context;

    public EditorHistoryAdapter(EditorHistoryService history, EditorHistoryContext context)
    {
        _history = history ?? throw new ArgumentNullException(nameof(history));
        _context = context;
    }

    public bool IsSuspended => _history.IsSuspended;

    public void Execute(IEditorCommand command) => _history.Execute(_context, new GuardedPluginCommand(command));

    public void BeginGesture(string description) => _history.BeginGesture(description);

    public void EndGesture() => _history.EndGesture();
}
