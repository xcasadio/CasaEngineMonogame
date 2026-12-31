using System.Reflection;

namespace CasaEngine.Engine.Plugins;

public enum LoadedPluginState
{
    /// <summary>Its runtime part is active, or it only has an editor part.</summary>
    Loaded,

    /// <summary>Disabled in the project file.</summary>
    Disabled,

    /// <summary>Left out: see <see cref="LoadedPlugin.Error"/>.</summary>
    Failed,
}

/// <summary>One entry of the plugin list of the open project, and what became of it (ADR-0406).</summary>
public sealed class LoadedPlugin
{
    internal LoadedPlugin(string id, string displayName, string directory, LoadedPluginState state, PluginFailure error = null)
    {
        Id = id;
        DisplayName = displayName;
        Directory = directory;
        State = state;
        Error = error;
    }

    /// <summary>The id of the manifest, or its file name when it could not be read.</summary>
    public string Id { get; }

    public string DisplayName { get; }

    /// <summary>The folder of the plugin.</summary>
    public string Directory { get; }

    public LoadedPluginState State { get; internal set; }

    /// <summary>Why the plugin failed; null otherwise.</summary>
    public PluginFailure Error { get; internal set; }

    /// <summary>The plugin failed only because its module, or the one of a dependency, waits for its first build.</summary>
    internal bool IsAwaitingFirstBuild { get; set; }

    internal PluginManifest Manifest { get; init; }

    /// <summary>The runtime module, or null. Dropped when the plugin stops: it would keep the load context alive.</summary>
    internal Assembly RuntimeAssembly { get; set; }

    internal PluginRegistrationScope Registrations { get; set; }
}
