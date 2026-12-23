# ADR-0354: Cutscenes drive virtual camera shots

- **Status**: Proposed
- **Date**: 2026-12-14
- **Source**: this chantier: `docs/tasks/cutscene-camera-shots-tasks.md` (decisions D1 to D3 and choices P1 to P11 approved by the author on 2026-12-14). Builds on [ADR-0346](0346-a-camera-track-may-follow-an-entity-or-a-bone.md), [ADR-0351](0351-a-game-driven-director-poses-camera-tracks-at-its-steps.md) and [ADR-0352](0352-a-camera-action-chooses-the-track-it-plays.md).

## Context

A cutscene can frame a scene only through a `.cameratrack` (ADR-0266): a list of absolute keys (position, rotation, field of view) with no point to look at and no anchor. `PlayCameraTrack` can follow an entity or a bone by adding a world-axes offset to the key position (ADR-0346), but the camera orientation stays keyed. No action aims a camera at a point, damps toward a moving target, or returns a camera to rest. Engines in wide use solve this with virtual cameras (a followed point for the eye, an aimed point for the target, damping), as the virtual cameras of a Timeline-driven camera system do. The author chose this form on 2026-12-14 (D1).

Facts of the code at `112b5d3b4`:

- A camera is posed by `PerspectiveCameraComponent.SetPositionAndTarget(position, target)`, up vector `Vector3.Up`, no roll; it throws when the target equals the position or is vertical.
- A bone is read by `TryGetJointSource`, private to `CutsceneActionCoroutineFactory`.
- A play receives named numeric parameters (`Play(asset, roles, parameters)`, read by `TryGetPlayParameter`), already used by two actions.
- A game-driven director poses camera tracks in a phase of `Step()` after the coroutines (ADR-0351); each `Play` of a `CameraTrackComponent` increments `PlayGeneration`.

## Decision

- **D1. Virtual camera shots.** A cutscene frames a scene with shots: an eye point and a focus point, each with its own transition. The `.cameratrack` format and the `PlayCameraTrack` and `StartCameraTrack` actions do not change.
- **D2. Base.** This work starts from the result of the driven-camera chantier (ADR-0351 to ADR-0353), contained in `main` at `112b5d3b4`.
- **D3. This record** carries the decision (ADR-0354).
- **P1. One action.** A single `CameraShot` action with optional `eye` and `focus`, each with its own transition; an absent point keeps its live value. Two parallel sequences of shots move the eye and the focus at different rhythms.
- **P2. Anchors.** A point is an absolute `position`, or a `target` (name or `$role`) with an optional `bone`, or a list `targets` whose roots' centre (mean of positions) is taken, plus a world-axes `offset`. `follow: true` (default) rereads the anchor every step, `false` reads it once at the start of the shot.
- **P11. Offset set by the play.** An anchor may name play parameters that, in this order, scale the offset per axis (`offset_scale`: three names), turn it around the world up axis (`offset_turn_degrees`: one name) and are added to it (`offset_add`: three names). A parameter missing at play time is a named error, like `start_seconds_add`. The game computes these values for the entities it binds to roles.
- **P3. Transitions.** `cut`, `linear` and `ease` (half cosine, `0.5 - 0.5*cos(pi*t)`) over `seconds`; `damp` over `half_life_seconds`, the final value set exactly once the gap falls under `tolerance` (default 0.001 unit). On a game clock, a half-life of one step gives exactly half the gap per step.
- **P4. Lifetime.** The shot stays live after its transition, with its anchors followed, while the cutscene plays; at the end of the play the camera keeps its last pose and last target (P5). `wait: true` (default) ends the action at the end of the transition, `wait: false` at once.
- **P5. Starting point.** The eye starts from the camera position; the focus starts from the last target posed on this camera, kept by `PerspectiveCameraComponent` (additive read-only property, set by `SetPositionAndTarget` and by shots, cleared when a camera track poses; a direct write of the orientation by the game does not clear it, and the documentation says so). A shot of a new play therefore continues the target of the previous play. Without a kept target, the focus starts from a point in front of the camera at the distance of the new target.
- **P6. Orientation.** Look from the eye to the focus, up vector `ResolveUp(world)`, no roll, field of view unchanged. A focus at the eye or on the vertical keeps the previous orientation and writes a single warning per shot.
- **P7. Pose phase.** The same phase as camera tracks: on a game clock, in `Step()` after the coroutines (ADR-0351); under the world director, after the world update (ADR-0346). Interpolated rendering restarts at a cut.
- **P8. Tracks.** A shot stops a track playing on the same camera; a `Play` of a track on that camera (new `PlayGeneration`) ends the live shot.
- **P9. Camera.** The camera must have no parent and carry a `PerspectiveCameraComponent` (same rule as tracks, ADR-0266).
- **P10. Bones.** A bone is read by a helper common with the follow of ADR-0346, drawn from `TryGetJointSource` (same named failure message); a source lost during following keeps the last value and writes a single warning (rule of ADR-0346).

Rejected alternatives:

- **Two actions, `CameraEye` and `CameraFocus` (P1 b).** Two actions share one live shot and one starting rule; one action with optional points is simpler.
- **Offset in the entity's local axes (P2 b).** It would couple the offset to the entity's rotation and scale; the play parameters (P11) give the game the control it needs.
- **Damping as a fraction per step (P3 b).** It depends on the step rate; a half-life does not.
- **The shot dies with the action (P4 b).** A followed point would freeze at the end of the transition.
- **Refuse a transition without a kept target (P5 b), throw on a degenerate look (P6 b), pose inside the coroutine (P7 b), refuse a shot on a playing camera (P8 b), accept a parent (P9 b), stop the shot at the loss of a bone (P10 b).** Each makes a routine cutscene fail or pose out of step with the other camera paths.

## Consequences

- A game can frame a scene from a cutscene, cut or blend between shots, follow a moving bone and return to a rest pose with a damped shot at fixed points, without a new action.
- Existing files and tracks are unchanged; the new action and keys are additive, and default values (`follow`, `wait`, `tolerance`) are not written.
- `PerspectiveCameraComponent` gains a read-only kept target; `CameraTrackComponent` clears it when it poses.
- The live shot list is held by the director and posed without allocation, LINQ or closure.
- Known limits: no orbit (open point O1), no animated field of view or roll (O3), no priority mixer of several virtual cameras, no camera collision. The centre of several entities is the mean of their roots (O2).
- The editor gains `CameraShot` rows in the cutscene inspector, a demo (`CutsceneCameraShotDemo`) and the documentation of the format ("CameraShot" in `docs/engine/cutscene_commandes_sequentielles_async_coroutine.md`) follow in the same plan.

Refinements found while implementing (the choices above stand):

- The last shot of a play that ends is posed one more time at that end, so a play chained by `Ended` does not lose it (P4).
- An action with `wait: true` ends after the timed laws last their `seconds`, and a damped law when it is within its `tolerance`.
- A shot that replaces a live one advances the old one to the current step before starting from its live value, so no step is repeated (P5).
- A play parameter that a point names and that is not supplied makes the play `Invalid` before anything starts, with a message that names the parameter and the cutscene (P11).
- A direct write of the camera orientation by the game does not clear the kept target (P5); this is documented as a limit.
