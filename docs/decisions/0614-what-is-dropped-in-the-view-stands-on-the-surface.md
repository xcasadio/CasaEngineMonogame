# ADR-0614: What is dropped in the view stands on the surface, by its bounds

- **Status**: Accepted
- **Date**: 2027-01-01
- **Source**: this chantier: decision of the author after the trial of the asset drop of ADR-0606

## Context

ADR-0606 puts the origin of the dropped asset on the point under the pointer, so a model whose origin is at its middle was
half inside the surface.

## Decision

- In a 3D view, what is dropped on a drawn surface or on the grid is then moved along the up axis of the view so that the
  bottom of its bounds is at the height of the point under the pointer. This amends the first point of ADR-0606; the rest stands.
- The bounds are those of what the root component, the components attached under it and the child entities draw. A scene
  component beside the root does not follow it and is not counted. Markers (light, camera, sound, volume) and particles
  have none: their origin stays on the point.
- The move is along the up axis only, whatever the normal of the surface: X and Z stay under the pointer.
- Nothing moves when there is nothing to stand on (the fallback point at the distance of the target) nor in a 2D view.

## Consequences

- A model whose origin is already at its base is placed as before; one that floats above its origin is lowered to the point.
- On a sloped surface the bottom is at the height of the point under the pointer: the uphill side of a wide model is inside
  the slope, the downhill side above it.
- Dropped on the underside of a surface, seen from below, a model goes up into it: the rule does not read the side that is met.
- The bounds are those of the axis-aligned box, and of the joint boxes for a skinned mesh, so a shape may stand slightly above
  the surface.
- The rule applies once, when the asset is dropped; undo and redo keep the place it gave.
