# ADR-0575: A root entity is drawn when the bounds of its child entities are in view

- **Status**: Accepted
- **Date**: 2026-12-31
- **Source**: this chantier: `openspec/changes/visibility-index/design.md` (D5), approved by the author on 2026-12-31; completes [ADR-0152](0152-the-bounds-of-an-entity-include-its-children.md), "Not treated"

## Context

A child entity is not in the spatial index: its root entity draws it. The world stored for the root a box that left the child entities out, so a child far from its parent disappeared as soon as the parent left the view.

## Decision

- **The world stores, for a root entity, the bounds of its whole tree of child entities**, through the internal `Entity.GetVisibilityBounds`, when the entity enters the world and every time it is indexed again.
- **`Entity.GetBoundingBox` does not change.** Picking, editor selection, camera framing and gameplay keep the bounds of one entity.
- **A child that draws nothing and has no extent is not counted**, so the small box that marks its place does not stretch the bounds. Its own children are counted.
- **A child counted whose bounds are not finite makes its root unbounded** ([ADR-0573](0573-an-entity-without-finite-bounds-is-kept-out-of-the-index-and-drawn-in-every-view.md)), and the warning names the child.
- A child that moves, joins, leaves or is shifted alone by `World.ShiftEntities` updates the box of its root.

## Consequences

- A root entity with far child entities is returned by `World.QueryEntities` and the other queries of the index for a larger region, and it is drawn whole: the parent is submitted when only a child is in view.
- A group spread over the whole level is drawn in almost every view. Putting each child in the index would avoid that, at the price of a second draw path.
- Reading the box of an entity with child entities costs one box per entity of its tree.
- Tests: `ChildEntityVisibilityTests`.
