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
}
