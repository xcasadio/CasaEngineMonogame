using System;
using System.Collections.Generic;
using System.Linq;
using CasaEngine.Editor.ViewportHandles;
using CasaEngine.EditorServices.Plugins;

namespace CasaEngine.Editor.Extensibility;

/// <summary>
/// Refuses a reload of the plugins while a shared asset edited in the viewport is not saved (ADR-0393): the reload clears the undo
/// history, so the change could no longer be undone.
/// </summary>
internal sealed class SharedAssetReloadGuard
{
    private readonly PendingSharedAssetEdits _edits;

    public SharedAssetReloadGuard(PendingSharedAssetEdits edits, EditorPluginReloadCoordinator coordinator)
    {
        _edits = edits ?? throw new ArgumentNullException(nameof(edits));
        ArgumentNullException.ThrowIfNull(coordinator);
        coordinator.AddUnsavedCheck(FindUnsavedAssets);
    }

    /// <summary>
    /// Forgets the assets that are back to their original content: what is kept to restore them may be of a type of a plugin.
    /// Called once the reload is accepted.
    /// </summary>
    public void Release() => _edits.ReleaseUnmodified();

    private IReadOnlyList<string> FindUnsavedAssets()
        => _edits.GetModifiedAssets().Select(asset => string.IsNullOrWhiteSpace(asset.Name) ? asset.AssetId.ToString() : asset.Name).ToList();
}
