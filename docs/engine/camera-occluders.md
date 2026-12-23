# Camera occluders

> **Status:** Design only
> **Verified against:** `977287a20`
> **Summary:** Scenery marked as able to occlude the camera gives way, per view, when it crosses the segment from the eye to the aimed point or touches the camera volume: hidden with its shadow kept, or faded by a screen-door dither. Not implemented yet.
> **Code:** none yet (planned: `CameraOccluderComponent`, `CameraOcclusionTargetComponent`, `CameraOccluderSystem`, `CameraOcclusionGeometry`, `CameraOccluderDemo`)

Decision: [ADR-0394](../decisions/0394-scenery-may-give-way-to-the-camera.md). Plan: [camera-occluders-tasks.md](../tasks/camera-occluders-tasks.md).

## Use

Put a **Camera Occluder** component on a scenery entity. Its own meshes (the sub-meshes of its static models and its skinned meshes) give way to the camera; its child entities do not. To aim at an entity rather than at the kept target of the camera, put a **Camera Occlusion Target** component on the camera's entity.

```json
{
  "type": "CameraOccluderComponent",
  "response": "Hide",
  "test": "Triangles",
  "target_clearance": 0.5,
  "show_delay_seconds": 0.1
}
```

## Keys

| Key | Values | Default | Meaning |
|---|---|---|---|
| `response` | `Hide`, `Dither` | `Hide` | Hide the meshes, or fade them with a dither. |
| `test` | `Bounds`, `Triangles` | `Triangles` | Boxes only, or boxes then the triangles of static triangle-list meshes. |
| `block_segment` | bool | `true` | Give way when the eye-to-aimed-point segment is crossed. |
| `block_camera_volume` | bool | `true` | Give way when the camera volume (eye and near plane) is touched; always immediate. |
| `camera_radius` | ≥ 0, world units | 0 | Added to the radius of the camera volume. |
| `target_clearance` | ≥ 0, world units | 0.5 | Length removed from the segment at the aimed point. |
| `show_delay_seconds` | ≥ 0 | 0 | Time without a hit before the meshes are shown again. |
| `fade_out_seconds` | ≥ 0 | 0.15 | `Dither`: time to fade out. |
| `fade_in_seconds` | ≥ 0 | 0.3 | `Dither`: time to fade in. |

Camera Occlusion Target: `target_entity_name`, optional `bone`, `offset`.

## Rules

- Tested at the draw of each view, with the presented camera; a view that edits the world never makes anything give way.
- Aimed point: the target component, else the kept target of a perspective camera (a cutscene shot focus, the last `SetPositionAndTarget`) in world space, else none. A point behind the eye is ignored, and a kept target more than 5° off the view axis too (a direct turn of the camera does not clear it). A target bone is read in the pose of the last update.
- A hidden mesh leaves colour and depth but keeps its shadow; the entity itself stays visible for the game.
- Times are in seconds, on the unscaled game frame time.

## Limits

- The kept target and the box of a skinned mesh are logic values: at most one step behind an interpolated camera.
- No camera collision, no physics or GPU-query test; sprites, particles, tiles and interface elements never give way; no dither in project effects (hidden for the whole fade).
