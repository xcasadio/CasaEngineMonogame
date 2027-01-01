using CasaEngine.EditorServices.Scripting;
using CasaEngine.Framework.Configuration.Project;

namespace CasaEngine.EditorServices.Plugins;

/// <summary>
/// The reload of the plugins as the editor runs it in the background: the modules, read on its thread, are built on another
/// one, then loaded on its own.
/// </summary>
public sealed class PluginReloadWork : ScriptBuildWork
{
    private readonly EditorPluginReloadCoordinator _coordinator;
    private readonly IReadOnlyList<PluginBuildModule> _modules;
    private readonly ProjectSettings _settings;
    private readonly string _projectPath;
    private readonly Action _releaseEditor;
    private readonly Action _restoreEditor;
    private readonly Func<bool> _showWorld;
    private readonly Action<string>? _reportRefusal;
    private PluginBuildResult? _build;

    /// <param name="modules">As <see cref="EditorPluginReloadCoordinator.PrepareReload"/> gave them.</param>
    /// <param name="showWorld">Called after the load; false when the world could not be shown again.</param>
    /// <remarks>The other parameters are those of <see cref="EditorPluginReloadCoordinator.TryReload"/>.</remarks>
    public PluginReloadWork(EditorPluginReloadCoordinator coordinator, IReadOnlyList<PluginBuildModule> modules, ProjectSettings settings,
        string projectPath, Action releaseEditor, Action restoreEditor, Func<bool> showWorld, Action<string>? reportRefusal = null)
    {
        _coordinator = coordinator;
        _modules = modules;
        _settings = settings;
        _projectPath = projectPath;
        _releaseEditor = releaseEditor;
        _restoreEditor = restoreEditor;
        _showWorld = showWorld;
        _reportRefusal = reportRefusal;
    }

    public override void Compile(CancellationToken cancellation) => _build = _coordinator.Compile(_modules, _projectPath, cancellation);

    public override bool HasSourcesChanged()
        => _build is { Success: true }
           && _build.Outputs.Any(output => EditorScriptReloadCoordinator.HaveSourcesChanged(
               output.Module.CsprojPath, _build.Sources[output.Module], File.GetLastWriteTimeUtc(output.BuiltAssemblyPath)));

    public override bool Load()
    {
        var reloaded = _coordinator.Load(_build!, _settings, _projectPath, _releaseEditor, _restoreEditor, _reportRefusal);
        // A plugin that does not run is named by the check made before Play.
        return _showWorld() && (reloaded || _coordinator.FindNotRunning().Count > 0);
    }

    public override void Discard() => _build?.Discard();
}
