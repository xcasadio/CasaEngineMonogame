using CasaEngine.Core.Logging;
using CasaEngine.EditorServices.Scaffolding;
using CasaEngine.EditorServices.Scripting;
using CasaEngine.Engine.Plugins;
using CasaEngine.Framework.Configuration.Project;

namespace CasaEngine.EditorServices.Plugins;

/// <summary>Builds one csproj into a folder, as <see cref="EditorScriptBuildService.Build"/> does.</summary>
public delegate ScriptBuildResult PluginModuleBuilder(string csprojPath, string outputFolder, string assemblyFileName);

/// <summary>
/// Builds the modules of a project that have a csproj (ADR-0406): the runtime modules in load order, the gameplay assembly, then the
/// editor modules. The project keeps its previous binaries until every build succeeded and <see cref="Install"/> is called.
/// </summary>
public sealed class EditorPluginBuildService
{
    private const string EnginePathPropsFileName = "CasaEngine.EnginePath.props";

    private static readonly Lazy<HashSet<string>> EngineAssemblyNames = new(ReadEngineAssemblyNames);

    private readonly PluginModuleBuilder? _build;

    // The last installed build: a module that could not be replaced is loaded from it. Kept until the next one is installed.
    private EditorScratchFolder? _installedBuild;

    /// <param name="build">Replaces the call to <c>dotnet build</c> in the tests.</param>
    public EditorPluginBuildService(PluginModuleBuilder? build = null)
    {
        _build = build;
    }

    /// <summary>Lists the modules to build, in build order. A plugin that cannot be loaded is left out, with a warning.</summary>
    public static IReadOnlyList<PluginBuildModule> FindModules(ProjectSettings settings, string projectPath)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(projectPath);

        var manifests = new Dictionary<PluginManifest, EditorPluginManifest>();
        foreach (var reference in settings.Plugins.Where(plugin => plugin.Enabled))
        {
            var path = Path.GetFullPath(Path.Combine(projectPath, reference.Path));
            try
            {
                var manifest = EditorPluginManifest.Read(path);
                manifests.Add(manifest.Plugin, manifest);
            }
            catch (Exception exception) when (exception is InvalidDataException or IOException or UnauthorizedAccessException)
            {
                Logs.WriteWarning($"Plugin not built: {exception.Message}");
            }
        }

        var plan = PluginLoadPlan.Create(manifests.Keys.ToList(), Array.Empty<string>());
        foreach (var failure in plan.Failures)
        {
            Logs.WriteWarning($"Plugin not built. {failure}");
        }

        var modules = new List<PluginBuildModule>();
        foreach (var plugin in plan.Plugins)
        {
            Add(plugin.Id, PluginModuleKind.Runtime, plugin.Runtime);
        }

        if (!string.IsNullOrWhiteSpace(settings.GameplayCsprojName) && !string.IsNullOrWhiteSpace(settings.GameplayDllName))
        {
            modules.Add(new PluginBuildModule(
                Path.GetFileNameWithoutExtension(settings.GameplayDllName),
                PluginModuleKind.Gameplay,
                Path.GetFullPath(Path.Combine(projectPath, settings.GameplayCsprojName)),
                Path.GetFullPath(Path.Combine(projectPath, settings.GameplayDllName))) { ProjectPath = projectPath });
        }

        foreach (var plugin in plan.Plugins)
        {
            Add(plugin.Id, PluginModuleKind.Editor, manifests[plugin].Editor);
        }

        return modules;

