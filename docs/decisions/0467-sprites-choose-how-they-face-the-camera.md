# ADR-0467: Sprites choose how they face the camera, computed for each view when they are drawn

- **Status**: Proposed. Amended by [ADR-0484](0484-an-animated-sprite-follows-the-transform-of-its-entity-by-default.md) (the default of the animated sprite is `World`)
- **Date**: 2026-12-23
- **Source**: this chantier: `openspec/changes/add-billboard-animated-sprites/design.md` (decisions 1, 2, 3, 4, 5 and 6)

## Context

- A `StaticSpriteComponent` is drawn with the world transform of its component (ADR-0151). Nothing turns it toward the camera.
- An `AnimatedSpriteComponent` is drawn in the xy plane of the world; the orientation of its component is ignored. In a 3D world it can neither be turned nor face the camera.
- A world can be drawn by several views in one frame, each with its own camera.
- The parts of an animated sprite lie in one plane. Under a perspective camera seen at an angle, the rounding of their depths is enough to make one part flicker through another.

## Decision

- One public setting, `SpriteOrientationMode`, with four modes: `Planar`, `World`, `FaceCamera` and `FaceCameraUpright`. Both components carry it. The default is the drawing each one had: `Planar` for the animated sprite, `World` for the static sprite, which refuses `Planar`.
- The plane of a sprite that faces the camera is computed when the sprite is drawn, for each view, from the direction of the camera and not from its position: the sprite is parallel to the screen. The result is written nowhere: the transform of the component, its collisions, its attached children and the scripts keep the pose of the entity.
- `FaceCameraUpright` stands on the vertical axis of the world, which is the one of its simulation space policy, or +Y without one. When the camera looks along that axis, the top of the camera gives the angle.
- The parts of an oriented sprite share one sort value, the Z of the component, then follow their draw order. Each part is brought toward the viewer along its lines of sight by a very small step, so its picture on the screen does not move and only its depth changes.
- These entries are given to the sprite shader in the space of the view, since the rounding of `World × ViewProj` in the shader is larger than that step far from the origin of the world.
- The two modes that face the camera draw both sides of the sprite. `World` draws the front only, as ADR-0151 says.
- The bounds of a sprite that faces the camera are a box around a sphere centred on the component, which holds the sprite for every camera.
- The mode is saved under `orientation_mode`, by its exact name, only when it differs from the default of the component. An unknown value fails the load.

Rejected: a separate billboard component that turns the entity, since it changes the pose of the game and serves one camera only; and a boolean, which does not cover the upright mode.

## Consequences

- Existing files load, draw and save as before: the planar path of the animated sprite is unchanged.
- An animated sprite can be used in a 3D world, and one sprite faces every camera that draws it.
- A child component of a sprite that faces the camera does not turn with it, and an orientation written on the component has no visible effect in these two modes.
- The bounds of these modes are larger than the picture: a sprite just outside the screen can be submitted.
- The step between the parts follows the precision of the depth buffer: with a very small near plane, it reaches several units for a distant sprite of many parts, which can then cover an object just in front of it.
- Blended sprites are still sorted by the Z of the world, not by their distance to the camera.
- In `Planar`, the parts still share one depth and can flicker under a perspective camera that sees them at an angle: use another mode in a 3D world.
- A sprite whose lower part goes below the ground is cut by the depth test, like any other geometry.
