using CasaEngine.Core.Logging;
using CasaEngine.Engine.Plugins;

namespace Spinner;

/// <summary>
/// The entry point of the runtime module. This plugin only brings a component, which the engine finds by itself: the class is here to
/// show where a plugin registers its assets, and where it stops.
/// </summary>
public sealed class SpinnerPlugin : IPluginWithContext, IPluginWithShutdown
{
    public void Initialize()
    {
    }

    public void Initialize(PluginContext context) => Logs.WriteInfo("Spinner: runtime module started.");

    public void Shutdown() => Logs.WriteInfo("Spinner: runtime module stopped.");
}
