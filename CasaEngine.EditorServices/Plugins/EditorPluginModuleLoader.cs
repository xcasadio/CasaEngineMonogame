using System.Reflection;
using CasaEngine.Core.Logging;
using CasaEngine.EditorServices.Scripting;
using CasaEngine.Engine.Environment;
using CasaEngine.Engine.Plugins;

namespace CasaEngine.EditorServices.Plugins;

/// <summary>The editor module of one plugin: loaded, or the reason why it is not.</summary>
public sealed record EditorPluginModule(LoadedPlugin Plugin, Assembly? Assembly, PluginFailure? Failure);

/// <summary>
/// Makes a <see cref="PluginManager"/> load its modules the editor's way (ADR-0406): each one is checked, then loaded from a copy of
/// its folder, in a context that can be unloaded. The files of the plugin stay writable while the project is open.
/// </summary>
public sealed class EditorPluginModuleLoader
{
    private readonly PluginManager _manager;

    // The build to load instead of a module that could not be replaced on disk, by path of the module.
    private readonly Dictionary<string, string> _builtAssemblies = new(StringComparer.OrdinalIgnoreCase);

    // The date of the file each module was loaded from, by path of the module: its copy is what runs, whatever the file becomes.
    private readonly Dictionary<string, DateTime> _loadedWriteTimes = new(StringComparer.OrdinalIgnoreCase);

    // The sources each module was built from, by path of the module, read when it was loaded.
    private readonly Dictionary<string, IReadOnlyList<string>?> _loadedSources = new(StringComparer.OrdinalIgnoreCase);

    private readonly string _copiesFolder;

    // The copies made by this editor; created with the first one, kept until the process ends.
    private EditorScratchFolder? _copies;

    /// <param name="copiesFolder">Where the modules are copied; a folder of the user's temporary files by default.</param>
    public EditorPluginModuleLoader(PluginManager manager, string? copiesFolder = null)
    {
        _copiesFolder = copiesFolder ?? Path.Combine(Path.GetTempPath(), "casaeditor-plugins");
        ArgumentNullException.ThrowIfNull(manager);
        _manager = manager;
        manager.IsCollectible = true;
        manager.PrepareModule = PrepareModule;
        manager.IsAwaitingFirstBuild = EditorScriptReloadCoordinator.IsNeverBuiltCsproj;

        // The project before this one may have left its gameplay assembly, whose types would hide those of the plugins.
        manager.Loading = () =>
        {
            EditorScriptAssemblyService.Unload();
            _loadedWriteTimes.Clear();
            _loadedSources.Clear();
        };
    }

    /// <summary>Loads the editor modules of the active plugins, in load order, in the context of the runtime modules.</summary>
    public IReadOnlyList<EditorPluginModule> LoadEditorModules()
    {
        var modules = new List<EditorPluginModule>();
        var owners = ReadModuleOwners();
        foreach (var plugin in _manager.Plugins)
        {
            if (plugin is not { State: LoadedPluginState.Loaded, Manifest.HasEditorModule: true })
            {
                continue;
            }

            var stage = PluginStage.Manifest;
            try
            {
                var editor = EditorPluginManifest.Read(plugin.Manifest).Editor!;
                stage = PluginStage.Load;
                var source = GetSourcePath(editor.AssemblyPath);
                if (!File.Exists(source))
                {
                    var hint = editor.CsprojPath != null && File.Exists(editor.CsprojPath) ? " Build it first, with File > Build Scripts." : string.Empty;
                    modules.Add(Fail(plugin, stage, $"editor assembly not found: '{source}'.{hint}"));
                    continue;
                }

                RememberLoaded(editor.AssemblyPath, source);
                if (PluginReferenceValidator.FindEditorProblem(plugin.Manifest, source, owners, out var usesEditorExecutable) is { } problem)
                {
                    modules.Add(Fail(plugin, PluginStage.Dependency, problem));
                    continue;
                }

                if (usesEditorExecutable)
                {
                    Logs.WriteWarning(
                        $"Plugin '{plugin.Id}': '{editor.AssemblyName}' references CasaEngine.Editor, which is not a supported API; use CasaEngine.Editor.Extensibility.");
                }

                var assembly = _manager.Host.Load(CopyFolder(source));
                stage = PluginStage.Types;
                assembly.GetTypes();
                modules.Add(new EditorPluginModule(plugin, assembly, null));
            }
            catch (Exception exception)
            {
                modules.Add(Fail(plugin, stage, PluginManager.Describe(exception), exception));
            }
        }

        return modules;
    }

    /// <summary>Stops the plugins when the editor exits: each one can still release what it holds.</summary>
    public void StopPlugins() => _manager.StopForExit();

    /// <summary>The file a module is loaded from: the module itself, or the build that could not replace it.</summary>
    internal string GetSourcePath(string assemblyPath) => _builtAssemblies.GetValueOrDefault(assemblyPath, assemblyPath);

