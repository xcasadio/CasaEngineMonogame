# ADR-0312: The UI is laid out just before it is drawn

- **Status**: Proposed
- **Date**: 2026-12-12
- **Source**: this chantier: `docs/tasks/ui-hover-and-layout-at-draw-tasks.md` (decisions D1 and D2, task T1.2). Replaces the place of the layout pass decided by ADR-0309.

## Context

- ADR-0309 lays out what the screens changed at the end of `UIRoot.RunFrame`, after the screens' update.
- `CasaEngineGame` updates the views' UI, then the window-level UI, then the worlds. A game that sets a screen's elements from its logic after
  the world's tick (the only place where the frame's state is known) changes them after `RunFrame`: they were drawn one frame with the layout
  of the frame before. Such a game laid its window out itself (`MGWindow.ApplySizeToContent`) to draw the frame's state.
- `UIRoot` is the only UI runtime of the engine (`IUIViewRuntime`); views and the window-level UI draw through `UIRoot.Draw`.

## Decision

- The layout pass (`MGDesktop.ValidateLayout()`, MGUI ADR-0043) moves from the end of `RunFrame` to `UIRoot.Draw`, just before
  `MGDesktop.Draw()`, through `UIRoot.LayOutBeforeDraw` (internal, testable without a graphics device).
- The order of a frame becomes: desktop update (input, animations, layout), screens, worlds, layout of what changed, draw. This is the order of
  Unity, which rebuilds its UI layouts just before rendering, after every update of the frame
  (`Canvas.willRenderCanvases`, https://docs.unity3d.com/ScriptReference/Canvas-willRenderCanvases.html).

## Consequences

- An element a screen changes in its update, or that the game's logic changes after the UI frame, is drawn at its place on the same frame.
  Games no longer lay their windows out themselves; existing calls keep working (the window is valid and is not laid out again).
- A view that is not drawn on a frame lays out at its next draw or its next desktop update, whichever comes first.
- No extra layout and no allocation with nothing changed, as in ADR-0309.
- The hover test after such a layout is done again at the next update (MGUI ADR-0044).
- The editor runs its own `MGDesktop.Update()` and is not changed.
