# ADR-0431: A dynamic body of a child entity is driven in world coordinates

- **Status**: Proposed
- **Date**: 2026-12-24
- **Source**: this chantier: `openspec/changes/fix-child-entity-world-pose/design.md`, decision 5 (finding D34 of `docs/audits/retrodoc-review-sprites.md`).

## Context

`PhysicsBaseComponent.Update` wrote the world pose of a dynamic body into the local transform of the parent component. A body in a child entity moved away from its parent from the first update, and a body offset from its root moved the root by that offset.

## Decision

- The body gives the component its rotation and the place where it is drawn (ADR-0432). The parent component is turned, then moved by the difference between the body and the component, through its world `Orientation` and `Position`.
- The target is the absolute pose of the body, so a body at rest does not drift.
- A component without an offset whose parent has nothing above it keeps the direct write of the body pose.
- The offset of the component is honoured for an entity without a parent too (author's decision of 2026-12-23).
- The scales are not written. A body keeps the size set on its own component.

## Consequences

- Moving the parent entity does not move a child whose body is dynamic: the simulation sets its world pose.
- A root that was moved by the offset of its body now stays that offset away from it.
