# ADR-0606: An asset dropped in the view goes under the pointer

- **Status**: Accepted (first decision amended by ADR-0614)
- **Date**: 2027-01-01
- **Source**: this chantier: defect (b) of the trial of the viewport selection, asked by the author

## Context

An asset dragged from the Content Browser into the World Viewport was created at the target of the camera, wherever it was released.

## Decision

- 3D view: the position of the entity is the nearest drawn surface under the pointer (`ViewportEntityPicker.NearestSurfaceDistance`; the
  markers and the background layer are no surface); else the grid, the plane through the origin across the up axis, within four times the
  distance to the target; else the point of the pointer ray at that distance.
- A surface farther than twenty times the distance to the target counts as none: the same fallback as a grid out of reach
  applies, so an asset dropped near the horizon of a large floor does not leave for a place where it cannot be seen. The
  value of twenty is proposed by the agent that wrote it and waits for the judgement of the author.
- 2D view: X and Y under the pointer, Z of the target of the view. Surfaces are not looked at.
- Several files: the first under the pointer, the next ones to the right as before.

## Consequences

- The origin of the asset is put on the surface: an asset whose origin is at its middle is half inside it.
- A surface is what picking meets, so a skinned mesh or a sprite is met by its boxes or its quad.
- A `.particle` dropped with one entity selected still goes on that entity.
