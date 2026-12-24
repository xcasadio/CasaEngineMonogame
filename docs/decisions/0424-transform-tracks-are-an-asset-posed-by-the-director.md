# ADR-0424: Transform tracks are an asset posed by the cutscene director

- **Status**: Proposed
- **Date**: 2026-12-23
- **Source**: this chantier: `openspec/changes/add-cutscene-transform-tracks/design.md`

The number is provisional.

## Context

- The movements of a cutscene go to one target (`MoveTo`, `MoveBy`, ADR-0303). Following a recorded path of several thousand keys needed one action per key.
- `.cameratrack` holds keys of a camera, with times in images.

## Decision

- **A separate asset**, `.transformtrack`: three optional channels, position, rotation and scale, each with its own times in seconds. One compact line per key, linear or step.
- **The action** `PlayTransformTrack` names the entity, the track, an optional reference entity and whether to wait.
- **The director poses the tracks**, right after its clock and before the entities are updated, from the time since the start. On a clock the game advances (ADR-0304) it poses them before the clock counts the step, like everything that clock drives.
- **The reference is read at each update**, without its scale, as a child follows its parent.
- **A step is a cut** for the interpolation of the rendering, and so is the first pose when it moves the entity.
- **Only the director's play holds the track.** Whatever ends the play ends its tracks and gives the asset back.

Rejected:

- keys inside the `.cutscene`: thousands of keys would hide the actions, and a track could not be shared;
- one JSON object per key: longer to write and to read;
- a binary format: no measured need;
- extending `.cameratrack`: its times are in images and its keys describe a camera.

## Consequences

- Following a track allocates nothing and does not depend on its number of keys.
- A long track is read when its action starts: the measured time is in `docs/engine/transform-tracks.md`.
- An entity a cutscene targets is in the list of the world and has no parent entity, so no conversion into the frame of a parent is needed.
- No key editor, tangent, loop or blend.
