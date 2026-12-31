# Editor 2D viewport

> **Status:** Implemented
> **Verified against:** `93c158860`
> **Verification:** code, build, tests, manual check missing
> **Summary:** The world viewport can switch between a 3D perspective view and an orthographic 2D view with its own camera controller, tile grid, XY-constrained gizmo and persisted view state.
> **Code:** `CasaEngine.Editor/Controls/WorldViewportPanel.cs` (`WorldViewportPanel`), `CasaEngine.Editor/Runtime/EditorViewport2dCameraController.cs`, `CasaEngine.Editor/Runtime/DebugTools/GridComponent.cs` (`GridComponent.DrawForView2d`), `GizmoTool/Gizmo.cs` (`Gizmo.ConstrainToXYPlane`), `CasaEngine.Editor/Runtime/EditorViewportGizmoController.cs`, `CasaEngine.Editor/Runtime/EditorViewportViewStateSerializer.cs`, `CasaEngine.Editor/GameEditor.cs` (`SavePersistedViewportViewState`, `LoadPersistedViewportViewState`)

The editor world viewport can switch between a 3D perspective view (a perspective camera posed by an orbit) and an orthographic 2D view. The mode is a property of the viewport, not of the scene: see [rendering-2d-3d-spaces.md](../engine/rendering-2d-3d-spaces.md) for the projection rule on the engine side. The other behaviours of the same viewport (gizmo, picking, drops, cameras) are described in [the world editing architecture](../architecture/world-editing.md).

## Switching between 2D and 3D

The toolbar of the viewport (`WorldViewportPanel.BuildGizmoToolbar`) has a toggle button labelled "2D", after a separator, following the World and Local buttons. The toolbar exists only when `WorldViewportPanel.ShowGizmoToolbar` is set, which `GameEditor.GetOrCreateWorldViewportContent` does for the main world viewport only.

The panel owns two cameras and two independent controllers:

```text
3D : PerspectiveCameraComponent + OrbitCameraComponent + EditorViewportCameraController (ADR-0148, ADR-0149)
2D : Camera2dComponent          + EditorViewport2dCameraController
```

The 2D camera is created on demand (`Ensure2dCameraCreated`) and carried by a hidden entity named `EditorViewport2dCamera`, next to the entity `EditorViewportCamera` of the 3D camera. Each controller keeps its own state, so switching from 2D to 3D and back restores both framings.

A single predicate, `UsesCamera2d`, gives the effective mode: the panel is in 2D mode and shows no substituted world (`HasWorldOverride` is false). A preview (a world substituted into the view with `SetWorldOverride`) is a runtime-like view and always renders through the perspective camera, whatever the mode of the panel; a switch made during a preview is remembered and takes effect when the preview ends. Switching to 2D ends a camera pilot session (`SetViewMode` calls `StopCameraPilot`); see [world-viewport-cameras.md](world-viewport-cameras.md).

## Navigation

- **Pan**: drag with the middle button. The delta is applied only from the second frame of the drag, to avoid a jump at the click. Pan and zoom are off when the panel uses the front-2D camera (`UseFront2dCamera`, set by the previews, not by the main world viewport).
- **Zoom**: mouse wheel, in whole steps, centred on the cursor (the world point under the cursor stays under the cursor: `ZoomAtCursor`). `ZoomFromStep` gives x1, x2, x3... for positive steps and 1/2, 1/3, 1/4... for negative steps. Steps are clamped to `[-7, 31]` (`MinimumZoomStep`, `MaximumZoomStep`), that is 1/8 to x32. A wheel delta that is not zero gives at least one notch (`WheelDeltaToSteps`).
- **Preferences** (ADR-0091, `Camera2dPreferences`, `EditorPreferenceBounds`): `PanSpeed` (key `pan_speed`, 0.1 to 10, multiplier of the pan, 1 = the world follows the cursor), `ZoomStepsPerNotch` (key `zoom_steps_per_notch`, 1 to 5, zoom steps per wheel notch) and `InvertY` (inverts the vertical pan). See [editor-preferences.md](editor-preferences.md).

## PixelSnap (opt-in, default false)

The 2D controller exposes `PixelSnap`, which drives `Camera2dComponent.PixelSnap`. There is no button for it in the UI: it is set by code or through the `pixel_snap` field of the persisted state.

The default is `false`, on purpose. With the snap on, the camera is quantised to the texel grid and the cursor-centred zoom drifts: the controller documents a drift of at most one texel (1 / zoom) per notch, visible while navigating. The trade-off:

