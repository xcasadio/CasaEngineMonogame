# ADR-0169: The perspective camera scales its picture about the camera axis for pixels that are not square

- **Status**: Proposed
- **Date**: 2026-11-27
- **Source**: this chantier: `ai-agent/tasks/unlit-models-and-projection-tasks.md` (task T1.1; decisions D2 and D3)

## Context

- `PerspectiveCameraComponent` projects with one vertical field of view and the aspect ratio of the viewport (ADR-0095); `PictureOffset` shifts the picture without moving the point of view (ADR-0147). Its pixels are always square: the horizontal and vertical focal lengths, in pixels, are equal.
- Some source data describe a camera whose vertical focal length is a fraction of the horizontal one (pixels that are not square). On a 224 line screen, with a fraction of about 0.933, drawing such data with square pixels puts points up to 25.6 pixels away from where the source draws them; scaling the vertical axis about the camera axis by the fraction brings every point within 0.05 pixel.
- No transform of the world can replace a scale of the picture: for a turned camera it would be a shear in the camera's frame, which position, rotation and scale cannot represent.

## Decision

- `PerspectiveCameraComponent.PictureScale` (`Vector2`, default (1, 1)) scales the picture about the point where the camera axis is drawn: a point drawn n pixels right of and m pixels below that point is drawn n * X pixels right of and m * Y pixels below it. The projection multiplies the x and y coordinates of view space by the scale.
- The field of view applies before the scale: it is the vertical angle of a picture with a scale of 1. The offset applies after the scale and is not scaled: it stays in fractions of the viewport.
- Each component must be positive and finite; another value throws `ArgumentOutOfRangeException` and the scale is kept.
- Key `picture_scale`, read and written through `[SerializedProperty]` (ADR-0118), written after `picture_offset`; a missing key means (1, 1).
- With a scale of (1, 1) the projection matrix is unchanged, bit for bit, with or without an offset.

## Consequences

- Existing cameras, files and projections are unchanged; the editor writer adds one key.
- The culling frustum follows the scale, since it comes from the view and the projection.
- Everything the camera draws is scaled, sprites that are its children included: a picture that must keep its size divides its own scale by the picture scale.
- A negative scale (a mirrored picture) is not supported: it would reverse the winding of the triangles.
- The inspector does not show the scale (its generic section edits no `Vector2`), as for the offset; no cutscene action drives it.
