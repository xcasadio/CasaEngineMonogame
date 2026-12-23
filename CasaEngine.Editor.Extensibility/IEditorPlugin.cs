namespace CasaEngine.Editor.Extensibility;

/// <summary>
/// The entry point of the editor module of a plugin (ADR-0394). The module has exactly one concrete implementation, with a public
/// constructor without parameter. It is activated after the runtime modules, before the world of the project is loaded.
/// </summary>
public interface IEditorPlugin
{
    /// <summary>
    /// Registers what the plugin adds to the editor. When this throws, the host removes what was registered and leaves the runtime
    /// module active.
    /// </summary>
    void Activate(IEditorPluginContext context);

    /// <summary>
    /// Called when the project is closed and before a reload. The host then removes every registration itself: only what the plugin
    /// did outside of its context is to be undone here.
    /// </summary>
    void Deactivate();
}
