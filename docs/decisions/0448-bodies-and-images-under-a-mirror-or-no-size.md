# ADR-0448: Bodies and images follow a mirror, and no body is built at no size

- **Status**: Accepted
- **Date**: 2026-12-24
- **Source**: this chantier: `openspec/changes/fix-mirrored-body-and-video-sprites`, author's request of 2026-12-24 and the review of [ADR-0447](0447-mirrored-sprites-are-drawn-two-sided.md)

## Context

A physics shape requires a positive scale on every axis, so the volumes of an animated sprite, a collision component and a tile map threw `ArgumentException` at a negative or zero scale. The volumes of a mirrored animated sprite that did not throw stayed on the unmirrored side. A mirrored video sprite was culled, and a turned part of a mirrored composed animation kept its angle. Under a mirroring parent, the body of a turned sprite turned the other way from the matrix it is drawn with. A static sprite body built once the sprite has a size started at whatever size it had then.

## Decision

- An animated sprite and a collision component size their bodies without the sign of the scale, and mirror the pose (offset and turn) of their fixtures. An animated sprite takes the mirror of its drawn scale and keeps one set of bodies per keyframe and mirror; a collision component takes the signs of its own scale when its bodies are built.
- An animated sprite, a collision component and a tile map build no body while the scale is zero on an axis, and build them at a later update.
- Under a mirroring parent, the body of a static sprite, and of an animated sprite that has its volumes on the root, takes its axes from the drawn matrix: the rule of the tile map bodies ([ADR-0440](0440-tile-map-images-and-bodies-follow-mirrors-and-flips.md)).
- A static sprite body built late follows the local scale afterwards. A turned box that a flat parent axis leaves unmeasured is resized once it can be measured. Both reshape the body in place, and only when its size changes.
- A mirrored video sprite is drawn two sided, and the angle of a part of a composed animation is reversed under a single mirror.

This replaces what [ADR-0432](0432-world-pose-follows-the-matrices.md) says of the volumes of an animated sprite: their offset is now mirrored.

## Consequences

- Under a mirroring parent, or with a mirrored animated sprite, volumes away from the sprite origin move to the side of the image.
- An animated sprite whose mirror alternates keeps up to four sets of bodies per keyframe.
- Limits. The bodies of animated sprites, collision components and tile maps keep the size they were built at, late or not. A paused animation takes a new mirror when it plays again. A parent mirror does not mirror the fixtures of a collision component, and the body of a turned collision component still turns without the mirror of its parents. The image of an animated sprite does not turn with its component, mirrored or not.
- A static sprite mirrored on X or Y and also on Z has a drawn matrix of positive determinant, which is that of a half turn: it is culled, as a tile map is.
