namespace CasaEngine.Editor.History;

/// <summary>
/// An edit in progress that has changed a document without any history entry yet, such as a handle being dragged
/// (<see cref="EditorHistoryService.BeginInteractiveEdit"/>).
/// </summary>
public interface IEditorInteractiveEdit
{
    /// <summary>Names the edit in the log.</summary>
    string Description { get; }

    /// <summary>Puts the content of before the edit back and closes it, without any history entry. Called once.</summary>
    void Cancel();
}
