# Camera occluders

> **Status:** Implemented
> **Verified against:** `d14abb76b`
> **Verification:** code, build, tests, demo, editor, manual check missing
> **Summary:** Scenery marked as able to occlude the camera gives way, per view, when it crosses the segment from the eye to the aimed point or touches the camera volume: hidden with its shadow kept, or faded by a screen-door dither over a time in seconds.
> **Code:** `CasaEngine/Framework/Scene/Entities/Components/CameraOccluderComponent.cs`, `CameraOcclusionTargetComponent.cs`, `CasaEngine/Framework/Scene/CameraOcclusion/CameraOccluderSystem.cs`, `CameraOcclusionGeometry.cs`, `CasaEngine/Framework/Rendering/CameraOcclusionShaderBinder.cs`, `CasaEngine/Content/Shaders/CameraOcclusionDither.fxh`, `CasaEngine.Demos/Demos/CameraOccluderDemo.cs`

Decision: [ADR-0394](../decisions/0394-scenery-may-give-way-to-the-camera.md). Plan: [camera-occluders-tasks.md](../tasks/camera-occluders-tasks.md).

## Use

Put a **Camera Occluder** component on a scenery entity. Its own meshes (the sub-meshes of its static models and its skinned meshes) give way to the camera; its child entities do not (mark each of them). To aim at an entity rather than at the kept target of the camera, put a **Camera Occlusion Target** component on the camera's entity.

```json
{
  "type": "CameraOccluderComponent",
  "response": "Dither",
  "test": "Triangles",
  "target_clearance": 0.5,
  "fade_out_seconds": 0.15,
  "fade_in_seconds": 0.3
}
```

Both components are in the add list of the editor; the inspector shows their settings under **Camera Occlusion**, with a description and a default for each.

## Keys

| Key | Values | Default | Meaning |
|---|---|---|---|
| `response` | `Hide`, `Dither` | `Hide` | Hide the meshes, or fade them with a dither. |
| `test` | `Bounds`, `Triangles` | `Triangles` | Boxes only, or boxes then the triangles of static triangle-list meshes. |
| `block_segment` | bool | `true` | Give way when the eye-to-aimed-point segment is crossed. |
| `block_camera_volume` | bool | `true` | Give way when the camera volume (eye and near plane) is touched; always immediate. |
| `camera_radius` | ≥ 0, world units | 0 | Added to the radius of the camera volume. |
| `target_clearance` | ≥ 0, world units | 0.5 | Length removed from the segment at the aimed point. |
| `show_delay_seconds` | ≥ 0 | 0 | Time without a hit before the meshes are shown again (or start to fade in). |
| `fade_out_seconds` | ≥ 0 | 0.15 | `Dither`: time to fade out; 0 is immediate. |
| `fade_in_seconds` | ≥ 0 | 0.3 | `Dither`: time to fade in; 0 is immediate. |

A value that is not finite or is negative goes back to its default, with one warning naming the entity, the key and the value.

Camera Occlusion Target: `target_entity_name`, optional `bone`, `offset`.

## Rules

