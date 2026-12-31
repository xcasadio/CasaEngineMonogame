using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Core.Logging;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Configuration.Project;
using CasaEngine.Framework.Scene.Entities.Components;

namespace CasaEngine.Engine.Plugins;

public enum PluginFailurePolicy
{
    /// <summary>Try every plugin, then throw a <see cref="PluginLoadException"/> with all the failures: a game never starts by halves.</summary>
    Throw,

    /// <summary>Log the failures and keep the plugins that work: the editor opens the project so that it can be repaired.</summary>
    Continue,
}

/// <summary>
/// Loads the runtime part of the enabled plugins of a project, then its gameplay assembly, in one load context, and stops them in
/// reverse order (ADR-0406). A project without enabled plugin never comes here: see <see cref="AssemblyManager"/>.
/// </summary>
public sealed class PluginManager
{
    private readonly List<LoadedPlugin> _plugins = new();

    // The started plugins, in load order; the gameplay assembly, when there is one, is the last.
    private readonly List<LoadedPlugin> _started = new();
    private IReadOnlyList<PluginFailure> _failures = Array.Empty<PluginFailure>();
    private PluginAssemblyHost _host;

    // The user interface keeps what it drew last until its next update, so code unloaded within a frame can be collected only later.
    private const int FramesBeforeReleaseCheck = 3;
    private readonly List<WeakReference> _uncollectedContexts = new();
    private int _framesToReleaseCheck;

    public PluginFailurePolicy FailurePolicy { get; set; } = PluginFailurePolicy.Throw;

    /// <summary>The plugins of the open project, in load order, then the disabled and the failed ones.</summary>
    public IReadOnlyList<LoadedPlugin> Plugins => _plugins;

    /// <summary>What does not run since the last load, the gameplay assembly included; empty when everything runs.</summary>
    internal IReadOnlyList<PluginFailure> Failures => _failures;

    /// <summary>True in the editor: the modules are loaded in a context that can be unloaded.</summary>
    internal bool IsCollectible { get; set; }

    /// <summary>
    /// Gives the file to load for a module: the editor validates the module and answers with a shadow copy. The manifest is null for
    /// the gameplay assembly. An exception is a load failure of the plugin.
    /// </summary>
    internal Func<PluginManifest, string, string> PrepareModule { get; set; }

    /// <summary>
    /// Says, for the csproj of a missing module, that it is only waiting for its first build: the module is then reported as
    /// information, not as an error. The standalone runtime leaves it null; the editor, which builds the modules, sets it.
    /// </summary>
    internal Func<string, bool> IsAwaitingFirstBuild { get; set; }

    /// <summary>Called before the plugins of a project are loaded, once the previous ones are stopped.</summary>
    internal Action Loading { get; set; }

    /// <summary>The context of the modules, where the editor loads the editor parts; null when no plugin is loaded.</summary>
    internal PluginAssemblyHost Host => _host;

    /// <summary>True when the settings have an enabled plugin, whether it can be loaded or not.</summary>
    public static bool HasEnabledPlugin(ProjectSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return settings.Plugins.Exists(plugin => plugin.Enabled);
    }

    /// <summary>Stops the current plugins, then loads those of <paramref name="settings"/>.</summary>
    /// <exception cref="PluginLoadException">A plugin failed and <see cref="FailurePolicy"/> is <see cref="PluginFailurePolicy.Throw"/>.</exception>
    public void Load(ProjectSettings settings, string projectPath, IReadOnlyList<string> launchArguments = null)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(projectPath);

        Unload();
        Loading?.Invoke();
        _host = new PluginAssemblyHost(IsCollectible);

        var failures = new List<PluginFailure>();
        var plan = Plan(settings, projectPath, failures);
        var gameplayModule = string.IsNullOrWhiteSpace(settings.GameplayDllName) ? null : Path.GetFileNameWithoutExtension(settings.GameplayDllName);
        var pluginsByModule = plan.Plugins
            .Where(manifest => manifest.Runtime != null)
            .GroupBy(manifest => manifest.Runtime.AssemblyName, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);

        var position = 0;
        foreach (var manifest in plan.Plugins)
        {
            var plugin = new LoadedPlugin(manifest.Id, manifest.DisplayName, manifest.Directory, LoadedPluginState.Loaded) { Manifest = manifest };
            _plugins.Insert(position++, plugin);
            var failure = FindFailedDependency(plugin)
                ?? Start(plugin, new PluginContext(launchArguments ?? Array.Empty<string>(), projectPath, manifest.Id, manifest.Directory), pluginsByModule, gameplayModule);
            if (failure != null)
            {
                Report(plugin, failure, failures);
            }
        }

