# ADR-0414: A sprite comes nearer to the camera, for the depth test, by a distance of the world

- **Status**: Proposed
- **Date**: 2026-12-23
- **Source**: this chantier: `openspec/changes/add-sprite-depth-offset/design.md` (decisions 1, 3, 4 and 8); plan approved by the author on 2026-12-23

## Context

- A sprite that faces the camera (ADR-0411) leans over the ground when the camera looks down. The part of its picture below its origin goes under the ground, and the depth test cuts it.
- A material has a depth bias (ADR-0329). Its unit depends on the backend and on the depth format, its effect changes with the distance, and each value is one more rasterizer state. Sprites have no material.
- `SpriteDepthStep` already separates the parts of an animated sprite by bringing them toward the viewer along the lines of sight, in the coordinates of the world. For a large move, the rounding of these coordinates far from the origin of the world shows on the screen.

## Decision

- Both sprite components carry `DepthOffset`, a distance in units of the world, 0 by default, saved under `depth_offset` only when it is not 0. A positive value is nearer to the camera. A negative value is refused: no need for it is known.
- The sprite is brought nearer along the lines of sight, for each view, by the projection that draws its entries: only its term M43 changes, so the position on the screen is the same to the last bit. In a perspective the distances are all reduced by one factor, in an orthographic projection they are all reduced by the offset. The offset is exact at the depth of the origin of the sprite.
- It works in the modes `World`, `FaceCamera` and `FaceCameraUpright`. `Planar` ignores it: that mode is for 2D games, ordered by Z and draw order.
- The offset is reduced, without a message, when it would take a point of the sprite past the near plane.
- The transform, the collisions, the bounds and the sort order of the sprite do not change.

Rejected: the depth bias of the materials on sprites, since a value tuned on one machine would be wrong on another; a depth changed in the sprite shaders, since several shaders would change for the same result; and a plane moved in the world, since its rounding moves the picture far from the origin of the world and changes the grid of the screen texel snap.

## Consequences

- Files, saves and pictures without the setting do not change. An entry without an offset is drawn with the projection of the view, as before.
- The same value has the same meaning on every backend, at every distance and in both projections.
- The sprite covers every object that stands less than the offset in front of it. The engine cannot tell the ground from a low wall: the game chooses the smallest value that is enough, and the documentation gives it for a flat ground.
- An opaque sprite writes the depth it was brought to, so what is drawn after it, and the composition of the layered view, are compared with that depth. The ambient occlusion does not read the sprites.
- When the camera is almost level, no offset is large enough: the origin of the sprite must be raised.
