# ADR-0657: A particle effect declares typed parameters

- **Status**: Proposed
- **Date**: 2027-01-01
- **Source**: this chantier: [OpenSpec change `add-particle-effect-parameters`](../../openspec/changes/add-particle-effect-parameters/design.md)

## Context

A game can change the speed, the emission scale and the tint of a whole particle component, nothing else. A visual effect declares numbers that multiply its tracks ([ADR-0351](0351-visual-effect-assets.md)) but passes only a camera offset to its particles. The particle asset is shared between entities.

## Decision

- A `.particle` declares named parameters of type `number`, `vector` or `color`, with a default.
- A setting of a module ([ADR-0656](0656-a-particle-emitter-is-a-stack-of-modules.md)) may be bound to one parameter, which multiplies it or, for a plain setting, replaces it. Settings that size memory or choose the drawing cannot be bound.
- Values are read once per emitter at the start of a step. They live in the component, never in the asset.
- A value comes from the default, the entity, the game code, the `particles` element of a `.vfx`, or the cutscene action `SetParticleParameter`. The last write wins.
- The parameters of a `.vfx` and of a cutscene stay numbers; a vector or a colour takes one number per component. `camera_offset_parameter` is kept and the camera offset cannot be bound.

## Consequences

- Variants of an effect no longer need a copy of its file.
- No cost per particle and no allocation. A change made between two frames is seen at the next step.
- Renaming a parameter breaks the entities, effects and games that name it; loading reports it.
- Textures, models, booleans and formulas are not parameters.
