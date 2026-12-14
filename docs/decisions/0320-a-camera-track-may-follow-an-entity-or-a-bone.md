# ADR-0320: A camera track may follow an entity or a bone

- **Status**: Proposed
- **Date**: 2026-12-14
- **Source**: this chantier: `docs/tasks/cutscene-camera-follow-tasks.md` (decisions D1 to D10; plan approved by the author on 2026-12-13, execution confirmed on 2026-12-14); the rule on the commit order is the answer to open point O1, given on 2026-12-14 by the designer of `RenderInterpolationClock.Commit` and [ADR-0323](0323-logic-steps-are-drawn-interpolated.md). Extends [ADR-0266](0266-a-camera-track-plays-a-keyed-pose-on-the-video-clock.md) and [ADR-0317](0317-a-cutscene-sound-may-be-placed-on-a-bone-and-follow-it.md).

## Context

A cutscene camera that accompanies a moving model (a character that runs, a creature that jumps) needs a position that depends on the model, whereas a `.cameratrack` (ADR-0266) holds fixed world poses. Engines in wide use do it with a virtual camera that follows a target (Cinemachine's Follow) or a position constraint on a bone, not by recomputing the track for each position of the model.

Facts of the code, read before this decision:

- `CameraTrackComponent.SetPose` is the single entry through which every pose reaches the camera (the frame sampler and the time sampler both end there). With a video clock, `Update` poses nothing and a `step` track poses only when the picture changes.
- ADR-0317 P2 defines how a bone is found: in the mesh that `PlayClip` would use, with three named failures. `CutsceneActionCoroutineFactory` already reads the origin of a joint in the current pose.
- `follow` is a third entity field of an action, after `entity` and `toward`: the validator, the role editing of the editor and `SetCutsceneRolesCommand` each know the two others by key.
- The loader checks no unknown key: an engine without `follow` and `bone` ignores them and plays the track without following.
- With render interpolation (ADR-0323) the drawn state exists only in an open render scope, where writing a `LocalTransform` is forbidden (`DEBUG` guard). A camera that follows therefore reads the logic pose, not the drawn one. A step is captured by `Commit`, which reads the transforms at that moment; the pose of a skinned mesh is taken once the image is over.
- A director on a clock driven by the game refuses `PlayCameraTrack` (`CutsceneDirector`), and a director of the world refuses a render interpolation clock. A followed track drawn interpolated is therefore played by a director of the world, while the model is posed by a director of steps; both roots are attached to one clock by their owners (a director attaches the roots it poses, never a camera).

## Decision

- **D1. Two optional keys.** `PlayCameraTrack` gains `follow` (an entity name or a `$role`, ADR-0302) and `bone` (a text). A blank text is "not given". Each key is saved only when given, so a file without them loads and saves as before. `bone` without `follow` is refused by the validator; a value that is not a text is a format error named by its key. The `.cameratrack` format does not change.
- **D2. The key becomes an offset.** While the track plays, the pose written is the key's position **plus** the current world position of the source, in world axes; the orientation, the field of view and the depth range are the key's. The source is the origin of the bone in the pose of the mesh, or the world position of the root of the followed entity. Without `follow` nothing is read and nothing is copied: the poses are those of before. World axes, not the axes of the entity: the follow has no rotation binding, as Cinemachine's Follow without a rotation binding (an option "turn with the entity" may come later).
- **D3. Resolved at the start.** The source is resolved when the action starts, by the rule of ADR-0317 P2 (the mesh of `PlayClip`; no mesh, no pose, no bone each fail and name the entity and the bone); the lookup is the one of `PlaySound`, cut in two, not a second search. The play fails, with a message that begins with `PlayCameraTrack`, when the entity is not found, is the camera itself (its position would drift with each pose), has no root, has no usable bone, or cannot be read at the start.
- **D4. One entry, a repose at each update.** The component receives the source with the play (`Play(source)`, internal; `Play()`, `Stop`, the end of the track and the release clear it). `SetPose` adds the source before writing the camera. With a source only, the component keeps the last sampled pose and poses it again, by `SetPose`, at each `Update` while the track plays, so a `step` track or a track on a video clock follows between two pictures. Nothing is allocated per update.
- **D5. The follow ends softly.** If the entity leaves the world, or the source can no longer be read, the follow stops without failing the track: the camera keeps the last offset added, the track goes on, and one warning is logged (never one per frame).
- **D6. A role field.** `follow` counts as a use of a role: the validator refuses an undeclared `$role`, a role rename rewrites `follow` in the same history entry as `entity`, and a removal is refused while `follow` uses the role.
- **D7. Sampling is untouched.** `CameraTrackAsset`, `step`, `linear`, Hermite, the video sprite and the video player do not change.
- **D8. Render interpolation: the commit comes after every write of the step.** A `Commit` validates the state of a step, so it comes after every write of that step on attached components, **a camera that follows a bone included**: the bone and the camera are captured in the same step and interpolated together. The camera reads the exact logic pose of the bone on the same clock and is committed in the same step; reading the interpolated pose would add a second lag, and writing during the draw is forbidden. The safe points for a game are the **gameplay proxy of the world**, called at the end of `World.Update` (after the entities, the removals and the pending moves), or the owner of the step posing the following camera itself just before its `Commit`. **A proxy of an entity is not a safe point** (its place among the entities is not guaranteed). The render interpolation work adds the same rule to [render-interpolation.md](../engine/render-interpolation.md), the reference for the clock. Measured in `PlayCameraTrackFollowRenderInterpolationTests` (30 steps per second, a bone that moves 0.3 unit per step, frames of zero, one or two steps, a render scope open):

  | Order | Saccade | Bias |
  |---|---|---|
  | Commit after `World.Update` (V1, supported) | 3.8e-6 | +0.05 (constant) |
  | Commit by the gameplay proxy of the world (V1) | 3.8e-6 | +0.05 (constant) |
  | Commit before the entities are updated (C1, counter-example) | 0.27 | -0.25 |
  | Same, exactly one step per frame | 5.7e-6 | -0.25 |
  | Camera not attached to the clock (witness) | 0.477 | 0.185 |

  The saccade is the largest change of the gap between the drawn camera (minus the key's offset) and the drawn bone from one drawn frame to the next; the bias is the constant gap. The bias is written, not corrected.
- **D9. Additive serialization.** `schema_version` does not change. An engine without `follow` and `bone` ignores them and plays the track without following.
- **D10. Editor.** `follow` is an entity text row (the `$role` choices, then the entities of the preview world), `bone` a text row, after `entity`; the summary reads `PlayCameraTrack  camera  follows entity:bone`; the read-only document shows each key only when given; the timeline projection does not change.

Rejected alternatives:

- **Recompute the track for each position of the model.** It repeats the work of the author for each model and breaks when the model moves differently.
- **A rotation bound to the entity.** It is not needed to follow a head or a root, and the source this was written for turns only the whole scene, already baked in the keys. Left to a later option.
- **Read the drawn pose of the bone.** It exists only in a render scope, where the camera cannot be written, and would add a second lag to the draw.
- **A commit made by the engine at the end of `World.Update`.** It would make every frame a step, and the step is the owner's choice (a fixed rate lower than the screen).
- **Fall back to the root when the bone is missing.** A typo or a changed skeleton would go unnoticed (as in ADR-0317).

## Consequences

- Existing files load, play and save as before. An engine without these keys ignores them and plays the track, without following.
- A game that draws a following camera interpolated must commit its clock after the update of the entities (D8). A commit placed before it draws the camera one commit late and shakes against the model. `CutsceneManualClockDemo`, whose update precedes `World.Update` and commits there, shows the counter-example for a model alone; `CutsceneCameraFollowDemo` builds the supported order with a `Demo.PostUpdate` hook.
- The followed entity and the camera are attached to the same clock by their owner; a director attaches the entities it poses, never a camera.
- The offset is in world axes; a camera that must turn with the entity needs a later option.
- `StartCameraTrack` does not follow: only the action that waits for the track does.
