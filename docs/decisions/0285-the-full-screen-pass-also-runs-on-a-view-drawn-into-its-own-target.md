# ADR-0285: The full-screen pass also runs on a view drawn into its own target

- **Status**: Accepted
- **Date**: 2026-12-05
- **Source**: this chantier: `docs/tasks/screen-feedback-render-target-view-tasks.md` (decision D2, proposals P1 to P5, approved by the author on 2026-12-05)
- **See also**: ADR-0290 (the pass may cover the whole window, bands included)

## Context

ADR-0284 runs a game effect as a full-screen pass with a history, but only on a target view drawn into the back buffer. A view with a buffered virtual resolution (`BufferedFit`, `BufferedIntegerFit`, ADR-0087) is drawn into the target of a `RenderTargetSurface` at the virtual size, then shown by a `VirtualResolutionPresenter`. The pass refuses it and shows the live image with a warning, although a game that uses the pass may well draw its view this way.

Where the image of such a view ends: in `Legacy`, the view is drawn into the applied surface; in HDR, the tonemap writes into the surface of the view. The interface is drawn into the same target. The presenter runs after the pass insertion point.

## Decision

- **Second eligibility case.** The pass applies when the view is the target view, colour is cleared, the surface is not the back buffer and has a non-null render target, and the rectangle is not empty. The initial target does not matter: a view drawn into a target sets its own. The scene target is not forced in this case. The first case (back buffer) is unchanged.
- **Target of the pass.** In the second case the pass reads and rewrites the render target of the surface of the view, at the size of its rectangle (the virtual size for a buffered view). The history has this size. The presenter then shows the output.
- **Retention.** The frozen frame of ADR-0086 stays reserved to the back buffer. A view drawn into its own target is never retained, so the pass does not meet the retention there.
- **Warning.** The warning for a non-eligible view names both accepted cases. Still one warning per `Start`.
- ADR-0284 is not rewritten: its API, inputs, cadence, history and output rule stay as they are.

## Consequences

- A game with a buffered virtual resolution gets the same effect as one drawn into the back buffer, at the virtual size, and the presenter upscales the result.
- With no active pass, the render path of a view drawn into its own target is the one from before.
