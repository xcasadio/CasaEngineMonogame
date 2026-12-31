# ADR-0589: Sixty updates per second is the reference of the settings that were per update

- **Status**: Accepted
- **Date**: 2026-12-31
- **Source**: this chantier: `openspec/changes/follow-elapsed-time-everywhere/design.md` (D2, D5, D6), approved by the author

## Context

The author's rule of 2026-12-22 is that everything advances with the elapsed time. The steering force was added to the velocity once per update, the wander steering drew a new direction once per update, and an analog mouse entry was pressed by the movement of one update. Their settings were all chosen at 60 updates per second.

## Decision

A setting that was read per update is now read per sixtieth of a second, so nothing changes at 60 updates per second and no setting has to be redone:

- A mouse X or Y entry of an input mapping compares its `dead_zone` with the movement over 1/60 s, that is the movement of the update divided by the elapsed time times 60. Its `Value` stays the movement of the update, so the sum over a gesture is the distance whatever the frame rate. The wheel stays in notches. With no elapsed time, a mouse axis is not pressed.
- The steering force is multiplied by the elapsed time times 60 before the velocity is limited.
- The wander steering draws once per accumulated 1/60 s, four times at most in one update.

The steering is not moved to physical units (force per second), which would have meant redoing every setting.

## Consequences

A game tuned at 60 updates per second behaves as before. At other rates the steering and the mouse thresholds now behave as at 60. The factor of the steering is exact for a constant force only, so a small difference remains between update rates.
