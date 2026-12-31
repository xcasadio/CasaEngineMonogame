# ADR-0585: Physics bodies follow the changes made in play

- **Status**: Accepted
- **Date**: 2026-12-31
- **Source**: this chantier: [the plan](../../openspec/changes/repair-world-and-entity-state/design.md), D11, approved by the author on 2026-12-31 (finding S05-D11 of the retrodocumentation)

## Context

`PhysicsBaseComponent.SimulatePhysics` was read only when bodies were created, so changing it in play did nothing: a ragdoll loaded switched off did not fall.

## Decision

- A change of `SimulatePhysics` creates or removes the bodies of an active component.
- A change made during a physics step, from a contact callback for instance, is applied at the end of that step: the last value wins.
- A body created this way takes the velocity asked of the component while it had no body.

## Consequences

- A script that toggles the flag now changes the simulation; a removed body ends its contacts, so `OnHitEnded` is raised.