- Tested at the draw of each view, with the presented camera; a view that edits the world never makes anything give way, and an entity hidden by the game is not tested.
- Aimed point: the target component, else the kept target of a perspective camera (the focus of a [`CameraShot`](cutscene_commandes_sequentielles_async_coroutine.md#camerashot-adr-0355), the last `SetPositionAndTarget`; see `KeptTarget` in [perspective-camera-component.md](perspective-camera-component.md)) in world space, else none. A point behind the eye is ignored, and a kept target more than 5° off the view axis too (a direct turn of the camera does not clear it). A target bone is read in the pose of the last update.
- Camera shakes (ADR-0417) are left out: the eye and the view axis are those of the camera at its drawn pose, so scenery at the limit does not flicker while the picture shakes.
- Camera volume: a sphere at the eye whose radius reaches the farthest corner of the near plane (taken from the projection, so right for an off-centre or scaled picture), plus `camera_radius`. With `Triangles`, an eye inside a closed static mesh (inside its box, no face within the sphere, and at least two of three rays from the eye crossing the triangles an odd number of times) counts as the camera volume too, with or without an aimed point. An open mesh, such as a wall, a box without a face or a room without a ceiling, never contains the eye and casts no ray: whether a mesh is closed is established once, at its first inside test, and kept with the mesh: once the vertices of the same position are merged, every edge is shared by an even number of triangles (a triangle with two corners at the same position is left out; an empty list or an index past the vertices is open). `SetData` and `Load` establish it again when the mesh data is replaced at run time; arrays changed in place after `SetData` are not seen. With `Bounds`, an eye inside the box is enough. Each view uses the larger of its own volume and the largest one its camera had in the views of the previous frame, so that all views of a camera answer alike.
- The state is kept per marker and per camera; two views of the same camera share it, and a hit in one view of the frame counts for the views drawn after it.
- `Hide`: a hidden mesh leaves the colour passes (opaque, background, transparent, nearest layer) and the scene depth pre-pass but keeps its shadow; the entity itself stays visible for the game.
- `Dither`: the visibility v of the marker for the camera moves linearly towards 0 in `fade_out_seconds` while it gives way and back towards 1 in `fade_in_seconds`, from its current value; the camera volume sets it to 0 at once. Each pixel of the mesh is kept when v is above an ordered 4 × 4 Bayer threshold read at its position in the viewport, so v = 0.5 keeps exactly half of the pixels; colour and depth reject the same pixels, the shadow stays whole. v = 1 costs one branch in the pixel shader, v = 0 is `Hide`.
- The fade advances once per game frame, by the unscaled time since the pair was last drawn; all times are in seconds.
- A picture with no continuity takes its final visibility at once, both ways, without the show delay of earlier hits: the first picture of a camera (a view switched to a new camera included), a marker enabled again, and a cut of the camera. A cut is `ResetInterpolation()` on the camera or on the root of its entity (which cuts the cameras of the entity's component list and the scene children of its components, at any depth), with or without a render clock, or the cut of a [`CameraShot`](cutscene_commandes_sequentielles_async_coroutine.md#camerashot-adr-0355). Game code that teleports a camera calls `ResetInterpolation()` on it, as it does for the interpolation.
- `CameraOccluderSystem.GetVisibility(occluder, camera)` gives the visibility of the last view of a camera (1 when never tested).

## Debug and counters

- `World.DisplayCameraOccluders` (not saved) draws what the last game view tested: the segment in yellow, the camera volume as three cyan circles, the box of each touched marked entity in red (camera volume) or orange (segment only).
- `RenderStats` of the view: `CameraOccludersTested`, `CameraOccluderTrianglesTested`, `CameraOccludersHidden`, `CameraOccludersFaded` (markers fading out or in) and `CameraOccludedItems` (meshes taken out of the colour and depth passes). The system keeps the same counters for the last view (`LastViewOccluders*`).

## Demo and tests

- "Camera occluder demo" (see [demos-check-notes.md](demos-check-notes.md#camera-occluder-demo)): a cutscene camera rises through a beam while it aims at a character, in four modes (no marker, hidden by boxes, hidden by triangles, dithered), with autonomous captures.
- Tests: `CameraOcclusionGeometryTests`, `CameraOccluderComponentTests`, `CameraOccluderSystemTests` (aimed point, volume, views, delays, fades, allocation), `CameraOccluderEditorTests`, `CameraOccluderGpuTests` (hidden colour and depth, shadow kept, through a world draw), `CameraOccluderDitherGpuTests` (exact pattern, depth, shadow, skinned meshes, picture offset and scale, NativeFit viewport, fallback), `CameraOcclusionDitherShaderCoverageTests`.

## Cost

The triangle test is not bounded: when the box of a mesh is touched and no triangle is, every triangle is read at each view, once more for the three inside rays when the eye is inside the box of a closed mesh (Debug build: about 5 to 7 ms per view for 50,000 triangles of an open mesh whose box holds the eye, about 13 to 15 ms per view for a closed mesh of 50,000 triangles with the eye inside; Release not measured). Whether a mesh is closed is established once, at its first inside test (6 to 45 ms for 50,000 triangles in Debug), then kept. For dense scenery prefer `test: Bounds`, or put the marker on a light piece (a low-polygon entity that stands for the part in the way) rather than on the dense mesh. Nothing new is allocated per frame in steady state, a fade included; the record the static renderer already allocates for each submitted mesh grows by 16 bytes (the occlusion and its marker), marked or not; triangles are tested only after a box hit. A fading static mesh leaves the instanced batches for the time of the fade. The shaders grow by one varying and one constant; the compiled OpenGL lit effects grow by about 1 to 2 %.

## Limits

- The kept target and the box of a skinned mesh are logic values: at most one step behind an interpolated camera.
- No camera collision, no physics or GPU-query test; sprites, particles, tiles and interface elements never give way.
- A material whose shader has no dither (a project effect, ADR-0297) is hidden for the whole fade, scene depth included, with one note naming the entity and the material.
- Without temporal anti-aliasing the dither stays a fixed pattern of the screen pixels during the fade.
- A camera track that starts or loops with a jump, a cutscene gesture of no duration that places the camera entity, and a camera moved by a script without `ResetInterpolation()` are not cuts: the scenery fades. A camera of a child entity is not cut by a reset of the parent's root: reset the child's root too. A view switched back to a camera it drew less than 2 s before goes on from that camera's fade, advanced by the time away.
