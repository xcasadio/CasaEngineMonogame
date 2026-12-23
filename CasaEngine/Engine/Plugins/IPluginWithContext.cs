namespace CasaEngine.Engine.Plugins;

/// <summary>
/// A plugin that receives the <see cref="PluginContext"/> of the launch (ADR-0330). <see cref="AssemblyManager"/> calls
/// <see cref="Initialize(PluginContext)"/> instead of <see cref="IPlugin.Initialize()"/> for a plugin that implements it.
/// </summary>
public interface IPluginWithContext : IPlugin
{
    void Initialize(PluginContext context);
}
