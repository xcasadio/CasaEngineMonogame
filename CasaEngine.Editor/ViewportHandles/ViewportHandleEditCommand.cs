#nullable enable
using System;
using CasaEngine.Core.Logging;
using CasaEngine.EditorServices.History;
using CasaEngine.EditorServices.ViewportHandles;
using CasaEngine.Framework.Scene.Entities.Components;

namespace CasaEngine.Editor.ViewportHandles;

/// <summary>
/// The history entry of one edit made through handles: the complete content before and after, and the handle selected on each
/// side, when a component owns the content. It holds no target and no generated entity. It has its own counted hold on the shared asset: when nothing else used it, a
/// world change would free it, and an undo would change an instance that no component shows any more.
/// </summary>
internal sealed class ViewportHandleEditCommand : IEditorCommand, IDisposable
{
    private readonly EntityComponent? _component;
    private readonly ViewportSharedAsset? _sharedAsset;
    private readonly IDisposable? _hold;
    private readonly IViewportHandleState _before;
    private readonly IViewportHandleState _after;
    private readonly ViewportHandleId? _handleBefore;
    private readonly ViewportHandleId? _handleAfter;
    private readonly PendingSharedAssetEdits _pendingAssets;
    private readonly ViewportHandleSelection _selection;
    private bool _isRecorded;

    public ViewportHandleEditCommand(
        string description,
        EntityComponent? component,
        ViewportSharedAsset? sharedAsset,
        IViewportHandleState before,
        IViewportHandleState after,
        ViewportHandleId? handleBefore,
        ViewportHandleId? handleAfter,
        PendingSharedAssetEdits pendingAssets,
        ViewportHandleSelection selection)
    {
        Description = description;
        _component = component;
        _sharedAsset = sharedAsset;
        _hold = sharedAsset?.Acquire();
        _before = before;
        _after = after;
        _handleBefore = handleBefore;
        _handleAfter = handleAfter;
        _pendingAssets = pendingAssets;
        _selection = selection;
    }

    public string Description { get; }

    public void Execute()
    {
        if (!_isRecorded)
        {
            // The content is already there. Restoring it would make the consumers do their complete rebuild twice.
            _isRecorded = true;
            return;
        }

        Apply(_before, _after, _handleAfter);
    }

    /// <summary>The history forgot the entry.</summary>
    public void Dispose() => _hold?.Dispose();

    public void Undo() => Apply(_after, _before, _handleBefore);

    private void Apply(IViewportHandleState current, IViewportHandleState next, ViewportHandleId? handle)
    {
        try
        {
            // After a save the asset is recorded again, and the saved content, the current one, becomes the original.
            if (_sharedAsset != null)
            {
                _pendingAssets.Record(_sharedAsset, current);
            }

            next.Restore();
            if (_sharedAsset != null)
            {
                _pendingAssets.NoteCommitted(_sharedAsset.AssetId, next);
            }
        }
        catch (Exception exception)
        {
            // The state belongs to a provider, maybe one of a plugin: its failure must not stop the editor.
            Logs.WriteError($"Cannot restore the content of '{Description}': {exception.Message}");
            return;
        }

        // Without a component, the owner of the content keeps its own chosen key: the history never holds the content.
        if (_component != null)
        {
            _selection.RestoreFromHistory(_component, handle);
        }
    }
}
