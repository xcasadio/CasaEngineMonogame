namespace CasaEngine.EditorServices.History;

/// <summary>
/// Represents a reversible editor operation. A command that also is <see cref="IDisposable"/> is disposed once the history
/// forgets it: it can hold a resource, such as an asset, as long as it can run.
/// </summary>
public interface IEditorCommand
{
    /// <summary>Human-readable description used by undo/redo UI.</summary>
    string Description { get; }

    /// <summary>Applies the command.</summary>
    void Execute();

    /// <summary>Reverses the command.</summary>
    void Undo();
}