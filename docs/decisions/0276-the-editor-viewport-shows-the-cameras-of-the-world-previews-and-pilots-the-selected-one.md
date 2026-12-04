# ADR-0276: The editor viewport shows the cameras of the world, previews and pilots the selected one

- **Status**: Proposed
- **Date**: 2026-12-01
- **Source**: this chantier: `ai-agent/tasks/editor-camera-gizmo-tasks.md` (decisions D1 to D3, settled with the author on 2026-12-01; proposals P1 to P8, approved by the author on 2026-12-01), branch `chantier/editor-camera-gizmo`, based on `main` `32760651`. Follows ADR-0018 (the Play works on a copy of the world), ADR-0089 (the viewport camera navigation), ADR-0121 (the editor cameras have an infinite far plane), ADR-0148 and ADR-0273 (the orbit camera and the up axis of the viewport), ADR-0153 (the depth range of a camera) and ADR-0275 (the fly speed and the grid at the scale of the camera).
- Renumbered from ADR-0173 on 2026-12-04 when origin/main was merged (its ADR-0173 is another decision)

## Context

- A camera of the world has no visual in the view of the editor while the world is edited: nothing shows where it is or where it looks.
- The overlays of the editor already mark the lights (a billboard icon of constant screen size and wireframes), but no overlay is clickable: the picking pool holds only the roots of the entities, tested by ray against their bounds.
- `EditorIcons.Camera` exists and was drawn nowhere.
- A `CameraComponent` owns its view, its projection and its viewport (the screen of the game). The editor cameras have an infinite far plane (ADR-0121), and a projection with an infinite far plane gives corners that are not finite.
- The World Viewport has one `RenderView`; several views can show the same world. In Play the view shows the camera of the game, and the history is suspended.
- An `OrbitCameraComponent` owns the pose of the camera of its entity; a `CameraTrackComponent` owns it only while it plays.

## Decision

- **Icon.** `EditorCameraOverlayCollector` (same filters as the light collector, reused list) retains the perspective and 2D cameras of the world. `EditorCameraBillboardOverlayRenderer` draws `EditorIcons.Camera` at 26 pixels, with no depth test, in the UI pass. Only in edit mode (never in Play) and only in a view that shows the editor overlays (`EditorCameraOverlayRules`). The position is the translation of the `WorldMatrixNoScale` of the camera, the matrix its view is deduced from.
- **Click on an icon.** At a selection click, an icon hit (the pointer less than 13 pixels from the projected centre, in front of the camera) wins over the bounds test; among several, the nearest to the camera of the view. Camera and light icons share the rule and the visibility of their drawing. A pure function (`EditorOverlayIconPicker`) does the test.
- **Frustum.** The selected perspective camera shows a wireframe frustum. The 8 corners are the corners of the NDC cube (depth 0 and 1) through the inverse of `ViewMatrix * ProjectionMatrix` of the camera itself, so aspect, depth and `PictureOffset` are its own, and nothing is written to the camera. With a far plane that is not finite, or a viewport of zero width or height, the frustum is open: the near plane and 4 edges of 1000 units, with no far plane (aspect 1 for a zero viewport). A 2D camera keeps only the icon.
- **Preview in a corner.** In the main view, in edit mode, with a perspective camera selected and the "Camera preview" button on (default, preference `viewport.show_camera_preview`), a second `RenderView` renders the edited world from that camera into a pool surface, with the default runtime pipeline (no overlay, no grid, hidden entities not drawn: the preview shows what the game shows). Its width is 25 % of the view, clamped to [160, 480] pixels, and its height is the width divided by the aspect of the viewport of the camera; there is no preview when that aspect is not defined. It sits at the bottom right (8 pixel margin), in an `MGOverlayPanel` that wraps the image of the main view, not clickable, with the name of the entity. The camera is never resized. The preview view never receives the pointer: its host reports empty screen bounds, so a pointer on the corner goes to the main view. The view is disabled with no camera selected, in Play, or with the button off, and removed when the panel closes.
- **Looking through a camera ("Pilot").** A toggle button in the toolbar of the main view. Eligible: a 3D view, and a selected perspective camera that is the root of an entity without a parent, enabled, with no `OrbitCameraComponent`, with a viewport size and a valid depth range; a pure function says why not (the tooltip). The pilot targets the entity captured at entry; a change of selection does not stop it. It stops with the button, Esc, the start of Play, a change of world, the switch to the 2D view, the removal of the entity, and as soon as the camera stops being eligible (checked every frame). A stop during a gesture closes that gesture first. At the start of Play, the pilot stops before the history is suspended.
- **How the pilot works.**
  - At entry, the controller of the view takes the pose of the camera (`SetCamera`, current distance, up axis of the world); nothing is written to the camera. The view renders through the piloted camera, never resized.
  - The surface of the view is resized to the largest rectangle of the aspect of the camera that fits (`FitToAspect`) and the image is stretched uniformly (bands); it is recomputed when the panel is resized, and restored at the current size of the panel on exit.
  - The camera is written only during a mouse gesture of the navigation, on the frames where the navigation reports a change: its local position and orientation take those of the editor camera; its field of view is not touched. One gesture is one history entry (position and orientation snapshots, context `World` / `panel_world_viewport`, as the gizmo does), so undo and redo work.
  - The wheel without the right button, the F key, `FocusEntity` and `FocusBounds` do not move anything while piloting.
  - The controller is taken again from the camera at each frame without a gesture and whenever the local pose differs from the last pose written (undo, redo, inspector), without writing.
  - Roll, and a pitch beyond plus or minus (pi/2 - 0.01), cannot be represented by the orbit: they are lost at the first gesture, and undoing that gesture gives them back.
  - A type without GPU, `EditorCameraPilotSession`, owns the session; `WorldViewportPanel` only wires it.
  - The gizmo and the picking are off while piloting; the icon and the frustum of the piloted camera are not drawn. On exit the editor camera returns to its captured state.
- **Nothing else changes the world.** The icon, the frustum, the preview and the buttons never change the world; only the gestures of the pilot write to it, and they can be undone.

## Consequences

- A camera of the world is visible and selectable in the view, its frustum shows what it covers, and the corner shows what it sees, as in the game; the author can place a camera by looking through it, with undo and redo.
- Preference files stay compatible: `viewport.show_camera_preview` is additive and read tolerantly. No asset or scene format changes, and the runtime does not depend on the editor.
- The preview renders the world a second time while a perspective camera is selected, at most 480 pixels wide; the button turns it off.
- The preview inherits what the runtime draws for any view (the physics debug drawing when it is on), as the view of the game does.
- A camera of a hidden, disabled or hidden-parent entity keeps its preview; its icon and frustum follow the filters of the collector.
- Not done: a remote-control command for these functions, the pilot of a 2D camera, of a camera that is the child of another entity, or of a camera posed by an orbit, the roll and the field of view while piloting, and a clickable or movable preview.
- Not covered: the icons and frustums in the asset previews without overlays (cutscene, 2D animation).
- The rendering by the piloted camera, the bands, the corner preview and the buttons need a `GraphicsDevice` and cannot be tested without one. The status stays Proposed until the author has looked at the icons, the click on an icon, the frustum, the preview and the pilot with undo in the editor.
