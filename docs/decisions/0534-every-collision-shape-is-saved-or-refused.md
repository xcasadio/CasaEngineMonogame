# ADR-0534: A collision shape is saved with its data, or the save is refused

- **Status**: Accepted
- **Date**: 2026-12-26
- **Source**: this chantier: question Q11, accepted by the author on 2026-12-26 (branch `fix/shapes-and-date-texts`)

## Context

`EditorEntityJsonSerializer` wrote the data of rectangle and circle volumes only. A line, a polygon or a compound shape was written as its `shape_type` alone, so the data was lost at the save and the file could not give it back. The engine readers of the line and the polygon already read `start` and `end`, `points` and `isABox`. The compound shapes have no reader and no format. A cone was written as its `shape_type` alone and could not be read back, and a cylinder read its length into a field nothing used, so it came back with 1.

## Decision

- A line is written with `start` and `end` (`{x, y}`), a polygon with `isABox` and `points` (an array of `{x, y}`), in sprites, tile sets and every other place that writes a 2D volume. Rectangle and circle keep their keys.
- A compound shape, 2D or 3D, and a cone collision shape are refused at the save. The message names the asset or the entity and the shape, and the file that was there is left as it is.
- A file that holds a line or a polygon without its data, a compound shape or a cone, is refused at the load with an `InvalidDataException` that names the asset or the entity ([ADR-0500](0500-a-bad-value-in-a-data-file-is-named-refused-only-when-it-has-no-meaning.md)).

- A cylinder is read back with its saved `length`.
- The "Cone" shape of a particle emitter (`ParticleShapeType`) is another type: it is not concerned.

| Shape | Written in | Saved | Simulated by the physics |
|---|---|---|---|
| `Box` | fixture (entity, world, animation) | yes: `w`, `h`, `l` | yes |
| `Sphere` | fixture | yes: `radius` | yes |
| `Capsule` | fixture | yes: `radius`, `length` | yes |
| `Cylinder` | fixture | yes: `radius`, `length` | yes |
| `Cone` | fixture | refused at save and at load | no |
| `Shape3dCompound` | fixture | refused at save and at load | no |
| `ShapeRectangle` | sprite, tile set | yes: `w`, `h` | yes, as a `Box` |
| `ShapeCircle` | sprite, tile set | yes: `radius` | yes, as a `Sphere` |
| `ShapeLine` | sprite, tile set | yes: `start`, `end` | no (`NotSupportedException`) |
| `ShapePolygone` | sprite, tile set | yes: `isABox`, `points` | no (`NotSupportedException`) |
| `Shape2dCompound` | sprite, tile set | refused at save and at load | no |

## Consequences

- Nothing is lost silently any more. Files written before this change with a line, a polygon, a compound shape or a cone do not load; none was found in the projects searched on 2026-12-26.
- A saved line or polygon is still not simulated: `SimulationSpacePolicy.Lower` and `SpriteCollisionHelper` lower rectangles and circles only and throw `NotSupportedException` for the others.
- A world that holds a cone or a compound shape can be neither saved nor played: Play copies it through the same serializer.
- A cylinder saved by an earlier version after a reload already holds 1: that length is lost.
- A format for compound shapes is not defined. Several fixtures or volumes replace one.
