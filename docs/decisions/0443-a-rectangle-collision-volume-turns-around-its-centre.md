# ADR-0443: A rectangle collision volume turns around its centre

- **Status**: Accepted
- **Date**: 2026-12-24
- **Source**: this chantier: `openspec/changes/fix-collision-volume-rotation`, author's decision of 2026-12-24

## Context

`Collision2d.Rotation` (file key `orientation`) was loaded, saved and edited in the sprite Inspector, but no body and no drawing read it. No unit, sense or pivot was written anywhere. The Tiled importer did not read the angle of a collision object. A read-only survey of the projects of the repository and of the author's game projects found no volume with a non-zero rotation.

## Decision

- The rotation of a rectangle volume is applied, **around the centre of the rectangle**.
- It is in **degrees, clockwise on the image as it is drawn** (Y down).
- A single flip or mirror of the image reverses its sense; two keep it (`Collision2d.GetDrawnRotation`).
- The same rule holds for the bodies of static and animated sprites, the bodies of tiles with their own rectangle volume, and the collision drawings of the runtime and of the editor (`Collision2d.GetRectangleCorners`).
- The Tiled import keeps the angle and converts the position: Tiled turns a rectangle around its top left corner, so `location` is the top left corner which, turned around the centre, covers what Tiled shows.

## Consequences

- A volume with a rotation of 0 gives the same body, the same merged rectangles and no new allocation.
- Circle volumes are not concerned. The `ColliderFixture` volumes of animation keyframes have their own 3D rotation and do not change.
- Under a scale which is not uniform, a rectangle turned by an angle which is not a multiple of 90 degrees becomes a parallelogram. The body is a box: it follows the width edge of the drawn rectangle.
- The public `SpriteCollisionHelper.UpdateBodyTransformation` overload which takes a position, a rotation and a scale does not apply the rotation of the volume. The engine does not call it.
- A `.tileset` imported before this decision from a turned Tiled object holds no angle: import the map again.
