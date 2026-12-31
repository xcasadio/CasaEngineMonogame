# ADR-0574: The world sorts its entities in a flat array tested with SIMD

- **Status**: Accepted
- **Date**: 2026-12-31
- **Source**: this chantier: `openspec/changes/visibility-index/design.md` (D4), approved by the author on 2026-12-31; `docs/audits/octree-visibility-audit.md`

## Context

The world kept its entities in an octree. The audit of 2026-12-31 reproduced three defects that stop a game or hide its picture (an entity very far away, more than 64 zero-size boxes at one point, an infinite box), and measured that a search and a move searched the whole tree. Measured during the audit, on a busy machine: among 1 000 objects a search took 19 µs in the octree and 1.2 µs in flat arrays.

## Decision

- **`FlatWorldSpatialIndex` is the index of a world**: six arrays of box centres and half sizes, tested eight at a time with `Vector256`, without unsafe code. It has no root, no depth and no setting.
- **An entity keeps its place** in the arrays, so adding, moving and removing search nothing, and entities that stay never change order. An entity is in one index only.
- **An entity is listed once, by one world.** `World.AddEntity` (and the entry of a runtime entity) ignores an entity that this world already lists or has queued, with a warning that names it, and refuses with an `InvalidOperationException` an entity that another world still lists; in both cases nothing has been done to the entity. An entity leaves a list when its world applies its removal or is cleared.
- **A box is rejected only when it is surely outside**: a plane that is not a number keeps it. The half size stored is widened until the centre and it give back edges that cover the box, both being rounded numbers.
- **`IWorldSpatialIndex3D` gains `Count`.** An implementation outside this repository has to add it.
- Rejected in the audit (section 4): a repaired octree, a loose octree, a BVH, a grid, the tree of bepuphysics2.

## Consequences

- Positions and counts that stopped a game now work.
- A search reads every entity of the world: its cost grows with their number, whatever the view shows.
- The order of the entities drawn no longer depends on where they are: it is the order of their places, and a new entity can take the place of a removed one.
- `draw.spatial_index` draws the box of each entity instead of the cells of a tree.
