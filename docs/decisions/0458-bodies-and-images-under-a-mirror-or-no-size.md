# ADR-0458: Bodies and images follow a mirror, and no body is built at no size

- **Status**: Accepted
- **Date**: 2026-12-24
- **Source**: this chantier: `openspec/changes/archive/2026-12-31-fix-mirrored-body-and-video-sprites`, author's request of 2026-12-24 and the review of [ADR-0457](0457-mirrored-sprites-are-drawn-two-sided.md)

## Context

A physics shape requires a positive scale on every axis, so the volumes of an animated sprite, a collision component and a tile map threw `ArgumentException` at a negative or zero scale. The volumes of a mirrored animated sprite that did not throw stayed on the unmirrored side. A mirrored video sprite was culled, and a turned part of a mirrored composed animation kept its angle. Under a mirroring parent, the body of a turned sprite turned the other way from the matrix it is drawn with. A static sprite body built once the sprite has a size started at whatever size it had then.

## Decision

- An animated sprite and a collision component size their bodies without the sign of the scale, and mirror the pose (offset and turn) of their fixtures. An animated sprite takes the mirror of its drawn scale and keeps one set of bodies per keyframe and mirror; a collision component takes the signs of its own scale when its bodies are built.
- An animated sprite, a collision component and a tile map build no body while the scale is zero on an axis, and build them at a later update.
- Under a mirroring parent, the body of a static sprite, and of an animated sprite that has its volumes on the root, takes its axes from the drawn matrix: the rule of the tile map bodies ([ADR-0440](0440-tile-map-images-and-bodies-follow-mirrors-and-flips.md)).
- A static sprite that has lacked a size follows its local scale from then on, bodies rebuilt after a disable or a reload included. A turned box that a flat parent axis leaves unmeasured is resized once it can be measured. Both reshape the body in place, and only when its size changes.
- A mirrored video sprite is drawn two sided, and the angle of a part of a composed animation is reversed under a single mirror.

This replaces what [ADR-0432](0432-world-pose-follows-the-matrices.md) says of the volumes of an animated sprite: their offset is now mirrored.

## Consequences

- Under a mirroring parent, or with a mirrored animated sprite, volumes away from the sprite origin move to the side of the image.
- An animated sprite whose mirror alternates keeps up to four sets of bodies per keyframe.
- Limits. The bodies of animated sprites, collision components and tile maps keep the size they were built at, late or not. A paused animation takes a new mirror when it plays again. The collision component under a mirroring parent is taken by [ADR-0461](0461-a-mirroring-parent-mirrors-collision-fixtures.md). The image of an animated sprite does not turn with its component, mirrored or not.
- Limit: a mirror set while a volume of an animated sprite is in contact replaces its body, so the contact ends and starts again (a second `OnHit` is possible; read in the code, the events were not measured).
- Limit: the sweep of the character controller reads no fixture offset: it sweeps the shape at the position of the root, mirrored or not; only the footprint it tests against the collision field takes the offset, mirrored as the body is ([ADR-0461](0461-a-mirroring-parent-mirrors-collision-fixtures.md)).
- A static sprite mirrored on X or Y and also on Z has a drawn matrix of positive determinant, which is that of a half turn: it is culled, as a tile map is.
