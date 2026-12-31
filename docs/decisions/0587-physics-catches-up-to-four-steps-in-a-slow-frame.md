# ADR-0587: Physics catches up to four steps in a slow frame

- **Status**: Accepted
- **Date**: 2026-12-31
- **Source**: this chantier: `openspec/changes/archive/2026-12-31-follow-elapsed-time-everywhere/design.md` (D3), approved by the author

## Context

`PhysicsEngineSettings.MaxSubSteps` was 1: the time beyond one step of 1/60 s in a frame was dropped, so bodies moved slower under 60 frames per second. The character motion already catches up to four steps per frame (`CharacterMotionSystem.DefaultMaxStepsPerFrame`). The contact buffer was cleared before each step, so only the contacts of the last step of a frame were raised.

## Decision

- `MaxSubSteps` is 4 by default, so the bodies move at the right speed down to 15 frames per second. Below that, the time beyond four steps is still dropped, so a slow frame does not make a slower one.
- The contacts of all the steps of a frame are kept together and raised after the frame: a brief contact of an intermediate step is signaled.
- There is no unlimited number of steps.

## Consequences

- A game that was tuned under 60 frames per second moves faster than before: about twice as fast at 30. `MaxSubSteps = 1` gives the old behaviour back.
- A slow frame costs up to four physics steps. Measured in a Release build with 300 awake boxes on a floor: 1.4 ms per frame with one step, 4.4 ms with four.
- A contact that begins and ends within one frame is raised as a hit, and ends on the next frame that runs a step.
- `GetContactPoints` returns the points of every step of the frame, so it can return more points than before.
