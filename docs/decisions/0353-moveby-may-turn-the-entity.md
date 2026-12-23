# ADR-0353: MoveBy may turn the entity

- **Status**: Proposed
- **Date**: 2026-12-14
- **Source**: this chantier: `docs/tasks/cutscene-driven-camera-tasks.md` (choice P10 approved by the author on 2026-12-14). Amends [ADR-0303](0303-cutscenes-drive-entity-gestures.md) P5.

## Context

A sequence that makes an entity leap or step aside wants the entity to turn while it moves, in one action. Engines in wide use do it with a transform track that carries a rotation next to the position. `MoveBy { entity, offset, seconds }` (ADR-0303 P5) moves only; `FaceEntity` turns only, toward a target.

Facts of the code at `2336c4484`:

- `MoveBy` computes at the start `to = from + Transform(offset, root.Orientation)` once, in the frame of the start; the loop writes `Lerp(from, to, p)` by `GestureProgress` and writes the exact end value, then `ResetIfPlacement` only if the entity moves.
- `FaceEntity` turns about `ResolveUp(world)` (the up axis of the physics space policy, otherwise `Vector3.Up`): `to = Normalize(Concatenate(from, CreateFromAxisAngle(up, yaw)))`. Its key `yaw_offset_degrees` is a number in degrees, positive counter-clockwise seen from above, and is always written.
- A kinematic body follows an orientation write as it follows a position write (`PhysicsBaseComponent`); a dynamic body and a character controller are refused at the start by every transform gesture (ADR-0303 P8).
- `MoveRelative` writes its optional key `stop_distance_add` only when it is given.

## Decision

- **P10. An optional `turn_degrees` key on `MoveBy`.**
  - **D1. Axis.** `ResolveUp(world)`, as `FaceEntity` (ADR-0303).
  - **D2. Sign.** Positive is counter-clockwise seen from above (right-hand rule about the up axis).
  - **D3. Writing.** The orientation written at progress `p` is `Normalize(Concatenate(from, CreateFromAxisAngle(up, radians * p)))`, from the orientation at the start. It keeps the direction and the turns of 360 degrees and more, which a slerp from the start to the end cannot.
  - **D4. Only when it turns.** The orientation is written only when the angle is not zero, so a `MoveBy` that does not turn does not undo a rotation made by another action.
  - **D5. Exact end.** The final orientation is the value computed for `p = 1`, exact.
  - **D6. Zero seconds.** `seconds = 0` turns at once. `ResetIfPlacement` runs when the entity moves or turns.
  - **D7. The offset.** It stays computed once at the start, in the orientation of the start, whatever the turn.
  - **D8. Format.** The key is saved only when it is not zero (the pattern of `stop_distance_add`); it is a number in degrees, a value that is not a number is a format error named by its key, and there is no bound. `schema_version` does not change. An engine without the key moves without turning.
  - **D9. Editor.** A number row with no limit after `seconds`; the read-only document shows it only when it is not zero.

Rejected alternatives:

- **Always write the key, as `yaw_offset_degrees` does (P10 b).** Every existing file would change at its first save.
- **A slerp from the start to the end orientation.** It takes the short way, so it loses the direction and the turns of 360 degrees and more.
- **A new action for a turn without a move.** `FaceEntity` and `MoveBy` with a zero offset already cover it.

## Consequences

- A `MoveBy` of a zero offset with a turn is a rotation of a given duration. A `MoveBy` and a `FaceEntity` that run in parallel on one entity both write the orientation: the last write of a step wins.
- Existing files load and save as before; the physics refusal of ADR-0303 P8 applies unchanged to the turn.
- A turn larger than 180 degrees in one step is drawn the short way by the render interpolation (ADR-0349), as any rotation of a logic step is; with `seconds = 0` the reset avoids drawing the turn.
- Amends ADR-0303 P5 (`MoveBy { entity, offset, seconds, turn_degrees }`).
