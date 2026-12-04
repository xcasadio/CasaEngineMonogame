# ADR-0278: A screen may fill the view in design pixels

- **Status**: Accepted
- **Date**: 2026-12-02
- **Source**: this chantier: `ai-agent/tasks/screen-fill-view-tasks.md` (decisions D1 to D4 of the author, 2026-12-02; proposals P1 to P5, approved with the plan; author's check accepted on 2026-12-03), branch `chantier/screen-fill-view`. Follows ADR-0048 (integer fit of a virtual resolution), ADR-0079 (data-driven screens follow the design resolution) and ADR-0277 (the screen preview at the chosen window size).
- Renumbered from ADR-0175 on 2026-12-04 when origin/main was merged (its ADR-0175 is another decision)

## Context

- Under ADR-0079, a data-driven screen keeps the size and the place its XAML declares and is drawn at the whole factor `k` of the design resolution. Written in design pixels for one window shape, it cannot use the room a wider or taller view gives, nor keep elements at the view's edges.
- MGUI already anchors a child of fixed size to the right or the bottom of a `Canvas` (`CanvasRight`, `CanvasBottom`), from the canvas size.
- `MGWindow.WindowWidth` and `WindowHeight` are clamped to the window's `MinWidth`…`MaxWidth` and `MinHeight`…`MaxHeight`, 50 to 4000 and 50 to 2000 by default, and a bound declared in a XAML cannot be told from a default once the window is built.

## Decision

- **An optional `.uiscreen` field, `fill_view`**: a boolean, false by default, written back only when true. Another type is reported in `CommandFormatErrors`.
- **A pure layout, `VirtualResolutionLayout.ComputeFill(viewWidth, viewHeight, k)`**: the screen's size in design pixels is the view floored by `k`, and the at most `k - 1` view pixels left over on each axis are shared on both sides, floored as in `Compute`.
- **`DataDrivenScreen` applies it** at load and on every change of the bounds: the window takes that place and size at the factor of the design resolution, or 1 without one. It clears the window's four size bounds first, whatever their origin, so the size is never clamped. The window's XAML `Left`, `Top`, `Width` and `Height` are ignored; a window placed by alignment is refused.
- **The screen preview applies it** at the chosen preview resolution: the root window is placed at the corner of the scaled container and gets that size, both as its window size and as its preferred size, since a window nested in the container is laid out at its preferred size.
- Elements anchor with what MGUI offers (`CanvasRight`, `CanvasBottom`). Nothing changes in MGUI.

## Consequences

- A screen can keep elements at the edges of the view, at a whole factor, at any view size, and the editor shows it as the game does.
- In a project whose view is the integer-fit image (`IntegerFit` or `BufferedIntegerFit` with `ScaleUI`), the view is always the design size times `k`: a screen that fills it gets no extra room there. The room exists for a view that is not reduced to that image, such as a project without `ScaleUI`, or a window-level UI (ADR-0070) that calls `ComputeFill` itself.
- After a change of the bounds, the elements move at the next update of the desktop, one frame later, as on the design-scale path of ADR-0079.
- `Projects/PixelUiSample` shows it with the `Edges` screen, opened from the options screen.
