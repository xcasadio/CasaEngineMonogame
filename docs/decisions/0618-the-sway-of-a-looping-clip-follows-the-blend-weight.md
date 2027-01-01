# ADR-0618: The sway of a looping clip follows the blend weight

- **Status**: Accepted
- **Date**: 2027-01-01
- **Source**: this chantier: `openspec/changes/keep-facing-in-animation-blends/design.md` (D1 to D4), approved by the author on 2027-01-01

## Context

The root motion of a step was the move of each clip weighted by its blend weight. A root that sways comes back to zero over a turn,
but while the weight changes the way out and the way back do not get the same weight: blending such a clip in and out left the
character turned. ADR-0579 accepted it as a limit of 5.7 degrees; repeated at some rhythms it reaches 49 degrees.

## Decision

- A looping clip whose root ends at the rotation it starts with, within 1 degree, and never leaves it by 90 degrees or more has a
  **sway**: its rotation at the current time, from the rotation it is held at. Every other clip has none.
- A step is the move without the sway plus the sway before and after it. Blend nodes and fades weight both as they weight the poses.
- The character is turned by the difference between the sway it was last given and the sway of the blend. The translation is blended
  without the sway and turned by the sway last given.
- `Play`, `PlayGraph`, `Stop`, `Seek` and a change of `Loop` during the playback start from the sway of the new pose without turning the
  character: what it was turned by stays. A move measured on the
  output pose (a layer that writes the root) does not use the sway.

## Alternatives considered

- Measuring on the blended pose again: the step back at the loop would return.
- Holding the facing of a clip node again when its weight leaves zero: tried for ADR-0579, 3.5 degrees remained.
- Giving back the rotation of every clip: a half turn interrupted by a fade would be undone.

## Consequences

- **The result changes for a game that reads root motion during a blend**: a game that had compensated the drift must remove that.
- A clip played alone, and a clip that really turns, give the same root motion as before.
- A clip just over a threshold, a walk in a circle that also sways, and a clip that sways without looping keep the drift.
- A fade interrupted by another one turns the character in one update by the sway the blend drops. With `Inertialize` the pose does
  not jump then, but the facing does.
- The classification samples the root at its keys and the middle of each interval, once per clip and controller.
