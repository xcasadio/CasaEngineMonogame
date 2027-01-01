# ADR-0596: A gizmo gesture is computed from the press

- **Status**: Accepted
- **Date**: 2026-12-31
- **Source**: this chantier: `openspec/changes/recreate-editor-gizmo/design.md`, decision D2, approved by the author on 2026-12-31; defects G1, G5 and G10 of `docs/audits/gizmo-audit.md`

## Context

- The angle of a rotation was the pointer step multiplied by the duration of the frame, so it depended on the frame rate.
- A scale added world units at each frame, so its result depended on the distance of the camera and on the path of the pointer.
- A mode key worked during a gesture.
- A move was already computed from the plane fixed at the press (ADR-0433).

## Decision

A gesture keeps what was there at the press (poses of the objects, pivot, axes, camera, pointer) and computes the new poses at each frame from that and the current pointer. Neither the time, nor the number of frames, nor the path of the pointer counts. It applies to the move, the rotation and the scale.

Two things keep a trace of the path: the number of turns of a rotation, and Shift. Pressing or releasing Shift takes a new start point, for the pointer and for the applied value, snap included, so that the object does not jump; then the hand is ten times slower and the steps are counted from that value. With the grid, an axis goes to a line only once the hand has moved it half a step, from the press or from the last change of Shift, and keeps its value until then: the centre handle does not move an axis the hand did not, and the object never moves against the hand.

A change of space, pivot or snap during a gesture applies to the next one.

**Amended 2027-01-01 (decision of the author, after the trial of the gizmo).** A snapped value goes to the nearest step, not to the step before it: +2.6 on a step of 1 gives +3 and -1.7 gives -2. Half a step goes away from zero both ways. A scale never rounds to zero or below: the step above is taken. The marks are counted from the same point as the value.

Alternative: keep accumulating the steps of the pointer. Not taken: it is the cause of the defects above.

## Consequences

- The pointer back at the press puts each object back at its start pose, unless a full turn was made or Shift was used.
- The calculation needs no graphics device and no `GameTime`, and is tested alone (`CasaEngine.Editor/Runtime/TransformGizmo/`).
- The speed of a rotation and of a scale is not the one of the old gizmo.
- ADR-0433 stays: the move uses the same plane (`GizmoDragPlane`).
