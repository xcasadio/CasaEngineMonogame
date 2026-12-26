# ADR-0534: A collision shape is saved with its data, or the save is refused

- **Status**: Accepted
- **Date**: 2026-12-26
- **Source**: this chantier: question Q11, accepted by the author on 2026-12-26 (branch `fix/shapes-and-date-texts`)

## Context

`EditorEntityJsonSerializer` wrote the data of rectangle and circle volumes only. A line, a polygon or a compound shape was written as its `shape_type` alone, so the data was lost at the save and the file could not give it back. The engine readers of the line and the polygon already read `start` and `end`, `points` and `isABox`. The compound shapes have no reader and no format.

## Decision

- A line is written with `start` and `end` (`{x, y}`), a polygon with `isABox` and `points` (an array of `{x, y}`), in sprites, tile sets and every other place that writes a 2D volume. Rectangle and circle keep their keys.
- A compound shape, 2D or 3D, is refused at the save. The message names the asset or the entity and the shape, and the file that was there is left as it is.
- A file that holds a line or a polygon without its data, or a compound shape, is refused at the load with an `InvalidDataException` that names the asset ([ADR-0500](0500-a-bad-value-in-a-data-file-is-named-refused-only-when-it-has-no-meaning.md)).

## Consequences

- Nothing is lost silently any more. Files written before this change with a line, a polygon or a compound shape do not load; none was found in the projects searched on 2026-12-26.
- A saved line or polygon is still not simulated: `SimulationSpacePolicy.Lower` and `SpriteCollisionHelper` lower rectangles and circles only and throw `NotSupportedException` for the others.
- A format for compound shapes is not defined. Several fixtures or volumes replace one.
