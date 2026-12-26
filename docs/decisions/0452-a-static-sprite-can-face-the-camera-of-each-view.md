# ADR-0452: A static sprite can face the camera of each view

- **Status**: Accepted. Amended on 2026-12-24 (the mode keeps the mirrors of the scales, see Amendment)
- **Date**: 2026-12-23
- **Source**: this chantier: OpenSpec change `openspec/changes/add-world-space-bone-attachment-rule/` (`design.md` decision 3, questions Q4 answered (a), Q5 answered no and Q6 answered "include it" by the author on 2026-12-23), branch `chantier/world-space-bone-attachment`.

## Context

- `StaticSpriteComponent.Submit` hands its `WorldMatrixWithScale` to the sprite renderer; the renderer keeps, per entry, the quad matrix (size of the source rectangle and offset of the origin) times that world matrix, and poses it as the `World` parameter when the queue is flushed (`SpriteRendererComponent.DrawPass`). The quad lies in the local xy plane and faces local +z (`docs/engine/oriented-sprites.md`).
- The engine has no mode that turns a sprite toward the camera: "billboard" exists only for particles (`ParticleRendererComponent.BuildBillboardBuffers`, which reads the axes of the camera in `frame.View`). The only documented way to keep a sprite facing the camera is to make it a child of the camera.
- Several views can be drawn in one frame (split screen): each view draws its world, then flushes the renderers with its own `RenderFrame`.

How modern engines do it: Godot `SpriteBase3D.billboard` (`BaseMaterial3D.BillboardMode`, "The billboard mode to use for the sprite"), applied when the sprite is drawn.

## Decision

- An enumeration `SpriteBillboardMode` (`None`, `FaceCamera`) and a property `Billboard` of `StaticSpriteComponent`, `None` by default (Q4: no fixed-axis mode). JSON key `billboard`, the name of the value, read with an error that names the key and the value, written by the editor only when it is not `None`.
- The mode is passed with the queue entry. At the flush of each view, on every path that poses `World` for such an entry, the world matrix of the component is rebuilt from the lengths of its axes (scale), the world rotation of the camera of that view (the inverse of the rotation of `frame.View`) and its translation; the quad matrix is applied in front of it. The rotation of the sprite is replaced as a whole: no roll of its own (Q5). The camera is read at the flush, after the updates, so each view sees the sprite face it.
- An entry that faces the camera and asks for the screen texel snap (ADR-0301) computes its grid from that drawn matrix, not from the chain of its component.
- The mode changes the drawing only: the transform of the component, its world matrices, its collisions and the sort key (the z of the translation of the entry) are unchanged. Its bounding box becomes the box that holds the quad in any orientation: a cube around the world position of the component, of half side the largest distance from that position to a corner of the quad at world scale (the origin of the sprite can be off its centre), so that no view culls it wrongly.
- The mode is part of this change (Q6), next to the world rule of the bone attachment (ADR-0402).

## Consequences

- A sprite faces the camera of every view without being a child of a camera and without game code copying the camera rotation every frame.
- Existing worlds draw as before: the key is optional.
- The gizmo of the editor shows the orientation of the component, not the one of the drawing. The mirrors of the scales are kept (see Amendment). A fixed-axis mode (Godot `BILLBOARD_FIXED_Y`) and a billboard for 3D models are not done; a mode can be added to the enumeration without changing the format.
- The rebuild of the matrix at the flush costs a few operations per entry in the mode, and allocates nothing.

## Amendment of 2026-12-24: the mode keeps the mirrors

Decided by the author when this mode met the mirrored sprites and bodies of ADR-0457 and ADR-0458: with the lengths of the axes alone, a mirrored sprite facing the camera showed an unmirrored picture beside a mirrored body. It replaces the sentence of the Consequences that said a negative scale was not kept.

- On X and on Y, the drawn scale is the length of the world axis, negated when the scales of the component and of its spatial parents hold an odd number of negative values on that axis. A bone attachment of absolute scale ends this chain, since nothing above it scales what is under it.
- The signs come from the scales, not from the world matrix: its determinant or its axes do not tell a mirror on X from a mirror on Y turned half a turn, which this mode draws differently.
- Rotations stay out of the drawing, those of the parents too: under a parent that is both turned and mirrored, the picture is mirrored on the axis where the scale was given, without the turn. Seen from the front without any rotation, it is the picture of the sprite without the mode. A parent turned half a turn around Y shows the picture flipped without the mode, and does not flip it in the mode.
- Mirrors on X and Y together are a half turn in the plane of the picture. A negative Z changes nothing, the quad being flat.
- When only one of X and Y is mirrored, the entry is drawn without face culling (ADR-0457).
- The scales of the bones of a skeleton pose are not part of the chain.

See also: ADR-0151, ADR-0301, ADR-0402.
