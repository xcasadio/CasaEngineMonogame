#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using CasaEngine.Core.Logging;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.ViewportHandles;
using CasaEngine.Framework.Assets;

namespace CasaEngine.Editor.ViewportHandles;

/// <summary>A shared asset whose content differs from its file, edited through viewport handles.</summary>
public sealed record ModifiedSharedAsset(Guid AssetId, string Name);

/// <summary>
/// The shared assets edited through viewport handles since the last project save (ADR-0398), on the model of
/// <see cref="Controls.PendingGameModeEdits"/> (ADR-0077). An asset is changed in place and its file is written only with the
/// project save. Each entry holds a counted hold on the instance and its original content, so an abandon puts the content back
/// and a save skips an asset that went back to it. Used on the game thread only.
/// </summary>
public sealed class PendingSharedAssetEdits
{
    private sealed class Entry
    {
        public Entry(ViewportSharedAsset asset, IDisposable hold, IViewportHandleState original)
        {
            Asset = asset;
            Hold = hold;
            Original = original;
            LastCommitted = original;
        }

        public ViewportSharedAsset Asset { get; }

        public IDisposable Hold { get; }

        public IViewportHandleState Original { get; }

        /// <summary>The content after the last committed change, undo or redo; an open gesture is not in it.</summary>
        public IViewportHandleState LastCommitted { get; set; }

        public bool IsModified => !LastCommitted.ContentEquals(Original);
    }

    // In recording order, which is the order of GetModifiedAssets and of the writes. A few entries at most.
    private readonly List<Entry> _entries = new();

    public static PendingSharedAssetEdits Current { get; } = new();

    /// <summary>Internal for the tests, which need entries of their own; the editor uses <see cref="Current"/>.</summary>
    internal PendingSharedAssetEdits()
    {
    }

    /// <summary>The number of recorded assets, modified or not.</summary>
    public int Count => _entries.Count;

    public bool IsPending(Guid assetId) => Find(assetId) != null;

    /// <summary>True while a save would write an asset. An asset that left the project does not count until it is back.</summary>
    public bool HasUnsavedChanges
    {
        get
        {
            foreach (var entry in _entries)
            {
                if (entry.IsModified && !HasLeftTheProject(entry.Asset.AssetId))
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>
    /// Removed from the project (deleted, or its creation undone): there is nothing to write, and the pending change waits for
    /// the asset to come back.
    /// </summary>
    internal static bool HasLeftTheProject(Guid assetId) => AssetCatalog.Get(assetId) == null;

    /// <summary>
    /// Records the asset before its content changes (by a gesture, an undo or a redo): the first call takes a hold on the
    /// instance and keeps <paramref name="currentContent"/> as the original one; later calls do nothing.
    /// </summary>
    public void Record(ViewportSharedAsset asset, IViewportHandleState currentContent)
    {
        ArgumentNullException.ThrowIfNull(asset);
        ArgumentNullException.ThrowIfNull(currentContent);

        if (Find(asset.AssetId) == null)
        {
            _entries.Add(new Entry(asset, asset.Acquire(), currentContent));
        }
    }

    /// <summary>Notes the content of a recorded asset after a committed change, an undo or a redo.</summary>
    public void NoteCommitted(Guid assetId, IViewportHandleState content)
    {
        ArgumentNullException.ThrowIfNull(content);

        var entry = Find(assetId)
            ?? throw new InvalidOperationException($"The shared asset '{assetId}' changed without being recorded first.");
        entry.LastCommitted = content;
    }

    /// <summary>
    /// The assets whose last committed content differs from the original one, in recording order. An asset saved, back to its
    /// original content, only changed by a gesture still open, or removed from the project is not in the list.
    /// </summary>
    public IReadOnlyList<ModifiedSharedAsset> GetModifiedAssets()
    {
        var modified = new List<ModifiedSharedAsset>();
        foreach (var entry in _entries)
        {
            if (entry.IsModified && !HasLeftTheProject(entry.Asset.AssetId))
            {
                modified.Add(new ModifiedSharedAsset(entry.Asset.AssetId, entry.Asset.Name));
            }
        }

        return modified.AsReadOnly();
    }

    /// <summary>
    /// Writes every modified asset, then forgets the written and the unchanged ones. A failed write is logged and keeps its entry
    /// (hold and original content); the method then returns false. A modified asset that left the project is not written and
    /// keeps its entry, without failing. The caller cancels an open gesture first.
    /// </summary>
    public bool TrySaveAll(out string errorMessage)
    {
        var errors = new List<string>();

        foreach (var entry in _entries.ToArray())
        {
            if (entry.IsModified && HasLeftTheProject(entry.Asset.AssetId))
            {
                LogNotWritten(entry.Asset.Name, entry.Asset.AssetId);
                continue;
            }

            if (entry.IsModified && !TryWrite(entry, out var reason))
            {
                var message = $"Cannot save asset {entry.Asset.Name} ({entry.Asset.AssetId}): {reason}.";
                Logs.WriteWarning(message);
                errors.Add(message);
                continue;
            }

            Release(entry);
        }

        errorMessage = string.Join(" ", errors);
        return errors.Count == 0;
    }

    /// <summary>
    /// Forgets the assets whose content is the original one, with their hold and their states: a state that comes from a plugin
    /// would keep its assembly loaded. An asset removed from the project is forgotten too, its original content put back: the
    /// reload that calls this empties the histories, so nothing can bring it back.
    /// </summary>
    public void ReleaseUnmodified()
    {
        foreach (var entry in _entries.ToArray())
        {
            if (!entry.IsModified)
            {
                Release(entry);
            }
            else if (HasLeftTheProject(entry.Asset.AssetId))
            {
                // A state may come from a plugin: the reload that called this is past the point where it could be refused.
                try
                {
                    entry.Original.Restore();
                }
                catch (Exception exception)
                {
                    Logs.WriteError($"The original content of asset {entry.Asset.Name} ({entry.Asset.AssetId}) could not be put back: {exception}");
                }

                Release(entry);
            }
        }
    }

    /// <summary>
    /// Puts the original content of every modified asset back, releases the holds and forgets the assets. The caller cancels an
    /// open gesture first.
    /// </summary>
    public void DiscardAll()
    {
        foreach (var entry in _entries.ToArray())
        {
            try
            {
                if (entry.IsModified)
                {
                    entry.Original.Restore();
                }
            }
            finally
            {
                Release(entry);
            }
        }
    }

    /// <summary>Said at each save that leaves a change unwritten, for a pending change of an asset out of the project.</summary>
    internal static void LogNotWritten(string name, Guid assetId)
        => Logs.WriteInfo($"Asset {name} ({assetId}) is no longer in the project: its change was not written.");

    private static bool TryWrite(Entry entry, out string reason)
    {
        var fileName = AssetCatalog.Get(entry.Asset.AssetId)?.FileName;
        if (string.IsNullOrEmpty(fileName))
        {
            reason = "it is not in the asset catalog";
            return false;
        }

        try
        {
            EditorAssetWriterService.SaveAsset(fileName, entry.Asset.Asset, EditorAssetSaveSource.WorldInspector);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            reason = exception.Message;
            return false;
        }

        reason = string.Empty;
        return true;
    }

    private Entry? Find(Guid assetId)
    {
        foreach (var entry in _entries)
        {
            if (entry.Asset.AssetId == assetId)
            {
                return entry;
            }
        }

        return null;
    }

    private void Release(Entry entry)
    {
        _entries.Remove(entry);
        entry.Hold.Dispose();
    }
}
