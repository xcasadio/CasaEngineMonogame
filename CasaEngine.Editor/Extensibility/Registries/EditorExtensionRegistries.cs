namespace CasaEngine.Editor.Extensibility.Registries;

/// <summary>What the plugins of the open project add to the editor. Empty when no project with editor plugins is open.</summary>
internal sealed class EditorExtensionRegistries
{
    /// <summary>The registries the editor reads.</summary>
    public static EditorExtensionRegistries Current { get; } = new();

    public PluginComponentEditors ComponentEditors { get; } = new();

    public PluginPanels Panels { get; } = new();

    public PluginMenus Menus { get; } = new();

    public PluginAssetTypes AssetTypes { get; } = new();
}
