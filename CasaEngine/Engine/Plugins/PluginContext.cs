using CasaEngine.Framework.Application;

namespace CasaEngine.Engine.Plugins;

/// <summary>
/// What the engine gives the gameplay code when it initializes its plugin (ADR-0330): the arguments that followed the project
/// file on the command line of the launcher, the folder of the project, and what the plugin entrusts to the engine (ADR-0393).
/// </summary>
public sealed class PluginContext
{
    public PluginContext(IReadOnlyList<string> launchArguments, string projectPath)
        : this(launchArguments, projectPath, pluginId: null, pluginDirectory: null)
    {
    }

    /// <summary>The context of an identified plugin.</summary>
    public PluginContext(IReadOnlyList<string> launchArguments, string projectPath, string pluginId, string pluginDirectory)
    {
        ArgumentNullException.ThrowIfNull(launchArguments);

        LaunchArguments = launchArguments;
        ProjectPath = projectPath ?? string.Empty;
        PluginId = pluginId ?? string.Empty;
        PluginDirectory = pluginDirectory ?? string.Empty;
        Registrations = new PluginRegistrationScope(PluginId);
        Assets = GameSettings.PluginAssets.CreateRegistry(PluginId.Length == 0 ? "The gameplay assembly" : $"Plugin '{PluginId}'", Registrations);
    }

    /// <summary>The launch arguments, in order and uninterpreted. Empty in the editor and when no argument was given.</summary>
    public IReadOnlyList<string> LaunchArguments { get; }

    /// <summary>The folder of the project file.</summary>
    public string ProjectPath { get; }

    /// <summary>The id of the plugin manifest; empty for the assembly of <c>GameplayDllName</c>.</summary>
    public string PluginId { get; }

    /// <summary>The folder of the plugin manifest; empty for the assembly of <c>GameplayDllName</c>.</summary>
    public string PluginDirectory { get; }

    /// <summary>
    /// What the engine undoes when the plugin stops: event subscriptions, entries in static registries. A plugin that keeps
    /// such an entry elsewhere survives its own reload.
    /// </summary>
    public PluginRegistrationScope Registrations { get; }

    /// <summary>
    /// The typed data schemas and asset loaders of the plugin, withdrawn with its <see cref="Registrations"/>. The game may not
    /// exist yet: they are applied when it does, so a plugin reads no asset while it initializes.
    /// </summary>
    public IPluginAssetRegistry Assets { get; }
}
