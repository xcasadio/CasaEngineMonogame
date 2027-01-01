using System.Globalization;
using CasaEngine.Core.Logging;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Application;

namespace CasaEngine.EditorServices.Scripting;

/// <summary>
/// Orchestrates the rebuild + reload of the gameplay script assembly:
/// build out of process, tear down every live script object (callback owned by the
/// editor), then unload the old assembly and load the fresh build through
/// <c>GameSettings.AssemblyManager</c> (shadow copy + collectible context in editor).
/// </summary>
public static class EditorScriptReloadCoordinator
{
    public static bool IsRebuildConfigured =>
        !string.IsNullOrWhiteSpace(GameSettings.ProjectSettings.GameplayCsprojName);

    /// <summary>
    /// True while the gameplay scripts of the project were never built here: it has a csproj to build and nothing of the project
    /// was ever built.
    /// </summary>
    public static bool IsAwaitingFirstBuild(string assemblyPath)
        => IsRebuildConfigured && IsNeverBuiltCsproj(ResolveCsprojPath());

    /// <summary>
    /// True when <paramref name="csprojPath"/> is there to build and the project has no build folder of the editor, for the
    /// scripts or for the plugins: any build creates one, a failed one included.
    /// </summary>
    internal static bool IsNeverBuiltCsproj(string csprojPath)
        => File.Exists(csprojPath)
           && !Directory.Exists(GetBuildOutputRoot())
           && !Directory.Exists(Path.Combine(EngineEnvironment.ProjectPath, ".casaeditor", "plugin-build"));

    private static string GetBuildOutputRoot()
        => Path.Combine(EngineEnvironment.ProjectPath, ".casaeditor", "script-build");

    /// <summary>
    /// True when a source of the configured csproj was changed, added, renamed or removed since the loaded gameplay dll was built
    /// (or when nothing is loaded yet while a csproj is configured).
    /// </summary>
    public static bool AreScriptsOutOfDate()
    {
        if (!IsRebuildConfigured)
        {
            return false;
        }

        if (!EditorScriptAssemblyService.IsLoaded)
        {
            return true;
        }

        return HaveSourcesChanged(ResolveCsprojPath(), EditorScriptAssemblyService.LoadedSources, EditorScriptAssemblyService.LoadedSourceWriteTimeUtc);
    }

    /// <summary>
    /// True when the csproj, or a C# source in its folder outside of <c>bin</c> and <c>obj</c>, is newer than
    /// <paramref name="builtWriteTime"/>, or when the sources are no longer <paramref name="builtSources"/>. An assembly whose
    /// sources are not known (null) is out of date.
    /// </summary>
    internal static bool HaveSourcesChanged(string csprojPath, IReadOnlyList<string>? builtSources, DateTime builtWriteTime)
    {
        string? rootDirectory = Path.GetDirectoryName(csprojPath);
        if (rootDirectory == null || !Directory.Exists(rootDirectory))
        {
            return false;
        }

        bool hasCsproj = File.Exists(csprojPath);
        if (hasCsproj && File.GetLastWriteTimeUtc(csprojPath) > builtWriteTime)
        {
            return true;
        }

        var sources = ListSources(csprojPath);
        foreach (string source in sources)
        {
            if (File.GetLastWriteTimeUtc(Path.Combine(rootDirectory, source)) > builtWriteTime)
            {
                return true;
            }
        }

        // Without csproj there is nothing to build, whatever the list says.
        return hasCsproj && (builtSources == null || !builtSources.SequenceEqual(sources, StringComparer.Ordinal));
    }

    /// <summary>The C# sources in the folder of the csproj, outside of <c>bin</c> and <c>obj</c>, relative to it and sorted.</summary>
    internal static IReadOnlyList<string> ListSources(string csprojPath)
    {
        string? rootDirectory = Path.GetDirectoryName(csprojPath);
        if (rootDirectory == null || !Directory.Exists(rootDirectory))
        {
            return Array.Empty<string>();
        }

        // On the path inside the project: a folder named bin or obj above it says nothing about its sources.
        string binSegment = Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar;
        string objSegment = Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar;

        var sources = new List<string>();
        foreach (var file in Directory.EnumerateFiles(rootDirectory, "*.cs", SearchOption.AllDirectories))
        {
            string source = Path.GetRelativePath(rootDirectory, file);
            string inProject = Path.DirectorySeparatorChar + source;
            if (!inProject.Contains(binSegment, StringComparison.OrdinalIgnoreCase)
                && !inProject.Contains(objSegment, StringComparison.OrdinalIgnoreCase))
            {
                sources.Add(source);
            }
        }

        sources.Sort(StringComparer.Ordinal);
        return sources;
    }

