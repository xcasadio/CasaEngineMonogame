# ADR-0585: Physics bodies follow the changes made in play

- **Status**: Accepted
- **Date**: 2026-12-31
- **Source**: this chantier: [the plan](../../openspec/changes/repair-world-and-entity-state/design.md), D11, approved by the author on 2026-12-31 (findings S05-D11 and S17-D9 of the retrodocumentation; D12 for the tile maps)

## Context

`PhysicsBaseComponent.SimulatePhysics` was read only when bodies were created, so changing it in play did nothing: a ragdoll loaded switched off did not fall. A tile map moved in play left its collision bodies at the old place.

## Decision

- A change of `SimulatePhysics` creates or removes the bodies of an active component.
- A change made during a physics step, from a contact callback for instance, is applied at the end of that step: the last value wins.
- A body created this way takes the velocity asked of the component while it had no body.
- A tile map whose transform, or a parent's, changes places its bodies again at the end of the world update, once per update, before the physics step. The bodies stay static. A change of its own scale builds them again.

## Consequences

- A script that toggles the flag now changes the simulation; a removed body ends its contacts, so `OnHitEnded` is raised.
- What rests on a moved map is not carried. A map moved every frame costs one pass over its bodies per update.
