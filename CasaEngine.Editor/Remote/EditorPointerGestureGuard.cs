using CasaEngine.Editor.History;
using CasaEngine.Remote;

namespace CasaEngine.Editor.Remote;

/// <summary>A command that changes something does not see the provisional pose of a gizmo drag (ADR-0441).</summary>
internal sealed class EditorPointerGestureGuard : IRemoteCommandGuard
{
    public object Before(RemoteCommand command)
        // Undo and redo apply the rule of the history themselves: they cancel the edit and do nothing else.
        => !command.ReadOnly && command.Name is not ("history.undo" or "history.redo")
            ? EditorHistoryService.Current.SuspendPointerGesture()
            : null;

    // A refused command changed nothing: the drag goes on.
    public void After(object state, bool refused)
        => EditorHistoryService.Current.SettlePointerGesture((IEditorPointerGesture)state, resume: refused);
}
