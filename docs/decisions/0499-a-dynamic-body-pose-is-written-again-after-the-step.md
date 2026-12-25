# ADR-0499: The pose of a dynamic body is written again after the physics step

- **Status**: Accepted
- **Date**: 2026-12-25
- **Source**: this chantier: the author's choice after the investigation of physics volumes drawn away from their meshes in pause (branch `fix/dynamic-body-drawn-pose`)

## Context

`CasaEngineGame.Update` updates the worlds (`GameManager.UpdateWorld`) before the game components, and `PhysicsSystemComponent` steps the physics after. `PhysicsBaseComponent.Update` copies the pose of a dynamic body to its entity during the update of the world, so the pose it copied was the one of the previous step: every frame drew a dynamic entity one step behind its body. In pause, or after a single step, the physics debug view showed the volumes away from the meshes.

## Decision

- After the step of each world, `PhysicsSystemComponent` calls `World.ApplySteppedBodyPoses`, which writes the pose of the dynamic bodies to their entities and moves those entities in the spatial index. It covers the components updated in the frame, so the update policies of entities are unchanged. The rules of the write are those of `PhysicsBaseComponent.Update` (child entities, mirroring parents, offset of the component).
- `PhysicsBaseComponent.Update` keeps its own write: scripts read the pose of the last step wherever their entity sits in the update.
- What was posed from an entity during the update is posed again when a body moved: `Follow2dCameraComponent`, a `CameraTrackComponent` that follows a source, and a camera shot with a following point. Each one redoes the step of the frame from the same state: dead zones, damping, transitions and track time advance once a frame. A camera that something else moved since is left alone.
- There is no new public API and no new public update order.

## Consequences

- The drawn frame, the audio listener and sources, shadows and attached components show the state of the step of that frame.
- **What a script reads changes in one case.** A script updated before the physics component of an entity read the pose of the step before the last one (N-2); it now reads the pose of the last step (N-1). A script updated after it reads N-1, as before. The physics of the frame has not run yet when scripts run, so none of them reads step N.
- A position written to a dynamic entity by a script without `SyncTransformFromScene` was overwritten at the next update of the component; it is now overwritten after the step of the same frame. To teleport a dynamic body, call `SyncTransformFromScene`.
- A body that did not move since its last write (asleep, or no step in the frame) is not written again, and nothing is posed again when none moved. Paused frames run nothing. Nothing is allocated.
- Not posed again, so still one step behind a dynamic anchor: visual effects and trails anchored on an entity, the positions of held cutscene sounds, and the last frame of a camera track whose follow ends on it. World UI is updated before the worlds and lags as it did.
- A director on a game-driven clock poses its shots at its own steps; a shot it posed during the update of the world is redone at the same step.
