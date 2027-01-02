# ADR-0656: A particle emitter is a stack of modules

- **Status**: Proposed
- **Date**: 2027-01-01
- **Source**: this chantier: [OpenSpec change `add-particle-module-stack`](../../openspec/changes/add-particle-module-stack/design.md)

## Context

A particle emitter has fixed settings, computed in a fixed order by one class (`FixedParticleEmitterRuntimeModules`). An author cannot add a second curve, switch a setting off or reorder anything but the forces. An older note proposed a `modules` field beside the fixed fields ([particle-system-v1-v2-migration-design-notes.md](../engine/particle-system-v1-v2-migration-design-notes.md)), which would keep two models. Game converters write `.particle` files whose drawing was accepted from pictures, so existing files must play the same bits.

## Decision

- The fixed setting groups of an emitter are replaced by one ordered list of modules in four sections: emission, birth, update, drawing. `particle`, `move` and `draw` are always there.
- The groups run in a fixed order: forces, move, after the move, look. A module is moved within its group only.
- Each random draw has a fixed rank, whatever the place of its module; a module type may draw at two ranks. The five force types are one draw family, drawn in stack order whatever their type, as the force list is today. Conversion, writing and the editor keep the relative order of forces across groups.
- The stack is compiled into passes over the living particles: one virtual call per module and step, none per particle. One loop alone ages, moves, collides and kills, as today.
- `.particle` version 11 holds a `modules` list. Older versions are converted when they load and play the same bits. Saving always writes version 11. The fixed properties of the C# API are removed, and so is `ParticleEffectAssetJsonSerializer.MigrateToCurrent`, which stamped the current version on a document without converting it.
- Each module type describes its settings once; the reader and the writer follow that description, and a version 11 file is refused on a key that is not a setting of its module, so that a save cannot drop it silently. The objects a setting holds (curve, gradient, range, vector, colour, burst) are read as strictly: a curve needs at least one key, and each key all its values.
- Gravity is one acceleration: the vector and the factor of the older versions are multiplied when they load.
- The list of module types is closed. Plugins cannot add one yet.

## Consequences

- One model, one computation and one writer. Code that builds emitters in C# must change.
- Files nobody saves do not change; a saved file is refused by an older engine.
- With the modules of today, the order changes the motion for orbits and radial forces only.
- Changing the relative order of two forces of variable strength redistributes their strengths, even across groups. A future random force joins the family or takes a rank after every other draw.
- Rejected: one rank per force type with a draw number written in each force module. Moving a force would never redistribute, at the price of a format field the author does not set.
- A module outside the move loop cannot kill a particle nor draw a random number.
- It is not a node graph: a module has values, no wires.
