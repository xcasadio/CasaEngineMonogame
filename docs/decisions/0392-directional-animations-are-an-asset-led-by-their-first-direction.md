# ADR-0392: Directional animations are an asset led by their first direction

- **Status**: Proposed
- **Date**: 2026-12-23
- **Source**: this chantier: `openspec/changes/add-directional-sprite-animations/design.md` (decisions 1, 2 and 4)

## Context

- A character drawn as sprites in a 3D world needs one drawing per side. ADR-0391 makes the sprite face the camera, but it shows the same drawing from everywhere.
- The sample games choose an animation by a name built in code, such as `swordman_stand_right`. A spelling mistake is not detected, and each game writes that code again.
- An animation raises events, ends on a logical clock (ADR-0046) and drives collision volumes. A world can be drawn by several cameras in one frame, or by none.

## Decision

- **A separate asset.** `DirectionalAnimation2dData`, extension `.directionalAnim2d`, is a named list of directions: an angle in degrees, the id of a `.anim2d` and an optional mirror. The number of directions and their angles are free. A set that is empty, has two equal angles or names an unknown animation is refused at load.
- **The first direction leads.** It alone drives the time, the events, the ends and the collision volumes. The direction shown is chosen when the sprite is drawn, for each view, and only gives an image at the current time. The camera never changes a rule of the game.
- **The angle** goes around the vertical axis of the world, from the forward of the entity (local -Z) to the camera: 0 is a camera in front, 90 a camera on the left of the entity. A perspective camera counts by its position, an orthographic one by its look direction. The nearest direction is shown; when two are equally near, the first of the list. There is no memory from one frame to the next.
- A component lists its sets under `directional_animations`, written only when it is not empty, and plays them by name like its plain animations.

Rejected:

- a list of directions in the component: it would be copied in every entity;
- directions inside the `.anim2d`: it would change a format used everywhere, and a view could no longer be used alone;
- a convention on names: a mistake is not detected;
- letting the direction shown drive the time: an event or an attack volume would depend on the camera.

## Consequences

- Existing files load, play and save as before. The sample games keep their choice by name.
- One name plays every view, and each camera of a frame sees its own.
- The collision volumes come from the first direction: they must be valid for every view.
- A direction shorter than the first one holds its last image, a longer one is cut; a warning says so once.
- A camera that stays exactly on the border between two directions can make the view change back and forth. A margin can be added later without a change of format.
- Vertical directions are not covered. The format can receive a second angle later.
