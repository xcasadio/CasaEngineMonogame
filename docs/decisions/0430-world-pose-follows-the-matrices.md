# ADR-0430: World pose follows the matrices

- **Status**: Proposed
- **Date**: 2026-12-24
- **Source**: this chantier: `openspec/changes/fix-child-entity-world-pose/design.md`, decisions 1 to 4 (findings D1 to D3 of `docs/audits/retrodoc-review-world-and-entities.md`). Replaces the open point O33 of ADR-0064 and its lines about `SceneComponent.Position` and `Orientation`.

## Context

A component under another component of a child entity received the transform of the parent entity twice, in the world matrices and in the properties. `Orientation` added quaternions, and `Position` added the positions of the parents while ignoring their rotation and scale, so the properties did not agree with the matrices.

## Decision

- **One spatial parent.** A component is placed under its parent component, else under the root of the parent entity (`SceneComponent.SpatialParent`), never both. The three world matrices, `Position`, `Orientation`, `Scale`, `RenderProjectionComponent` and `ScreenTexelGrid` compose through it.
- **Orientation** is composed like the matrices: read `parent * local`, written `Inverse(parent) * value`.
- **Position** is where the object is drawn: with a parent, the translation of the matrix with scale, and a write goes through the inverse of that matrix of the parent. A write under a parent of zero scale changes nothing.
- **Scale** stays the product of the scales.
- A component without a parent keeps its values to the bit. There is no compatibility mode (author's decision of 2026-12-23).
- **Sound** keeps the matrix without scale.

The place and size of the **physics bodies** under a scaled parent are open: the question whether every body follows the drawn object waits for the author (see the open points of the plan).

## Consequences

- Worlds that compensated for the old composition in their data or scripts render differently; they are not converted.
- Under a rotated parent with a non-uniform scale, no three-axis `Scale` is exact; the matrix is.
- The implementation is in three steps: the single parent, then the orientation, then the position. The first two are done; until the third is, `Position` still adds positions.
