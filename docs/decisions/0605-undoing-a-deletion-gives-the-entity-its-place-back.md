# ADR-0605: Undoing a deletion gives the entity its place back

- **Status**: Accepted
- **Date**: 2027-01-01
- **Source**: this chantier: defect (d) of the trial of the viewport selection, asked by the author

## Context

`World.AddEntity` and `Entity.AddChild` only append, so an entity whose deletion was undone came back at the end of its siblings, in the
`Hierarchy` and in the saved world file.

## Decision

`EntityWorldPlacement` notes, when the entity leaves, its place among its siblings and the place of its entity reference, and moves both back
after the entity has entered again (`World.MoveListedEntity`, `Entity.MoveChild`, internal). The move raises no event: it happens in the same
command as the entry, before anything reads the order. A command that removes several entities enters them in the reverse of the order they
left. The `Hierarchy` inserts a new row at the place the world gives its entity.

Rejected: a public reorder API of the world (nothing else needs it).

## Consequences

- Deleting and undoing leaves the order of the file as it was.
- A redo of an addition also returns the entity to the place it had when undo removed it.
- Reparenting is unchanged: it still appends.
