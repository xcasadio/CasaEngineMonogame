using CasaEngine.EditorServices.History;

namespace CasaEngine.Editor.Extensibility;

/// <summary>An undo history.</summary>
public interface IEditorHistory
{
    /// <summary>True during a play session: commands are refused, with a warning in the log.</summary>
    bool IsSuspended { get; }

    /// <summary>Executes the command and records it.</summary>
    void Execute(IEditorCommand command);

    /// <summary>Until <see cref="EndGesture"/>, gathers the commands in one history entry, such as those of a slider drag.</summary>
    /// <param name="description">The name of the entry when its first command has none.</param>
    void BeginGesture(string description);

    /// <summary>Ends the gesture. Does nothing without one.</summary>
    void EndGesture();
}
