#nullable enable
using System.Collections.Generic;
using CasaEngine.EditorServices.ViewportHandles;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor.Remote;

/// <summary>A handle as a remote client sees it. <paramref name="ScreenPosition"/> is null when the handle is not in the view.</summary>
internal readonly record struct EditorRemoteHandle(ViewportHandle Handle, string Label, Vector2? ScreenPosition);

/// <summary>An action of a component on its selected handle; <paramref name="Reason"/> tells why it is refused now.</summary>
internal readonly record struct EditorRemoteHandleAction(string Id, string Label, bool IsEnabled, string Reason);

/// <summary>
/// What the handle commands ask the world viewport (ADR-0398). A method that returns false gives the reason in <c>error</c>. The
/// edits go through the same session as the mouse.
/// </summary>
internal interface IEditorRemoteHandleHost
{
    /// <summary>Reads the handles and actions of a component, selected or not. False when the component has no handle.</summary>
    bool TryDescribeHandles(
        EntityComponent component,
        List<EditorRemoteHandle> handles,
        List<EditorRemoteHandleAction> actions,
        out ViewportHandleId? selected,
        out string error);

    /// <summary>Selects the component and one of its handles, or no handle.</summary>
    bool TrySelectHandle(EntityComponent component, ViewportHandleId? handle, out string error);

    /// <summary>True between a begun drag of a remote client and its end or its cancellation.</summary>
    bool IsRemoteHandleDragOpen { get; }

    /// <summary>Selects the handle and starts its drag; <paramref name="start"/> is its position.</summary>
    bool TryBeginHandleDrag(EntityComponent component, ViewportHandleId handle, out Vector3 start, out string error);

    /// <summary>Moves the dragged handle to its start plus <paramref name="totalDelta"/>; <paramref name="reached"/> is where it is.</summary>
    bool TryMoveHandleDrag(Vector3 totalDelta, out Vector3 reached, out string error);

    /// <summary>The position of the dragged handle when its drag began.</summary>
    Vector3 HandleDragStart { get; }

    /// <summary>Ends the drag. Returns true when a history entry was added; <paramref name="description"/> names the edit.</summary>
    bool EndHandleDrag(bool commit, out string description);

    /// <summary>
    /// Runs an action as one history entry. Returns true when the content changed; <paramref name="error"/> is empty when the action
    /// ran and changed nothing.
    /// </summary>
    bool TryExecuteHandleAction(
        EntityComponent component,
        string actionId,
        ViewportHandleId? handle,
        out ViewportHandleId? newSelection,
        out string error);
}