        void Add(string id, PluginModuleKind kind, PluginModuleDescriptor? module)
        {
            if (module?.CsprojPath != null)
            {
                modules.Add(new PluginBuildModule(id, kind, module.CsprojPath, module.AssemblyPath) { ProjectPath = projectPath });
            }
        }
    }

    /// <summary>True when the assembly of a module is missing, or when the sources of its csproj changed since it was built.</summary>
    public static bool IsOutOfDate(IReadOnlyList<PluginBuildModule> modules)
    {
        ArgumentNullException.ThrowIfNull(modules);
        foreach (var module in modules)
        {
            if (!File.Exists(module.AssemblyPath)
                || EditorScriptReloadCoordinator.HaveSourcesChanged(
                    module.CsprojPath,
                    EditorScriptReloadCoordinator.ReadSourceList(module.ProjectPath, module.AssemblyPath),
                    File.GetLastWriteTimeUtc(module.AssemblyPath)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Writes the machine-local engine path beside each csproj that imports it, as for the gameplay project.</summary>
    public static void EnsureEnginePathProps(IReadOnlyList<PluginBuildModule> modules, string enginePath)
    {
        ArgumentNullException.ThrowIfNull(modules);
        foreach (var module in modules)
        {
            try
            {
                if (File.Exists(module.CsprojPath) && File.ReadAllText(module.CsprojPath).Contains(EnginePathPropsFileName, StringComparison.Ordinal))
                {
                    EditorGameplayProjectScaffolder.EnsureEnginePathProps(Path.GetDirectoryName(module.CsprojPath)!, enginePath);
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Logs.WriteWarning($"Could not write the engine path beside '{module.CsprojPath}': {exception.Message}");
            }
        }
    }

    /// <summary>Builds the modules, each in its own folder, and stops at the first failure. Installs nothing.</summary>
    /// <param name="cancellation">Stops the compiler that runs; the build then throws <see cref="OperationCanceledException"/>.</param>
    public PluginBuildResult Build(IReadOnlyList<PluginBuildModule> modules, string projectPath, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(modules);
        ArgumentNullException.ThrowIfNull(projectPath);

        if (modules.Count == 0)
        {
            return new PluginBuildResult { Success = true, Outputs = Array.Empty<(PluginBuildModule, string)>() };
        }

        // Before anything is deleted or built: a compiler an editor left may write in the scratch folder of its build, and
        // the build of an editor module also compiles the runtime module it references.
        foreach (var module in modules)
        {
            ProjectBuildTurn.Take(module.CsprojPath, EditorScriptBuildService.BuildTimeoutMilliseconds)?.Dispose();
        }

        // Carried by the result: an abandoned build may still run when the next one starts.
        var builds = Path.Combine(projectPath, ".casaeditor", "plugin-build");
        var folderOfBuild = new EditorScratchFolder(builds, Path.GetFileName(EditorScratchFolder.NewFolderPath(builds, string.Empty)));
        var handedOver = false;
        try
        {
            var root = folderOfBuild.Path;
            var outputs = new List<(PluginBuildModule, string)>();
            var sourceLists = new Dictionary<PluginBuildModule, IReadOnlyList<string>>();
            foreach (var module in modules)
            {
                var folder = Path.Combine(root, module.OwnerId, module.Kind.ToString());
                sourceLists[module] = EditorScriptReloadCoordinator.ListSources(module.CsprojPath);
                cancellation.ThrowIfCancellationRequested();
                var assemblyFileName = Path.GetFileName(module.AssemblyPath);
                var result = _build != null
                    ? _build(module.CsprojPath, folder, assemblyFileName)
                    : EditorScriptBuildService.Build(module.CsprojPath, folder, assemblyFileName, cancellation: cancellation);
                if (!result.Success)
                {
                    Logs.WriteError($"The {module.Kind} module of '{module.OwnerId}' does not build: nothing was replaced.");
                    return new PluginBuildResult
                    {
                        Success = false, FailedModule = module, Errors = result.Errors, CompilerNotStarted = result.CompilerNotStarted,
                    };
                }

                outputs.Add((module, result.OutputAssemblyPath!));
            }

            handedOver = true;
            return new PluginBuildResult { Success = true, Outputs = outputs, Sources = sourceLists, Folder = folderOfBuild };
        }
        finally
        {
            // Without a successful result, nobody else can delete the folder.
            if (!handedOver)
            {
                folderOfBuild.Dispose();
            }
        }
    }

    /// <summary>
    /// Copies the built modules into the project, without the assemblies of the engine and of the other modules. Returns the build to
    /// load for each module whose files could not be replaced, by path of the module.
    /// </summary>
    public IReadOnlyDictionary<string, string> Install(PluginBuildResult build)
    {
        ArgumentNullException.ThrowIfNull(build);

        var notReplaced = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var moduleNames = build.Outputs.Select(output => Path.GetFileNameWithoutExtension(output.Module.AssemblyPath)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var (module, builtPath) in build.Outputs)
        {
            try
            {
                Copy(module, builtPath, moduleNames);
                Logs.WriteInfo($"Module installed: {module.AssemblyPath}");
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Logs.WriteWarning($"Could not replace '{module.AssemblyPath}', the editor uses the build output: {exception.Message}");
                notReplaced[module.AssemblyPath] = builtPath;
            }

            // Written only for a build that is installed, whether the files were replaced or the module is loaded from the build.
            EditorScriptReloadCoordinator.WriteSourceList(module.ProjectPath, builtPath, File.GetLastWriteTimeUtc(builtPath), build.Sources[module]);
        }

        // The build of before is no longer loaded from: the modules it stood for have a new one.
        _installedBuild?.Dispose();
        _installedBuild = build.Folder;
        return notReplaced;
    }

    internal static void Copy(PluginBuildModule module, string builtPath, HashSet<string> moduleNames)
    {
        var source = Path.GetDirectoryName(builtPath)!;
        var target = Path.GetDirectoryName(module.AssemblyPath)!;
        var moduleName = Path.GetFileNameWithoutExtension(module.AssemblyPath);
        Directory.CreateDirectory(target);

        foreach (var file in Directory.EnumerateFiles(source))
        {
            var assemblyName = GetAssemblyName(Path.GetFileName(file));
            if (assemblyName == null)
            {
                continue;
            }

            // The gameplay assembly lies in the folder of the project, where it has always been alone.
            var isOfThisModule = string.Equals(assemblyName, moduleName, StringComparison.OrdinalIgnoreCase);
            if (isOfThisModule
                || (module.Kind != PluginModuleKind.Gameplay && !moduleNames.Contains(assemblyName) && !IsProvided(assemblyName, module.Kind)))
            {
                File.Copy(file, Path.Combine(target, Path.GetFileName(file)), overwrite: true);
            }
        }

        var runtimes = Path.Combine(source, "runtimes");
        if (module.Kind == PluginModuleKind.Gameplay || !Directory.Exists(runtimes))
        {
            return;
        }

        foreach (var file in Directory.EnumerateFiles(runtimes, "*", SearchOption.AllDirectories))
        {
            var copy = Path.Combine(target, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            File.Copy(file, copy, overwrite: true);
        }
    }

    // The game has fewer assemblies than the editor: what only the editor provides must follow a runtime module.
    private static bool IsProvided(string assemblyName, PluginModuleKind kind)
        => kind == PluginModuleKind.Editor ? PluginAssemblyHost.IsProvidedByHost(assemblyName) : EngineAssemblyNames.Value.Contains(assemblyName);

    private static string? GetAssemblyName(string fileName)
    {
        foreach (var suffix in new[] { ".deps.json", ".dll", ".pdb" })
        {
            if (fileName.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
            {
                return fileName[..^suffix.Length];
            }
        }

        return null;
    }

    // The engine and the assemblies it references, from the files beside it.
    private static HashSet<string> ReadEngineAssemblyNames()
    {
        var engine = typeof(PluginManager).Assembly.Location;
        var folder = Path.GetDirectoryName(engine)!;
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var pending = new Stack<string>();
        pending.Push(Path.GetFileNameWithoutExtension(engine));
        while (pending.TryPop(out var name))
        {
            var path = Path.Combine(folder, name + ".dll");
            if (!File.Exists(path) || !names.Add(name))
            {
                continue;
            }

            foreach (var reference in PluginAssemblyReferences.Read(path))
            {
                pending.Push(reference);
            }
        }

        return names;
    }
}
