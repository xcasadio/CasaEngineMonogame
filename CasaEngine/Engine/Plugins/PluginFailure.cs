namespace CasaEngine.Engine.Plugins;

/// <summary>The step a plugin failed at.</summary>
public enum PluginStage
{
    Manifest,
    Dependency,
    Load,
    Types,
    Initialize,
    Activate,
}

/// <summary>Why one plugin is not loaded: which plugin, at which step, and the cause.</summary>
/// <param name="PluginId">The id of the plugin, or the path of a manifest that could not be read.</param>
public sealed record PluginFailure(string PluginId, PluginStage Stage, string Message, Exception Exception = null)
{
    public override string ToString() => $"Plugin '{PluginId}' failed ({Stage}): {Message}";
}
