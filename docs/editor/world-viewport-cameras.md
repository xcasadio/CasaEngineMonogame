# World viewport: the cameras of the world

> **Status:** Implemented
> **Verified against:** `93c158860`; the picture follow and its bounds against `38d52d54a`
> **Verification:** code, tests, editor, manual check missing
> **Summary:** How the editor World Viewport shows, selects, previews and pilots the cameras of the world being edited.
> **Code:** `CasaEngine.Editor/Runtime/Overlays/EditorCameraOverlayCollector.cs`, `EditorCameraBillboardOverlayRenderer.cs`, `EditorCameraFrustum.cs`, `EditorCameraFrustumOverlayRenderer.cs`, `CasaEngine.Editor/Runtime/Overlays/EditorOverlayIconPicker.cs`, `EditorCameraPreviewRules.cs`, `EditorCameraPilotSession.cs`, `CasaEngine.Editor/Controls/WorldViewportPanel.cs`

How the "World Viewport" of the editor shows the cameras of the world being edited. Decision: [ADR-0276](../decisions/0276-the-editor-viewport-shows-the-cameras-of-the-world-previews-and-pilots-the-selected-one.md). All of it works in edit mode only, in the main view (the one with the toolbar); none of it changes the world, except the gestures of the pilot, which can be undone.

## Icon

| What | Behaviour |
| --- | --- |
| Drawing | Every enabled, visible camera of the world (perspective and 2D) is marked by a camera icon of constant screen size (26 pixels), drawn over the scene with no depth test. The icon is at the position of the camera. |
| Where | Edit mode, in a view that shows the editor overlays. Not in Play (the view shows the camera of the game), not in the asset previews without overlays (cutscene, 2D animation). |
| Click | A left click on an icon (less than 13 pixels from its centre) selects the entity of the camera and wins over a bounding box hit nearer to the view. Among several icons, the nearest to the camera of the view wins. Ctrl or Shift adds to the selection. The icons of the lights select the same way. |
| Asset previews | A view of a preview world marks only the cameras and the lights of the object it shows (`WorldViewportPanel.PreviewSubject`), none when it names no object (materials, visual effects). |
| Not shown | The icon of a camera whose entity is removed, disabled or hidden (the same filters as the light icons), and the icon of the camera being piloted. |

## Frustum

The selected perspective camera shows its frustum as a wireframe (yellow): near plane, far plane and the four edges, built from the projection of the camera itself (field of view, aspect of its viewport, depth range, `PictureOffset`). A 2D camera keeps only its icon.

