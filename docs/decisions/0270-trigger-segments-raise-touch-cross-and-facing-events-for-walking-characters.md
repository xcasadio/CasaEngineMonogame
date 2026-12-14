# ADR-0270: Trigger segments raise touch, cross and facing events for walking characters

- **Status**: Proposed
- **Date**: 2026-11-30
- **Source**: this chantier: `docs/tasks/walk-mesh-tasks.md` (decision D2, settled with the author on 2026-11-30; proposal P10, approved by the author on 2026-11-30), branch `chantier/walk-mesh`. Follows ADR-0267 (`World.SegmentTriggers` holds the segments), ADR-0268 (the fixed step and the controller mode) and ADR-0269 (the contact report).
- Renumbered from ADR-0167 on 2026-12-04 when origin/main was merged (its ADR-0167 is another decision)
- Amended by ADR-0282 on 2026-12-04: "walk mesh" below means the `.collisionMesh` field; its segments and points are `CollisionMeshSegment` and `CollisionMeshPoint`, loaded by `CollisionMeshComponent`. The decision is unchanged.

## Context

- A walk mesh asset carries segments (two ends, an id, a free `kind`, `active`, `no_slide`, properties) and `World.SegmentTriggers` holds them with the segments a game adds at run time (ADR-0267). Until now that was data only: nothing compared the segments with the characters.
- A game needs to know, for each walking character and each segment, whether it touches the segment, enters or leaves it, crosses it, or looks at it, and it needs the answer at a precise moment of the step (the characters have just moved, scripts have not yet run). What a segment means (a door, an exit, a trigger zone) belongs to the game.
- A walk step can be refused by a wall; the character may still have tried to cross a line.

## Decision

- **Evaluation once per step, right after the controllers.** `CharacterMotionSystem.RunStep` calls `World.SegmentTriggers.Evaluate` just after the controllers were updated and before the animation bridges and the `AfterStep` hook. Only controllers with `CharacterControllerSettings.RaisesSegmentEvents` (false by default; `raises_segment_events`) in a world that has a walk mesh are evaluated, in the order the motion system registered them. A controller that ran no step (disabled, no triangle, no elapsed time) is left alone, its touches kept.
- **Contact is measured from the position before the step.** The system works in the horizontal plane of the walk mesh. A segment is touched when the perpendicular from the position of the root before the step falls on the segment, ends included, and its length is under `CharacterControllerSettings.Radius` (strictly). A segment without horizontal extent is never touched; an inactive one is ignored.
- **Events.** `SegmentTriggerSystem.EventRaised` (`Action<SegmentEvent>`; `SegmentEvent` is a struct with `Kind`, `Segment`, `Controller` and `Entity`, so raising it allocates nothing):
  - `Crossed`: the segment is touched and its line separates the position before the step from the last point the step tried to reach (the last candidate of the deflection passes), **even when the step was refused**. A crossing of the line outside the extent of the segment is not a crossing, since the segment is not touched; a position whose perpendicular falls exactly on an end counts. A point exactly on the line counts as the positive side of `cross(end - start, point - start)`, so a crossing is reported once whether or not the character stops on the line.
  - `TouchBegin`: touched now, not at the previous evaluation. `TouchEnd`: touched at the previous evaluation, not now (moved away, segment made inactive, moved or removed; for a removal the event carries the segment that was removed). `Touching`: touched at this evaluation, including the one of `TouchBegin`.
  - `Facing`: touched, and the angle between the heading of the character (`CurrentHeading` after the step) and the vector from the position to the foot of the perpendicular is at most `SegmentTriggerSystem.FacingHalfAngle` (0 to pi, 90 degrees by default). A position on the segment faces it.
- **Stable order.** Characters in the order of registration, then segments by increasing id, and for one segment `Crossed`, `TouchBegin`, `TouchEnd`, `Touching`, `Facing`. A `TouchEnd` for a removed segment is placed at the position of its id.
- **Events are raised after the evaluation.** All the events of an evaluation are computed first and raised afterwards, so a handler may add, move, remove or activate segments; the change applies from the next evaluation. The touched state of each character is kept per character (two reused lists), with no allocation.
- **No slide.** A touched active segment with `no_slide` limits the next step of that character to two deflection passes (`min(2, MaxPasses)`): the pass limit of ADR-0268 is lowered for one step only, and applies again at the step after the next evaluation if the segment is still touched.
- **Debug draw** is the one of ADR-0267 (cyan, magenta without sliding, grey inactive).

## Consequences

- A game reads touch, entry, exit, crossing and facing of its segments from one event and keeps its own meaning for `kind` and properties; scripts that must run before the movement of the step can use `BeforeStep`, and those that must run after it `AfterStep` (ADR-0268).
- Contact from the position before the step, with the last candidate for the crossing, means a character is told about a crossing one step before it stands on the other side, and a refused step can cross a segment without moving: this follows the plan text and is to be confirmed by the game against its own reference (D1).
- The radius of the segment test is `CharacterControllerSettings.Radius`, not the radius of a `SolidCylinderComponent` (ADR-0269); the heading used by `Facing` is the heading after the deflection passes. Both are choices of this record.
- A segment is a line in the horizontal plane: its height is ignored, and a character on another floor of a stacked mesh at the same place touches it too.
- A character with `RaisesSegmentEvents` costs one pass over all the segments per step: meant for the few dozens of segments of a field.
- The status stays Proposed until the author has tried it (D5).
