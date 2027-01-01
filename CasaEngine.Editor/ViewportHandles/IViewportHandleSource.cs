#nullable enable
using System;
using System.Collections.Generic;
using CasaEngine.EditorServices.ViewportHandles;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor.ViewportHandles;

/// <summary>What the gizmo of a view needs to pick, drag and act on the handles the view shows (ADR-0398).</summary>
internal interface IViewportHandleSource
{
    /// <summary>The handles of the last drawn frame; empty while the view shows none.</summary>
    IReadOnlyList<ViewportHandleItem> Items { get; }

    /// <summary>The lines of the last drawn frame.</summary>
    IReadOnlyList<ViewportHandleLine> Lines { get; }

    /// <summary>Dots drawn with a constant size, which cannot be picked; none by default.</summary>
    IReadOnlyList<Vector3> Marks => Array.Empty<Vector3>();

    ViewportHandleSelection Selection { get; }

    /// <summary>
    /// Brings the handles up to date, once before the input of the view and once before its drawing;
    /// <paramref name="isAvailable"/> is the answer of <see cref="ViewportHandleRules.AreHandlesAvailable"/>.
    /// </summary>
    void Refresh(bool isAvailable);

    ViewportHandleEditSession Session { get; }

    /// <summary>
    /// The selected handle and its target; false without a selected handle or while the view shows none. Called every frame,
    /// allocates nothing.
    /// </summary>
    bool TryGetSelectedHandle(out IViewportHandleContent? target, out ViewportHandle handle);

    /// <summary>Runs an action of the target of the selected handle, if it offers it.</summary>
    void ExecuteAction(string actionId);

    /// <summary>
    /// A pick that touched no handle, with the ray under the pointer, in a view without entity selection; ignored by default.
    /// </summary>
    void PickedBeside(in Ray ray)
    {
    }

    /// <summary>
    /// The view was given another world: the selected handle is dropped, unless the source says otherwise because its handles
    /// do not belong to the entities of the world.
    /// </summary>
    void WorldReplaced() => Selection.Clear();

    /// <summary>
    /// True while clicks beside the handles matter more than dragging them: the selected handle stays, without a gizmo to take
    /// the click that falls next to it. False by default.
    /// </summary>
    bool HidesGizmo => false;

    /// <summary>Escape in the view: true when it ended a mode of this source, and then does nothing else.</summary>
    bool CancelMode() => false;
}
