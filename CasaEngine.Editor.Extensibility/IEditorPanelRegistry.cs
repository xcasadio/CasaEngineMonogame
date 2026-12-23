namespace CasaEngine.Editor.Extensibility;

/// <summary>The tool panels of the plugin, listed in the <c>Windows</c> menu and kept in the saved layouts.</summary>
public interface IEditorPanelRegistry
{
    /// <exception cref="InvalidOperationException">The plugin already has a panel with this id.</exception>
    IDisposable Register(EditorPanelContribution panel);

    /// <summary>Opens a panel of the plugin, or shows it when it is already open.</summary>
    /// <param name="panelId">The <see cref="EditorPanelContribution.Id"/> given to <see cref="Register"/>.</param>
    /// <exception cref="ArgumentException">The plugin has no such panel.</exception>
    void Open(string panelId);
}
