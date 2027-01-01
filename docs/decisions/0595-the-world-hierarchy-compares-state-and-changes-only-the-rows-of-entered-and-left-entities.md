# ADR-0595: The world hierarchy changes only the rows of the entities that entered or left

- **Status**: Accepted
- **Date**: 2026-12-31
- **Source**: this chantier: `openspec/changes/update-hierarchies-row-by-row` (design D1, D2)

## Context

The `Hierarchy` panel built its whole tree again whenever an entity entered or left the world, during Play too: 0.2 to 0.5 s at 1,000 entities
(measured in the proposal of this change). The world raises `EntityAdded` and `EntityRemoved` for each member of a group, parent first, and a
single gesture or game frame can raise many of them for the same entity.

## Decision

An event only notes the entity. `EntitiesPanel.Update` applies the notes once, in this order:

1. the row of each entity that left is removed, with its descendants;
2. a row is built, at the end of its parent, for each entered entity that is still in the world, in the order of its last entry;
3. the row of each renamed entity gets the name the entity has now; with a filter, the row and the parents that only lead to it enter or
   leave with the name. A change of visibility in the Inspector only changes the opacity of the names.

The panel compares what is noted with the state of the world instead of replaying each event, so an entity that enters and leaves in the same
frame gets no row, and one that leaves and comes back gets a new row at the end, as in the world. Each row that stays is the same object. The
tree is still built from nothing for another world, a cleared world, `Refresh` and a typed filter.

Rejected: applying each event at once (160 entities would give 160 updates of the summary and of the selection, and a short effect would build
rows for nothing).

## Consequences

- The cost of an event depends on the rows it changes, not on the size of the world.
- The game code may show or hide an entity without an event, so each application reads the visibility of every row again: one test per row, no
  allocation.
- A row moved in the world without leaving it would not be seen; the world only appends (`World.AddEntity`, `Entity.AddChild`), so a change of
  order is a removal and an addition.
- Amended by ADR-0605 (2027-01-01): undoing a deletion moves the entity back to its place after its entry, in the same command. A new row
  is therefore inserted at the place the world gives its entity, not at the end.
