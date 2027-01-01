# ADR-0638: Cutscene paths are edited in the preview and can be smooth

- **Status**: Proposed
- **Date**: 2027-01-01
- **Source**: this chantier: OpenSpec change `openspec/changes/cutscene-movement-editing/` (`design.md`, decisions D1 to D12) and the answers of the author of 2027-01-01 to the analysis of movement editing. Completes ADR-0401 (`FollowPath`) and ADR-0437 (`AnimateTransform`); extends the handles of ADR-0398.

## Context

- ADR-0401 deferred curved interpolation, a smoothed turn and an editor for the points. The points of a `FollowPath` are edited in the file only, and the editor creates the action without a point, which the validator refuses.
- The curves of an `EffectTrack` give one share of the way to all the components, so a move between two keys is always straight. The same type and the same JSON reading serve the `.vfx` files, which have a format version of their own.
- `SplineInterpolation.CatmullRom` is uniform, and its bits are guaranteed (ADR-0404): it can overshoot and loop between points at uneven distances.
- A viewport handle belongs to an `EntityComponent`, and previews have no handles. The preview of a cutscene loads its world again after each edit.

## Decision

- **Optional fields, format version 2.** `FollowPath` gets `shape` (`Linear` by default, or `Smooth`), `ease` (`None` by default, `In`, `Out`, `InOut`) and `turn_seconds` (0 by default). A field at its default value is not written. Points stay in world coordinates.
- **The times of the points are the only timing.** The distance along the path is a monotone cubic of time through the time of each point, so the entity never goes back and is exactly on each point at its time. `ease` only brings the speed to zero at the start or at the end. An even speed is an editor command that rewrites the times, not a field.
- **Smooth shape.** Centripetal Catmull-Rom across the horizontal plane, stored as Bezier tangents in a `Spline`; the height stays between those of the two points of each segment.
- **Turn.** The heading at a time is the mean heading over a window of `turn_seconds` centered on that time. It keeps no state from one update to the next.
- **`smooth` track curve.** A monotone cubic per component, which stays between the values of its two keys. A `.cutscene` accepts it; a `.vfx` refuses it.
- **One evaluation.** The game and the editor use the same public type, `CutscenePath`, to play and to draw.
- **Handles without a component.** `IViewportHandleContent` holds the members of `IViewportHandleTarget` except `Component`, and `IViewportHandleTarget` derives from it. The cutscene preview has its own handles and its own selection.
- **A gesture edits a draft.** The document changes once, when the mouse is released, as one history entry and one replay.

## Consequences

- Existing files and converters need no change: same motion, same bytes.
- An older engine ignores the three new fields without a message and plays straight lines; its editor drops them on save. It refuses the `smooth` curve with an error. A game updates its engine before it uses them.
- Providers of handles keep their source, but plugins that hold some must be compiled again.
- The start pose of an `AnimateTransform` is measured by the preview: its path is not drawn before the preview has played the start of the action.
- Between two points the height follows the path, not the ground, as for a straight path.
- Deferred: a drawn speed curve, camera rails from a `.spline` asset, `smooth` in `.vfx` files, points relative to the start of the entity.

See also: ADR-0138, ADR-0398, ADR-0401, ADR-0404, ADR-0437.
