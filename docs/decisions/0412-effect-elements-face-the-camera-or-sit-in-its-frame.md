# ADR-0412: Effect elements face the camera or sit in its frame

- **Status**: Accepted
- **Date**: 2026-12-24
- **Source**: this chantier: [OpenSpec change `add-effect-view-placement`](../../openspec/changes/archive/2026-12-31-add-effect-view-placement/design.md)

## Context

Only particle quads face the camera. A modelled halo, or a veil that must stay in front of the camera with a size given as a share of the image, needs game code at every frame, wrong as soon as two views show the world. `World.Draw` runs once per view and exposes its camera to the components it draws; it draws the entities that the spatial index finds in the view, with no exception for an element that is always visible.

Modern engines: Unity aligns particles to the camera plane or to the camera position ([Renderer module](https://docs.unity3d.com/6000.0/Documentation/Manual/PartSysRendererModule.html)) and places a canvas at a given distance in front of a camera ([Canvas](https://docs.unity3d.com/Packages/com.unity.ugui@2.0/manual/UICanvas.html)); Godot has `billboard_mode` ([BaseMaterial3D](https://docs.godotengine.org/en/stable/classes/class_basematerial3d.html)).

## Decision

- **Per view, at draw time.** The logic pose of an element does not depend on a camera. Each view applies its own correction to the drawn matrix.
- **`facing`** of a `mesh`: `none`, `camera_plane`, `camera_position` or `camera_yaw`. One law, one shared function, also for mesh particles: the model takes the orientation of the camera, its forward (`Vector3.Forward`, −Z) along the gaze, so its +Z side looks at the camera. The rotation of the element applies in those axes. `camera_yaw` turns about the up of the world, Y or not.
- **Anchor source `camera`** for `mesh` and `particles`: `distance` in metres and `unit`, `meters`, `view_height` (every length in view heights) or `view` (x in view widths, y and z in view heights). A 1 × 1 panel at scale 1 with `view` covers the image exactly, at any aspect ratio and field of view.
- A `particles` element in the camera frame takes `meters` only, and only `Local` emitters without collision: a `World` particle has one position for every view.
- The world draws these entities in every view, once, outside the spatial index.
- Depth is the real depth of the distance; the background layer of ADR-0415 puts the element behind everything.
- Version 12 of `.vfx`, shared with ADR-0410, ADR-0411, ADR-0414 and ADR-0415.

## Consequences

- Correct in a split screen and in the editor preview, whose own camera is used.
- Nearer scenery hides an element of the camera frame.
- `facing` excludes an inherited joint rotation and an orientation along a path. A trail cannot follow an element of the camera frame.
- A mesh that starts in the world and ends in front of the camera is two elements that take over from each other.
- Mesh particles that face the camera are a setting of the particle renderer, outside this decision.

## Amendment of 2026-12-31: what the code does

- **Source**: the author's acceptance, on 2026-12-31, of a comparison of this record with the code.

- **One law, two readings.** No single function is shared: the `mesh` elements take `CameraFacing.PlaneOrientation` (`ViewPlacement`), the mesh particles read `RenderFrame.CameraRotation`. Both give the orientation of the camera of the drawn view; the law of the decision stands.
