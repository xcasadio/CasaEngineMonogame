# ADR-0168: A character controller moves on a triangle field as a circle through the stateful mover query

- **Status**: Accepted, amended by ADR-0283
- **Date**: 2026-11-26
- **Source**: this chantier: `docs/tasks/triangle-collision-field-tasks.md` (task T5.1; decisions D1 and D13)
- Amended by ADR-0283 on 2026-12-04: `CharacterFieldMoveMode` has a third value, `HeadingDeflect`, the heading and deflection mode of the walking controller; the two values of the Decision below are unchanged.

## Context

- The field stage of `CharacterControllerComponent` samples the four corners of its footprint on `World.CollisionField`, axis by axis, with the step height, and advances a blocked axis to the contact (ADR-0045); the movement obstacle probe is asked first (ADR-0047). Its ground is the highest of the four corners.
- On a triangle field (ADR-0165), the walkable area is defined by the links between triangles, not by heights: a footprint corner that hangs over a border, or over a blocked neighbour, stops a move that the field allows for the centre, and a link between two triangles of different heights is walkable by construction.
- Decision D1 of the plan asks for a stateful move query used by a new controller mode; existing behaviour must not change.

## Decision

- `CharacterControllerSettings.FieldMoveMode` (`CharacterFieldMoveMode`): `Footprint` (default, the existing stage) or `TriangleMover`. Serialized additively as the string `field_move_mode`; an absent key reads as `Footprint`; an unknown or numeric value is rejected.
- `TriangleMover` applies when the world's field implements `ITriangleFieldMover` and its up axis equals the controller's; otherwise the controller silently uses `Footprint`.
- In `TriangleMover` mode the probe is still asked first, axis by axis, as before; the corner test is skipped. Then one `Move` query takes the foot centre to the probed target with radius `Settings.Radius` and blocking mask the low byte of `WalkabilityMask`. The field's result replaces the horizontal amounts; an axis is curtailed when its amount changed by more than 1e-5. Off the field, the horizontal move is curtailed to zero, as the footprint mode blocks a move without ground.
- The step height does not limit a crossing in this mode: a link between two triangles is walkable. Heights still come from the ground stage.
- The ground comes from one sample under the foot centre instead of the highest corner, with the same acceptance window.
- The controller keeps the triangle of the last query (`FieldTriangle`) and passes it back; it is forgotten (-1) on `Teleport`, on `RestoreStateSnapshot` and when the world's field changes. It is not part of the state snapshot.

## Consequences

- Existing controllers, files and tests are unchanged (default `Footprint`).
- A game picks the mode per character; the actor class is the controller's walkability mask.
- The reported ground normal stays the up axis, as in footprint mode; the slope of a triangle is only used for walkability.
