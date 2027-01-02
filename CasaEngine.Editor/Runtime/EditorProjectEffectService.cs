using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using CasaEngine.Core.Logging;
using CasaEngine.Editor.Log;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Configuration;
using CasaEngine.Framework.Assets;
using CasaEngine.Shaders;

namespace CasaEngine.Editor.Runtime;

/// <summary>
/// Compiles and hot-reloads the effects a project catalogues as their <c>.fx</c> source (ADR-0297, decisions D6 and D6b).
/// <list type="bullet">
/// <item><description>When a project is presented (<see cref="Reconfigure"/>): compiles every catalogued <c>.fx</c> whose
/// derived file under <c>.cache/effects/</c> is missing or stale, and holds the last good instance of each.</description></item>
/// <item><description>Watches the <c>.fx</c> and <c>.fxh</c> files under the project root (except <c>.cache/</c>,
/// <c>.casaeditor/</c>, <c>bin/</c> and <c>obj/</c>). A change compiles again, off the game thread, the effects it touches
/// directly or through an include listed in their derived file.</description></item>
/// <item><description><see cref="ProcessPendingChanges"/>, called once per editor frame on the game thread, applies the
/// finished compilations: the shared instance of the editor's game is replaced, so the next acquisition (in editing or in
/// Play, which share the editor runtime's <see cref="AssetContentManager"/>) gets the new effect. The mesh renderers draw the new one
/// from the next frame (ADR-0512); another handle already held keeps the old one (ADR-0037). A failure goes to the editor diagnostics and, once per save, to the Logs tab; the hold on the last good instance stays.</description></item>
/// <item><description>Follows the catalog: an effect added to it is compiled, one removed from it gives its hold back.</description></item>
/// <item><description>Watches the <c>.matdef</c> files too: a catalogued one that changed, or that was just added, is handed
/// to the callback given to the constructor, on the game thread.</description></item>
/// </list>
/// </summary>
internal sealed class EditorProjectEffectService : IDisposable
{
    private static readonly string[] ExcludedTopFolders = { ProjectEffectCache.CacheDirectoryName, ".casaeditor", "bin", "obj" };

    private readonly Func<AssetContentManager> _assetContentManagerProvider;
    private readonly object _syncRoot = new();
    private readonly HashSet<string> _pendingChangedRelativePaths = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<CompletedCompilation> _completed = new();
    private readonly HashSet<ProjectEffectSet.Entry> _compiling = new();
    private readonly HashSet<ProjectEffectSet.Entry> _changedWhileCompiling = new();
    private readonly List<ProjectEffectSet.Entry> _affected = new();
    private readonly Action<Guid> _materialDefinitionChanged;
    private readonly HashSet<Guid> _addedDefinitions = new();
    private bool _catalogChanged;
    private ProjectEffectSet _effects;
    private FileSystemWatcher _watcher;
    private string _projectRoot;
    private int _generation;

    private readonly struct CompletedCompilation
    {
        public CompletedCompilation(int generation, ProjectEffectSet.Entry entry, ProjectEffectCompileResult result, Exception error)
        {
            Generation = generation;
            Entry = entry;
            Result = result;
            Error = error;
        }

        public int Generation { get; }

        public ProjectEffectSet.Entry Entry { get; }

        public ProjectEffectCompileResult Result { get; }

        public Exception Error { get; }
    }

    public EditorProjectEffectService(Func<AssetContentManager> assetContentManagerProvider, Action<Guid> materialDefinitionChanged)
    {
        _materialDefinitionChanged = materialDefinitionChanged ?? throw new ArgumentNullException(nameof(materialDefinitionChanged));
        _assetContentManagerProvider = assetContentManagerProvider ?? throw new ArgumentNullException(nameof(assetContentManagerProvider));
    }

    /// <summary>
    /// For the project just presented: releases what the previous project held, compiles the stale source effects, takes
    /// the holds on the last good instances and starts watching the project's effect files. On the game thread.
    /// </summary>
    public void Reconfigure()
    {
        Shutdown();

        AssetContentManager assetContentManager = _assetContentManagerProvider();
        string projectRoot = assetContentManager?.ProjectRootPath;
        if (assetContentManager?.GraphicsDevice == null || string.IsNullOrWhiteSpace(projectRoot) || !Directory.Exists(projectRoot))
        {
            EditorDiagnosticsBuffer.Append(LogVerbosity.Info, "[Editor] Source effects disabled: no project root or no graphics device.");
            return;
        }

        _projectRoot = Path.GetFullPath(projectRoot);
        _effects = new ProjectEffectSet(assetContentManager, _projectRoot, AssetCatalog.AssetInfos, EditorDiagnosticsBuffer.Append);
        _effects.CompileStaleAndAcquire();
        EditorAssetCatalogService.AssetAdded += OnAssetAdded;
        EditorAssetCatalogService.AssetRemoved += OnAssetRemoved;

        _watcher = new FileSystemWatcher(_projectRoot)
        {
            IncludeSubdirectories = true,
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.CreationTime,
            Filter = "*.*",
            EnableRaisingEvents = true,
        };
        _watcher.Changed += OnWatcherChanged;
        _watcher.Created += OnWatcherChanged;
        _watcher.Deleted += OnWatcherChanged;
        _watcher.Renamed += OnWatcherRenamed;
        _watcher.Error += OnWatcherError;

        EditorDiagnosticsBuffer.Append(LogVerbosity.Info,
            $"[Editor] Source effects watching='{_projectRoot}' effects={_effects.Entries.Count} targetPlatform={_effects.Platform}");
    }

