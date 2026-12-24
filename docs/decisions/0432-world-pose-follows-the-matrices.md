# ADR-0432: World pose follows the matrices

- **Status**: Accepted
- **Date**: 2026-12-24
- **Source**: this chantier: `openspec/changes/fix-child-entity-world-pose/design.md`, decisions 1 to 4 (findings D1 to D3 of `docs/audits/retrodoc-review-world-and-entities.md`). Replaces the open point O33 of ADR-0064 and its lines about `SceneComponent.Position` and `Orientation`.

## Context

A component under another component of a child entity received the transform of the parent entity twice, in the world matrices and in the properties. `Orientation` added quaternions, and `Position` added the positions of the parents while ignoring their rotation and scale, so the properties did not agree with the matrices.

## Decision

- **One spatial parent.** A component is placed under its parent component, else under the root of the parent entity (`SceneComponent.SpatialParent`), never both. The three world matrices, `Position`, `Orientation`, `Scale`, `RenderProjectionComponent` and `ScreenTexelGrid` compose through it.
- **Orientation** is composed like the matrices: read `parent * local`, written `Inverse(parent) * value`.
- **Position** is where the object is drawn: with a parent, the translation of the matrix with scale, and a write goes through the inverse of that matrix of the parent. A write changes nothing when the determinant of that matrix is under 1e-12 in absolute value: a parent of zero scale, or of a very small one.
- **Scale** is the size the component is drawn with (author's decision of 2026-12-24: "oui, la regle FF9 remplace celle du plan 3 mais ameliore les limites", that is, the rule of the FF9 engine replaces the product of the scales, with better limits). Per axis it is the local scale times the stretch of that axis of the component by its parents: the length of the axis once the parent matrices with scale are applied. Writing divides by the same stretch, so a written value reads back and is drawn.
  - **Sign** (chosen on 2026-12-24 by the agent coordinating the work, as the prudent and reversible option, and reported to the author; not a decision of the author). The sign of an axis is that of the product of the parent scales on the axis of the same name, the sign the earlier product gave, times that of the local scale. It does not change when a component turns, so a sprite does not flip while it rotates, and the parity of the mirrors is always right. Limit: under a mirror of one axis, a child turned by 90 degrees looks flipped along its other axis, and the minus stays on the axis of the same name, as before. A sign read from the drawn direction was tried and dropped: it flipped as the child turned, which hid and showed sprites.
  - **Crushed axes.** A stretch of zero, or under 1e-6 times the largest of the three, is left unchanged by a write. A parent of zero scale gives neither NaN nor an infinity.
  - **Huge scales.** A measured chain computes the length of an axis in single precision, so beyond about 1.8e19 `Scale` reads infinity although the matrix is finite, and NaN on an axis of zero local scale. A write stays finite. The read path is not made heavier for it.
  - **Fast paths.** Without a parent the value is `LocalScale`. Parents that each scale the three axes alike, by a positive or a negative number, give the product of those numbers. So does a chain in which nothing under the top component is turned. Other chains follow the three axes through the cached local matrices.
  - **FF9 engine.** Its ADR-0407 (branch `chantier/scene-component-transform-proposals`, commit `25232b517`; 0407 is another record in this repository) holds the same rule of length. It differs on the sign, which it takes from the local scale only, so that a mirrored parent reads positive there. Only this rule of `Scale` is taken from that branch.
- A component without a parent keeps its values to the bit. There is no compatibility mode (author's decision of 2026-12-23).
- **Physics bodies** (author's answer of 2026-12-24): every body of a component under a spatial parent is placed at its `Position`, where it is drawn, with the rotation of `WorldMatrixNoScale`. A body keeps the size set on its own component; the scale of the parents does not enter it. Two kinds of bodies do not follow the `Position` of their component. The tile bodies of a tile map, under a parent or not, are at the centre of their tile, or of its collision volume, transformed by `WorldMatrixWithScale`, with the rotation of `WorldMatrixNoScale`, or, under a parent with a negative scale, taken from the axes of the drawn matrix. The bodies of an animated sprite follow the amendment below (`AnimatedSpriteComponent.GetLogicalWorldMatrix`). **Sound** keeps the matrix without scale.
- **Static sprites.** A volume of a `StaticSpriteComponent` is offset from the origin of the sprite. With or without a spatial parent, the centre of each volume goes through `WorldMatrixWithScale`, the matrix the sprite is drawn with, and the body takes the `Orientation` of the sprite without scale. The author extended this to sprites without a parent on 2026-12-24: a turned one now turns the centres of its volumes, and the matrix handed to the backend no longer carries the scale. A sprite that is not turned keeps its places. The public world-axis overload of `SpriteCollisionHelper.UpdateBodyTransformation` is unchanged; no engine component calls it.
- **Amendment of 2026-12-24, animated sprites that are not the root.** The first text put the bodies of an animated sprite on the root component of its entity in every case. The author accepted placing them where the sprite is drawn, without breaking the render projection.
  - A root sprite is unchanged. So is a sprite that is not in the tree of the root component: its bodies stay on the root.
  - A sprite under the root has its bodies at its `Position`, with the rotation of its `WorldMatrixNoScale`.
  - Under a `RenderProjectionComponent` whose policy renders where it simulates, the move made by the projection (the pixel snap, or a place not updated yet) is taken back.
  - Under a projection whose policy renders elsewhere (`TopDownElevation`), the bodies stay on the root, offsets included. This is a choice of the agent that analysed the case, not a decision of the author: an offset below the projection is in render axes, which have no single logical equivalent.
  - The size is unchanged: the bodies keep the `LocalScale` of the root component, so the scale of the sprite itself does not enter them. The image of an animated sprite does not turn with its component, so a turned body may not follow the image; this already held for a turned root sprite.

The camera view stays the inverse of `WorldMatrixNoScale`, so the camera position handed to the shaders is the eye of that matrix. A world shift adds the offset to `Position`, not to `LocalPosition`.

## Consequences

- Under a scaled parent a body is where its object is drawn but not scaled with it, and a sound is heard at the unscaled place.
- Worlds that compensated for the old composition in their data or scripts render differently; they are not converted.
- A child turned under a parent with a non-uniform scale can have its drawn axes sheared (a turned parent does not shear a child that is not turned): `Scale` gives their lengths, and no three numbers describe the whole shape; the matrix does.
- `Scale` now changes when a child is turned under an unevenly scaled parent, so a caller that writes both writes the orientation first. The gizmo undo does.
- Readers of the world `Scale`: animated sprites, video sprites, the offscreen surface of a rotated tile map, and the gizmo. They now use the drawn size. A tile map whose matrix has no rotation takes its place and its scale from the matrix, in its surface and, when its axes follow the world ones, on screen. Physics bodies read `LocalScale` and sound reads the matrix without scale; neither changes.
- Cost of one read, measured on a Release build at 2, 3 and 5 levels, without allocation: 7, 12 and 23 ns for the earlier product; 8 to 21 ns with alike positive scales or nothing turned under uneven ones (up to 49 ns); 34 to 120 ns for turned chains under uneven scales, mirrored or not. The machine was in use, so the figures vary by about a third from run to run.
- The implementation is in three steps: the single parent, then the orientation, then the position. All three are done.
