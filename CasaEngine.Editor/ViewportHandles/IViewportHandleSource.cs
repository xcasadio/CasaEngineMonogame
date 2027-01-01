#nullable enable
using System.Collections.Generic;
using CasaEngine.EditorServices.ViewportHandles;

namespace CasaEngine.Editor.ViewportHandles;

/// <summary>What the gizmo of a view needs to pick, drag and act on the handles the view shows (ADR-0398).</summary>
internal interface IViewportHandleSource
{
    /// <summary>The handles of the last drawn frame; empty while the view shows none.</summary>
    IReadOnlyList<ViewportHandleItem> Items { get; }

    ViewportHandleSelection Selection { get; }

    ViewportHandleEditSession Session { get; }

    /// <summary>
    /// The selected handle and its target; false without a selected handle or while the view shows none. Called every frame,
    /// allocates nothing.
    /// </summary>
    bool TryGetSelectedHandle(out IViewportHandleContent? target, out ViewportHandle handle);

    /// <summary>Runs an action of the target of the selected handle, if it offers it.</summary>
    void ExecuteAction(string actionId);
}
