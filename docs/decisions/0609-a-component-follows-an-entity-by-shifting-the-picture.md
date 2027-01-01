# ADR-0609: A component follows an entity by shifting the picture of a fixed camera

- **Status**: Proposed
- **Date**: 2027-01-01
- **Source**: this chantier: `openspec/changes/add-picture-follow-camera/design.md`, on main at `f65e42c5a`

## Context

A 3D scene set on a large painted backdrop keeps its camera still: moving it would slide the characters over the picture. When the backdrop is larger than the screen, the picture scrolls instead.

`PerspectiveCameraComponent.PictureOffset` shifts the picture, but nothing in the engine computes that shift from an entity. `Follow2dCameraComponent` (ADR-0148) is the only component that follows an entity, and it moves the camera in world X and Y. A game has to project its character, clamp the result and write it on every frame, with settings the inspector never shows.

Cinemachine has a target offset and a confiner, Unreal a target offset in world axes and timed view blends, Godot camera limits and an interpolated target. All three can shift a picture without moving the camera (lens shift, projection offset, frustum offset). The design file holds the links.

## Decision

- **D1. A component of its own.** `PictureFollowCameraComponent` sits beside a `PerspectiveCameraComponent`. `Follow2dCameraComponent` is not extended: what is driven, the space of the limits and the kind of camera all differ, and only the target name would be shared.
- **D2. A derived shift, never written.** The camera adds the shift of the component to `PictureOffset` in its projection, as camera shakes are added to its view (ADR-0417). `PictureOffset` stays the authored place of the target in the picture. The shift is derived when the projection is read, so no update order matters.
- **D3. Settings.** `target_entity_name`, `target_offset` in world units and axes, and optional bounds `has_bounds`, `bounds_min`, `bounds_max`. The bounds are measured from the camera axis in picture heights, y down, so they hold for every window size and shape.
- **D4. Bounds.** The visible window stays inside the bounds. On an axis where the window is larger than the bounds, it is centred on them.
- **D5. Changes during play.** A change of target, offset or bounds applies at once. `Follow` with a duration blends in world seconds, from the picture shown to the live place of the new target, with the linear and ease curves of camera shots.
- **D6. Cutscenes take the picture.** While a camera track plays or a camera shot lives on the camera, the shift is zero and the cutscene alone frames the picture. The follow returns when it ends, whatever the cause.
- **D7. Drawn places.** In a render scope, the shift is computed from the drawn places of the target and the camera (ADR-0350). It has no state of its own to interpolate.
- **D8. Editor.** The camera preview shows the followed picture, and a selected camera draws the bounds.

## Consequences

- A scrolling backdrop needs no game code, and its settings are edited in the inspector.
- A camera without the component keeps the same projection, bit for bit. Saving a world never writes a computed shift.
- Culling, picking and world-attached UI follow the picture, because they read the projection.
- The bounds depend on the field of view: changing it changes what a picture height covers.
- A track or a shot still leaves its last pose on the camera. A game that wants the pose from before the cutscene restores it.
- There is no dead zone, damping, rail or non-rectangular bound. They can be added later without changing the saved keys.