    /// <summary>
    /// Applies the compilations that finished since the last call, then starts the ones the watched changes call for. Once
    /// per editor frame, on the game thread.
    /// </summary>
    public void ProcessPendingChanges()
    {
        if (_effects == null)
        {
            return;
        }

        ApplyCompletedCompilations();

        string[] changedRelativePaths = DrainPendingChangedRelativePaths();
        Guid[] addedDefinitions = DrainCatalogChanges(out bool catalogChanged);
        if (changedRelativePaths.Length == 0 && !catalogChanged)
        {
            return;
        }

        _affected.Clear();

        // A moved or deleted source changes its file before or without a catalog event: the set follows both.
        _effects.Synchronize(AssetCatalog.AssetInfos, _affected);
        for (int i = 0; i < changedRelativePaths.Length; i++)
        {
            if (IsMaterialDefinitionFile(changedRelativePaths[i]))
            {
                if (TryFindDefinition(changedRelativePaths[i], out Guid definitionId))
                {
                    _materialDefinitionChanged(definitionId);
                }
            }
            else
            {
                _effects.CollectAffected(changedRelativePaths[i], _affected);
            }
        }

        for (int i = 0; i < addedDefinitions.Length; i++)
        {
            _materialDefinitionChanged(addedDefinitions[i]);
        }

        for (int i = 0; i < _affected.Count; i++)
        {
            StartCompilation(_affected[i]);
        }

        _affected.Clear();
    }

    /// <summary>Stops watching and gives back every hold of the current project. Called when a project closes.</summary>
    public void Shutdown()
    {
        EditorAssetCatalogService.AssetAdded -= OnAssetAdded;
        EditorAssetCatalogService.AssetRemoved -= OnAssetRemoved;
        DisposeWatcher();

        lock (_syncRoot)
        {
            // Compilations still running belong to the previous generation: their results are dropped.
            _generation++;
            _pendingChangedRelativePaths.Clear();
            _completed.Clear();
            _addedDefinitions.Clear();
            _catalogChanged = false;
        }

        _compiling.Clear();
        _changedWhileCompiling.Clear();
        _effects?.Dispose();
        _effects = null;
        _projectRoot = null;
    }

    public void Dispose()
    {
        Shutdown();
    }

    private void StartCompilation(ProjectEffectSet.Entry entry)
    {
        if (!_compiling.Add(entry))
        {
            // The running compilation may have read the file before this change: compile again once it is done.
            _changedWhileCompiling.Add(entry);
            return;
        }

        ProjectEffectSet effects = _effects;
        int generation;
        lock (_syncRoot)
        {
            generation = _generation;
        }

        EditorDiagnosticsBuffer.Append(LogVerbosity.Info, $"[Editor] Source effect '{entry.SourceRelativePath}' changed: compiling.");
        Task.Run(() =>
        {
            ProjectEffectCompileResult result = null;
            Exception error = null;
            try
            {
                result = effects.Compile(entry);
            }
            catch (Exception ex)
            {
                error = ex;
            }

            lock (_syncRoot)
            {
                _completed.Add(new CompletedCompilation(generation, entry, result, error));
            }
        });
    }

    private void ApplyCompletedCompilations()
    {
        CompletedCompilation[] completed;
        int generation;
        lock (_syncRoot)
        {
            if (_completed.Count == 0)
            {
                return;
            }

            completed = _completed.ToArray();
            _completed.Clear();
            generation = _generation;
        }

        for (int i = 0; i < completed.Length; i++)
        {
            CompletedCompilation compilation = completed[i];
            if (compilation.Generation != generation)
            {
                continue;
            }

            _compiling.Remove(compilation.Entry);

            // Removed from the project while it was compiling.
            if (!_effects.Contains(compilation.Entry))
            {
                _changedWhileCompiling.Remove(compilation.Entry);
                continue;
            }

            if (compilation.Error != null)
            {
                _effects.ReportCompilationError(compilation.Entry, compilation.Error);
            }
            else
            {
                _effects.Apply(compilation.Entry, compilation.Result);
            }

            if (_changedWhileCompiling.Remove(compilation.Entry))
            {
                StartCompilation(compilation.Entry);
            }
        }
    }

