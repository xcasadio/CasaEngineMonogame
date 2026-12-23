# ADR-0386: A camera shot point may orbit the other point

- **Status**: Proposed
- **Date**: 2026-12-22
- **Source**: this chantier: `docs/tasks/camera-shot-relative-point-tasks.md` (choices P1 to P13, open points O1 to O11; O3 and O11 answered by the author on 2026-12-22, the others taken at their recommendation). Builds on [ADR-0354](0354-cutscenes-drive-virtual-camera-shots.md), [ADR-0351](0351-a-game-driven-director-poses-camera-tracks-at-its-steps.md) and [ADR-0359](0359-opt-in-clip-anchor-pose.md).

## Context

A `CameraShot` (ADR-0354) poses the eye and the focus of a camera. Each point has an anchor (a fixed position, an entity, a bone, the centre of several entities) and an offset in world axes, resolved once when the action starts and then constant. No anchor reads the other point of the same shot, and nothing moves an offset during a shot: ADR-0354 lists "no orbit" among its known limits (open point O1 of its plan).

The case to cover: the focus slides toward a bone of an entity (a `linear` transition to a bone anchor); during the slide the eye turns around the current focus, with an angle that advances at a constant rate, a horizontal radius and a height that change linearly; the height is a height of the world, it does not follow the height of the focus; at the end of the orbit the eye stops where it is.

Modern engines do this with a position relative to a target read again at every update, written in orbit coordinates whose values are animated: Cinemachine Orbital Follow (horizontal, vertical and radial axes around a tracking target), Unreal `ACameraRig_Crane` (`CraneYaw`, `CranePitch`, `CraneArmLength` keyed by Sequencer) on an actor that moves, and in Godot a pivot node on the target, with the follow axis lock of the Phantom Camera extension for a single axis.

Facts of the code at `a065f1ec1`:

- `CameraShotRuntime.Pose` advances the eye, then the focus, then looks from the eye to the focus (`CameraShotRuntime.cs:311-329`); `Install` replaces the eye, then the focus, each replaced point first advanced to the start pass of the new one (`:269-291`). The two points are independent.
- A point that was never posed (`Started == false`) has `Current == Vector3.Zero`.
- `OrbitCameraComponent` (ADR-0148) owns the pose of its camera and is driven by the mouse; it is another writer of the camera, not usable from a shot.

## Decision

