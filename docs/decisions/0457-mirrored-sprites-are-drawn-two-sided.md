# ADR-0457: A mirrored sprite is drawn two sided, and a sprite of no size has no body

- **Status**: Accepted
- **Date**: 2026-12-24
- **Source**: this chantier: `openspec/changes/archive/2026-12-31-fix-static-sprite-mirror-and-zero-size`, author's agreement of 2026-12-24

## Context

The sprite renderer culls back faces. A negative scale on one axis reverses the winding of a sprite quad, so a mirrored sprite was not drawn while its collision body existed. [ADR-0440](0440-tile-map-images-and-bodies-follow-mirrors-and-flips.md) solved the same case for tile maps and left the culling of the other sprites. A physics shape requires a positive scale on every axis, so a static sprite with a collision volume and a scale of zero threw `ArgumentException` when its body was built.

## Decision

- A component sets the internal two-sided flag of `SpriteRendererComponent` around its own submission: a `StaticSpriteComponent` when the determinant of its drawn matrix is negative, an `AnimatedSpriteComponent` when `Scale.X * Scale.Y` is negative (the only scales its drawing applies).
- A static sprite that faces the camera keeps only the X and Y mirrors of its scales (ADR-0452, amended): it is two sided when exactly one of the two is mirrored, whatever the determinant of its world matrix.
- The public `DrawSprite` overloads do not change: a direct call keeps its culling.
- A `StaticSpriteComponent` whose local scale is zero on an axis builds no body; it builds its bodies at the first update where the three axes are not zero. A body that exists keeps its shape when the scale becomes zero.

## Consequences

- A sprite that a negative scale hid is now visible.
- A mirrored sprite is visible from behind too, as a mirrored tile map is. A sprite without a mirror seen from behind is still culled.
- The test costs one determinant for each static sprite submitted.
- Not covered here, and taken by [ADR-0458](0458-bodies-and-images-under-a-mirror-or-no-size.md): the volumes of an animated sprite, which threw on a zero scale or a negative root scale, and otherwise stayed on the unmirrored side of the mirrored image; the bodies of tile maps and collision components at such scales; a mirrored video sprite; the rotation of a part of a mirrored composed animation; the body of a turned sprite under a mirroring parent. Sprites cast no shadow, mirrored or not.
