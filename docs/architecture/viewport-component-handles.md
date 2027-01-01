# Component handles architecture

> **Status:** Implemented
> **Verified against:** `b7a0111cb`; the case of an asset removed from the project against `79c51372d` + the change that added it; the content without a component against `76de34cf1` + this change
> **Verification:** code, build, tests, editor, manual check missing
> **Summary:** How the World Viewport shows and edits positions that live inside a component: the provider contract of the editor services, the selected handle, the single edit session shared by the mouse, the Inspector and the remote commands, the drawing and picking, the shared assets written with the project, and how to write a provider.
> **Code:** `CasaEngine.EditorServices/ViewportHandles/`, `CasaEngine.Editor/ViewportHandles/`, `CasaEngine.Editor/Runtime/Overlays/EditorHandleOverlayCollector.cs`, `CasaEngine.Editor/Runtime/Overlays/EditorHandleOverlayRenderer.cs`, `CasaEngine.Editor/Runtime/EditorViewportGizmoController.cs`, `CasaEngine.Editor/Remote/EditorRemoteHandleCommands.cs`, `CasaEngine.Editor.Extensibility/IViewportHandleProviderRegistry.cs`

The use of the handles is in [the editor guide](../editor/viewport-component-handles.md). The decision and its alternatives are in [ADR-0398](../decisions/0398-viewport-component-handles.md).

## Pieces

| Piece | Project | Duty |
|---|---|---|
| `IViewportHandleProvider`, `IViewportHandleContent`, `IViewportHandleTarget`, `IViewportHandleState` | `CasaEngine.EditorServices` | The contract a component type implements. It names no type of the view, the gizmo or the history. |
| `ViewportHandleProviderRegistry` | `CasaEngine.EditorServices` | The provider of a component type: the exact type, else the nearest base type. One provider per type. |
| `ViewportHandleController` | `CasaEngine.Editor` | What one view shows for its selection. Owned by the main `WorldViewportPanel` only (`ShowsComponentHandles`). |
| `ViewportHandleSelection` | `CasaEngine.Editor` | The selected handle, beside `EditorSelection`. |
| `ViewportHandleEditSession` | `CasaEngine.Editor` | The only way to edit. |
| `ViewportHandleTransformable` | `CasaEngine.Editor` | Stands for the selected handle in the gizmo. It never enters the list of what a click can pick. |
| `EditorHandleOverlayCollector`, `EditorHandleOverlayRenderer`, `ViewportHandlePicker` | `CasaEngine.Editor` | Lists, drawing and picking. |
| `PendingSharedAssetEdits`, `HandleEditingLifecycle` | `CasaEngine.Editor` | What happens to the shared assets on save, Play and change of world. |
| `SplineHandleProvider` | `CasaEngine.Editor` | The provider of `SplineComponent`, registered by `BuiltInViewportHandleProviders`. |

## Content without a component

`IViewportHandleContent` holds everything a set of handles does: version, handles, lines, edit, actions, shared asset. `IViewportHandleTarget`, what a provider returns, derives from it and adds the `Component` ([ADR-0638](../decisions/0638-cutscene-paths-are-edited-in-the-preview-and-can-be-smooth.md)). The edit session, the selection, the picking and the drawing take the base interface:

- the selection remembers a handle by its component when it has one, because the target is created again at each rebuild; else by the reference of the content;
- the history entry of a content without component keeps no reference to it, and does not put a selected handle back: the owner of the content keeps its own chosen key;
- the collector, the providers and the remote commands only deal with components.

## An edit

| Moment | What happens |
|---|---|
| Press on an axis | The session is armed, takes the starting state and registers with the history. No consumer is notified. |
| First move that is not zero | The shared asset is recorded as "to save" with the starting state, then `BeginEdit`. |
| Each frame with a move | One `MoveHandle` with the **total** delta since the start. |
| Release | `EndEdit(Committed)`, the final state is taken, and one history entry is added when it differs. All in the same call. |
| Cancel | `Restore` of the starting state, then `EndEdit(Cancelled)`. No entry. |