- **P1. Relative anchor.** A point may have the source `relative_to: "focus"`, exclusive of `position`, `target` and `targets`; `bone` is refused with it. Only the eye may be relative in this version (O2). Its centre is the current value of the focus of the same camera at this pass (`Focus.Current` after its pose, transition included), else, when no focus point is live, the target kept by the camera (`KeptTarget`). With neither when the action starts, the play fails with a message that names the camera.
- **P2. Pose order: always the same pass (author's answer to O3).** `Pose` advances the focus first, then the eye, which receives the centre of that pass: `Focus.Current` when `Focus.Started`, else `KeptTarget`. `Install`: (1) only when the replaced eye is relative, the live focus, if any, is advanced to the start pass (a second call at the same pass does nothing) and the centre of that pass is its value, else `KeptTarget`; a replaced eye that is not relative ignores the centre, and a new relative eye reads the focus at its first pose, which follows the focus; (2) the focus is replaced (the new one starts from that value and is not read before its first pose); (3) the old eye is advanced to the pass with that centre, then replaced. There is no "previous frame" mode and no key to choose. Shots without a relative anchor are unchanged: their points stay independent.
- **P3. `follow`** keeps its meaning: `true` reads the centre at every pass, `false` reads it once, at the first pose of the shot. The frozen end of an orbit is written with `orbit.hold_at_end` (P8), not with a second `follow: false` shot.
- **P4. Height lock.** `anchor_height: false` (default `true`) removes from the anchor read its component along the world up axis (`ResolveUp`): `anchor - up * dot(anchor, up)`. The offset and the orbit then give a height of the world. Valid for every anchor that reads an entity, a bone, several entities or the other point; refused by the validator with `position` (O4).
- **P5. Orbit offset.** Object `orbit` of a point: `degrees`, `radius`, `height`, `degrees_per_second`, `radius_per_second`, `height_per_second`, `seconds` (finite numbers, `seconds >= 0`, an absent key is 0) and `hold_at_end` (boolean, default `false`). The effective duration `d` is, on a game-driven clock, `seconds` rounded to whole steps by the rule of the transitions (`StepsFor(seconds) / StepsPerSecond`), and `seconds` under a director advanced by the world. At the time `t` of the shot (`(tick - StartTick) / StepsPerSecond` on a game-driven clock, the accumulated time otherwise), with `u = min(t, d)`: angle `degrees + degrees_per_second * u`, radius `radius + radius_per_second * u`, height `height + height_per_second * u`. The orbit offset is `radius * turn(up, angle) * ref + height * up`. The target of the point is the anchor (P4 applied) plus the resolved offset (P11 of ADR-0354, unchanged) plus the orbit offset; the transition of the point moves toward it as it does toward a followed anchor. The final values are `degrees + degrees_per_second * d`, and the same for the radius and the height.
- **P6. Frame of the angle.** The angle is in world axes: 0 degrees puts the point on the +Z side of the centre (`Vector3.Backward`); the positive direction follows the right-hand rule about the up axis, like `offset_turn_degrees`. With Y up the orbit offset is `(r sin a, h, r cos a)`. For another up axis, `ref` is the normalised projection of +Z on the plane perpendicular to the up axis, else +X when that projection is zero (O5). Orbital Follow also offers a frame bound to the target (recentring behind the target, its parent or a fixed centre); it is not taken.
- **P7. Play parameters.** `offset_scale`, `offset_turn_degrees` and `offset_add` apply to `offset` only, not to `orbit` (O6).
- **P8. End of the orbit.** After `d`, the orbit offset keeps its last value. `hold_at_end: false` (default): the point keeps following its anchor when `follow`. `hold_at_end: true` (author's answer to O11): the anchor is read a last time at the pass where `u` reaches `d`, then no more, like a `follow: false` anchor after its first read; the target of the point stays the one of that pass, and a point in `cut`, or whose transition is done, stops where it is, without a step. Without `seconds` (`d = 0`), `hold_at_end` freezes the point at its first pose. `wait: true` also waits for the end of an orbit over the same `d`: the longest of the `seconds` of the `linear` and `ease` laws and of the `d` of the orbits, then the `damp` laws (O7).
- **P9. Additive format.** Keys `relative_to`, `anchor_height` and `orbit` of a point, written only when they differ from their default; `schema_version` unchanged; existing files load and save byte for byte. Format errors are named by their path (`eye.orbit.degrees`).
- **P10. Cost.** Nothing is allocated per pass: the centre is passed by value to the advance of the point, the orbit is a computation on fields of the point.
- **P11. Editor.** Rows `eye.relative_to` (none or `focus`), `eye.anchor_height`, `eye.orbit.*` and the check box `eye.orbit.hold_at_end`; under `focus.` the same without `relative_to`, which would always be refused. A point set back to its defaults is removed, the new fields included.
- **P12.** Constant rates only: the arrival keeps the transition laws (O8). A curve per axis would be a separate work.
- **P13. Limit.** The centre is the focus of the live shot of the same camera in the same director. When a cutscene played by another director (a companion cutscene, ADR-0382) poses the focus of this camera, the eye sees it only through `KeptTarget`, with the value of the previous pass.

Alternatives not taken:

- **A. Relative anchor and height lock without an orbit law**: the game writes one shot per step of the orbit (20 to 70 shots per orbit), unreadable in the editor and copying the cadence of a source instead of describing the motion. It is the subset delivered before the orbit offset.
- **C. Pivot node**: the camera of a shot has no parent (P9 of ADR-0354); a writer of the pivot would need this same relative anchor, plus an entity.
- **D. The game recomputes the centre** in an entity the eye follows: the game would redo a camera law outside cutscenes.

## Consequences

- One action describes an orbit around a moving centre, editable in the Inspector, as with Orbital Follow or a crane rig.
- The focus is always posed before the eye. This changes nothing for shots without a relative anchor; for a relative eye, the centre is never one pass late.
- An older engine refuses an eye that has only `relative_to` ("needs exactly one of position, target and targets") instead of playing it wrong; it would silently ignore `anchor_height` and `orbit` next to another source.
- The sine and cosine of the engine are exact: a game that wants to reproduce a whole sine table of another program differs slightly (a question of the game, outside the engine).
- Not covered: a focus relative to the eye (O2), the sphere and three-ring orbit styles, a pitch of the orbit, a curve per axis, play parameters for the orbit, an orbit frame bound to the target.
