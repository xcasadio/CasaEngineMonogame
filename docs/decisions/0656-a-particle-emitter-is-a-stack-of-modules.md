# ADR-0656: A particle emitter is a stack of modules

- **Status**: Proposed
- **Date**: 2027-01-01
- **Source**: this chantier: [OpenSpec change `add-particle-module-stack`](../../openspec/changes/add-particle-module-stack/design.md)

## Context

A particle emitter has fixed settings, computed in a fixed order by one class (`FixedParticleEmitterRuntimeModules`). An author cannot add a second curve, switch a setting off or reorder anything but the forces. An older note proposed a `modules` field beside the fixed fields ([particle-system-v1-v2-migration-design-notes.md](../engine/particle-system-v1-v2-migration-design-notes.md)), which would keep two models. Game converters write `.particle` files whose drawing was accepted from pictures, so existing files must play the same bits.

## Decision

- The fixed setting groups of an emitter are replaced by one ordered list of modules in four sections: emission, birth, update, drawing. `particle`, `move` and `draw` are always there.
- The groups run in a fixed order: forces, move, after the move, look. A module is moved within its group only.
- The order of the random draws depends on the type of a module, not on its place.
- The stack is compiled into passes over the living particles: one virtual call per module and step, none per particle. One loop alone ages, moves, collides and kills, as today.
- `.particle` gets a new version with a `modules` list. Older versions are converted when they load and play the same bits. Saving always writes the new version. The fixed properties of the C# API are removed.
- The list of module types is closed. Plugins cannot add one yet.

## Consequences

- One model, one computation and one writer. Code that builds emitters in C# must change.
- Files nobody saves do not change; a saved file is refused by an older engine.
- With the modules of today, the order is visible for orbits and radial forces only.
- A module outside the move loop cannot kill a particle nor draw a random number.
- It is not a node graph: a module has values, no wires.