An action and a field of the Inspector go through the same steps in one call.

Only the release validates. `EditorHistoryService` knows the open edit (`IEditorInteractiveEdit`): `Execute`, `Undo`, `Redo`, `Clear` and the suspension during Play cancel it first, even before the first move; an edit made by another session, such as a field of the Inspector during a remote drag, does too, before it reads the content. The save, Play, the closing of the project, a change of world and the loss of the pointer cancel it too.

**Order at the release.** The end of the edit is notified before the history entry exists, and no tick of the world can run between the two. A consumer that builds entities from the edited data must therefore do it in its next update, not in the notification; it compares `Revision` and `IsEditing` ([splines](splines.md)).

The gizmo measures a drag from the press (`Gizmo.StartDrag`), of a handle and of an entity, and applies the move of the release frame, so the distance does not depend on the frame rate. The rotation of an entity still depends on it (D12 of [the review](../audits/retrodoc-review-world-editing.md)). A handle whose axis or plane is seen from the edge moves in proportion to the pointer, like an entity ([ADR-0433](../decisions/0433-gizmo-drags-stay-in-proportion-at-grazing-angles.md)).

## Display and picking

- `ViewportHandleRules.AreHandlesAvailable` is the one rule read by both: false in Play, over another world (previews), while a camera is piloted, and in a view that did not ask for the handles.
- The lists are rebuilt only when the version of a target, the world matrix, the selection or the registry changes. With a stable selection, nothing is allocated per frame.
- Picking is done in screen space, within 10 pixels, after the axes of the gizmo and before the icons and the boxes of the entities.
- The renderer draws without depth test under a `GraphicsStateGuard`, at most 8192 lines and 4096 handles.

## Shared assets

A target whose data is an asset used by several components returns a `ViewportSharedAsset`. `PendingSharedAssetEdits` then keeps, per asset, a counted hold on the instance and its original state.

| Event | Shared asset | World |
|---|---|---|
| Committed edit | changed in memory, recorded | marked modified |
| Project save | written when it differs from the original, then forgotten | written next |
| Failed write | stays recorded | stays modified |
| Project save while the asset is out of the project (deleted, or its creation undone) | not written (an information line in the log), stays recorded, the save succeeds | written next |
| The asset comes back | written by the next save | counted as modified by the save prompts and the remote control (`IsWorldModified`); the tab shows no ` *` |
| Another world opened while the asset is out of the project, even after "Save" | the change is dropped | closed |
| Plugin reload while the asset is out of the project (Play can trigger one) | the change is dropped without a message | reloaded |
| Undo after a save | recorded again, the saved content being the original | modified again |
| Another world opened without saving | the original content is put back | closed |

`GetModifiedAssets()` names the assets with unsaved changes, leaving out those removed from the project ([ADR-0536](../decisions/0536-an-asset-that-left-the-project-is-not-saved.md)): the reload of the plugins is refused while there are some, because it empties the undo history and a state may hold types of a plugin. The rebuild of the scripts of a project without plugin does not look at them.

A history entry has its own hold on the asset, given back when the history forgets the entry: after the deletion of its only user and a world change, an undo still changes the instance that the component shows.

A target whose data belongs to the component returns null: the world file holds the data.

## Rules for a provider

- Everything is called on the game thread.
- `Version` changes with every change of the handles or lines, whoever made it: the Inspector, an undo or a game script.
- The lists given to `CollectHandles` and `CollectLines` belong to the editor: add to them, never keep them.
- An identifier names a place, not an object. After an insertion, index 5 is the new handle 5.
- `BeginEdit` is always followed by exactly one `EndEdit`; `MoveHandle` and `Execute` are called only between them.
- `MoveHandle` gets the total delta: start from the content taken in `BeginEdit`.
- A state refers to the component or the asset, never to the target or the view: the history keeps it.
- `Restore` gives the content back bit for bit. During an edit, the edit stays open; outside an edit, it is one complete change.
- An exception cancels the edit, removes the handles of the target until the selection changes, and writes one line in the log.
- An action named `insert_after` or `delete` also answers the Insert or Delete key.

