# ADR-0440: Tile map images and bodies follow mirrors, flips and depth scale

- **Status**: Accepted
- **Date**: 2026-12-24
- **Source**: this chantier: `openspec/changes/archive/2026-12-31-fix-tilemap-leftovers/` (author's approval of 2026-12-24)

## Context

After the world pose of tile maps was made to follow their matrices (ADR-0432), some cases still drew or collided differently from what the map says: a map mirrored on one axis was culled away; the offscreen surface cut a rotated map and reversed the layers of a map turned away; the axis-aligned path did not scale the layer depth offset while the world matrix path did; the body of a flipped tile stayed on the unflipped side.

## Decision

- The tiles of a map with an odd number of negative scales (X, Y or Z) along its parents, and every tile painted into an offscreen surface, are drawn without face culling. Other sprites keep their culling.
- The offscreen surface frames a turned map on the box of its four corners, extended to the depth offsets of its layers, the target taking the size of that box in map pixels, and looks from the other side when the depth axis of the map is turned away.
- The layer depth offset is a local depth: it is scaled by the Z scale of the map on every drawing path.
- The rectangle volume of a tile is mirrored inside its cell by the flips its image is drawn with.

## Consequences

- A map with no mirror, rotation, flip or Z scale draws and collides as before.
- A map scaled on Z separates its layers by the scaled offset.
- A map seen edge on still leaves its surface empty; the author chose on 2026-12-24 to keep it so.
- The own rotation of a tile's rectangle volume is still applied nowhere. The author chose on 2026-12-24 that it turns about the centre of the volume, in a separate change; the direction of the angle is not decided.
