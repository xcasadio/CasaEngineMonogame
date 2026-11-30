# ADR-0172: A frame fade can sweep the screen from an edge

- **Status**: Accepted
- **Date**: 2026-11-27
- **Source**: this chantier: `ai-agent/tasks/sprite-color-scale-and-screen-wipe-tasks.md` (decisions D3 and D4), branch `chantier/sprite-color-scale-and-screen-wipe`, executed on the autonomy the author gave on 2026-11-27. Extends ADR-0088.

## Context

- `ScreenEffectService` holds one overlay over the whole view: a colour, an alpha, a blend, a layer and a ramp in seconds or in frames (ADR-0088). `ScreenEffectComponent.SubmitOverlay` and the overlay of the cutscene preview in the editor stretch one pixel over the whole view.
- Cutscenes need a wipe: a reveal or an occlusion swept across the view over a number of frames. Nothing in the engine covers only a part of the view.

## Decision

- **Service.** `ScreenEffectService` gains `Coverage` (the part of the view covered, from 0 to 1, 1 by default) and `WipeEdge` (a new enum `ScreenWipeEdge`: `Left`, `Right`, `Top`, `Bottom`, the edge the covered band touches). A new overload `StartFadeFrames(fromR, fromG, fromB, fromA, toR, toG, toB, toA, frames, blend, edge, fromCoverage, toCoverage)` ramps the coverage by k / `frames` with the colour, without rounding, and sets the exact target on the last step; with `frames` at 0 or less it sets the target at once. A coverage outside 0..1 or NaN, or an undefined edge, throws `ArgumentOutOfRangeException`. `SetOverlay`, `StartFade` and the overload without an edge set the coverage back to 1.
- **Area.** `GetCoveredArea(width, height, out x, out y, out w, out h)` gives the covered rectangle of a view in pixels (y down), its swept extent being `Coverage` times the size rounded to the nearest pixel, and returns false when it is empty. The game's submission and the editor's preview both draw that rectangle and nothing when it is empty.
- **Data.** `FadeScreenFrames` gains three optional keys: `wipe_edge` (exact name of `ScreenWipeEdge`), `wipe_from` and `wipe_to` (numbers from 0 to 1). With `wipe_edge` both numbers are required; either number without `wipe_edge` is refused by the validator. Without the keys the action is unchanged, and the save path writes them only when they are set. No new action type: a wipe is a frame fade whose covered part varies.

## Consequences

- Every existing overlay and cutscene draws as before.
- A wipe reuses the frame contract of ADR-0088: the band drawn at U+k-1 covers `Lerp(wipe_from, wipe_to, k/N)` of the view.
- The next overlay that is not a wipe covers the whole view again; `Clear` leaves the coverage, which the next overlay sets.
- Deferred: a band in the middle of the view, a diagonal wipe, a wipe through a mask texture, and a wipe on the ramp in seconds.
