# Component handles and spline editing

> **Status:** Implemented
> **Verified against:** `b7a0111cb`; the case of an asset removed from the project against `79c51372d` + this change; the viewport gizmo against `65577726d` + this change (tests)
> **Verification:** code, build, tests, editor, manual check missing
> **Summary:** How to edit the points, tangents and markers of a spline in the World Viewport and its data in the Inspector: select a handle, drag it with the gizmo, cancel, insert, delete, undo, and save the shared `.spline` asset with the project.
> **Code:** `CasaEngine.Editor/ViewportHandles/`, `CasaEngine.Editor/ViewportHandles/Splines/`, `CasaEngine.Editor/Controls/ComponentEditors/SplineComponentEditor.cs`, `CasaEngine.Editor/Runtime/EditorViewportGizmoController.cs`, `CasaEngine.Editor/Runtime/Overlays/EditorHandleOverlayRenderer.cs`

A component can show **handles** in the World Viewport: small marks that stand for positions inside the component. The spline component is the only one of the engine that has some; a plugin can add its own ([architecture](../architecture/viewport-component-handles.md#write-a-provider)). What a spline is, and how a game reads it, is in [the engine guide](../engine/splines.md).

## Objective

Shape a curve where it is used, in the world, without typing coordinates; and edit the data that goes with it.

## Prerequisites

- An entity with a `Spline` component whose `SplineAssetId` names a `.spline` asset of the project. The editor has no command that creates a `.spline` file: write it by hand ([format](../engine/splines.md#configuration)) or copy an existing one.
- To try it: the project `Projects/SplineEditingSample` ([README](../../Projects/SplineEditingSample/README.md)).

## Access

Select the entity in the Hierarchy or in the World Viewport. The handles of all its components appear. With a component selected in the Inspector, only its own handles are shown.

The handles are shown and can be clicked only in the main World Viewport, on the edited world. There are none during Play, in the preview of a cutscene or of another document, and while a camera is piloted. After Stop, select the entity again.

## Interface

![The editor on SplineEditingSample with point 5 of the circuit selected: the curve, its handles, the gizmo on the point, and the Spline section of the Inspector](../images/editor/viewport-component-handles-point.png)

| Mark | Meaning |
|---|---|
| Blue line | The curve. |
| Orange line | A part of the curve that is inside a range (`tunnel` in the sample). |
| White square | A point. |
| Green diamond | A marker, or a tangent of the selected point. |
| Grey line | Joins the selected point and its tangents. |
| Yellow mark | The selected handle. The gizmo is on it. |
| Grey mark | A handle that cannot move, for example on a curve that is read only. |

The marks keep the same size on screen and are drawn over the world, even behind an object.

## Panels

- **World Viewport**: the handles and the gizmo.
- **Inspector**, with the spline component selected: the sections `Spline`, `Channels`, `Ranges` and `Markers`. The groups of the last three are collapsed at first.

## Actions

### In the viewport

- **Select a handle.** Click it: it is picked within 10 pixels of its centre, and the nearest to the pointer wins. A handle comes before a camera or light icon and before an entity, but after a handle of the gizmo. The entity stays selected and the Inspector shows the component. In the 3D view the click selects on release, in the 2D views on press. With Ctrl, Shift or Alt held, a click ignores the handles.
- **Move it.** Drag an axis, a plane square or the centre of the gizmo, as for an entity: local or world space, snapping (I) and precision (Shift) work the same way. While a handle is selected the gizmo only moves; the mode you had comes back afterwards.
- **Validate or cancel.** Only the release of the button keeps the move. Escape, a save, Play, an undo, another command, a modal window or the removal of the entity puts the starting position back and leaves no history entry. After a cancel, the gizmo waits for the release of the button.
- **Insert.** The Insert key adds a point in the middle of the segment that follows the selected point, on the curve. After the last point of an open curve, the new point goes on past the end. With a marker selected, a new marker is added right after it.
- **Delete.** The Delete key removes the selected point or marker, once per press. It never deletes the entity while a handle is selected. A press during a drag does nothing.
- **Escape**, step by step: cancels the drag, then drops the handle, then clears the selection.

![The world viewport in the middle of a drag of point 5: the curve follows](../images/editor/viewport-component-handles-drag.png)

### Bezier curves

- Choose `Bezier` in `Interpolation`. From `CatmullRom`, when all the tangents are zero, the editor computes them so that the shape does not change. From `Linear`, the tangents stay at zero and the segments stay straight.
- Select a point: its two tangents appear. When they are opposed, dragging one turns the other, which keeps its length. Two tangents that are not opposed move alone.
- To break the link, type a value in `Tangent In` or `Tangent Out`: only this side changes. `Align Tangents` joins them again.

### In the Inspector

- `Used By` counts the components of the world that place the same curve. A change shows in all of them, and in the other worlds of the project.
- The buttons `Insert After`, `Delete`, `Open or Close Spline` and `Align Tangents` act on the selected handle or on the curve. When one is refused, the reason is shown on the row `Points`.
- `Add` and `Remove` in `Channels`, `Ranges` and `Markers` change the lists. An invalid value is refused, the curve does not change, and the error is shown on the field.

### Remote commands

`viewport.handles`, `viewport.handle_select`, `viewport.handle_drag_begin`, `viewport.handle_drag_move`, `viewport.handle_drag_end` and `viewport.handle_action` do the same edits from outside: see [the remote control guide](editor-remote-control.md). They do not test the click nor the gizmo.

## Editable properties

| Section | Property | Notes |
|---|---|---|
| `Spline` | `SplineAssetId` | The curve that the component places. |
| `Spline` | `Interpolation` | `Linear`, `CatmullRom` or `Bezier`. |
| `Spline` | `Point Position`, `Tangent In`, `Tangent Out` | Of the selected point, in the space of the component; the tangents are offsets from the point. |
| `Channels` | name, `Interpolation`, one value per point | |
| `Ranges` | name, start and end: segment and parameter | The parameter goes from 0 to 1 in the segment. |
| `Markers` | name, `Position`, `Value` | |

`Used By`, `Points`, `Closed` and `Selected Handle` are read only.

## Workflow

1. Open the project and select the entity.
2. Click a point, drag an axis, release.
3. Press Insert where the curve needs more detail, and drag the new point.
4. Edit the channels and the ranges in the Inspector.
5. Save the project with Ctrl+S.

The author's check of these gestures, on `Projects/SplineEditingSample`:

1. Click the first entity. The curve and eight points appear, with the tunnel in another colour.
2. Click a point. The entity stays selected in the Hierarchy and the Inspector shows the point.
3. Drag the X axis and release. Both curves change. Ctrl+Z: the point comes back in one step.
4. Drag again and press Escape before the release. The point comes back and does not move any more.
5. Drag until the pointer leaves the view, come back, release. The drag goes on without a jump.
6. Press Insert, then Delete. A point is added, then removed. The entity stays.
7. Open the curve, then close it, with the button of the Inspector.
8. Change a width and the end of the tunnel in the Inspector. Undo twice.
9. Drag a point and save. The star of the title goes away. Ctrl+Z: the star comes back.
10. Start Play: no handle. Stop, select the entity again: the handles are back.
11. Do steps 2 to 4 on the second entity, then in the 2D view.
12. Change the curve to Bezier: its shape does not change. Drag a tangent, then a marker. Undo twice.

## Shortcuts

With the keyboard focus on the viewport and a handle selected:

| Keys | Action |
|---|---|
| Insert | Insert a point or a marker after the selected one |
| Delete | Delete the selected point or marker |
| Escape | Cancel the drag, else drop the handle |
| O, I, P, Shift (held) | As for an entity: space, snapping, pivot, precision |
| E, R, 4 | Ignored: a handle only moves |

## Saving

The curve is a shared asset. An edit changes it in memory and marks the **world** as modified, even when the world file itself does not change. Ctrl+S, `File > Save` and `project.save` write the curves that changed, then the world. There is no save of a curve alone. When a curve cannot be written, the log says why, the world stays modified and the next save tries again. A curve deleted from the project before the save is not written and does not fail the save, and the log says so; if the deletion is undone before you leave the world, the change is still there and the next save writes it (the save prompts ask again, the tab shows no ` *`). Changing the world drops it, even if you answer Save, and so does a plugin reload, without a message ([ADR-0536](../decisions/0536-an-asset-that-left-the-project-is-not-saved.md)).

Opening another world without saving puts the curves back to their content on disk.

## Undo and redo

A drag, an action and a field of the Inspector are one entry each in the history of the world: `Move Point 2`, for example. Undo and redo put the exact numbers back and select the handle again. After a save, an undo marks the world modified again.

## Limitations

- A handle only moves: it has no rotation and no scale. One handle is selected at a time.
- The handles exist only in the main World Viewport. In the editor of an entity asset, the curve is read only: that document does not save it.
- A curve set by code (`RuntimeSpline`) is shown and cannot be edited: it is never saved.
- The editor keeps at least two points, three when the curve is closed.
- Inserting a point in a `CatmullRom` curve moves the curve a little around the new point: this belongs to that kind of curve.
- In the 2D views, a drag is cancelled when the pointer leaves the view (D8 of [the review](../audits/retrodoc-review-world-editing.md)): the point goes back to its start. In the 3D view the drag goes on.
- With a scale of zero on the entity, the handles are shown and cannot move.
- At most 8192 lines and 4096 handles are drawn; a long curve is drawn with fewer lines per segment.
- Not verified with a hand on the mouse in the running editor. A test drives the real gizmo with a simulated mouse, and the running editor was driven by remote commands. The check above is waiting for its author.

## Screenshots

| Image | Shows |
|---|---|
| [viewport-component-handles-point.png](../images/editor/viewport-component-handles-point.png) | The editor window with point 5 of `circuit` selected. |
| [viewport-component-handles-drag.png](../images/editor/viewport-component-handles-drag.png) | The world viewport during a drag of this point. |

Both were taken on a temporary copy of `Projects/SplineEditingSample` whose first entity was scaled down to 0.075, so that the whole curve fits in the default view. The rows of [../images/README.md](../images/README.md) take them again.

## Links

- [Splines](../engine/splines.md) and [architecture of the component handles](../architecture/viewport-component-handles.md)
- [World editing](world-editing.md), [2D viewport](editor-2d-viewport.md), [history](editor-history.md), [Inspector](editor-inspector.md), [remote control](editor-remote-control.md)
- [ADR-0398](../decisions/0398-viewport-component-handles.md) (component handles), [ADR-0077](../decisions/0077-the-world-inspector-edits-the-world-game-mode.md) (shared assets saved with the project), [ADR-0536](../decisions/0536-an-asset-that-left-the-project-is-not-saved.md) (deleted assets)
