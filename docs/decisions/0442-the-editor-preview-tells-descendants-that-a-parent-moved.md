# ADR-0442: The editor preview tells descendants that a parent moved

- **Status**: Accepted
- **Date**: 2026-12-24
- **Source**: this chantier: `openspec/changes/archive/2027-01-01-fix-gizmo-cancel-and-child-bodies/`

## Context

A physics component places its bodies and its cached box when its own local transform changes, or when it is updated. The editor preview does not update physics components, so moving a parent left the bodies and the clickable boxes of the descendants behind.

## Decision

When the policy of the world is `UseExternalViewManagement` without `UpdatePhysicsComponents` (the editor preview), a change of the local transform of a scene component walks its descendants: child components, then the roots and entity components of child entities. Each is marked with a stale box, and a physics component places its bodies again.

## Consequences

- Event driven: nothing per frame for what does not move, and no allocation during a drag.
- The behaviour of a game and of a Play is unchanged.
- A reparent and the own scale of a body are not covered.
- Only `PhysicsBaseComponent` places bodies again. The bodies of `TileMapComponent` and `AnimatedSpriteComponent` stay where they were, as when their own entity is moved.
