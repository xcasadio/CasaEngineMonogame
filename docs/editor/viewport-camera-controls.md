# Viewport camera controls

> **Status:** Implemented
> **Verified against:** `93c158860`
> **Verification:** code, tests, manual check missing
> **Summary:** Mouse and keyboard controls of the editor 3D world viewport and of the demos' arc-ball camera, which share `ViewportCameraNavigation` and follow Unreal's perspective viewport.
> **Code:** `CasaEngine/Framework/Scene/Cameras/ViewportCameraNavigation.cs`, `EditorViewportCameraController`, `EditorViewportGizmoInput`

The perspective view of the editor's world viewport and the default camera of `CasaEngine.Demos` (`ScriptArcBallCamera`) share the controls of Unreal Engine's perspective viewport ([Viewport Controls, UE 5.9](https://dev.epicgames.com/documentation/unreal-engine/viewport-controls-in-unreal-engine)). Both run the same code, `ViewportCameraNavigation` (`CasaEngine/Framework/Scene/Cameras`). Decision: [ADR-0089](../decisions/0089-viewport-camera-navigation-follows-unreal.md). The values below are the defaults; the editor lets each user change them ([editor-preferences.md](editor-preferences.md)).

## Mouse

| Control | Action |
| --- | --- |
| Left drag | Move forward/back (mouse up/down) and turn left/right. |
| Right drag | Look around from the camera position. |
| Middle drag, or left + right drag | Pan up, down, left and right. |
| Wheel | Move toward or away from the pivot by steps (10 % of the distance, at least 0.5). The pivot does not move; at the minimum distance (0.5) it is pushed ahead of the camera. |
| Right held + wheel | Change the fly speed (×1.25 per notch, 0.1 to 1000 units/s, before the factor of the pivot distance below). |
| Alt + left drag | Orbit around the pivot. |
| Alt + right drag | Move toward or away from the pivot. |
| Alt + middle drag | Track (pan). |

A left press becomes a camera drag once the pointer has moved 4 pixels. Below that it is a click.

## Keyboard (right button held)

The letters are key positions on a US QWERTY keyboard, read on the active layout (ADR-0096): W A S D is Z Q S D on AZERTY.
The gizmo keys (W / E / R) and the Ctrl shortcuts stay by letter.

| Keys | Action |
| --- | --- |
| W / S, Up / Down, numpad 8 / 2 | Forward / back along the view. |
| A / D, Left / Right, numpad 4 / 6 | Left / right. |
| E / Q, Page Up / Page Down, numpad 9 / 7 | Up / down in world space. |
| R / F | Up / down in camera space. |
| Z / C, numpad 1 / 3 | Wider / narrower field of view (45° per second). |

Without the right button these keys do not move the camera. In the editor, letter keys are ignored while Ctrl is held, so Ctrl shortcuts (Ctrl+S, Ctrl+D) never move the camera.

## Views that use these controls

Every view of the editor that shows a world is a `WorldViewportPanel` and follows the controls and the grid below (ADR-0307). In 3D (orbit, F frames the selected entity or the preview entity): the world viewport, the material, entity, `.staticModel`, `.skeletonAnim` and `.particle` documents, and the glTF preview. In front 2D (pan, wheel zoom, F): the `.sprite`, `.texture` and 2D animation documents, the cutscene preview, and the image, cube map and bitmap font previews. The tile map and the UI screen designer have their own navigation ([editor-2d-viewport.md](editor-2d-viewport.md)).

## Fly speed and the pivot distance

In the editor the fly follows the distance to the pivot, as the wheel step and the pan do (ADR-0275): the camera moves by `fly speed × (distance / 10)` units per second. At the starting distance (10) the speed is the fly speed itself, at 3000 it is 300 times larger, at 1 it is ten times smaller. After F on a large object the fly is therefore at the right scale at once. The wheel with the right button still adjusts the fly speed, on top of the factor. The preference `camera_3d.fly_speed_follows_distance` switches the factor off (a fixed speed in units per second, as before); see [editor-preferences.md](editor-preferences.md).

In code, `ViewportCameraNavigation.FlySpeedReferenceDistance` is the distance at which `FlySpeed` applies as is. It is 0 by default, which keeps the fixed speed: the demos and `ScriptArcBallCamera` do not use the factor. A negative or NaN value is refused. The editor sets it to 10, or to 0 when the preference is off.

## Grid

The 3D grid of the main view and of the previews scales and follows the camera (ADR-0275):

| Distance to the pivot | Grid spacing |
| --- | --- |
| up to 100 | 1 |
| up to 1000 | 10 |
| up to 10 000 | 100 |
| and so on, by powers of 10 | |

- The grid is centred on the pivot projected on the horizontal plane (Z = 0 for a Z-up world, Y = 0 for a Y-up one), rounded to a multiple of 10 times the spacing, so its major lines stay fixed in the world while the camera moves. The centre lines no longer mark the world axes once the grid has moved away from the origin.
- The 3D grid tests and writes scene depth before transparent meshes draw ([ADR-0366](../decisions/0366-composite-the-editor-ground-grid-before-mesh-transparency.md)). A grid line behind a faded character is seen through the character instead of overwriting it; a nearer line still occludes the character. The 2D tile grid remains a post-world overlay.
- The grid keeps its previous look (spacing 1 at the origin) in a front 2D preview (cutscene, 2D animation) and in the 2D view. The entity asset preview frames its entity when it opens, so its grid and its fly speed follow the size of the entity.
- The "Grid" button of the toolbar of the main view shows or hides the grid (3D and 2D); it is on by default and the choice is the preference `viewport.show_grid`. A preview has no such button and always draws its grid. During Play, pause included, the main view draws no grid (3D and 2D); it comes back after Stop as chosen, and the preference does not change.

## Other keys

| Key | Editor | Demos |
| --- | --- | --- |
| F (right button up) | Frame the selected entity. | Put the pivot on `ScriptArcBallCamera.FocusPoint` (world origin by default). |
| W / E / R (right button up, no Ctrl) | Gizmo mode: translate / rotate / scale. 4 stays the uniform scale. | — |

## Selection in the editor's perspective view

- A left click (press and release without dragging) selects the entity drawn under the cursor and replaces the selection; on nothing, it empties it. Ctrl or Shift + click adds to it, and never removes. What "drawn under the cursor" covers is in [world-editing.md](world-editing.md#selection).
- Selection happens on release, so a left drag never changes the selection.
- A left press on a gizmo handle manipulates the gizmo; the camera does not move.

The 2D camera and the front-2D view keep their own navigation (see [editor-2d-viewport.md](editor-2d-viewport.md)) and select on press: Ctrl adds. Alt removes the selected entities drawn under the pointer in front of the first unselected one, but it also adds the nearest entity that was not selected, and what is removed depends on the order of the entities (D11 of [the review](../audits/retrodoc-review-world-editing.md); `Gizmo.PickObject`). The perspective view has no removal: Alt+left drag orbits.

## Limits

- The gizmo handle under the cursor is the one hovered at the previous frame.
- A Z/C field-of-view change is lost when the viewport is resized: the camera recomputes its field of view from the aspect ratio. Play mode does not save it.
- In the demos, the camera script reads and writes the `OrbitCameraComponent` of the camera entity each frame, so a demo can set the initial camera on that component (`DemoCameraFraming.Frame`). See [camera-behaviour-components.md](../engine/camera-behaviour-components.md).
- The camera follows the up axis of the world's space policy (Y, or Z for `identity_3d_z_up`), and the grid with it: see [world-viewport-hidden-entities-and-up-axis.md](world-viewport-hidden-entities-and-up-axis.md) (ADR-0273).
- The cameras of the world are marked by an icon, the selected one shows its frustum and a preview, and the view can look through it and move it: see [world-viewport-cameras.md](world-viewport-cameras.md) (ADR-0276).
- Not verified: the document was read against the code (`ViewportCameraNavigation`, `EditorViewportGizmoInput`, `EditorViewportGizmoController`) and its tests were run; the mouse and keyboard controls were not performed in the editor.
- Not implemented: marquee selection, Space and Q of Unreal, vertex snapping, moving the pivot with the middle button. In the editor, sensitivities, fly speed and Y inversion are user preferences: see [editor-preferences.md](editor-preferences.md).
