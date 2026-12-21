# ADR-0309: A UI frame lays out the screens' changes before it is drawn

- **Status**: Proposed; the place of the call is replaced by ADR-0312 (just before the draw, after the worlds)
- **Date**: 2026-12-12
- **Source**: this chantier: `docs/tasks/archive/ui-layout-before-draw-tasks.md` (decisions D1 and D2, plan approved by the author on 2026-12-12)

## Context

- `UIRoot.RunFrame` runs one frame of a view's UI: `MGDesktop.Update()`, then the navigation, then `ScreenStack.Update`. The frame is drawn
  next (`UIRoot.Draw`). The window-level UI (`CasaEngineGame.SetWindowUI`) goes through the same `UIRoot`.
- MGUI lays a window out only in its update, and draws each element at the bounds of its last layout, while it reads `Visibility` when it
  draws. A screen that sets its elements from its state in `Update` was therefore drawn one frame late: an element it showed and moved in the
  same update was drawn one frame at its former place, then jumped.
- Games worked around it screen by screen: a window laid out by `MGWindow.ApplySizeToContent` after the screen's update, or an element shown
  one frame after it was moved.
- MGUI ADR-0043 adds `MGDesktop.ValidateLayout()`, which lays out, at once and without input, the windows whose layout is invalid.

## Decision

- `UIRoot.RunFrame` calls `desktop.ValidateLayout()` last, after the screens' update: the order of a UI frame is desktop update (input,
  animations, layout), screens, layout of what the screens changed, draw.
- This is the order of current engines: Unity rebuilds its UI layouts just before rendering (`Canvas.willRenderCanvases`), WPF runs its layout
  pass before rendering.

## Consequences

- An element a screen changes in `Update` is drawn at its new place on the same frame, for every view and for the window-level UI. Screens no
  longer need a workaround; existing ones keep working (a window laid out by `ApplySizeToContent` is valid and is not laid out again).
- No extra layout: a window laid out after the screens is valid at the next desktop update. With nothing changed, the call walks the windows
  and allocates nothing.
- The editor runs its own `MGDesktop.Update()` (`CasaEngine.Editor/GameEditor.cs`) and is not changed by this decision.
- Known limit, unchanged (MGUI ADR-0043): an element moved under a still mouse is found by the hover test only at the next mouse move. Lifted by MGUI ADR-0044.