    /// <summary>
    /// Writes the sources an assembly was built from, as <see cref="ListSources"/> gave them before the build, in the folder of the
    /// editor in the project: nothing is added beside the assembly, which the game ships with.
    /// </summary>
    /// <param name="assemblyPath">The built assembly, or a copy of it: they have the same file name.</param>
    /// <param name="assemblyWriteTime">The date of the built assembly, which its copies keep: the list is only for that build.</param>
    internal static void WriteSourceList(string projectPath, string assemblyPath, DateTime assemblyWriteTime, IReadOnlyList<string> sources)
    {
        try
        {
            string listPath = GetSourceListPath(projectPath, assemblyPath);
            Directory.CreateDirectory(Path.GetDirectoryName(listPath)!);
            File.WriteAllLines(listPath, sources.Prepend(assemblyWriteTime.Ticks.ToString(CultureInfo.InvariantCulture)));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Logs.WriteWarning($"Could not write the source list of '{assemblyPath}', it will be built again: {exception.Message}");
        }
    }

    /// <summary>The sources the assembly at <paramref name="assemblyPath"/> was built from; null when no list was written for it.</summary>
    internal static IReadOnlyList<string>? ReadSourceList(string projectPath, string assemblyPath)
    {
        try
        {
            string listPath = GetSourceListPath(projectPath, assemblyPath);
            if (!File.Exists(listPath) || !File.Exists(assemblyPath))
            {
                return null;
            }

            string[] lines = File.ReadAllLines(listPath);
            string builtTime = File.GetLastWriteTimeUtc(assemblyPath).Ticks.ToString(CultureInfo.InvariantCulture);
            return lines.Length > 0 && lines[0] == builtTime ? lines[1..] : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static string GetSourceListPath(string projectPath, string assemblyPath)
        => Path.Combine(projectPath, ".casaeditor", "script-build", Path.GetFileNameWithoutExtension(assemblyPath) + ".sources.txt");

    /// <summary>
    /// Rebuilds the scripts and reloads the resulting assembly.
    /// <paramref name="prepareWorldsForReload"/> runs between a successful build and
    /// the assembly swap: it must drop every live script object (proxies of the edit
    /// world) so the old collectible context can be collected.
    /// Returns false when the build failed; the previous assembly stays loaded.
    /// </summary>
    public static bool TryRebuildAndReload(Action? prepareWorldsForReload)
    {
        if (PrepareBuild() is not { } request)
        {
            return false;
        }

        var result = Compile(request);
        if (!result.Success)
        {
            return false;
        }

        Load(request, result, prepareWorldsForReload);
        return true;
    }

    /// <summary>
    /// The first of the three steps of a rebuild: reads what the build needs from the open project. Null, with a warning,
    /// when the project has no csproj to build.
    /// </summary>
    public static ScriptBuildRequest? PrepareBuild()
    {
        if (!IsRebuildConfigured)
        {
            Logs.WriteWarning("No gameplay csproj is configured (GameplayCsprojName); nothing to build.");
            return null;
        }

        var dllName = GameSettings.ProjectSettings.GameplayDllName;
        var csprojPath = ResolveCsprojPath();
        return new ScriptBuildRequest(
            EngineEnvironment.ProjectPath,
            csprojPath,
            GetBuildOutputRoot(),
            string.IsNullOrWhiteSpace(dllName) ? null : dllName,
            // Listed before the build: a file added while it runs is not in the assembly.
            ListSources(csprojPath));
    }

    /// <summary>The second step, for any thread: it reads only the request, and writes only its own build folder.</summary>
    public static ScriptBuildResult Compile(ScriptBuildRequest request, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        return EditorScriptBuildService.Build(
            request.CsprojPath,
            request.OutputRoot,
            request.GameplayDllName == null ? null : Path.GetFileName(request.GameplayDllName),
            cancellation: cancellation);
    }

    /// <summary>The last step, on the thread of the editor, for a successful build: installs it and loads it.</summary>
    public static void Load(ScriptBuildRequest request, ScriptBuildResult result, Action? prepareWorldsForReload)
    {
        Record(request, result);
        prepareWorldsForReload?.Invoke();

        RefreshCanonicalGameplayDll(request, result.OutputAssemblyPath!);

        // Routed through the pluggable loader: in the editor this unloads the previous
        // collectible context and loads the fresh build (shadow-copied), then runs the
        // IPlugin initialization like any project open.
        GameSettings.AssemblyManager.Load(result.OutputAssemblyPath!);

        Logs.WriteInfo("Gameplay scripts reloaded.");
    }

    /// <summary>
    /// Builds the gameplay scripts and refreshes the canonical gameplay dll on disk, without
    /// loading the assembly into the running process. Used right after project creation, when
    /// the editor's shadow-copy <c>AssemblyManager.AssemblyLoader</c> is not guaranteed to be
    /// wired yet (and never is for callers outside a running <c>GameEditor</c>, e.g. tests or
    /// tooling): loading through the default <c>Assembly.LoadFile</c> loader would lock the
    /// canonical dll on disk. Fail-soft: returns false and logs on build failure, same as
    /// <see cref="TryRebuildAndReload"/>.
    /// </summary>
    public static bool TryBuildCanonicalDll()
    {
        if (PrepareBuild() is not { } request)
        {
            return false;
        }

        var result = Compile(request);
        if (!result.Success)
        {
            return false;
        }

        Record(request, result);
        RefreshCanonicalGameplayDll(request, result.OutputAssemblyPath!);

        Logs.WriteInfo("Gameplay scripts built (canonical dll refreshed, not loaded).");
        return true;
    }

    /// <summary>
    /// Deletes the build folders under <paramref name="outputRoot"/>, except the last successful one and the one of the loaded
    /// assembly. Only a folder named as <see cref="EditorScriptBuildService.Build"/> names it, and older than the last build, is
    /// touched: a later one may be the build of another editor, and so may one whose build still runs. A file in use is left, the
    /// rest of its folder is deleted.
    /// </summary>
    internal static void DeleteOldBuilds(string outputRoot, string lastBuildDirectory, string? loadedAssemblyPath)
    {
        try
        {
            if (!Directory.Exists(outputRoot))
            {
                return;
            }

            string lastName = Path.GetFileName(lastBuildDirectory);
            string? loadedDirectory = loadedAssemblyPath == null ? null : Path.GetDirectoryName(Path.GetFullPath(loadedAssemblyPath));
            foreach (string folder in Directory.GetDirectories(outputRoot))
            {
                string name = Path.GetFileName(folder);
                if (DateTime.TryParseExact(name, EditorScriptBuildService.BuildDirectoryNameFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out _)
                    && string.CompareOrdinal(name, lastName) < 0
                    && !string.Equals(Path.GetFullPath(folder), loadedDirectory, StringComparison.OrdinalIgnoreCase)
                    && !IsBuildRunning(folder))
                {
                    TryDeleteBuild(folder);
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Logs.WriteWarning($"Could not remove the old script builds: {exception.Message}");
        }
    }

    // The build holds its marker open. A marker nobody holds was left by a power cut: it does not keep its folder.
    private static bool IsBuildRunning(string folder)
    {
        string marker = Path.Combine(folder, EditorScriptBuildService.RunningMarkerName);
        try
        {
            if (!File.Exists(marker))
            {
                return false;
            }

            using var opened = new FileStream(marker, FileMode.Open, FileAccess.Read, FileShare.None);
            return false;
        }
        catch (FileNotFoundException)
        {
            // The build ended meanwhile.
            return false;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return true;
        }
    }

    private static void TryDeleteBuild(string folder)
    {
        try
        {
            Directory.Delete(folder, recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // In use: a later build will remove it.
        }
    }

    /// <summary>True when a source was changed, added, renamed or removed since the successful build of <paramref name="result"/> started.</summary>
    public static bool HaveSourcesChanged(ScriptBuildRequest request, ScriptBuildResult result)
        => HaveSourcesChanged(request.CsprojPath, request.Sources, File.GetLastWriteTimeUtc(result.OutputAssemblyPath!));

    private static void Record(ScriptBuildRequest request, ScriptBuildResult result)
    {
        WriteSourceList(request.ProjectPath, result.OutputAssemblyPath!, File.GetLastWriteTimeUtc(result.OutputAssemblyPath!), request.Sources);
        DeleteOldBuilds(request.OutputRoot, result.BuildDirectory, EditorScriptAssemblyService.LoadedSourcePath);
    }

    /// <summary>
    /// Copies the fresh build over the project's canonical gameplay dll (GameplayDllName).
    /// The canonical file is never locked (the editor loads shadow copies), so the next
    /// editor session and the standalone runtime pick up the rebuilt scripts, and the
    /// out-of-date detection stays accurate across sessions. Best effort.
    /// </summary>
    private static void RefreshCanonicalGameplayDll(ScriptBuildRequest request, string builtAssemblyPath)
    {
        string? dllName = request.GameplayDllName;
        if (dllName == null)
        {
            return;
        }

        try
        {
            string canonicalPath = Path.GetFullPath(Path.Combine(request.ProjectPath, dllName));
            if (string.Equals(canonicalPath, Path.GetFullPath(builtAssemblyPath), StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            File.Copy(builtAssemblyPath, canonicalPath, overwrite: true);

            string builtPdb = Path.ChangeExtension(builtAssemblyPath, ".pdb");
            if (File.Exists(builtPdb))
            {
                File.Copy(builtPdb, Path.ChangeExtension(canonicalPath, ".pdb"), overwrite: true);
            }

            Logs.WriteInfo($"Gameplay dll refreshed: {canonicalPath}");
        }
        catch (Exception ex)
        {
            Logs.WriteWarning($"Could not refresh the canonical gameplay dll: {ex.Message}");
        }
    }

    private static string ResolveCsprojPath()
        => Path.GetFullPath(Path.Combine(
            EngineEnvironment.ProjectPath,
            GameSettings.ProjectSettings.GameplayCsprojName));
}