        if (gameplayModule != null)
        {
            var gameplayCsproj = string.IsNullOrWhiteSpace(settings.GameplayCsprojName)
                ? null
                : Path.GetFullPath(Path.Combine(projectPath, settings.GameplayCsprojName));
            StartGameplayAssembly(
                settings.GameplayDllName, gameplayCsproj, new PluginContext(launchArguments ?? Array.Empty<string>(), projectPath), failures);
        }

        _failures = failures;
        if (failures.Count > 0 && FailurePolicy == PluginFailurePolicy.Throw)
        {
            Unload();
            throw new PluginLoadException(failures);
        }
    }

    /// <summary>
    /// Stops the plugins in reverse order and forgets them. For each one: <see cref="IPluginWithShutdown.Shutdown"/>, then its
    /// registrations. False when an unloadable context is still alive: <see cref="UpdateReleaseCheck"/> looks at it again.
    /// </summary>
    public bool Unload()
    {
        StopAll();
        var host = _host;
        _host = null;
        if (host == null || host.Unload())
        {
            return true;
        }

        _uncollectedContexts.Add(host.UncollectedContext);
        _framesToReleaseCheck = FramesBeforeReleaseCheck;
        return false;
    }

    /// <summary>
    /// Called by the editor at each frame. A few frames after an unload that left code alive, looks once more and logs the result.
    /// </summary>
    /// <returns>True when that code is freed, false when something else keeps it, null at the frames that do not look.</returns>
    internal bool? UpdateReleaseCheck()
    {
        if (_uncollectedContexts.Count == 0 || --_framesToReleaseCheck > 0)
        {
            return null;
        }

        var areFreed = true;

        foreach (var context in _uncollectedContexts)
        {
            if (PluginAssemblyHost.TryCollect(context, 5))
            {
                Logs.WriteInfo("Plugin context unloaded.");
            }
            else
            {
                areFreed = false;
                Logs.WriteWarning(
                    "The code of the previous plugins stays in memory, because something still refers to it. The code in use is not affected. "
                    + "After many reloads, restart the editor to give the memory back.");
            }
        }

        _uncollectedContexts.Clear();
        return areFreed;
    }

    /// <summary>Stops the plugins like <see cref="Unload"/>, for a process that ends: nothing waits for their code to be collected.</summary>
    internal void StopForExit()
    {
        StopAll();
        _host = null;
    }

    // In its own frame, so that no local of the caller keeps the load context alive.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private void StopAll()
    {
        for (var i = _started.Count - 1; i >= 0; i--)
        {
            Stop(_started[i]);
        }

        _started.Clear();
        _plugins.Clear();
        _failures = Array.Empty<PluginFailure>();
    }

    private static void Stop(LoadedPlugin plugin)
    {
        plugin.Registrations?.Dispose();
        plugin.Registrations = null;
        if (plugin.RuntimeAssembly != null)
        {
            ElementFactory.UnregisterScriptAssembly(plugin.RuntimeAssembly);
            plugin.RuntimeAssembly = null;
        }
    }

    // Reads the manifests and lists the plugins that are not going to be started.
    private PluginLoadPlan Plan(ProjectSettings settings, string projectPath, List<PluginFailure> failures)
    {
        var enabled = new List<PluginManifest>();
        var disabledIds = new List<string>();
        foreach (var reference in settings.Plugins)
        {
            var manifestPath = Path.GetFullPath(Path.Combine(projectPath, reference.Path));
            var fallbackId = Path.GetFileNameWithoutExtension(manifestPath);
            try
            {
                var manifest = PluginManifestReader.Read(manifestPath);
                if (reference.Enabled)
                {
                    enabled.Add(manifest);
                    continue;
                }

                disabledIds.Add(manifest.Id);
                _plugins.Add(new LoadedPlugin(manifest.Id, manifest.DisplayName, manifest.Directory, LoadedPluginState.Disabled) { Manifest = manifest });
            }
            catch (Exception exception) when (exception is InvalidDataException or IOException or UnauthorizedAccessException)
            {
                var plugin = new LoadedPlugin(fallbackId, fallbackId, Path.GetDirectoryName(manifestPath), LoadedPluginState.Disabled);
                _plugins.Add(plugin);
                if (reference.Enabled)
                {
                    Report(plugin, new PluginFailure(fallbackId, PluginStage.Manifest, exception.Message, exception), failures);
                }
            }
        }

        var plan = PluginLoadPlan.Create(enabled, disabledIds);
        foreach (var failure in plan.Failures)
        {
            var manifest = enabled.Last(candidate => string.Equals(candidate.Id, failure.PluginId, StringComparison.Ordinal));
            var plugin = new LoadedPlugin(manifest.Id, manifest.DisplayName, manifest.Directory, LoadedPluginState.Failed) { Manifest = manifest };
            _plugins.Add(plugin);
            Report(plugin, failure, failures);
        }

        return plan;
    }

    private PluginFailure FindFailedDependency(LoadedPlugin dependent)
    {
        var manifest = dependent.Manifest;
        PluginFailure result = null;
        foreach (var dependency in manifest.Dependencies)
        {
            var plugin = _plugins.Find(candidate => candidate.State != LoadedPluginState.Disabled
                && string.Equals(candidate.Id, dependency, StringComparison.OrdinalIgnoreCase));
            if (plugin?.State != LoadedPluginState.Failed)
            {
                continue;
            }

            // A dependency that really failed wins over one that only waits for its build.
            if (result == null || !plugin.IsAwaitingFirstBuild)
            {
                result = new PluginFailure(manifest.Id, PluginStage.Dependency, $"its dependency '{plugin.Id}' failed.");
                dependent.IsAwaitingFirstBuild = plugin.IsAwaitingFirstBuild;
            }

            if (!plugin.IsAwaitingFirstBuild)
            {
                break;
            }
        }

        return result;
    }

    private PluginFailure Start(LoadedPlugin plugin, PluginContext context, Dictionary<string, PluginManifest> pluginsByModule, string gameplayModule)
    {
        var module = plugin.Manifest.Runtime;
        if (module == null)
        {
            return null;
        }

        var stage = PluginStage.Load;
        try
        {
            if (!File.Exists(module.AssemblyPath))
            {
                plugin.IsAwaitingFirstBuild = module.CsprojPath != null && IsAwaitingFirstBuild?.Invoke(module.CsprojPath) == true;
                var hint = module.CsprojPath != null && File.Exists(module.CsprojPath)
                    ? " Build it first, with File > Build Scripts in the editor."
                    : string.Empty;
                return new PluginFailure(plugin.Id, stage, $"assembly not found: '{module.AssemblyPath}'.{hint}");
            }

            if (FindForbiddenReference(plugin.Manifest, pluginsByModule, gameplayModule) is { } problem)
            {
                return new PluginFailure(plugin.Id, PluginStage.Dependency, problem);
            }

            var assembly = _host.Load(PrepareModule?.Invoke(plugin.Manifest, module.AssemblyPath) ?? module.AssemblyPath);

            // Before the registration: an assembly with missing types would break the resolution of every component.
            stage = PluginStage.Types;
            var types = assembly.GetTypes();
            var pluginTypes = Array.FindAll(types, IsPluginType);
            if (pluginTypes.Length > 1)
            {
                return new PluginFailure(plugin.Id, stage,
                    $"'{module.AssemblyName}' has several implementations of IPlugin: {string.Join(", ", pluginTypes.Select(type => type.FullName))}.");
            }

            WarnAboutTakenComponentNames(plugin.Id, types);
            Register(plugin, assembly, context);

            stage = PluginStage.Initialize;
            if (pluginTypes.Length == 1)
            {
                AssemblyManager.InitializePlugin((IPlugin)Activator.CreateInstance(pluginTypes[0]), context);
            }

            Logs.WriteInfo($"Plugin loaded: {plugin.Id} ({module.AssemblyPath})");
            return null;
        }
        catch (Exception exception)
        {
            StopFailed(plugin);
            return new PluginFailure(plugin.Id, stage, Describe(exception), Unwrap(exception));
        }
    }

    // Same rules as AssemblyManager for the content of the assembly: the first implementation of IPlugin, a warning when there is none.
    private void StartGameplayAssembly(string fileName, string csprojPath, PluginContext context, List<PluginFailure> failures)
    {
        var fullPath = Path.GetFullPath(Path.Combine(context.ProjectPath, fileName));
        if (!File.Exists(fullPath))
        {
            if (csprojPath != null && IsAwaitingFirstBuild?.Invoke(csprojPath) == true)
            {
                Logs.WriteInfo($"Gameplay scripts not built yet, Play builds them: {fullPath}");
            }
            else
            {
                Logs.WriteError($"Gameplay assembly not found: {fullPath}");
            }

            return;
        }

        var gameplay = new LoadedPlugin(fileName, fileName, Path.GetDirectoryName(fullPath), LoadedPluginState.Loaded);
        var stage = PluginStage.Load;
        try
        {
            var assembly = _host.Load(PrepareModule?.Invoke(null, fullPath) ?? fullPath);
            stage = PluginStage.Types;
            var types = assembly.GetTypes();
            WarnAboutTakenComponentNames(fileName, types);
            Register(gameplay, assembly, context);

            stage = PluginStage.Initialize;
            var pluginType = Array.Find(types, type => typeof(IPlugin).IsAssignableFrom(type) && !type.IsInterface);
            if (pluginType == null)
            {
                Logs.WriteWarning($"Gameplay assembly '{fileName}' contains no IPlugin implementation.");
                return;
            }

            AssemblyManager.InitializePlugin((IPlugin)Activator.CreateInstance(pluginType), context);
        }
        catch (Exception exception)
        {
            StopFailed(gameplay);
            Report(gameplay, new PluginFailure(fileName, stage, Describe(exception), Unwrap(exception)), failures);
        }
    }

    private void Register(LoadedPlugin plugin, Assembly assembly, PluginContext context)
    {
        ElementFactory.RegisterScriptAssembly(assembly);
        plugin.RuntimeAssembly = assembly;
        plugin.Registrations = context.Registrations;
        _started.Add(plugin);
    }

    private void StopFailed(LoadedPlugin plugin)
    {
        Stop(plugin);
        _started.Remove(plugin);
    }

    // Loading would succeed or not depending on the order of the project, or on a copy of the other module beside this one.
    private static string FindForbiddenReference(PluginManifest manifest, Dictionary<string, PluginManifest> pluginsByModule, string gameplayModule)
    {
        foreach (var reference in PluginAssemblyReferences.Read(manifest.Runtime.AssemblyPath))
        {
            if (pluginsByModule.TryGetValue(reference, out var owner)
                && !ReferenceEquals(owner, manifest)
                && !manifest.Dependencies.Contains(owner.Id, StringComparer.OrdinalIgnoreCase))
            {
                return $"'{manifest.Runtime.AssemblyName}' references '{reference}' of plugin '{owner.Id}', which is not in its Dependencies.";
            }

            if (string.Equals(reference, gameplayModule, StringComparison.OrdinalIgnoreCase))
            {
                return $"'{manifest.Runtime.AssemblyName}' references the gameplay assembly '{reference}', which is loaded after the plugins.";
            }
        }

        return null;
    }

    private static bool IsPluginType(Type type)
        => type is { IsClass: true, IsAbstract: false, IsGenericTypeDefinition: false } && typeof(IPlugin).IsAssignableFrom(type);

    private static void WarnAboutTakenComponentNames(string pluginId, Type[] types)
    {
        foreach (var type in types)
        {
            if (type is { IsClass: true, IsAbstract: false } && type.IsSubclassOf(typeof(EntityComponent))
                && ElementFactory.FindTypeBySimpleName(type.Name) is { } kept && kept != type)
            {
                Logs.WriteWarning(
                    $"Plugin '{pluginId}': the component name '{type.Name}' is already taken. '{kept.AssemblyQualifiedName}' is kept, '{type.AssemblyQualifiedName}' cannot be found by name.");
            }
        }
    }

    private static void Report(LoadedPlugin plugin, PluginFailure failure, List<PluginFailure> failures)
    {
        plugin.State = LoadedPluginState.Failed;
        plugin.Error = failure;
        failures.Add(failure);
        if (plugin.IsAwaitingFirstBuild)
        {
            Logs.WriteInfo($"Plugin not built yet, Play builds it. {failure}");
            return;
        }

        Logs.WriteError(failure.Exception == null ? failure.ToString() : $"{failure}{System.Environment.NewLine}{failure.Exception}");
    }

    private static Exception Unwrap(Exception exception)
        => exception is TargetInvocationException { InnerException: { } inner } ? inner : exception;

    internal static string Describe(Exception exception)
    {
        if (Unwrap(exception) is not ReflectionTypeLoadException types)
        {
            return Unwrap(exception).Message;
        }

        var causes = types.LoaderExceptions.Where(cause => cause != null).Select(cause => cause.Message).Distinct();
        return "some of its types cannot be loaded: " + string.Join(" ", causes);
    }
}
