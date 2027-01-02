using CasaEngine.Editor.History;
using CasaEngine.Editor.Inspector;
using CasaEngine.Remote;

namespace CasaEngine.Editor.Remote;

/// <summary>A command that changes something does not see the provisional pose of a gizmo drag (ADR-0441), nor join a colour pick.</summary>
internal sealed class EditorPointerGestureGuard : IRemoteCommandGuard
{
    public object Before(RemoteCommand command)
    {
        // A colour still being picked is kept before a command changes anything: what the command does must not be part of the
        // pick, which Escape would take back. Replayed input drives the picker itself.
        if (!command.ReadOnly && command.Name != EditorRemoteInputCommands.Command)
        {
            EditorColorPicks.CommitOpen();
        }

        // Undo and redo apply the rule of the history themselves: they cancel the edit and do nothing else.
        return !command.ReadOnly && command.Name is not ("history.undo" or "history.redo")
            ? EditorHistoryService.Current.SuspendPointerGesture()
            : null;
    }

    // A refused command changed nothing: the drag goes on.
    public void After(object state, bool refused)
        => EditorHistoryService.Current.SettlePointerGesture((IEditorPointerGesture)state, resume: refused);
}
