# ADR-0443: A rectangle collision volume turns around its centre

- **Status**: Accepted
- **Date**: 2026-12-24
- **Source**: this chantier: `openspec/changes/archive/2026-12-31-fix-collision-volume-rotation`, author's decision of 2026-12-24

## Context

`Collision2d.Rotation` (file key `orientation`) was loaded, saved and edited in the sprite Inspector, but no body and no drawing read it. No unit, sense or pivot was written anywhere. The Tiled importer did not read the angle of a collision object. A read-only survey of the projects of the repository and of the author's game projects found no volume with a non-zero rotation.

## Decision

- The rotation of a rectangle volume is applied, **around the centre of the rectangle**.
- It is in **degrees, clockwise on the image as it is drawn** (Y down).
- A single flip or mirror of the image reverses its sense; two keep it (`Collision2d.GetDrawnRotation`).
- The same rule holds for the bodies of static sprites, the bodies of tiles with their own rectangle volume, and the collision drawings of the runtime and of the editor. The bodies of animated sprites do not come from these volumes: they come from the `ColliderFixture` volumes of the animation, which have their own rotation.
- The debug outline of a sprite drawn by its world matrix is the outline of the box of its body, mirrors included.
- The Tiled import keeps the angle and converts the position: Tiled turns a rectangle around its top left corner, so `location` is the top left corner which, turned around the centre, covers what Tiled shows.

## Consequences

- A volume with a rotation of 0 gives the same body, the same merged rectangles and no new allocation, with one exception: a mirrored static sprite with a collision volume used to throw `ArgumentException` when its body was built (a shape needs a positive scale); it now has a body, sized by the absolute scale.
- The debug outline of a mirrored or turned sprite drawn by its world matrix now follows the sprite, also at a rotation of 0: it used to take the scale without its sign and to stay along the world axes. Its size still takes the scale of the parents, which the body does not.
- When the angle of a volume changes in play and changes the size of its body (uneven scale), a static sprite gives that body another shape in place: the body stays in the simulation and its contacts go on. A tile reads the angle again only when its collision block is rebuilt. While the new size is zero on an axis (a scale of 0), the body of a static sprite keeps its shape, and takes the new one once the scale is back. Building a body under a size of zero still throws `ArgumentException`, as before this decision.
- The debug outline of a sprite drawn by a position and a scale (not by a world matrix), as for animated sprites, does not follow `SpriteEffects` nor the rotation of the draw.
- Circle volumes are not concerned. The `ColliderFixture` volumes of animation keyframes have their own 3D rotation and do not change.
- Under a scale which is not uniform, a rectangle turned by an angle which is not a multiple of 90 degrees becomes a parallelogram. The body is a box: it follows the width edge of the drawn rectangle.
- The public `SpriteCollisionHelper.UpdateBodyTransformation` overload which takes a position, a rotation and a scale does not apply the rotation of the volume. The engine does not call it.
- A `.tileset` imported before this decision from a turned Tiled object holds no angle: import the map again.
