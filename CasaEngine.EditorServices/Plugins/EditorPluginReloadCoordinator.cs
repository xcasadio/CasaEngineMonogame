using CasaEngine.Core.Logging;
using CasaEngine.Engine.Plugins;
using CasaEngine.Framework.Configuration.Project;

namespace CasaEngine.EditorServices.Plugins;

/// <summary>
/// Rebuilds and reloads every plugin of a project together, since they share one load context (ADR-0406). A refusal or a failed
/// build changes nothing: the current plugins stay active.
/// </summary>
public sealed class EditorPluginReloadCoordinator
{
    private readonly PluginManager _manager;
    private readonly EditorPluginModuleLoader _loader;
    private readonly EditorPluginBuildService _buildService;
    private readonly List<Func<IReadOnlyList<string>>> _unsavedChecks = new();

    public EditorPluginReloadCoordinator(PluginManager manager, EditorPluginModuleLoader loader, EditorPluginBuildService? buildService = null)
    {
        _manager = manager ?? throw new ArgumentNullException(nameof(manager));
        _loader = loader ?? throw new ArgumentNullException(nameof(loader));
        _buildService = buildService ?? new EditorPluginBuildService();
    }

    /// <summary>
    /// Adds a check that names what a reload would lose, such as a modified document: any name refuses the reload. Every check is
    /// read before the build.
    /// </summary>
    public void AddUnsavedCheck(Func<IReadOnlyList<string>> findUnsaved)
    {
        ArgumentNullException.ThrowIfNull(findUnsaved);
        _unsavedChecks.Add(findUnsaved);
    }

    /// <summary>
    /// True when a module with a csproj does not run in its current version: not loaded, replaced on disk since, or older than its
    /// sources.
    /// </summary>
    public bool IsOutOfDate(ProjectSettings settings, string projectPath)
        => EditorPluginBuildService.FindModules(settings, projectPath).Any(_loader.IsOutOfDate);

    /// <summary>The plugins, and the gameplay assembly, that failed to load or to start: the game would run without them.</summary>
    public IReadOnlyList<PluginFailure> FindNotRunning() => _manager.Failures;

    /// <summary>To call at each frame: some frames after a reload, logs whether the old code left the memory.</summary>
    public void UpdateReleaseCheck() => _manager.UpdateReleaseCheck();

    /// <summary>
    /// Builds, then swaps the plugins. False when the reload was refused, did not build, or left a plugin that failed to load; in the
    /// last case the new code is in place and the next successful reload repairs the project.
    /// </summary>
    /// <param name="releaseEditor">
    /// Called after the build: the editor lets go of every object of the plugins (world, histories, editor modules). When it throws,
    /// it has released nothing: the reload is refused and the plugins go on.
    /// </param>
    /// <param name="restoreEditor">Called once the plugins are loaded, also when some failed: the editor recreates what it released.</param>
    /// <param name="reportRefusal">Receives the message for the author when the reload is refused.</param>
    public bool TryReload(ProjectSettings settings, string projectPath, Action releaseEditor, Action restoreEditor, Action<string>? reportRefusal = null)
    {
        if (PrepareReload(settings, projectPath, reportRefusal) is not { } modules)
        {
            return false;
        }

        return Load(Compile(modules, projectPath), settings, projectPath, releaseEditor, restoreEditor, reportRefusal);
    }

    /// <summary>
    /// The first of the three steps of a reload, on the thread of the editor: the modules to build. Null when the reload is
    /// refused, with the reason reported.
    /// </summary>
    public IReadOnlyList<PluginBuildModule>? PrepareReload(ProjectSettings settings, string projectPath, Action<string>? reportRefusal = null)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(projectPath);

        if (RefusedForUnsavedWork(reportRefusal))
        {
            return null;
        }

        try
        {
            var modules = EditorPluginBuildService.FindModules(settings, projectPath);
            EditorPluginBuildService.EnsureEnginePathProps(modules, AppContext.BaseDirectory);
            return modules;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            Refuse(exception.Message, reportRefusal);
            return null;
        }
    }

    /// <summary>The second step, for any thread: it builds and installs nothing.</summary>
    public PluginBuildResult Compile(IReadOnlyList<PluginBuildModule> modules, string projectPath, CancellationToken cancellation = default)
    {
        try
        {
            return _buildService.Build(modules, projectPath, cancellation);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            // The build could not even run: a full disk, a folder held by another program. It is told as a compiler not started.
            return new PluginBuildResult { Success = false, Errors = [exception.Message], CompilerNotStarted = true };
        }
    }

    /// <summary>The last step, on the thread of the editor: <see cref="TryReload"/> describes it.</summary>
    public bool Load(PluginBuildResult build, ProjectSettings settings, string projectPath, Action releaseEditor, Action restoreEditor,
        Action<string>? reportRefusal = null)
    {
        ArgumentNullException.ThrowIfNull(build);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(projectPath);
        ArgumentNullException.ThrowIfNull(releaseEditor);
        ArgumentNullException.ThrowIfNull(restoreEditor);

        if (!build.Success)
        {
            // A module that does not compile has its errors in the log; a compiler that did not start is told to the author.
            return build.CompilerNotStarted && Refuse(string.Join(" ", build.Errors), reportRefusal);
        }

        // Read again: something may have been modified while the modules were built.
        if (RefusedForUnsavedWork(reportRefusal))
        {
            build.Discard();
            return false;
        }

        try
        {
            releaseEditor();
        }
        catch (Exception exception)
        {
            build.Discard();
            return Refuse(exception.Message, reportRefusal);
        }

        try
        {
            // A context that stays alive is logged by the manager; the new code is loaded beside it.
            _manager.Unload();
            _loader.SetBuiltAssemblies(_buildService.Install(build));
            _manager.Load(settings, projectPath);
        }
        finally
        {
            restoreEditor();
        }

        var succeeded = _manager.Failures.Count == 0;
        Logs.WriteInfo(succeeded ? "Plugins reloaded." : "Plugins reloaded with failures.");
        return succeeded;
    }

    private bool RefusedForUnsavedWork(Action<string>? reportRefusal)
    {
        var unsaved = _unsavedChecks.SelectMany(check => check()).ToList();
        if (unsaved.Count == 0)
        {
            return false;
        }

        Refuse($"Save or undo first: {string.Join(", ", unsaved)}.", reportRefusal);
        return true;
    }

    // Always false, for the callers that refuse and return.
    private static bool Refuse(string reason, Action<string>? reportRefusal)
    {
        var message = $"The plugins are not reloaded. {reason}";
        Logs.WriteWarning(message);
        reportRefusal?.Invoke(message);
        return false;
    }
}
