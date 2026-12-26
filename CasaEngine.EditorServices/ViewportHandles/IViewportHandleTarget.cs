#nullable enable
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;

namespace CasaEngine.EditorServices.ViewportHandles;

/// <summary>
/// The handles, lines and actions of one component. An exception thrown by a target cancels the open gesture and removes its
/// handles until the selection changes.
/// </summary>
public interface IViewportHandleTarget : IDisposable
{
    EntityComponent Component { get; }

    /// <summary>Changes whenever the handles or the lines change, whoever made the change. Read every frame.</summary>
    long Version { get; }

    /// <summary>Adds the handles to <paramref name="handles"/>, a list the editor clears and reuses: do not keep it.</summary>
    void CollectHandles(ViewportHandleId? selected, List<ViewportHandle> handles);

    /// <summary>Adds the lines to <paramref name="lines"/>, a list the editor clears and reuses: do not keep it.</summary>
    void CollectLines(ViewportHandleId? selected, List<ViewportHandleLine> lines);

    /// <summary>False when <paramref name="id"/> names no handle now.</summary>
    bool TryGetHandle(ViewportHandleId id, out ViewportHandle handle);

    /// <summary>The name of the handle shown to the user and used in the history.</summary>
    string Describe(ViewportHandleId id);

    /// <summary>The complete, immutable content of what this target edits.</summary>
    IViewportHandleState CaptureState();

    /// <summary>The shared asset this target edits, or null when the data belongs to the component.</summary>
    ViewportSharedAsset? SharedAsset { get; }

    /// <summary>Opens an edit. Always followed by exactly one <see cref="EndEdit"/>.</summary>
    void BeginEdit();

    /// <summary>
    /// Moves a handle, between <see cref="BeginEdit"/> and <see cref="EndEdit"/>. <paramref name="totalWorldDelta"/> is counted
    /// from <see cref="BeginEdit"/>, never from the previous call. Returns false when the move is refused.
    /// </summary>
    bool MoveHandle(ViewportHandleId id, Vector3 totalWorldDelta);

    void EndEdit(ViewportHandleEditOutcome outcome);

    IReadOnlyList<ViewportHandleAction> Actions { get; }

    /// <summary>When false, <paramref name="reason"/> tells the user why.</summary>
    bool CanExecute(string actionId, ViewportHandleId? selected, out string reason);

    /// <summary>
    /// Runs an action, between <see cref="BeginEdit"/> and <see cref="EndEdit"/>. <paramref name="newSelection"/> is the handle to
    /// select afterwards. Returns false when nothing was done.
    /// </summary>
    bool Execute(string actionId, ViewportHandleId? selected, out ViewportHandleId? newSelection);
}