## Write a provider

A plugin registers its provider through the context of its editor module; the host removes it when the plugin stops. This example is complete. It is compiled and run by `RailHandleExampleTests` (`CasaEngine.Tests/Editor/ViewportHandles/`), which also checks that this text is the compiled one. `RailComponent` goes in the runtime module, the rest in the editor module.

Namespaces: `System.ComponentModel`, `CasaEngine.Core.Serialization`, `CasaEngine.Editor.Extensibility`, `CasaEngine.EditorServices.ViewportHandles`, `CasaEngine.Framework.Scene.Entities.Components`, `Microsoft.Xna.Framework`; nullable annotations enabled.

```csharp
/// <summary>A rail between two points, in the space of the component. Belongs to the runtime module.</summary>
[DisplayName("Rail")]
public class RailComponent : SceneComponent
{
    private Vector3 _start;
    private Vector3 _end = Vector3.UnitX * 10f;

    public RailComponent()
    {
    }

    protected RailComponent(RailComponent other)
        : base(other)
    {
        _start = other._start;
        _end = other._end;
    }

    [SerializedProperty("start")]
    public Vector3 Start
    {
        get => _start;
        set { _start = value; Revision++; }
    }

    [SerializedProperty("end")]
    public Vector3 End
    {
        get => _end;
        set { _end = value; Revision++; }
    }

    [Browsable(false)]
    public long Revision { get; private set; }

    public override RailComponent Clone() => new(this);
}

/// <summary>The entry point of the editor module: the host removes the provider when the plugin stops.</summary>
public sealed class RailEditorPlugin : IEditorPlugin
{
    public void Activate(IEditorPluginContext context)
        => context.ViewportHandles.Register(typeof(RailComponent), new RailHandleProvider());

    public void Deactivate()
    {
    }
}

public sealed class RailHandleProvider : IViewportHandleProvider
{
    public IViewportHandleTarget? CreateTarget(EntityComponent component)
        => component is RailComponent rail ? new RailHandleTarget(rail) : null;
}

public sealed class RailHandleTarget(RailComponent rail) : IViewportHandleTarget
{
    private const string EndpointKind = "endpoint";

    // The content when the edit opened: every move starts from it, so no error adds up.
    private Vector3 _startAtBegin;
    private Vector3 _endAtBegin;

    public EntityComponent Component => rail;

    public long Version => rail.Revision;

    // The points belong to the component: they are saved with the world.
    public ViewportSharedAsset? SharedAsset => null;

    public IReadOnlyList<ViewportHandleAction> Actions => [];

    public void CollectHandles(ViewportHandleId? selected, List<ViewportHandle> handles)
    {
        handles.Add(CreateHandle(0));
        handles.Add(CreateHandle(1));
    }

    public void CollectLines(ViewportHandleId? selected, List<ViewportHandleLine> lines)
        => lines.Add(new ViewportHandleLine(ToWorld(rail.Start), ToWorld(rail.End), ViewportHandleLineStyle.Normal));

    public bool TryGetHandle(ViewportHandleId id, out ViewportHandle handle)
    {
        bool exists = id is { Kind: EndpointKind, Index: 0 or 1 };
        handle = exists ? CreateHandle(id.Index) : default;
        return exists;
    }

    public string Describe(ViewportHandleId id) => id.Index == 0 ? "Rail Start" : "Rail End";

    public IViewportHandleState CaptureState() => new RailHandleState(rail, rail.Start, rail.End);

    public void BeginEdit()
    {
        _startAtBegin = rail.Start;
        _endAtBegin = rail.End;
    }

    public bool MoveHandle(ViewportHandleId id, Vector3 totalWorldDelta)
    {
        if (!TryGetHandle(id, out var handle) || !handle.CanMove)
        {
            return false;
        }

        Vector3 delta = Vector3.TransformNormal(totalWorldDelta, Matrix.Invert(rail.WorldMatrixWithScale));
        if (id.Index == 0)
        {
            rail.Start = _startAtBegin + delta;
        }
        else
        {
            rail.End = _endAtBegin + delta;
        }

        return true;
    }

    // The editor already put the starting content back when the outcome is Cancelled.
    public void EndEdit(ViewportHandleEditOutcome outcome)
    {
    }

    public bool CanExecute(string actionId, ViewportHandleId? selected, out string reason)
    {
        reason = $"A rail has no action '{actionId}'.";
        return false;
    }

    public bool Execute(string actionId, ViewportHandleId? selected, out ViewportHandleId? newSelection)
    {
        newSelection = selected;
        return false;
    }

    public void Dispose()
    {
    }

    // A zero scale has no inverse: the handle is shown and cannot move.
    private ViewportHandle CreateHandle(int index) => new(
        new ViewportHandleId(EndpointKind, index),
        ToWorld(index == 0 ? rail.Start : rail.End),
        ViewportHandleStyle.Primary,
        CanMove: rail.WorldMatrixWithScale.Determinant() != 0f);

    private Vector3 ToWorld(Vector3 local) => Vector3.Transform(local, rail.WorldMatrixWithScale);
}

/// <summary>Refers to the component, never to the target: the history keeps it after the target is gone.</summary>
public sealed class RailHandleState(RailComponent rail, Vector3 start, Vector3 end) : IViewportHandleState
{
    private Vector3 Start { get; } = start;

    private Vector3 End { get; } = end;

    public bool ContentEquals(IViewportHandleState other)
        => other is RailHandleState state && SameBits(Start, state.Start) && SameBits(End, state.End);

    public void Restore()
    {
        rail.Start = Start;
        rail.End = End;
    }

    // Bit for bit: == says that 0 equals -0.
    private static bool SameBits(Vector3 left, Vector3 right)
        => BitConverter.SingleToInt32Bits(left.X) == BitConverter.SingleToInt32Bits(right.X)
           && BitConverter.SingleToInt32Bits(left.Y) == BitConverter.SingleToInt32Bits(right.Y)
           && BitConverter.SingleToInt32Bits(left.Z) == BitConverter.SingleToInt32Bits(right.Z);
}
```

