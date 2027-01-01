# ADR-0581: The backdrop layers and the effect quads are submitted once per drawn frame

- **Status**: Accepted
- **Date**: 2026-12-31
- **Source**: this chantier: `openspec/changes/repair-animation-and-layer-playback/design.md` (D6), accepted by the author on 2026-12-31; S18-D3 of `docs/audits/retrodoc-defects-status.md`

## Context

`ScrollingLayerComponent`, `CellularLayerComponent` and `EffectQuadComponent` queued their quads in `Update`, and the sprite queue
is emptied when a view is drawn. Two updates before one draw queued everything twice: a blend other than opaque was applied twice.

## Decision

The advance stays in `Update`; the submission moves to `Draw`, before the views are drawn. The three components are
`DrawableGameComponent`s with the draw order `ComponentDrawOrder.DebugManager`. The effect quads move with the layers, so the order
of entries with the same sort key does not change between them.

## Consequences

- A layer or a quad is queued once per drawn frame, at the state of the last update. A game with one update per draw sees no difference.
- A hidden component (`Visible` false) is not drawn.
- A disabled component (`Enabled` false) is no longer advanced but stays on screen, frozen: hide it with `Visible`. Before, it
  was not drawn.
- "Once per drawn frame" supposes a view is drawn: when no view is redrawn (`Throttled` or `OnDemand` views), the queue is not
  emptied and the layers add up until the next draw, as before. Game views are `RealTime` by default. Read in the code, not
  measured.
- The device scissor is read when the frame starts to be drawn.
- Code that drives these components by hand calls `Draw` after `Update` to queue them.
- The screen effect veil below the interface was left queued in `Update` by this decision. It follows the same rule since 2027-01-01: its quad under a 2D camera is queued in `Draw`.
