using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CasaEngine.Core.Logging;
using CasaEngine.Editor.ViewportHandles;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Gameplay;

namespace CasaEngine.Editor.Controls;

/// <summary>
/// The gameplay modes whose class was edited, and the game modes whose default pawn was edited from the world inspector since the last project save (ADR-0077).
/// A game mode is shared by every world that uses it, so the edit lands on the shared <see cref="PlayerStartupSettings"/>
/// instance and its <c>.gameMode</c> file is written only with the project save. Each entry holds a counted handle on the
/// instance (ADR-0037), so a world reloaded meanwhile finds the same modified instance, and remembers the pawn the mode had
/// when it was first recorded, so an abandon puts it back and a save skips a mode whose pawn went back to it.
/// </summary>
public sealed class PendingGameModeEdits
{
    private sealed class Entry
    {
        public Entry(AssetHandle<PlayerStartupSettings> handle, Guid originalPawn)
        {
            Handle = handle;
            OriginalPawn = originalPawn;
        }

        public AssetHandle<PlayerStartupSettings> Handle { get; }

        public Guid OriginalPawn { get; }
    }

    private sealed record GameplayModeEntry(AssetHandle<GameplayModeAsset> Handle, string OriginalClass);

    private readonly Dictionary<Guid, Entry> _entries = new();
    private readonly Dictionary<Guid, GameplayModeEntry> _gameplayModes = new();

    /// <summary>The number of recorded game modes and gameplay modes.</summary>
    public int Count => _entries.Count + _gameplayModes.Count;

    public bool IsPending(Guid gameModeAssetId) => _entries.ContainsKey(gameModeAssetId) || _gameplayModes.ContainsKey(gameModeAssetId);

    /// <summary>True while a save would write a mode. A mode that left the project does not count until it is back.</summary>
    public bool HasUnsavedChanges
    {
        get
        {
            foreach (var (modeId, entry) in _entries)
            {
                if (entry.Handle.Asset.DefaultPawnAssetId != entry.OriginalPawn && !PendingSharedAssetEdits.HasLeftTheProject(modeId))
                {
                    return true;
                }
            }

            foreach (var (modeId, entry) in _gameplayModes)
            {
                if (entry.Handle.Asset.ModeClassName != entry.OriginalClass && !PendingSharedAssetEdits.HasLeftTheProject(modeId))
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>The shared instance of a gameplay mode, without recording it.</summary>
    public static GameplayModeAsset ReadGameplayMode(AssetContentManager assetContentManager, Guid gameplayModeAssetId)
    {
        using var handle = assetContentManager.Acquire<GameplayModeAsset>(gameplayModeAssetId);
        return handle.Asset;
    }

    /// <summary>As <see cref="Record"/>, for a gameplay mode before its class changes; returns the instance to change.</summary>
    public GameplayModeAsset RecordGameplayMode(AssetContentManager assetContentManager, Guid gameplayModeAssetId)
    {
        ArgumentNullException.ThrowIfNull(assetContentManager);

        if (!_gameplayModes.TryGetValue(gameplayModeAssetId, out var entry))
        {
            var handle = assetContentManager.Acquire<GameplayModeAsset>(gameplayModeAssetId);
            entry = new GameplayModeEntry(handle, handle.Asset.ModeClassName);
            _gameplayModes[gameplayModeAssetId] = entry;
        }

        return entry.Handle.Asset;
    }

    /// <summary>
    /// Records the mode before its pawn changes (by a command or by its undo): the first call acquires the handle and keeps the
    /// current pawn as the original one; later calls do nothing.
    /// </summary>
    public void Record(AssetContentManager assetContentManager, Guid gameModeAssetId)
    {
        ArgumentNullException.ThrowIfNull(assetContentManager);

        if (_entries.ContainsKey(gameModeAssetId))
        {
            return;
        }

        var handle = assetContentManager.Acquire<PlayerStartupSettings>(gameModeAssetId);
        _entries[gameModeAssetId] = new Entry(handle, handle.Asset.DefaultPawnAssetId);
    }

    /// <summary>
    /// Writes every mode whose pawn differs from its original one, then releases the written and the unchanged entries.
    /// A failed write is logged and keeps its entry (handle and original pawn); the method then returns false. An asset that
    /// left the project is not written and keeps its entry, without failing.
    /// </summary>
    public bool TrySaveAll(out string errorMessage)
    {
        var errors = new List<string>();

        foreach (var (modeId, entry) in _entries.ToArray())
        {
            var settings = entry.Handle.Asset;
            bool changed = settings.DefaultPawnAssetId != entry.OriginalPawn;
            if (changed && PendingSharedAssetEdits.HasLeftTheProject(modeId))
            {
                PendingSharedAssetEdits.LogNotWritten(settings.Name, modeId);
                continue;
            }

            if (changed && !TrySave(modeId, settings, errors))
            {
                continue;
            }

            entry.Handle.Dispose();
            _entries.Remove(modeId);
        }

        foreach (var (modeId, entry) in _gameplayModes.ToArray())
        {
            var mode = entry.Handle.Asset;
            bool changed = mode.ModeClassName != entry.OriginalClass;
            if (changed && PendingSharedAssetEdits.HasLeftTheProject(modeId))
            {
                PendingSharedAssetEdits.LogNotWritten(mode.Name, modeId);
                continue;
            }

            if (changed && !TrySave(modeId, mode, errors))
            {
                continue;
            }

            entry.Handle.Dispose();
            _gameplayModes.Remove(modeId);
        }

        errorMessage = string.Join(" ", errors);
        return errors.Count == 0;
    }

    /// <summary>Puts every recorded instance's original pawn back, releases every handle and forgets the modes.</summary>
    public void DiscardAll()
    {
        foreach (var entry in _entries.Values)
        {
            entry.Handle.Asset.DefaultPawnAssetId = entry.OriginalPawn;
            entry.Handle.Dispose();
        }

        _entries.Clear();

        foreach (var entry in _gameplayModes.Values)
        {
            entry.Handle.Asset.ModeClassName = entry.OriginalClass;
            entry.Handle.Dispose();
        }

        _gameplayModes.Clear();
    }

    private static bool TrySave(Guid modeId, object asset, List<string> errors)
    {
        var fileName = AssetCatalog.Get(modeId)?.FileName;
        if (string.IsNullOrEmpty(fileName))
        {
            AddError(errors, modeId, "the game mode is not in the asset catalog");
            return false;
        }

        try
        {
            EditorAssetWriterService.SaveAsset(fileName, asset, EditorAssetSaveSource.WorldInspector);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            AddError(errors, modeId, exception.Message);
            return false;
        }
    }

    private static void AddError(List<string> errors, Guid modeId, string reason)
    {
        var name = AssetCatalog.Get(modeId)?.Name;
        var label = string.IsNullOrEmpty(name) ? modeId.ToString() : $"{name} ({modeId})";
        var message = $"Cannot save game mode {label}: {reason}.";
        Logs.WriteWarning(message);
        errors.Add(message);
    }
}
