using CasaEngine.Core.Serialization;
using CasaEngine.EditorServices.Plugins;
using CasaEngine.EditorServices.Scripting;
using CasaEngine.Engine.Plugins;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CasaEngine.EditorServices.Publishing;

/// <param name="WorkFolder">Where everything the builds write goes, outside the project.</param>
/// <param name="EngineFolder">The folder of the engine assemblies of the published game.</param>
/// <param name="EngineSourceFolder">The sources of the engine, replaced by a fixed name in what the compiler records.</param>
public sealed record PublishScriptsOptions(
    string WorkFolder, string EngineFolder, string? EngineSourceFolder = null, CancellationToken Cancellation = default);

/// <summary>
/// Builds the scripts and the runtime modules of the plugins of a project into its <c>Game</c> folder (ADR-0602).
/// Nothing is written into the project: the steps that a C# project runs after its build do not run.
/// </summary>
public static class PublishScripts
{
    /// <param name="gameFolder">The folder <see cref="PublishGameFolder.Write"/> has written.</param>
    /// <param name="build">Replaces the call to <c>dotnet build</c> in the tests.</param>
    /// <returns>The warnings for the author of the game.</returns>
    /// <exception cref="PublishException">A module does not build, or an assembly is missing.</exception>
    public static IReadOnlyList<string> Build(
        PublishPlan plan, string gameFolder, PublishScriptsOptions options, PluginModuleBuilder? build = null)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(gameFolder);
        ArgumentNullException.ThrowIfNull(options);

        var modules = FindModules(plan);
        var moduleNames = modules
            .Select(module => Path.GetFileNameWithoutExtension(module.AssemblyPath))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var warnings = new List<string>();

        for (var index = 0; index < modules.Count; index++)
        {
            options.Cancellation.ThrowIfCancellationRequested();
            var module = modules[index];
            var target = PublishedPath(plan, gameFolder, module);
            var assemblyName = Path.GetFileName(module.AssemblyPath);

            if (module.Kind == PluginModuleKind.Gameplay)
            {
                // It moves to the root of the game: the copy made at its place in the project is not kept.
                var copied = Path.Combine(gameFolder, Path.GetRelativePath(plan.ProjectFolder, module.AssemblyPath));
                if (!SamePath(copied, target) && File.Exists(copied))
                {
                    File.Delete(copied);
                }
            }

            if (module.CsprojPath == null)
            {
                if (!File.Exists(module.AssemblyPath))
                {
                    throw new PublishException($"'{assemblyName}' is missing and no C# project builds it: {module.AssemblyPath}");
                }

                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(module.AssemblyPath, target, overwrite: true);
                warnings.Add($"'{assemblyName}' has no C# project: it is published as it is, and may be a debug build.");
                continue;
            }

            if (!File.Exists(module.CsprojPath))
            {
                throw new PublishException($"The C# project of '{assemblyName}' is missing: {module.CsprojPath}");
            }

            var buildFolder = Path.Combine(options.WorkFolder, "modules", index.ToString());
            var result = build != null
                ? build(module.CsprojPath, buildFolder, assemblyName)
                : EditorScriptBuildService.BuildForPublication(
                    module.CsprojPath, buildFolder, assemblyName,
                    Path.Combine(options.WorkFolder, "artifacts"), options.EngineFolder, options.EngineSourceFolder,
                    cancellation: options.Cancellation);
            if (!result.Success)
            {
                throw new PublishException(
                    $"'{assemblyName}' does not build:{Environment.NewLine}{string.Join(Environment.NewLine, result.Errors)}");
            }

            var installed = new PluginBuildModule(module.OwnerId, module.Kind, module.CsprojPath, target);
            EditorPluginBuildService.Copy(installed, result.OutputAssemblyPath!, moduleNames);

            if (module.Kind == PluginModuleKind.Gameplay)
            {
                ReportDependencies(assemblyName, result.OutputAssemblyPath!, moduleNames, options.EngineFolder, warnings);
            }
        }

