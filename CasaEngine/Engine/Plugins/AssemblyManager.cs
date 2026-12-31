using System.Reflection;
using CasaEngine.Core.Logging;
using CasaEngine.Framework.Assets;

namespace CasaEngine.Engine.Plugins;

public class AssemblyManager
{
    /// <summary>
    /// Load strategy for the gameplay assembly. The standalone runtime keeps the
    /// default direct load; the editor plugs a shadow-copying, unloadable loader so
    /// the dll file on disk stays writable while the project is open.
    /// </summary>
    public Func<string, Assembly> AssemblyLoader { get; set; } = DefaultAssemblyLoader;

    private static readonly Func<string, Assembly> DefaultAssemblyLoader = Assembly.LoadFile;

    /// <summary>
    /// Says, for the full path of a missing gameplay assembly, that it is only waiting for its first build: nothing is wrong
    /// then. The standalone runtime builds nothing and leaves it null; the editor, which builds the scripts, sets it.
    /// </summary>
    public Func<string, bool> IsAwaitingFirstBuild { get; set; }

    // The assembly this manager registered with the script factory (default loader only), so a reload replaces it.
    private Assembly _registeredAssembly;

    // What the current gameplay plugin entrusted to the engine; empty for a plugin that entrusts nothing.
    private PluginRegistrationScope _registrations;

    /// <summary>Loads the gameplay assembly and initializes its plugin with empty launch arguments (ADR-0330).</summary>
    public void Load(string fileName)
        => Load(fileName, new PluginContext(Array.Empty<string>(), EngineEnvironment.ProjectPath));

    /// <summary>
    /// Loads the gameplay assembly and initializes its plugin: <see cref="IPluginWithContext.Initialize(PluginContext)"/>
    /// with <paramref name="context"/> for a plugin that implements it, <see cref="IPlugin.Initialize()"/> otherwise (ADR-0330).
    /// </summary>
    public void Load(string fileName, PluginContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Before the loader: the editor's loader unloads the previous assembly, which these entries would keep alive.
        ReleaseRegistrations();

        var fullPath = Path.Combine(EngineEnvironment.ProjectPath, fileName);
        if (!File.Exists(fullPath))
        {
            if (IsAwaitingFirstBuild?.Invoke(fullPath) == true)
            {
                Logs.WriteInfo($"Gameplay scripts not built yet, Play builds them: {fullPath}");
            }
            else
            {
                Logs.WriteError($"Gameplay assembly not found: {fullPath}");
            }

            return;
        }

        var gamePlayAssembly = AssemblyLoader(fullPath);
        RegisterScriptAssembly(gamePlayAssembly);
        Type iPluginType = typeof(IPlugin);
        var pluginClass = gamePlayAssembly.GetTypes().FirstOrDefault(t => iPluginType.IsAssignableFrom(t) && !t.IsInterface);
        if (pluginClass == null)
        {
            Logs.WriteWarning($"Gameplay assembly '{fileName}' contains no IPlugin implementation.");
            return;
        }

        var plugin = (IPlugin)Activator.CreateInstance(pluginClass);
        _registrations = context.Registrations;
        try
        {
            InitializePlugin(plugin, context);
        }
        catch
        {
            ReleaseRegistrations();
            throw;
        }
    }

    /// <summary>
    /// Stops the plugin of the gameplay assembly: <see cref="IPluginWithShutdown.Shutdown"/> when it implements it, then its
    /// <see cref="PluginContext.Registrations"/> in reverse order (ADR-0406). The assembly itself stays registered.
    /// </summary>
    public void ReleaseRegistrations()
    {
        var registrations = _registrations;
        _registrations = null;
        registrations?.Dispose();
    }

    internal static void InitializePlugin(IPlugin plugin, PluginContext context)
    {
        if (plugin is IPluginWithContext pluginWithContext)
        {
            pluginWithContext.Initialize(context);
        }
        else
        {
            plugin.Initialize();
        }

        // Added last, so undone first: Shutdown runs while the registrations of the plugin are still active.
        if (plugin is IPluginWithShutdown pluginWithShutdown)
        {
            context.Registrations.Add(pluginWithShutdown.Shutdown);
        }
    }

    // One owner of the registration by path (ADR-0075, D5): with the default loader this manager registers the
    // assembly (script objects are created by full name from registered assemblies only) and replaces its own
    // registration on a reload. A loader the caller provides, such as the editor's shadow copy, registers and
    // unregisters by itself: the manager then registers nothing and keeps no reference.
    private void RegisterScriptAssembly(Assembly gamePlayAssembly)
    {
        UnregisterScriptAssembly();

        if (AssemblyLoader == DefaultAssemblyLoader)
        {
            ElementFactory.RegisterScriptAssembly(gamePlayAssembly);
            _registeredAssembly = gamePlayAssembly;
        }
    }

    /// <summary>Forgets the assembly this manager registered: the next project loads its code through the plugin manager.</summary>
    internal void UnregisterScriptAssembly()
    {
        if (_registeredAssembly != null)
        {
            ElementFactory.UnregisterScriptAssembly(_registeredAssembly);
            _registeredAssembly = null;
        }
    }
}
