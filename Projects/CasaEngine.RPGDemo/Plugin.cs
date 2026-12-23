using CasaEngine.Core.Logging;
using CasaEngine.Engine.Plugins;

namespace CasaEngine.RPGDemo;

public class Plugin : IPluginWithContext
{
    public void Initialize()
    {
    }

    // ADR-0330: the arguments that followed the project file on the command line of the launcher. The engine does not
    // interpret them; this sample only writes them to the log.
    public void Initialize(PluginContext context)
    {
        Logs.WriteInfo($"[RPGDemo] Launch arguments ({context.LaunchArguments.Count}): {string.Join(" ", context.LaunchArguments)}");
    }
}