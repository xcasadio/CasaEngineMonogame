#nullable enable
using System;
using CasaEngine.Editor.History;

namespace CasaEngine.Editor.ViewportHandles;

/// <summary>
/// What the editor does with the edits made through handles when it saves, plays or changes world (ADR-0398). Every step cancels
/// the open gesture first: only the release of the button validates it.
/// </summary>
internal sealed class HandleEditingLifecycle(EditorHistoryService history, PendingSharedAssetEdits pendingAssets)
{
    /// <summary>
    /// Before the world is written: writes the modified shared assets. False when one could not be written; the world must then
    /// stay modified, and the next save tries again.
    /// </summary>
    public bool TrySaveAssets()
    {
        history.CancelInteractiveEdit();
        return pendingAssets.TrySaveAll(out _);
    }

    /// <summary>The world is left without being saved: the shared assets get their original content back.</summary>
    public void DiscardAssets()
    {
        history.CancelInteractiveEdit();
        pendingAssets.DiscardAll();
    }

    /// <summary>
    /// Starts Play: cancels the gesture, then brings the scripts up to date, then copies the world and starts the session. The
    /// gesture goes first, because the scripts are not reloaded over a target being edited and the copy must hold the content
    /// that Stop gives back.
    /// </summary>
    /// <param name="copyWorldAndStart">Not called when the scripts are not ready.</param>
    /// <returns>False when the scripts are not ready.</returns>
    public bool TryStartPlay(Func<bool> updateScripts, Action copyWorldAndStart)
    {
        history.CancelInteractiveEdit();
        if (!updateScripts())
        {
            return false;
        }

        copyWorldAndStart();
        return true;
    }
}
