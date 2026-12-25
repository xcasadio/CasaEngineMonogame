# ADR-0484: An animated sprite follows the transform of its entity by default

- **Status**: Proposed
- **Date**: 2026-12-25
- **Source**: decision of the author of 2026-12-25, on the default chosen by [ADR-0467](0467-sprites-choose-how-they-face-the-camera.md); `openspec/changes/add-billboard-animated-sprites`

## Context

- ADR-0467 gave each sprite component the drawing it had as its default mode: `World` for the static sprite, `Planar` for the animated one, which ignores the orientation of its component.
- An animated sprite that is turned with its entity then kept its picture straight, while its collision volumes, and any static sprite, turned.
- `orientation_mode` is written only when it differs from the default. Once files are saved, changing the default changes the meaning of those that do not have the key.

## Decision

- The default mode of `AnimatedSpriteComponent` is `World`, as the one of `StaticSpriteComponent`. This amends the default of ADR-0467, and nothing else of it.
- `Planar` stays, on request, for a 2D game that wants a picture that never turns. The key `orientation_mode` holds it like any mode but `World`.
- The load does not guess: a file without the key is `World`. The files of the repository saved without it name `Planar` from now on, so their picture stays the same: six entities of `Projects/RPGDemo`, `LiveWorld.world` of `Projects/SpriteCutsceneSample` and one sprite of `FacingWorld.world` of `Projects/OrientedSpriteSample`. The preview of a 2D animation in the editor and the tile map demo set `Planar` in code, for the same reason.

Rejected: writing the mode in every file, which would leave the older files without the key as ambiguous as before; and a version of the component node to tell the old default from the new one, since the files concerned are known.

## Consequences

- The picture of an animated sprite, its collision volumes and a static sprite turn together, without a setting.
- **A file saved elsewhere without the key loads as `World`.** Its picture changes when the component is turned, and also, without a turn, when its parts overlap and its entity has no `DepthSortable2DComponent`: `Planar` then moves a part away along z as its draw order grows, so the lowest draw order is in front under a camera that looks along -z, while in `World` the highest one is, as with a sort key. To keep the planar drawing, add `"orientation_mode": "Planar"` next to `sprite_effect`.
- A game that creates an `AnimatedSpriteComponent` in code, and turns its entity without wanting the picture to turn, sets `OrientationMode` to `Planar`.
- A sprite turned away from the camera is not drawn, since `World` shows the front only.
- A `DepthOffset` works without choosing a mode, since only `Planar` ignores it.
