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
- **Repeats.** A `Repeat` that plays more than one lap plays the actions of a sprite again on every lap, and the next lap stops a move of the lap before. When all actions of a sprite lie in the same such `Repeat`, and that `Repeat` is not inside another one that loops, the projection adds the next lap of these actions, shifted by one lap and not drawn, so that it cuts the moves of the first lap. The first lap is the one drawn and the one a play measures. When the actions of a sprite lie both inside and outside a looping `Repeat`, or in several, its moves keep the estimate: their order in time depends on laps the projection does not lay out. A `Repeat` of one lap is read like a `Sequence`.
- **Exact, not estimated.** A computed move is a solid bar, or a marker when its distance is zero.
- **The estimate otherwise.** A move whose start position is unknown keeps the 1 s estimate. That covers a sprite placed only by the world, or one whose previous move started from an unknown position.
- **A measure stays first.** A duration measured by a play replaces the computed one.
- **The preview world is not read.** Only the cutscene gives positions.

## Consequences

- On the measured cutscene, whose actions all lie in one `Repeat` that loops forever, all 126 moves get a computed length and none keeps the estimate. During the play, the 24 moves that ended were measured at their computed length (5.3333 s). Every measure updated only the times (ADR-0307), and no bar changed length by more than 0.1 ms.
- A move whose sprite gets its position only from the world still shows 1 s until a play measures it. Reading the start position from the preview world is left for later.
- A sprite whose actions lie both inside and outside a looping `Repeat` keeps the 1 s estimate.
- The measure follows the same rule. `CutscenePreviewSession` ends the measure of a move when the next `ShowSprite`, `HideSprite` or `MoveSprite` of the same sprite starts. Before, it waited until the sprite stopped, so a move cut by another move was measured up to the end of the second one. A measure can still differ from the computed length by less than one frame (0.796 s computed, 0.8 s measured), since the play advances frame by frame.
- Actions that start at the same time are ordered as in the tree. That is an approximation when parallel branches touch the same sprite at the same instant.
- `CutsceneTimelineItem.Shape` and `IsEstimated` are now set inside `CasaEngine.EditorServices` after an item is added. They stay read-only outside it.
