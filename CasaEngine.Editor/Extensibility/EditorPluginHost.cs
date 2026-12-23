using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Core.Logging;
using CasaEngine.Editor.Extensibility.Registries;
using CasaEngine.EditorServices.Plugins;
using CasaEngine.Engine.Plugins;

namespace CasaEngine.Editor.Extensibility;

/// <summary>
/// Activates the editor modules of the open project and deactivates them in reverse order (ADR-0394). A module that fails is
/// reported and leaves nothing behind; the others, and its own runtime module, go on.
/// </summary>
internal sealed class EditorPluginHost
{
    private readonly EditorExtensionRegistries _registries;
    private readonly Func<EditorSession> _createSession;
    private readonly IEditorHistory _worldHistory;
    private readonly Action<string> _openPanel;
    private readonly List<ActiveModule> _modules = new();

    /// <param name="openPanel">Opens a panel by its id in the layout.</param>
    public EditorPluginHost(EditorExtensionRegistries registries, Func<EditorSession> createSession, IEditorHistory worldHistory, Action<string> openPanel)
    {
        _registries = registries ?? throw new ArgumentNullException(nameof(registries));
        _createSession = createSession ?? throw new ArgumentNullException(nameof(createSession));
        _worldHistory = worldHistory;
        _openPanel = openPanel;
    }

    /// <summary>The ids of the active plugins, in load order.</summary>
    public IEnumerable<string> ActivePluginIds => _modules.Select(module => module.Context.PluginId);

    /// <summary>Activates the loaded modules, after having deactivated those of before. Returns the failures, also logged.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public IReadOnlyList<PluginFailure> Activate(IReadOnlyList<EditorPluginModule> modules, string projectPath)
    {
        ArgumentNullException.ThrowIfNull(modules);
        Deactivate();

        var failures = new List<PluginFailure>();
        foreach (var module in modules)
        {
            var failure = module.Failure;
            if (failure == null)
            {
                failure = Activate(module, projectPath);
                if (failure != null)
                {
                    Logs.WriteError($"{failure} The runtime part of the plugin stays active.");
                }
            }

            if (failure != null)
            {
                failures.Add(failure);
            }
        }

        return failures;
    }

    /// <summary>For each module, the last one first: <see cref="IEditorPlugin.Deactivate"/>, then everything it registered is removed.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public void Deactivate()
    {
        for (var i = _modules.Count - 1; i >= 0; i--)
        {
            var module = _modules[i];
            try
            {
                module.Plugin.Deactivate();
            }
            catch (Exception exception)
            {
                Logs.WriteError($"Plugin '{module.Context.PluginId}': its editor module failed to stop: {exception}");
            }

            Release(module.Context, module.Session);
        }

        _modules.Clear();
    }

    /// <summary>Runs a command of a plugin; its exception is logged.</summary>
    public static void Execute(PluginMenuEntry entry)
    {
        try
        {
            entry.Command.Execute();
        }
        catch (Exception exception)
        {
            Logs.WriteError($"Plugin '{entry.PluginId}': command '{entry.Command.Label}' failed: {exception}");
        }
    }

    /// <summary>False also when the plugin fails to answer, which is logged.</summary>
    public static bool IsEnabled(PluginMenuEntry entry)
    {
        try
        {
            return entry.Command.IsEnabled?.Invoke() ?? true;
        }
        catch (Exception exception)
        {
            Logs.WriteError($"Plugin '{entry.PluginId}': command '{entry.Command.Label}' cannot tell whether it is enabled: {exception}");
            return false;
        }
    }

    private PluginFailure Activate(EditorPluginModule module, string projectPath)
    {
        var id = module.Plugin.Id;
        IEditorPlugin plugin;
        try
        {
            plugin = CreatePlugin(module.Assembly);
        }
        catch (Exception exception)
        {
            return CreateFailure(id, exception);
        }

        var session = _createSession();
        var context = new EditorPluginContext(
            _registries, id, module.Plugin.DisplayName, module.Plugin.Directory, projectPath, session, _worldHistory, _openPanel);
        try
        {
            plugin.Activate(context);
        }
        catch (Exception exception)
        {
            Release(context, session);
            return CreateFailure(id, exception);
        }

        _modules.Add(new ActiveModule(plugin, context, session));
        return null;
    }

    private static IEditorPlugin CreatePlugin(Assembly assembly)
    {
        var types = assembly.GetTypes().Where(type => type is { IsAbstract: false, IsInterface: false } && typeof(IEditorPlugin).IsAssignableFrom(type)).ToList();
        if (types.Count != 1)
        {
            var found = types.Count == 0 ? "none" : string.Join(", ", types.Select(type => type.FullName));
            throw new InvalidOperationException($"'{assembly.GetName().Name}' must have one class that implements {nameof(IEditorPlugin)}; found: {found}.");
        }

        if (types[0].GetConstructor(Type.EmptyTypes) == null)
        {
            throw new InvalidOperationException($"'{types[0].FullName}' needs a public constructor without parameter.");
        }

        return (IEditorPlugin)Activator.CreateInstance(types[0]);
    }

    private static PluginFailure CreateFailure(string pluginId, Exception exception)
    {
        var cause = exception is TargetInvocationException { InnerException: { } inner } ? inner : exception;
        return new PluginFailure(pluginId, PluginStage.Activate, cause.ToString(), cause);
    }

    private static void Release(EditorPluginContext context, EditorSession session)
    {
        context.Registrations.Dispose();
        session.Stop();
    }

    private sealed record ActiveModule(IEditorPlugin Plugin, EditorPluginContext Context, EditorSession Session);
}
