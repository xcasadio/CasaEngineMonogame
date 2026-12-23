using CasaEngine.Engine.Plugins;

namespace CasaEngine.Editor.Extensibility;

/// <summary>
/// What the editor gives one plugin. Every registration made here belongs to the plugin and is removed by the host when the plugin
/// stops; the returned <see cref="IDisposable"/> only serves to remove one earlier.
/// </summary>
public interface IEditorPluginContext
{
    /// <summary>The id of the plugin manifest.</summary>
    string PluginId { get; }

    /// <summary>The folder of the plugin manifest.</summary>
    string PluginDirectory { get; }

    /// <summary>The folder of the project file.</summary>
    string ProjectPath { get; }

    IComponentEditorRegistry ComponentEditors { get; }

    IEditorPanelRegistry Panels { get; }

    IEditorMenuRegistry Menus { get; }

    IAssetTypeRegistry AssetTypes { get; }

    IViewportHandleProviderRegistry ViewportHandles { get; }

    IEditorSession Session { get; }

    /// <summary>The history of the edited world.</summary>
    IEditorHistory History { get; }

    /// <summary>For anything else to undo when the plugin stops, such as a subscription to an event of the engine.</summary>
    PluginRegistrationScope Registrations { get; }
}