For actions, a shared asset and handles that depend on the selection, read `SplineHandleTarget` (`CasaEngine.Editor/ViewportHandles/Splines/`).

## Remote commands

The six `viewport.handle*` commands reach the same controller through `IEditorRemoteHandleHost`, so the same session. `viewport.handles` only reads. A remote drag is cancelled after 30 seconds without a drag command, and when the user presses the left button in the view. See [remote-control-and-automation.md](remote-control-and-automation.md) and [the command list](../editor/editor-remote-control.md).

## Limitations

- A handle has a position only: no rotation, no scale, no handle that slides on a surface.
- One handle is selected at a time, and one edit is open at a time.
- An edit concerns one target: there is no transaction over several assets.
- The registry refuses a second provider for a type: a plugin cannot replace the one of `SplineComponent`.

## Tests

`CasaEngine.Tests/Editor/ViewportHandles/` covers each piece with a fake provider, and the spline tool with real curves. `HandleDragGpuTests` drives the real view and gizmo with a simulated mouse. `EditorRemoteHandleCommandsTests` covers the commands. Not covered: a mouse of the operating system in the running editor.

## Links

- [The editor guide](../editor/viewport-component-handles.md), [splines](splines.md), [world editing](world-editing.md)
- [ADR-0398](../decisions/0398-viewport-component-handles.md), [ADR-0077](../decisions/0077-the-world-inspector-edits-the-world-game-mode.md)
