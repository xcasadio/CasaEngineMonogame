# ADR-0460: A mirroring parent mirrors the fixtures of a collision component

- **Status**: Accepted
- **Date**: 2026-12-25
- **Source**: this chantier: `openspec/changes/fix-turned-animated-sprite-and-collision-component`, author's agreement of 2026-12-25, after the limits of [ADR-0458](0458-bodies-and-images-under-a-mirror-or-no-size.md)

## Context

`SceneComponent.WorldMatrixNoScale` leaves out the scales of the parents. Under a mirroring parent, the body of a turned collision component therefore turned the other way from the matrix its image and its children are drawn with, and the offset of its fixtures stayed on the unmirrored side. The sprite and tile map bodies already take their axes from the drawn matrix ([ADR-0440](0440-tile-map-images-and-bodies-follow-mirrors-and-flips.md), ADR-0458).

## Decision

- Under a mirroring parent, the body of a collision component takes its axes from the drawn matrix, all the mirrors of the component and its parents taken back, and its fixtures carry them: offset and turn are mirrored by the parents as by the component's own scale, on X, Y and Z.
- A dynamic body does not take its turn from the drawn matrix, which shears under parents scaled unevenly and then cannot be read back. It takes the rotations of the chain, each mirrored by the scales above it (`SpriteCollisionHelper.GetMirroredOrientation`), and writes its parent the exact inverse: a body at rest does not turn its entity.
- Only the mirrors the drawn matrix carries count: a bone attachment that takes its scale or its rotation in world space ([ADR-0402](0402-a-bone-attachment-can-take-its-rotation-and-scale-in-world-space.md)) cuts off those above it.
- A static or kinetic body is built again when the mirrors of its parents change in play, so that its fixtures follow them on the three axes; its contacts then end and start again. Where every fixture sits on the origin without a turn, the mirror moves none: the body and its contacts are kept, only turned. A dynamic body keeps the fixtures it was built with, and its motion.
- A steering wall of a collision root under a mirroring parent follows the body, and the field footprint of the character controller mirrors the fixture offset as the body does.
- A component without a mirroring parent is placed as before.

## Consequences

- The limits of ADR-0458 about the parent mirror of a collision component no longer hold.
- Limits. The size of the fixtures still ignores the scale of the parents ([ADR-0432](0432-world-pose-follows-the-matrices.md)). Under parents scaled unevenly over a turned component (shear) there is no exact box. A negative scale of a bone of the pose is not counted. A mirror of the component's own scale set in play is not taken by its bodies, and a steering wall follows that mirror only under a mirroring parent. The sweep of the character controller reads no fixture offset: it sweeps the shape at the position of the root, mirrored or not; only the footprint it tests against the collision field takes the offset, mirrored as the body is. A steering wall of a `TransformComponent` root with the collision component as its child stays on the unmirrored side. A reference kept to a body (`Bodies[0]`) is stale once the body is built again. A static or kinetic body stands at its previous placement of fixtures until the next update of its component.
