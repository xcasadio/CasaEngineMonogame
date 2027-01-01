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
- **D2. A derived shift, never written.** The camera adds the shift of the component to `PictureOffset` in its projection, as camera shakes are added to its view (ADR-0417). `PictureOffset` stays the authored place of the target in the picture. The shift is derived when the projection is read, so no update order matters, and a read changes no state.
- **D3. Settings.** `target_entity_name`, `target_offset` in world units and axes, and optional bounds `has_bounds`, `bounds_min`, `bounds_max`. The bounds are measured from the camera axis in picture heights, y down, so they hold for every window size and shape. Their defaults are valid. A maximum that is not above its minimum centres that axis and is reported, and never stops a world from loading.
  A target found by name is kept while it bears that name, then searched again. In a world that is not updated, such as the one open in the editor, a missing target is searched when the picture is read. When the followed point cannot be computed, the picture stays on the last point the update of the component kept, in picture heights and before the bounds.
- **D4. Bounds.** The visible window stays inside the bounds. On an axis where the window is larger than the bounds, it is centred on them.
- **D5. Changes during play.** A change of target, offset or bounds applies at once. `Follow` with a duration blends in world seconds, from the picture shown to the live place of the new target, with the linear and ease curves of camera shots. It remembers the whole picture shown, `PictureOffset` included, so a game that scrolled the picture itself hands it back without a jump.
  The update order does not show. A blend started during an update of the world counts the whole time of that update, wherever its caller runs in it, and a blend it replaces gives back what it had counted in the same update. So the picture leaves with the entities that start to move in that update, as the plain follow does. A call between two updates counts from the next one. Code that reads the offset before the component was updated sees the time of the updates already done.
  Bounds hold at every picture of a blend: a start that was inside them is clamped again when the window or the bounds change. A start outside, where a game scrolled the picture, comes back in on the way without a jump.
- **D6. Cutscenes hold the picture and give the pose back.** From the first track or shot it plays on the camera until its own end, whatever the cause, a cutscene alone frames the picture: the shift is zero. A track played outside a cutscene, or that outlives it, holds the picture until it ends. When the last holder ends, the camera goes back to the pose it had when the picture was taken, before `Ended` is raised, and the follow returns. The bounds are only valid for that pose.
  A cutscene that frames the camera and starts when another one ends, in `Ended` or by replacing it, goes on from the last picture of the first one: the view of the game is not shown between them. The pose the camera has after `Ended`, the one of before or the one a handler chose, is given back at the end of the last cutscene. A cutscene that frames the camera is one with a track or a shot on it anywhere among its actions; any other one leaves the view of the game at once.
- **D7. Drawn places.** In a render scope, the shift is computed from the drawn places of the target and the camera (ADR-0350). The elapsed time of a blend is a state of the logic: it is kept at the two last steps, each at the instant its clock dates it, and drawn between them, as camera shakes are (ADR-0417). A cut is never spread over a step.
- **D8. Editor.** The camera preview shows the followed picture, and a selected camera draws the bounds.

## Consequences

- A scrolling backdrop needs no game code, and its settings are edited in the inspector.
- A camera without the component keeps the same projection, bit for bit. Saving a world never writes a computed shift.
- Culling, picking and world-attached UI follow the picture, because they read the projection.
- The bounds depend on the field of view: changing it changes what a picture height covers.
- A camera without the component keeps the last pose of a track or a shot, as before. With it, a game that wants another pose than the one from before the cutscene writes it in `Ended`.
- Ambient occlusion rebuilds positions from the scale of the projection and ignores its shift. The error exists today with `PictureOffset` and becomes common with this component; it needs its own fix.
- Shadows without cascades stay centred on the camera or on `FocusPosition`, a video behind the view does not scroll, and a shake can show a little past the bounds.
- There is no dead zone, damping, rail or non-rectangular bound. They can be added later without changing the saved keys.
