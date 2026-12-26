namespace CasaEngine.EditorServices.History;

/// <summary>
/// A command whose undo or redo can be refused, such as one that writes files. A refused step keeps the entry where it is in
/// the history. <see cref="IEditorCommand.Undo"/> stays the same step, for a caller that cannot use the answer.
/// </summary>
public interface IRefusableEditorCommand : IEditorCommand
{
    /// <summary>False when nothing was undone; <paramref name="refusal"/> then says why, when the command knows it.</summary>
    bool TryUndo(out string? refusal);

    /// <summary>False when nothing was redone; <paramref name="refusal"/> then says why, when the command knows it.</summary>
    bool TryRedo(out string? refusal);

    /// <summary>
    /// Why the last attempt was refused, when the step cannot be done as the files are now (one of them changed or
    /// disappeared since). Null after a step that ran, and after a refusal that lifts by itself (Play, an unsaved document,
    /// a locked file). The entry can then be forgotten (<see cref="EditorHistoryStack.Forget"/>).
    /// </summary>
    string? PermanentRefusal { get; }
}
