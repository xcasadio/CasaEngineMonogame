namespace CasaEngine.Editor.Extensibility;

/// <summary>The commands of the plugin, in the <c>Tools</c> menu under its display name.</summary>
public interface IEditorMenuRegistry
{
    /// <exception cref="InvalidOperationException">The plugin already has a command with this label.</exception>
    IDisposable Register(EditorMenuCommand command);
}