| `PixelSnap` | For | Against |
| --- | --- | --- |
| `false` (default) | exact navigation, the cursor point is stable while zooming | the image is not aligned on the texel grid |
| `true` | previews the pixel-perfect rendering of the game | the point under the cursor drifts at each zoom |

Practical rule: `true` to check a pixel-perfect rendering, `false` to edit.

## 2D grid

In 2D mode, `GridComponent.DrawForView2d` replaces the 3D grid (`DrawForView`, unchanged). It draws a grid in the XY plane graduated in tiles (32 pixels by default, `DefaultTileSizeInPixels`), with an emphasised line every 8 tiles, a dark red X axis and a dark green Y axis, over 50 tiles on each side of the origin (`Size = 50`, so plus or minus 1600 pixels at 32 pixels per tile). The vertex array is built once and rebuilt only when the tile size changes: no allocation per frame. The "Grid" toolbar button and the preference `viewport.show_grid` hide or show it, in 2D as in 3D (see [viewport-camera-controls.md](viewport-camera-controls.md)).

## XY-constrained gizmo

In 2D mode, `Gizmo.ConstrainToXYPlane` is on. It is an opt-in property whose default is `false`, so the 3D behaviour is unchanged; `EditorViewportGizmoController.ConstrainToXYPlane` sets it, and `WorldViewportPanel` feeds it from `UsesCamera2d`. `Gizmo.SelectAxis` then skips the Z axis box, the Z sphere and the ZX and YZ planes: only the X, Y and XY handles can be selected. Translation and scale stay in the XY plane.

- In rotate mode, only the X and Y handles remain (the XY plane box is used by translate and scale only), so no handle rotates around Z, and the X and Y handles rotate around the X and Y axes, which tilts the object out of the XY plane ([D21 of the review](../audits/retrodoc-review-world-editing.md)).
- 2D views pick on the left press, not on a released click: Ctrl adds to the selection and Alt removes the nearest selected object under the pointer, without adding any (`EditorViewportGizmoInput.ReadSelection`). Pressing again at the same place, on an already selected object and away from a gizmo handle, takes the object behind ([world-editing.md](world-editing.md#selection)).

## Persisting the view state

The state is stored in a companion file `viewport.editor.json`, in the `.casaeditor/` folder of the project, next to `layout.editor.json`.

Content (`EditorViewportViewStateSerializer`):

```json
{
  "world_viewport": {
    "is_2d_view_mode": true,
    "target_x": 480.0,
    "target_y": 176.0,
    "target_z": 0.0,
    "zoom_step": 1,
    "pixel_snap": false
  }
}
```

The example is the shape `EditorViewportViewStateSerializer.Save` writes; the values are illustrative.

Writing:

- when the editor closes (`GameEditor.Dispose(bool)`, first in the shutdown work): only the companion file is written, the docking layout keeps its explicit save command;
- by the Save Layout command (`SavePersistedDockLayout`, which then calls `SavePersistedViewportViewState`).

Reading: when the persisted layout is loaded (`TryLoadPersistedDockLayout`: each time a project is loaded, in `PresentLoadedProject`, and by the Load Layout command); the state is read only if the layout file `layout.editor.json` exists. The viewport panel is created lazily, so a state read before the panel exists is kept by `GameEditor` and applied when the panel is created. An I/O or parsing error is logged as a warning and never stops the layout from loading; without a loaded project the save does nothing. A file without the `world_viewport` object is ignored without a message.

The file holds only the 2D state (`EditorViewportViewState`: mode, target, zoom step, `pixel_snap`): the state of the 3D camera is not written there.

## Limitations

- `GizmoTool` sizes the gizmo on the camera distance (`Gizmo.RefreshPresentation`: the camera-to-gizmo distance divided by `SCREEN_SCALE_FACTOR`, 25). In orthographic mode the 2D camera keeps a fixed distance (`Camera2dComponent.DefaultDistance = 500`), so the gizmo has a fixed world size and its screen size varies with the zoom instead of staying constant.
- In the 2D view only the middle button captures the mouse. The gizmo controller never captures it: a gizmo drag waits while the pointer is outside the view and goes on when it comes back; a release outside cancels it, and the object goes back with no history entry. [D8 of the review](../audits/retrodoc-review-world-editing.md)
- Rotation at the gizmo multiplies the mouse distance by the frame duration, so the same gesture rotates less at a higher frame rate. [D12 of the review](../audits/retrodoc-review-world-editing.md)
- Not verified: the visual result of the 2D view and of the gizmo (no editor was run for this document).
