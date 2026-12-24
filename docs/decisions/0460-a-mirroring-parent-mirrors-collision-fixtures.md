# ADR-0460: A mirroring parent mirrors the fixtures of a collision component

- **Status**: Accepted
- **Date**: 2026-12-25
- **Source**: this chantier: `openspec/changes/fix-turned-animated-sprite-and-collision-component`, author's agreement of 2026-12-25, after the limits of [ADR-0458](0458-bodies-and-images-under-a-mirror-or-no-size.md)

## Context

`SceneComponent.WorldMatrixNoScale` leaves out the scales of the parents. Under a mirroring parent, the body of a turned collision component therefore turned the other way from the matrix its image and its children are drawn with, and the offset of its fixtures stayed on the unmirrored side. The sprite and tile map bodies already take their axes from the drawn matrix ([ADR-0440](0440-tile-map-images-and-bodies-follow-mirrors-and-flips.md), ADR-0458).

## Decision

- Under a mirroring parent, the body of a collision component takes its axes from the drawn matrix, all the mirrors of the component and its parents taken back, and its fixtures carry them: offset and turn are mirrored by the parents as by the component's own scale, on X, Y and Z.
- A dynamic body writes its parent the local rotation that gives the body its own, through the same mirrors.
- A static or kinetic body keeps the mirrors it was built with; a mirror set in play turns it, which keeps it on the image on X and Y. A dynamic body takes the mirrors of its parents as they are, so that a parent flipped in play is not turned back.
- A component without a mirroring parent is placed as before.

## Consequences

- The limits of ADR-0458 about the parent mirror of a collision component no longer hold.
- Limits. The size of the fixtures still ignores the scale of the parents ([ADR-0432](0432-world-pose-follows-the-matrices.md)). A parent mirror set on Z in play is not followed by a static or kinetic body until it is built again, and a dynamic body never takes a mirror set in play into its fixtures. Under parents scaled unevenly over a turned component (shear) there is no exact box. The character controller sweeps with the fixture offset as authored: under a mirroring parent too, its sweep is now on the other side of the body.
