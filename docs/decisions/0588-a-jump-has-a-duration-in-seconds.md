# ADR-0588: A jump has a duration in seconds

- **Status**: Accepted
- **Date**: 2026-12-31
- **Source**: this chantier: `openspec/changes/archive/2026-12-31-follow-elapsed-time-everywhere/design.md` (D4), approved by the author

## Context

`JumpMove` counted the calls of `Step`: a jump of 12 steps lasted 12 updates of the controller, so without a fixed step its duration followed the frame rate.

## Decision

- A jump takes a duration in seconds, through the named factory `JumpMove.WithDuration(start, target, arrivalTriangleId, duration, height)`. `Duration` and `ElapsedTime` replace `StepCount` and `StepsDone`.
- The public constructor is removed, without `[Obsolete]`: changing only the type of the parameter would let a number of steps be read as seconds, with no error.
- The end is reached within one hundredth of a step of the duration, so that a duration of N steps ends on the N-th.

## Consequences

Code that builds a jump no longer compiles and must be adapted: `duration = steps x duration of a step`. With a fixed step the positions are then the ones it had; with a variable step the duration is constant at every frame rate. This amends [ADR-0271](0271-a-character-hands-its-position-to-a-jump-or-a-ladder-move.md) on how the length of a jump is given.