When the entity of the camera has a [`PictureFollowCameraComponent`](../engine/camera-behaviour-components.md#picturefollowcameracomponent) with `has_bounds`, the edges of the picture are drawn too, as a blue rectangle at the depth of the followed entity (on the far plane without one): put it on the edges of the backdrop. Selecting that component shows the same as selecting the camera. The frustum, the preview and the pilot show the picture shifted towards the entity, at the place it has in the world being edited.

![A selected camera with its yellow frustum, the blue bounds on the edges of a backdrop and the followed picture in the preview.](../images/editor/world-viewport-cameras-picture-bounds.png)

- With an infinite far plane (the editor cameras), or a camera whose viewport has a zero width or height, the frustum is open: the near plane and four edges of 1000 units, with no far plane. A zero viewport uses the aspect 1.
- A camera with no valid depth range (never entered in a world) has no frustum.
- Several selected cameras each draw their frustum.

## Preview in a corner

With a perspective camera selected, a corner of the view (bottom right, 8 pixel margin) shows what that camera sees, rendered as in the game: no grid, no overlay, hidden entities not drawn. The entity name is written in the box.

| What | Behaviour |
| --- | --- |
| Size | 25 % of the width of the view, between 160 and 480 pixels; the height follows the aspect of the viewport of the camera. No preview when that aspect is not defined. |
| Camera | The selected camera component, the camera of the selected picture follow, or the first perspective camera of the selected entity. The camera is never resized: the aspect comes from its own viewport. |
| Pointer | The preview takes no pointer input: a click on the corner goes to the main view. |
| Off | No camera selected, Play, or the "Camera preview" toolbar button off. |
| Button | "Camera preview" (camera icon), after "Grid"; on by default. |
| Preference | `viewport.show_camera_preview` in `editor.preferences.json` (default `true`), see [editor-preferences.md](editor-preferences.md). |

The preview draws what the runtime draws for any view, so the physics debug drawing appears in it when it is on, as in the game.

## Looking through a camera

The "Pilot" toolbar button (eye icon, after "Camera preview") makes the view look through the selected camera. Navigating the view then moves that camera.

### When it starts

The 3D view is open and the selection has a perspective camera that is the root component of an entity with no parent, enabled, with no `OrbitCameraComponent` (an orbit owns the pose), and with a viewport size. Otherwise the button explains why in its tooltip (for example "Select a perspective camera to look through it", "The entity of the camera has a parent", "An orbit camera component poses this camera").

### While it lasts

| What | Behaviour |
| --- | --- |
| Image | The view renders through the camera, with its own projection and aspect: the surface is cut to the aspect of the camera and the image is centred with bands. It follows a resize of the panel. |
| Writing | The camera is written only during a mouse gesture of the navigation (look, fly with the right button, pan, orbit, drag): its position and orientation take those of the view. Its field of view is not touched. |
| History | One gesture is one entry ("Pilot Camera"), undone and redone with the usual shortcuts; after an undo or redo the view takes the camera's pose again. A change from the inspector is followed too, without writing. |
| Disabled | The wheel without the right button, the F key, the framing of an entity (including a double click in the hierarchy) and the field of view keys do nothing. The wheel with the right button still sets the fly speed. The gizmo and the picking are off. |
| Selection | A change of selection does not stop the pilot: it keeps the camera captured at the start. The button stays checked. |
| Not drawn | The icon and the frustum of the piloted camera. |

### When it stops

By the "Pilot" button or Esc (the view must have the keyboard focus), at the start of Play, at a change of world, when the view goes to 2D, when the entity is removed, and as soon as the camera is no longer eligible (a parent or an orbit added, the component removed or disabled). A stop during a gesture closes that gesture first, with its single history entry. On exit the view gets back its own camera state and the full size of the panel.

## Parallax layers

The "Parallax" toolbar button makes the [parallax layers](../engine/parallax-layers.md) of the world move with the camera of the view, as in the game. It is off by default: each layer is then shown at the place of its sprite, so that it can be posed. The corner preview, the piloted camera and Play always show the movement, whatever the button. Preference: `viewport.show_parallax`.

## Limits

- Roll, and a pitch beyond plus or minus (pi/2 - 0.01), cannot be represented by the orbit of the view: they are lost at the first gesture. Undoing that gesture gives them back.
- A 2D camera, a camera that is the child of another entity and a camera posed by an orbit cannot be piloted.
- The field of view and the roll are not piloted.
- The preview cannot be clicked or moved.
- No command of the remote control ([editor-remote-control.md](editor-remote-control.md)) shows or pilots a camera.
- Seen in the editor, on a copy of `EmptyProject` driven by the remote control (a perspective camera added at 0, 2, 8 and selected): the yellow frustum in the view and, bottom right, the corner preview with the box labelled `Cam` and the sky colour of the world; see [world-editing.md](world-editing.md#screenshots). Not seen: the camera icon in that picture, the click on an icon, the `Pilot` button and everything it does, the hidden-entity and Play cases. They come from the code (`EditorCameraPilotSession`, `EditorCameraPreviewRules`, `EditorCameraFrustum`) and its tests.
- The GPU rendering (the icons, the corner, the bands) is checked by looking at the editor, not by an automated test; the rules behind it (collection, click, corners of the frustum, sizes, eligibility, history) are tested in `CasaEngine.Tests/Editor/`.