    private void OnAssetAdded(object sender, AssetInfo assetInfo)
    {
        lock (_syncRoot)
        {
            _catalogChanged = true;
            if (IsMaterialDefinitionFile(assetInfo.FileName))
            {
                _addedDefinitions.Add(assetInfo.Id);
            }
        }
    }

    private void OnAssetRemoved(object sender, AssetInfo assetInfo)
    {
        lock (_syncRoot)
        {
            _catalogChanged = true;
        }
    }

    private Guid[] DrainCatalogChanges(out bool catalogChanged)
    {
        lock (_syncRoot)
        {
            catalogChanged = _catalogChanged;
            _catalogChanged = false;
            if (_addedDefinitions.Count == 0)
            {
                return Array.Empty<Guid>();
            }

            var added = new Guid[_addedDefinitions.Count];
            _addedDefinitions.CopyTo(added);
            _addedDefinitions.Clear();
            return added;
        }
    }

    private static bool TryFindDefinition(string relativePath, out Guid definitionId)
    {
        foreach (AssetInfo assetInfo in AssetCatalog.AssetInfos)
        {
            if (string.Equals(assetInfo.FileName.Replace('\\', '/'), relativePath, StringComparison.OrdinalIgnoreCase))
            {
                definitionId = assetInfo.Id;
                return true;
            }
        }

        definitionId = Guid.Empty;
        return false;
    }

    private void OnWatcherChanged(object sender, FileSystemEventArgs e)
        => QueueChangedFile(e.FullPath);

    private void OnWatcherRenamed(object sender, RenamedEventArgs e)
    {
        QueueChangedFile(e.OldFullPath);
        QueueChangedFile(e.FullPath);
    }

    private void OnWatcherError(object sender, ErrorEventArgs e)
    {
        EditorDiagnosticsBuffer.Append(LogVerbosity.Warning,
            $"[Editor] Source effect watcher encountered an error: {e.GetException()?.Message ?? "unknown error"}");
    }

    private void QueueChangedFile(string fullPath)
    {
        string projectRoot = _projectRoot;
        if (projectRoot == null || string.IsNullOrWhiteSpace(fullPath)
            || !(IsWatchedEffectFile(fullPath) || IsMaterialDefinitionFile(fullPath)))
        {
            return;
        }

        string relativePath = Path.GetRelativePath(projectRoot, Path.GetFullPath(fullPath)).Replace('\\', '/');
        if (relativePath.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(relativePath) || IsUnderExcludedFolder(relativePath))
        {
            return;
        }

        lock (_syncRoot)
        {
            _pendingChangedRelativePaths.Add(relativePath);
        }
    }

    private string[] DrainPendingChangedRelativePaths()
    {
        lock (_syncRoot)
        {
            if (_pendingChangedRelativePaths.Count == 0)
            {
                return Array.Empty<string>();
            }

            var changedPaths = new string[_pendingChangedRelativePaths.Count];
            _pendingChangedRelativePaths.CopyTo(changedPaths);
            _pendingChangedRelativePaths.Clear();
            return changedPaths;
        }
    }

    private void DisposeWatcher()
    {
        if (_watcher == null)
        {
            return;
        }

        _watcher.EnableRaisingEvents = false;
        _watcher.Changed -= OnWatcherChanged;
        _watcher.Created -= OnWatcherChanged;
        _watcher.Deleted -= OnWatcherChanged;
        _watcher.Renamed -= OnWatcherRenamed;
        _watcher.Error -= OnWatcherError;
        _watcher.Dispose();
        _watcher = null;
    }

    internal static bool IsWatchedEffectFile(string path)
    {
        string extension = Path.GetExtension(path);
        return string.Equals(extension, ".fx", StringComparison.OrdinalIgnoreCase)
            || string.Equals(extension, ".fxh", StringComparison.OrdinalIgnoreCase);
    }

    internal static bool IsMaterialDefinitionFile(string path)
        => string.Equals(Path.GetExtension(path), Constants.FileNameExtensions.MaterialDefinition, StringComparison.OrdinalIgnoreCase);

    internal static bool IsUnderExcludedFolder(string relativePath)
    {
        int separator = relativePath.IndexOf('/');
        if (separator <= 0)
        {
            return false;
        }

        string topFolder = relativePath.Substring(0, separator);
        for (int i = 0; i < ExcludedTopFolders.Length; i++)
        {
            if (string.Equals(topFolder, ExcludedTopFolders[i], StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
