# ADR-0432: World pose follows the matrices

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
- **Physics bodies** (author's answer of 2026-12-24): every body of a component under a spatial parent is placed at its `Position`, where it is drawn, with the rotation of `WorldMatrixNoScale`. A body keeps the size set on its own component; the scale of the parents does not enter it. **Sound** keeps the matrix without scale.
- **Static sprites.** A volume of a `StaticSpriteComponent` is offset from the origin of the sprite. With or without a spatial parent, the centre of each volume goes through `WorldMatrixWithScale`, the matrix the sprite is drawn with, and the body takes the `Orientation` of the sprite without scale. The author extended this to sprites without a parent on 2026-12-24: a turned one now turns the centres of its volumes, and the matrix handed to the backend no longer carries the scale. A sprite that is not turned keeps its places. The public world-axis overload of `SpriteCollisionHelper.UpdateBodyTransformation` is unchanged; no engine component calls it.

The camera view stays the inverse of `WorldMatrixNoScale`, so the camera position handed to the shaders is the eye of that matrix. A world shift adds the offset to `Position`, not to `LocalPosition`.

## Consequences

- Under a scaled parent a body is where its object is drawn but not scaled with it, and a sound is heard at the unscaled place.
- Worlds that compensated for the old composition in their data or scripts render differently; they are not converted.
- Under a rotated parent with a non-uniform scale, no three-axis `Scale` is exact; the matrix is.
- The implementation is in three steps: the single parent, then the orientation, then the position. All three are done.
