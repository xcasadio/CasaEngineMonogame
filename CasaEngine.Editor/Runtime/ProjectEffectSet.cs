using System;
using System.Collections.Generic;
using System.IO;
using CasaEngine.Core.Logging;
using CasaEngine.Framework.Assets;
using CasaEngine.Shaders;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Editor.Runtime;

/// <summary>
/// The effects a project catalogues as their <c>.fx</c> source (ADR-0297), with the logic of
/// <see cref="EditorProjectEffectService"/> that needs no window: compiling a stale effect, finding the effects a changed file
/// belongs to, and swapping the shared instance after a compilation. For each effect it holds a handle on the last good
/// instance (decision D6b): while that handle is held, <see cref="AssetContentManager.CollectUnreferenced"/> keeps the instance
/// and <see cref="AssetContentManager.Acquire{T}(Guid)"/> returns it without reading the derived file again, so a failed
/// compilation leaves the editor's game with the last good effect.
/// <para/>
/// <see cref="Compile"/> only reads and writes files and may run on any thread; every other member runs on the game thread.
/// </summary>
internal sealed class ProjectEffectSet : IDisposable
{
    internal sealed class Entry
    {
        public Entry(Guid id, string sourceRelativePath)
        {
            Id = id;
            SourceRelativePath = sourceRelativePath;
        }

        public Guid Id { get; }

        /// <summary>The source, relative to the project root, with <c>/</c> as separator.</summary>
        public string SourceRelativePath { get; }

        /// <summary>The sources recorded by the last derived file: the source itself, then its includes.</summary>
        public IReadOnlyList<string> Sources { get; set; } = Array.Empty<string>();

        /// <summary>The includes read from the source when its last compilation failed: it may never have had a derived file.</summary>
        public IReadOnlyList<string> FailedIncludes { get; set; } = Array.Empty<string>();

        /// <summary>The hold on the last good instance (D6b), or null while none was ever loaded.</summary>
        public AssetHandle<Effect> LastGood { get; set; }

        /// <summary>The save the last compilation read, for <see cref="ShaderCompileLog"/>.</summary>
        public long CompiledSaveStamp { get; set; }
    }

    private readonly AssetContentManager _assetContentManager;
    private readonly List<Entry> _entries = new();
    private readonly Action<LogVerbosity, string> _report;
    private readonly ShaderCompileLog _compileLog = new();

    public ProjectEffectSet(
        AssetContentManager assetContentManager,
        string projectRoot,
        IEnumerable<AssetInfo> catalogue,
        Action<LogVerbosity, string> report,
        TargetPlatform platform = TargetPlatform.DesktopGL)
    {
        ArgumentNullException.ThrowIfNull(assetContentManager);
        ArgumentException.ThrowIfNullOrWhiteSpace(projectRoot);
        ArgumentNullException.ThrowIfNull(catalogue);

        _assetContentManager = assetContentManager;
        _report = report ?? ((_, _) => { });
        ProjectRoot = Path.GetFullPath(projectRoot);
        Platform = platform;

        foreach (AssetInfo assetInfo in catalogue)
        {
            if (TryGetSourcePath(assetInfo, out string relative))
            {
                _entries.Add(new Entry(assetInfo.Id, relative));
            }
        }
    }

    public string ProjectRoot { get; }

    public TargetPlatform Platform { get; }

    public IReadOnlyList<Entry> Entries => _entries;

