# ADR-0255: Ground regions raise enter, inside and exit events for characters

- **Status**: Proposed
- **Date**: 2026-12-02
- **Source**: this chantier: `docs/tasks/ground-regions-and-interaction-facing-tasks.md` (decision D4, taken by the agent under the author's autonomous-mode approval of 2026-12-02), branch `chantier/field-regions-interaction`. Follows ADR-0254 (the regions) and ADR-0252 (the model of the evaluation and of the events).

## Context

- A game needs to know, for each character, when it enters a ground region, when it is in it, and when it leaves it, at a precise moment of the step: the characters have just moved, the scripts have not yet run. The trigger segments of ADR-0252 do that for a walk mesh only; the regions of ADR-0254 must work with a field of triangles or with no field.
- Regions can be removed or made inactive while a character is in them, a character can be cloned or restored from a snapshot, and its controller can leave the motion system: the membership state kept per character must have defined rules in each case.

## Decision

- **Evaluation once per step, after the segments.** `CharacterMotionSystem.RunStep` calls `World.GroundRegions.Evaluate` right after `World.SegmentTriggers.Evaluate` and before the animation bridges and the `AfterStep` hook. A character is evaluated when its controller has `CharacterControllerSettings.RaisesRegionEvents` (JSON `raises_region_events`, false by default; read, written, cloned and copied by the editor serializer), **whatever the collision field**, on the position of the root of its entity. A controller whose entity has no root is left alone.
- **Events.** `GroundRegionSystem.EventRaised` (`Action<GroundRegionEvent>`; `GroundRegionEvent` is a struct with `Kind`, `Region`, `Controller` and `Entity`, so raising it allocates nothing). `GroundRegionEventKind` has `Exited`, `Entered` and `Inside`, in that order.
- **Order.** Characters in the order the motion system registered them. For one character: all the exits, then all the entries, then all the presences, each group region by region in the order the regions were added. `Inside` is raised at every step the character is in the region, including the step of `Entered`. A region made inactive or removed gives an `Exited` to whoever was in it; a removed region keeps the place it had in the order of addition, and the event carries the region that was removed. A region removed and added again is a new region at the end: the character gets `Exited` then `Entered`.
- **Events are raised after the evaluation.** All the events of an evaluation are computed first and raised afterwards, so a handler may add, remove or activate regions; the change applies from the next evaluation. The memberships of a character are two reused lists, so a steady state allocates nothing.
- **Resets, without any event, of the memberships of a controller** (the next evaluation then raises an `Entered` if the position is in a region):
  - a clone starts with no membership;
  - `RestoreStateSnapshot` empties them (the memberships are not part of the snapshot);
  - an evaluation that finds `RaisesRegionEvents` false empties them (at the next step after the change, like the touches of the segments);
  - a controller that leaves the character motion system, including `CharacterMotionSystem.Clear`, has them emptied.
- **Not extended.** The trigger segments stay a walk mesh feature and the field of triangles does not read the solids to block (D6 of the plan).

## Consequences

- A game gets enter, stay and exit of its regions from one event, for any world; what a region means stays with the game, and an action button is answered with `TryFindFirstContaining` (ADR-0254), the engine reading no input.
- The events follow `RunStep`, which runs once per rendered frame unless the world chooses a fixed step (ADR-0250): a game that runs its logic at another rate asks the query on its own cadence (open point O1 of the plan).
- A controller that is disabled, or has no triangle, is still evaluated on the position of its root: the position is what counts, not whether a step ran. This differs from the segments, which need a step on a walk mesh.
- A teleport raises `Exited` and `Entered` like a walk does, with no way to tell them apart; the game that must distinguish them uses its own cause.
- A character that moves from one region to another between two evaluations raises exits and entries but nothing for the line between: the position is sampled once per step.
- A character with `RaisesRegionEvents` costs one pass over all the regions per step: meant for the few dozens of regions of a field. The status stays Proposed until the author has tried it.
