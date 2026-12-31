# ADR-0573: An entity without finite bounds is kept out of the spatial index and drawn in every view

- **Status**: Accepted
- **Date**: 2026-12-31
- **Source**: this chantier: `openspec/changes/visibility-index/design.md` (D3), approved by the author on 2026-12-31; `docs/audits/octree-visibility-audit.md`

## Context

A position, scale or size that is not a number, or is infinite, gives an entity a box that no spatial index can place. Before this decision a `NaN` box was replaced by an empty box at the origin, without a message, so the entity was tested there. An entity entering the world at an infinite position was not drawn. The union of boxes (`BoundingBoxHelper.ExpandBy`) drops a box it cannot compare, so one unusable child box can disappear inside a finite union.

## Decision

- **The index only receives finite boxes.** Each box counted by `Entity.GetBoundingBox` is checked, not only their union.
- **A box is unusable** when a component is not a number, or is infinite in a box that is not inverted. An inverted box means "empty" and is no defect.
- **Such an entity is kept in a list of the world and drawn in every view**, like the entities posed in a view (ADR-0412). It enters the index again as soon as its bounds are finite. Entry, moves, held bounds (ADR-0378), origin shifts, removal and `Clear` go through the same rule.
- **One warning per entity and per world** names it; nothing is logged each frame.
- A throw was rejected: a defect of data in one entity must not stop the game.

## Consequences

- A broken entity stays visible where its own draw puts it, and the log names it.
- `World.QueryEntities` does not return it: it has no place to be found at.
- An entity with such a position is marked again at every update, since `NaN` is not equal to itself; it is checked again each time.
