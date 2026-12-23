namespace CasaEngine.Engine.Plugins;

/// <summary>
/// A plugin told when it stops: when its project closes and before a reload in the editor (ADR-0393).
/// <see cref="Shutdown"/> runs before the entries of <see cref="PluginContext.Registrations"/> are undone.
/// </summary>
public interface IPluginWithShutdown : IPlugin
{
    void Shutdown();
}
