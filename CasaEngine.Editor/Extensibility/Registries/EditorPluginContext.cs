using System;
using CasaEngine.EditorServices.ViewportHandles;
using CasaEngine.Engine.Plugins;

namespace CasaEngine.Editor.Extensibility.Registries;

/// <summary>
/// The view one plugin has of the registries: each registration carries its id and is entrusted to <see cref="Registrations"/>, so
/// disposing that scope removes everything the plugin added.
/// </summary>
internal sealed class EditorPluginContext : IEditorPluginContext, IComponentEditorRegistry, IEditorPanelRegistry, IEditorMenuRegistry, IAssetTypeRegistry,
    IViewportHandleProviderRegistry
{
    private readonly EditorExtensionRegistries _registries;
    private readonly string _displayName;
    private readonly Action<string> _openPanel;

    /// <param name="openPanel">Opens a panel by its id in the layout.</param>
    public EditorPluginContext(
        EditorExtensionRegistries registries,
        string pluginId,
        string displayName,
        string pluginDirectory,
        string projectPath,
        IEditorSession session,
        IEditorHistory history,
        Action<string> openPanel)
    {
        _registries = registries ?? throw new ArgumentNullException(nameof(registries));
        _displayName = displayName;
        _openPanel = openPanel;
        PluginId = pluginId ?? throw new ArgumentNullException(nameof(pluginId));
        PluginDirectory = pluginDirectory;
        ProjectPath = projectPath;
        Session = session;
        History = history;
        Registrations = new PluginRegistrationScope(pluginId);
    }

    public string PluginId { get; }

    public string PluginDirectory { get; }

    public string ProjectPath { get; }

    public IComponentEditorRegistry ComponentEditors => this;

    public IEditorPanelRegistry Panels => this;

    public IEditorMenuRegistry Menus => this;

    public IAssetTypeRegistry AssetTypes => this;

    public IViewportHandleProviderRegistry ViewportHandles => this;

    public IEditorSession Session { get; }

    public IEditorHistory History { get; }

    public PluginRegistrationScope Registrations { get; }

    IDisposable IComponentEditorRegistry.Register(Type componentType, Func<IComponentEditor> factory)
        => Entrust(_registries.ComponentEditors.Register(PluginId, componentType, factory));

    IDisposable IEditorPanelRegistry.Register(EditorPanelContribution panel)
        => Entrust(_registries.Panels.Register(PluginId, panel));

    void IEditorPanelRegistry.Open(string panelId)
    {
        var layoutId = PluginPanels.GetPanelId(PluginId, panelId);
        if (_registries.Panels.Find(layoutId) == null)
        {
            throw new ArgumentException($"Plugin '{PluginId}' has no panel '{panelId}'.", nameof(panelId));
        }

        _openPanel?.Invoke(layoutId);
    }

    IDisposable IEditorMenuRegistry.Register(EditorMenuCommand command)
        => Entrust(_registries.Menus.Register(PluginId, _displayName, command));

    IDisposable IAssetTypeRegistry.Register(AssetTypeContribution assetType)
        => Entrust(_registries.AssetTypes.Register(PluginId, assetType));

    IDisposable IViewportHandleProviderRegistry.Register(Type componentType, IViewportHandleProvider provider)
        => Entrust(ViewportHandleProviderRegistry.Current.Register(componentType, provider));

    private IDisposable Entrust(IDisposable registration)
    {
        Registrations.Add(registration);
        return registration;
    }
}