    /// <summary>
    /// True when the module that runs is not the current one: it was never loaded, its file was replaced since (a build made outside
    /// the editor), or the sources of its csproj changed.
    /// </summary>
    internal bool IsOutOfDate(PluginBuildModule module)
        => !_loadedWriteTimes.TryGetValue(module.AssemblyPath, out var loadedWriteTime)
            || File.GetLastWriteTimeUtc(GetSourcePath(module.AssemblyPath)) != loadedWriteTime
            || EditorScriptReloadCoordinator.HaveSourcesChanged(module.CsprojPath, _loadedSources.GetValueOrDefault(module.AssemblyPath), loadedWriteTime);

    /// <summary>Gives the builds to load instead of the modules they could not replace; the previous ones are forgotten.</summary>
    internal void SetBuiltAssemblies(IReadOnlyDictionary<string, string> builtAssemblies)
    {
        _builtAssemblies.Clear();
        foreach (var (assemblyPath, builtPath) in builtAssemblies)
        {
            _builtAssemblies.Add(assemblyPath, builtPath);
        }
    }

    private void RememberLoaded(string assemblyPath, string source)
    {
        _loadedWriteTimes[assemblyPath] = File.GetLastWriteTimeUtc(source);
        _loadedSources[assemblyPath] = EditorScriptReloadCoordinator.ReadSourceList(EngineEnvironment.ProjectPath, source);
    }

    private string PrepareModule(PluginManifest? manifest, string assemblyPath)
    {
        var source = GetSourcePath(assemblyPath);
        RememberLoaded(assemblyPath, source);
        if (manifest == null)
        {
            // The gameplay assembly lies in the folder of the project: only its own files are copied, as without plugin.
            return CopyFiles(source, Directory.EnumerateFiles(Path.GetDirectoryName(source)!, Path.GetFileNameWithoutExtension(source) + ".*")
                .Where(file => IsSiblingOf(source, file)));
        }

        // Also checks the editor section, so that a plugin is either valid as a whole or reported.
        EditorPluginManifest.Read(manifest);
        if (PluginReferenceValidator.FindRuntimeProblem(source, ReadEditorModuleNames()) is { } problem)
        {
            throw new InvalidOperationException(problem);
        }

        return CopyFolder(source);
    }

    private HashSet<string> ReadEditorModuleNames()
        => _manager.Plugins
            .Where(plugin => plugin.Manifest is { HasEditorModule: true })
            .Select(plugin => TryReadEditorModule(plugin.Manifest)?.AssemblyName)
            .OfType<string>()
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

    private Dictionary<string, PluginManifest> ReadModuleOwners()
    {
        var owners = new Dictionary<string, PluginManifest>(StringComparer.OrdinalIgnoreCase);
        foreach (var plugin in _manager.Plugins)
        {
            if (plugin.Manifest == null || plugin.State == LoadedPluginState.Disabled)
            {
                continue;
            }

            if (plugin.Manifest.Runtime != null)
            {
                owners.TryAdd(plugin.Manifest.Runtime.AssemblyName, plugin.Manifest);
            }

            if (TryReadEditorModule(plugin.Manifest) is { } editor)
            {
                owners.TryAdd(editor.AssemblyName, plugin.Manifest);
            }
        }

        return owners;
    }

    private static PluginModuleDescriptor? TryReadEditorModule(PluginManifest manifest)
    {
        try
        {
            return EditorPluginManifest.Read(manifest).Editor;
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            // Reported for its own plugin.
            return null;
        }
    }

    private static EditorPluginModule Fail(LoadedPlugin plugin, PluginStage stage, string message, Exception? exception = null)
    {
        var failure = new PluginFailure(plugin.Id, stage, message, exception!);
        Logs.WriteError(exception == null ? failure.ToString() : $"{failure}{System.Environment.NewLine}{exception}");
        return new EditorPluginModule(plugin, null, failure);
    }

    private static bool IsSiblingOf(string assemblyPath, string file)
    {
        var suffix = Path.GetFileName(file)[Path.GetFileNameWithoutExtension(assemblyPath).Length..];
        return suffix.ToLowerInvariant() is ".dll" or ".pdb" or ".deps.json";
    }

    private string CopyFolder(string assemblyPath)
        => CopyFiles(assemblyPath, Directory.EnumerateFiles(Path.GetDirectoryName(assemblyPath)!, "*", SearchOption.AllDirectories));

    private string CopyFiles(string assemblyPath, IEnumerable<string> files)
    {
        var sourceFolder = Path.GetDirectoryName(assemblyPath)!;
        _copies ??= new EditorScratchFolder(_copiesFolder, Guid.NewGuid().ToString("N"));
        var shadowFolder = Path.Combine(_copies.Path, Guid.NewGuid().ToString("N"));
        foreach (var file in files)
        {
            var target = Path.Combine(shadowFolder, Path.GetRelativePath(sourceFolder, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }

        return Path.Combine(shadowFolder, Path.GetFileName(assemblyPath));
    }
}