    /// <summary>True for a catalogue entry whose file is an effect source (<c>.fx</c>).</summary>
    public static bool IsSourceEffect(AssetInfo assetInfo)
    {
        return assetInfo != null
            && !string.IsNullOrWhiteSpace(assetInfo.FileName)
            && string.Equals(Path.GetExtension(assetInfo.FileName), ".fx", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Follows the catalog of the open project: drops the effects it no longer lists under the same file, giving their hold
    /// back, and adds to <paramref name="added"/> those it now lists.
    /// </summary>
    public void Synchronize(IEnumerable<AssetInfo> catalogue, List<Entry> added)
    {
        ArgumentNullException.ThrowIfNull(catalogue);
        ArgumentNullException.ThrowIfNull(added);

        var listed = new Dictionary<Guid, string>();
        foreach (AssetInfo assetInfo in catalogue)
        {
            if (TryGetSourcePath(assetInfo, out string relative))
            {
                listed[assetInfo.Id] = relative;
            }
        }

        for (int i = _entries.Count - 1; i >= 0; i--)
        {
            Entry entry = _entries[i];
            if (listed.TryGetValue(entry.Id, out string path)
                && string.Equals(path, entry.SourceRelativePath, StringComparison.OrdinalIgnoreCase))
            {
                listed.Remove(entry.Id);
                continue;
            }

            entry.LastGood?.Dispose();
            entry.LastGood = null;
            _entries.RemoveAt(i);
        }

        foreach (var pair in listed)
        {
            var entry = new Entry(pair.Key, pair.Value);
            _entries.Add(entry);
            added.Add(entry);
        }
    }

    public bool Contains(Entry entry) => _entries.Contains(entry);

    private bool TryGetSourcePath(AssetInfo assetInfo, out string relative)
    {
        relative = null;
        if (!IsSourceEffect(assetInfo))
        {
            return false;
        }

        try
        {
            relative = ProjectEffectCache.NormalizeRelativePath(assetInfo.FileName);
            return true;
        }
        catch (ArgumentException ex)
        {
            _report(LogVerbosity.Warning, $"[Editor] Source effect '{assetInfo.Name}' skipped: {ex.Message}");
            return false;
        }
    }

    /// <summary>
    /// When the project opens: compiles every effect whose derived file is missing or stale and swaps it in as
    /// <see cref="Apply"/> does, and takes the hold on the last good instance of every other effect that loads. An effect that
    /// neither compiles nor loads is reported and left without a hold.
    /// </summary>
    public void CompileStaleAndAcquire()
    {
        for (int i = 0; i < _entries.Count; i++)
        {
            Entry entry = _entries[i];
            if (!ProjectEffectCache.IsUpToDate(ProjectRoot, entry.SourceRelativePath, Platform))
            {
                // A compiled effect replaces any instance an earlier project session left in memory under the same id.
                if (Apply(entry, Compile(entry)))
                {
                    continue;
                }
            }
            else
            {
                _report(LogVerbosity.Info, $"[Editor] Source effect '{entry.SourceRelativePath}' is up to date.");
            }

            entry.Sources = ProjectEffectCache.ReadSources(ProjectRoot, entry.SourceRelativePath);

            try
            {
                entry.LastGood ??= _assetContentManager.Acquire<Effect>(entry.Id);
            }
            catch (InvalidOperationException ex)
            {
                _report(LogVerbosity.Error, $"[Editor] Source effect '{entry.SourceRelativePath}' could not be loaded: {ex.Message}");
            }
        }
    }

    /// <summary>Compiles the effect into its derived file. Touches no engine state: any thread.</summary>
    public ProjectEffectCompileResult Compile(Entry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        // Taken before the compilation reads the files: a save that comes during it is another save.
        entry.CompiledSaveStamp = SaveStamp(entry);
        return ProjectEffectCache.Compile(ProjectRoot, entry.SourceRelativePath, Platform);
    }

    /// <summary>
    /// After <see cref="Compile"/>, on the game thread. On success: reads the new derived file, replaces the shared instance
    /// so the next acquisition gets it, and moves the hold on the last good instance to it. On failure: reports the
    /// diagnostics; the derived file on disk is the previous one and the hold is unchanged.
    /// </summary>
    /// <returns>True when the shared instance was replaced.</returns>
    public bool Apply(Entry entry, ProjectEffectCompileResult result)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(result);

        Report(entry, result);
        if (!result.Succeeded)
        {
            return false;
        }

        entry.Sources = result.Sources;

        Effect effect;
        try
        {
            effect = _assetContentManager.LoadCopy<Effect>(entry.Id);
        }
        catch (InvalidOperationException ex)
        {
            _report(LogVerbosity.Error, $"[Editor] Source effect '{entry.SourceRelativePath}' compiled but could not be loaded: {ex.Message}");
            Failed(entry, ex.Message);
            return false;
        }

        _assetContentManager.Replace(entry.Id, effect);
        AssetHandle<Effect> previous = entry.LastGood;
        entry.LastGood = _assetContentManager.Acquire<Effect>(entry.Id);
        previous?.Dispose();
        _compileLog.Succeeded(entry.SourceRelativePath);

        _report(LogVerbosity.Info, $"[Editor] Source effect '{entry.SourceRelativePath}' replaced: it is drawn from the next frame; a handle held elsewhere keeps the old code.");
        return true;
    }

    /// <summary>
    /// Adds to <paramref name="affected"/> the effects whose source is <paramref name="changedRelativePath"/>, or whose last
    /// derived file lists it as an include, or whose source included it when its last compilation failed.
    /// </summary>
    public void CollectAffected(string changedRelativePath, List<Entry> affected)
    {
        ArgumentNullException.ThrowIfNull(affected);
        if (string.IsNullOrWhiteSpace(changedRelativePath))
        {
            return;
        }

        string changed = changedRelativePath.Replace('\\', '/');
        for (int i = 0; i < _entries.Count; i++)
        {
            Entry entry = _entries[i];
            if (affected.Contains(entry))
            {
                continue;
            }

            if (string.Equals(entry.SourceRelativePath, changed, StringComparison.OrdinalIgnoreCase) || Lists(entry.Sources, changed)
                || Lists(entry.FailedIncludes, changed))
            {
                affected.Add(entry);
            }
        }
    }

    /// <summary>Gives back every hold on a last good instance.</summary>
    public void Dispose()
    {
        for (int i = 0; i < _entries.Count; i++)
        {
            _entries[i].LastGood?.Dispose();
            _entries[i].LastGood = null;
        }
    }

    /// <summary>A compilation that threw instead of returning diagnostics.</summary>
    public void ReportCompilationError(Entry entry, Exception error)
    {
        _report(LogVerbosity.Error, $"[Editor] Source effect '{entry.SourceRelativePath}' could not be compiled: {error.Message}");
        Failed(entry, error.Message);
    }

    private void Failed(Entry entry, string output)
    {
        entry.FailedIncludes = ReadIncludes(entry);

        // Stamped with the includes just read too, so that saving one of them is another save.
        entry.CompiledSaveStamp = Math.Max(entry.CompiledSaveStamp, SaveStamp(entry));
        _compileLog.Failed(entry.SourceRelativePath, entry.CompiledSaveStamp, output, entry.LastGood != null);
    }

    private IReadOnlyList<string> ReadIncludes(Entry entry)
    {
        try
        {
            return new ShaderDependencyIndex(ProjectRoot, Array.Empty<string>()).GetDependencies(entry.SourceRelativePath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return entry.FailedIncludes;
        }
    }

    private long SaveStamp(Entry entry)
    {
        long stamp = ShaderCompileLog.SaveStamp(new[] { Path.Combine(ProjectRoot, entry.SourceRelativePath) });
        for (int i = 0; i < entry.Sources.Count; i++)
        {
            stamp = Math.Max(stamp, ShaderCompileLog.SaveStamp(new[] { Path.Combine(ProjectRoot, entry.Sources[i]) }));
        }

        for (int i = 0; i < entry.FailedIncludes.Count; i++)
        {
            stamp = Math.Max(stamp, ShaderCompileLog.SaveStamp(new[] { Path.Combine(ProjectRoot, entry.FailedIncludes[i]) }));
        }

        return stamp;
    }

    private void Report(Entry entry, ProjectEffectCompileResult result)
    {
        if (result.Succeeded)
        {
            entry.FailedIncludes = Array.Empty<string>();
            _report(LogVerbosity.Info, $"[Editor] Source effect '{entry.SourceRelativePath}' compiled to '{result.CachePath}'.");
            if (!string.IsNullOrWhiteSpace(result.Logs))
            {
                _report(LogVerbosity.Warning, $"[Editor] Shader compiler diagnostics for '{entry.SourceRelativePath}': {result.Logs}");
            }

            for (int i = 0; i < result.IgnoredDependencies.Count; i++)
            {
                _report(LogVerbosity.Warning,
                    $"[Editor] Source effect '{entry.SourceRelativePath}' includes '{result.IgnoredDependencies[i]}', outside the project: a change to it does not make the effect stale.");
            }

            return;
        }

        _report(LogVerbosity.Error, $"[Editor] Source effect '{entry.SourceRelativePath}' failed to compile; the previous derived file is kept: {result.Logs}");
        Failed(entry, result.Logs);
    }

    private static bool Lists(IReadOnlyList<string> sources, string path)
    {
        for (int i = 0; i < sources.Count; i++)
        {
            if (string.Equals(sources[i], path, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
