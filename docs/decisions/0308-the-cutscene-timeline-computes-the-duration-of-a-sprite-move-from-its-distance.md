# ADR-0308: The cutscene timeline computes the duration of a sprite move from its distance

- **Status**: Proposed
- **Date**: 2026-12-12
- **Source**: this chantier: `docs/tasks/cutscene-timeline-performance-tasks.md` (decision D6, chosen by the author on 2026-12-12)

## Context

The cutscene timeline shows a `MoveSprite` as a bar. Until now its length was known only from a play: `CutscenePreviewSession` measures it from the start of the move until the sprite stops moving, and before that measure the projection drew a dashed bar of 1 s (`CutsceneTimelineProjection.UnknownDurationSeconds`).

During a preview play the measure arrives when the move ends. On a cutscene of 126 sprite moves, measured with a temporary probe, every move was drawn as 1 s, then grew to 5.333 s at once when the playhead was already more than 5 s past its start: the bars seemed to appear behind the playhead.

The runtime gives the duration exactly. `StaticSpriteComponent.StartMove` goes from the current position of the sprite to the target at a constant speed, in world units per second, and stops on arrival. A `ShowSprite` with `x` and `y` sets the position, and a `ShowSprite`, a `HideSprite` or a new `StartMove` stops a move in progress (`CutsceneActionCoroutineFactory`, `StopMotionAndTint`). So the duration is the distance divided by the speed, when the start position is known. In the measured cutscene every `ShowSprite` gives `x` and `y`.

## Decision

- **Computed when the cutscene gives the start position.** After placing the actions, the projection reads the `ShowSprite`, `HideSprite` and `MoveSprite` actions of each sprite in the order of their starts, then of the tree. A `ShowSprite` with `x` and `y` sets the position. A `MoveSprite` lasts its distance divided by its speed, and the next action of the same sprite cuts it, at the position it reached.
- **Repeats.** A `Repeat` plays its actions again on every lap, and a `Repeat` inside another one plays all its laps on every lap of the outer one. Each sprite action therefore occurs at its start shifted by every combination of laps of the `Repeat`s around it (a count above 1, or 0 for an endless one; a single lap shifts nothing). The projection follows these occurrences in time, up to a horizon: the latest first start plus one lap of each `Repeat`, doubled (16 times at most) while a drawn move is still running at the horizon and occurrences are left beyond it. At the same instant, occurrences follow the order in which the flow reaches them: every lap of a `Repeat` comes before what follows the `Repeat`, and lap k before lap k + 1. Each occurrence has a path, made of the place of each `Repeat` around it and its lap, outermost first, then the place of the action. Only the occurrences of the first laps are drawn and measured; the others stop them and move the sprite. A sprite with more than 100,000 occurrences, or inside a looping `Repeat` whose lap takes no time, keeps the estimate.
- **Exact, not estimated.** A computed move is a solid bar, or a marker when its distance is zero.
- **The start position from the preview world.** Before the cutscene places a sprite, the sprite is where the preview world puts it when the world has just been loaded from its asset, which is the state at the start of a play. `CutscenePreviewSession.SpritePositions` records it then, because the live world moves its sprites during a play. It reads the entity of that exact name whose root is a sprite. A `$role` is not resolved.
- **The estimate otherwise.** A move whose start position is unknown keeps the 1 s estimate. That happens without a preview world, for a `$role`, or after a move from an unknown position.
- **A measure stays first.** A duration measured by a play replaces the computed one.

## Consequences

- On the measured cutscene, whose actions all lie in one `Repeat` that loops forever, all 126 moves get a computed length and none keeps the estimate. During the play, the 24 moves that ended were measured at their computed length (5.3333 s). Every measure updated only the times (ADR-0307), and no bar changed length by more than 0.1 ms.
- **Actions that never run.** An action that comes after an endless `Repeat` never runs. That covers the rest of its `Sequence`, and what follows a `Parallel` with such a branch. The computation ignores these actions, and their moves keep the estimate. A `Repeat` whose lap never ends plays one lap.
- The horizon and the cap bound the work: the projection runs again on each measure during a play.
- The measure follows the same rule. `CutscenePreviewSession` ends the measure of a move when the next `ShowSprite`, `HideSprite` or `MoveSprite` of the same sprite starts. Before, it waited until the sprite stopped, so a move cut by another move was measured up to the end of the second one. A measure can still differ from the computed length by less than one frame (0.796 s computed, 0.8 s measured), since the play advances frame by frame.
- At the same instant, two branches of a `Parallel` are ordered as in the tree. That is an approximation when both touch the same sprite.
- `CutsceneTimelineItem.Shape` and `IsEstimated` are now set inside `CasaEngine.EditorServices` after an item is added. They stay read-only outside it.