        return warnings;
    }

    internal sealed record Module(string OwnerId, PluginModuleKind Kind, string? CsprojPath, string AssemblyPath);

    // The gameplay assembly and the runtime modules: a game loads no editor module.
    internal static List<Module> FindModules(PublishPlan plan) => FindModules(plan.ProjectFile, plan.ProjectFolder);

    internal static List<Module> FindModules(string projectFile, string projectFolder)
    {
        var projectName = Path.GetFileName(projectFile);
        JObject settings;
        try
        {
            settings = JsonHelper.ParseObject(File.ReadAllText(projectFile));
        }
        catch (JsonException exception)
        {
            throw new PublishException($"{projectName} cannot be read: {exception.Message}", exception);
        }
        var modules = new List<Module>();

        foreach (var reference in settings["Plugins"] as JArray ?? [])
        {
            if (reference is not JObject
                || reference["Path"] is { Type: not (JTokenType.String or JTokenType.Null) }
                || reference["Enabled"] is { Type: not (JTokenType.Boolean or JTokenType.Null) })
            {
                throw new PublishException($"{projectName} has a plugin reference that is not a path and a switch: {reference.ToString(Formatting.None)}");
            }

            if ((bool?)reference["Enabled"] == false || (string?)reference["Path"] is not { Length: > 0 } path)
            {
                continue;
            }

            PluginManifest plugin;
            try
            {
                plugin = EditorPluginManifest.Read(Path.GetFullPath(Path.Combine(projectFolder, path))).Plugin;
            }
            catch (Exception exception) when (exception is InvalidDataException or JsonException or IOException or UnauthorizedAccessException)
            {
                throw new PublishException($"The plugin '{path}' cannot be read: {exception.Message}", exception);
            }

            if (plugin.Runtime is { } runtime)
            {
                modules.Add(new Module(plugin.Id, PluginModuleKind.Runtime, runtime.CsprojPath, runtime.AssemblyPath));
            }
        }

        if ((string?)settings["GameplayDllName"] is { Length: > 0 } dll)
        {
            var assembly = Path.GetFullPath(Path.Combine(projectFolder, dll));
            var csproj = (string?)settings["GameplayCsprojName"] is { Length: > 0 } name
                ? Path.GetFullPath(Path.Combine(projectFolder, name))
                : null;
            modules.Add(new Module(Path.GetFileNameWithoutExtension(dll), PluginModuleKind.Gameplay, csproj, assembly));
        }

        return modules;
    }

    internal static string PublishedPath(PublishPlan plan, string gameFolder, Module module)
    {
        if (module.Kind == PluginModuleKind.Gameplay)
        {
            return Path.Combine(gameFolder, Path.GetFileName(module.AssemblyPath));
        }

        var relative = Path.GetRelativePath(plan.ProjectFolder, module.AssemblyPath);
        if (Path.IsPathRooted(relative) || relative.StartsWith("..", StringComparison.Ordinal))
        {
            throw new PublishException($"The plugin module '{module.AssemblyPath}' is outside the project folder.");
        }

        return Path.Combine(gameFolder, relative);
    }

    private static bool SamePath(string first, string second)
        => string.Equals(Path.GetFullPath(first), Path.GetFullPath(second), StringComparison.OrdinalIgnoreCase);

    // Only the gameplay assembly is copied: what else it was built with must come with the engine.
    private static void ReportDependencies(
        string assemblyName, string builtPath, HashSet<string> moduleNames, string engineFolder, List<string> warnings)
    {
        foreach (var file in Directory.EnumerateFiles(Path.GetDirectoryName(builtPath)!, "*.dll").Order(StringComparer.Ordinal))
        {
            var name = Path.GetFileName(file);
            if (!moduleNames.Contains(Path.GetFileNameWithoutExtension(file)) && !File.Exists(Path.Combine(engineFolder, name)))
            {
                warnings.Add($"'{assemblyName}' may need '{name}', which is not published and does not come with the engine.");
            }
        }
    }
}
