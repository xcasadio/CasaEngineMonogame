# ADR-0499: The pose of a dynamic body is written again after the physics step

- **Status**: Accepted
- **Date**: 2026-12-25
- **Source**: this chantier: the author's choice after the investigation of physics volumes drawn away from their meshes in pause (branch `fix/dynamic-body-drawn-pose`)
- **Manual check**: the author validated the falling boxes of the Debug tools demo with the physics volumes on 2026-12-25.

## Context

`CasaEngineGame.Update` updates the worlds (`GameManager.UpdateWorld`) before the game components, and `PhysicsSystemComponent` steps the physics after. `PhysicsBaseComponent.Update` copies the pose of a dynamic body to its entity during the update of the world, so the pose it copied was the one of the previous step: every frame drew a dynamic entity one step behind its body. In pause, or after a single step, the physics debug view showed the volumes away from the meshes.

## Decision

- After each step of a world's physics, `PhysicsWorld` calls `World.ApplySteppedBodyPoses` (through an internal callback set when the context is created), so the game and a preview that steps its own physics behave alike. It writes the pose of the dynamic bodies of the components updated in the frame, parents before what hangs under them; the update policies of entities are unchanged. The rules of the write are those of `PhysicsBaseComponent.Update` (child entities, mirroring parents, offset of the component).
- A write happens only when the pose of the body, the place of the component or the mirrors above it differ from the last write. `PhysicsBaseComponent.Update` follows the same rule: scripts read the pose of the last step wherever their entity sits in the update, and nothing is written twice.
- Everything under a written component derives again what it had derived in `Update`: cached world matrices and bounds, `RenderProjectionComponent`, kinetic collision volumes, the collision bodies of static and animated sprites. The entities are then moved in the spatial index.
- `Follow2dCameraComponent`, a `CameraTrackComponent` that follows a source and a camera shot with a following point are applied again **only when the write moved their own target**. Each redoes the step of the frame from the same state: dead zones, damping, transitions and track time advance once a frame. A camera that something else moved since is left alone, and a target moved by a script behaves as before.
- There is no new public API and no new public update order.

## Where each value derived from a place stands

| Value | State |
|---|---|
| Attached cameras, attached components, bone attachments, lights, shadows | right: derived when read |
| World matrices, normal matrices, bounds, spatial index | derived again after the step |
| `RenderProjectionComponent` | derived again after the step |
| Kinetic collision volumes, sprite collision bodies | derived again after the step |
| `DepthSortable2DComponent` sort key, UI elements attached to the world, local-space particles | right: derived when drawn |
| 2D follow camera, following camera track, following camera shot | applied again when their target was moved |
| Audio listener and sound emitters | one step behind: they publish their position in `Update` |
| World-space particles, visual effects and trails anchored on an entity, held cutscene sounds | one step behind |
| Foot lock of a skinned mesh | one step behind: it runs with the animation in `Update` |
| Last frame of a camera track whose follow ends on it | one step behind |
| Scrolling and cellular layers | the game pushes their scroll from its own code during the update: behind a camera that was applied again after the step |
| What hangs under a camera that was applied again: what is read from its transform when drawn | right |
| What hangs under a camera that was applied again: what it derived in `Update` (`RenderProjectionComponent`, kinetic and sprite volumes, audio listener and emitters) | one step behind: applying a follow again writes the camera only, its subtree derives nothing again |
| `EffectQuadComponent` quads placed from a dynamic entity | one step behind: the game pushes their positions from its own code during the update |
| Orbit camera, camera shakes, neighbourhood and steering indexes | do not depend on it, or are prepared for the next frame |

## Consequences

- The frame that is drawn shows the bodies, what hangs under them and the cameras that follow them at the step of that frame. Above the step rate, a frame without a step writes nothing and the camera and its target stay together.
- **What a script reads changes in one case.** A script updated before the physics component of an entity read the pose of the step before the last one (N-2); it now reads the pose of the last step (N-1). A script updated after it reads N-1, as before. The physics of the frame has not run yet when scripts run, so none of them reads step N. Contact callbacks run before the write.
- A position written to a dynamic entity without `SyncTransformFromScene` is overwritten after the step of the same frame, also when its body sleeps; in a paused frame, which runs no step, at the next update of the component. To teleport a dynamic body, call `SyncTransformFromScene`.
- **A camera posed by a script from a dynamic entity is one step behind it**, because the script reads N-1 and the frame shows N. To follow a dynamic entity, use `Follow2dCameraComponent`, a camera track or camera shot that follows it, or attach the camera to the entity.
- Cost, measured with 4000 moving bodies on the development machine, Release build, median of a whole frame: 16 ms without the write after the step, 33 to 39 ms with a write in `Update` and another after the step, 14 to 16 ms with the single write kept here. A body that did not move (asleep, or a frame without a step) is not written but is not free: per dynamic component the depth is walked, the mirrors of the parents are read, and the world matrix of the component is composed and compared with the last write. Parents are ordered by a linear counting sort, skipped for a queue already in order. With 4000 bodies, half at depth 1 and half at depth 2, median of `ApplySteppedBodyPoses` alone: 0.8 to 2.3 ms asleep and 25 ms moving (11 to 13 ms and 35 to 37 ms with the insertion sort used first, which was quadratic there). Nothing is allocated once the buffers have grown. Paused frames run nothing.
- **A camera drawn through a render interpolation clock** (ADR-0350) keeps one more step of lag behind a dynamic target that is not on that clock: the clock captures the pose of the camera when its owner commits a step, during the update, before the physics step, and applying a follow camera again captures nothing (a cut excepted). The target is drawn at its logical place, so the drawn camera holds the older pose (measured by the review: 0.3 behind instead of 0.2 at 6 units per second).
- A shift of the group of a camera and its target (`ShiftEntities`, ADR-0323) shifts the positions the camera is applied again from, so they stay together in the frame of the shift.
- A director on a game-driven clock poses its shots at its own steps; a shot it posed during the update of the world is redone at the same step.
