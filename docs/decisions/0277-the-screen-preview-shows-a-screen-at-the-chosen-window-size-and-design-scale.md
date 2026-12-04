# ADR-0277: The screen preview shows a screen at the chosen window size and design scale

- **Status**: Proposed
- **Date**: 2026-12-02
- **Source**: this chantier: `ai-agent/tasks/screen-preview-resolution-tasks.md` (decisions D1 to D4, settled with the author on 2026-12-02; proposals P1 to P5, approved by the author on 2026-12-02), branch `chantier/editor-preview-resolution`. Follows ADR-0079 (screens drawn at a whole scale of a design resolution) and ADR-0048 (the integer-fit layout of a virtual resolution).
- Renumbered from ADR-0174 on 2026-12-04 when origin/main was merged (its ADR-0174 is another decision)

## Context

- The screen preview of the editor (`UIScreenPreviewPanel`) has resolution buttons (`1280×720`, `1920×1080`, `375×667`, `768×1024`) and a zoom. A button rebuilt the screen with the chosen size, but `UIScreenPreviewBuilder.CreatePreviewMarkup` keeps a document whose root is a `Window` as it is, so a window of fixed size was rebuilt identically, and the frame of the preview was never resized. Only the status line changed.
- The zoom resized the frame but not the drawn screen.
- The preview always started at 1280×720, although the `.uiscreen` stores a `preview_resolution`.
- At runtime, with a virtual resolution that sets `ScaleUI`, a screen window is drawn at the whole factor `k` that `VirtualResolutionLayout.Compute` gives for the window and the design resolution, at `Left*k`, `Top*k` (ADR-0079).
- `MGWindow.Scale` scales around the window's own `Left` and `Top`, not around the place where the preview lays out the nested window, so it cannot scale the preview. `MGElement.RenderTransform` (MGUI ADR-0006) is a draw-only transform of an element and its children, never seen by the layout.

## Decision

- **A resolution button simulates a game window of that size.** The frame of the preview has the chosen size times the zoom. When the project's virtual resolution sets `ScaleUI`, the screen is drawn at the factor `k` of `VirtualResolutionLayout.Compute(width, height, design width, design height)`, as at runtime; otherwise `k = 1`.
- **The geometry is a pure type.** `UIScreenPreviewLayout.Compute(width, height, zoom, virtualResolution)` gives `k`, the draw scale `k × zoom`, the frame size (`round(size × zoom)`) and the screen size in design pixels (`ceil(size / k)`), and maps a rectangle laid out without the scale to where it is drawn. It repeats the runtime rule that only a virtual resolution with `ScaleUI` has a design resolution (`GameManager.DesignResolutionOf` stays internal to the runtime).
- **The scale is a render transform of a container.** The preview window is placed in a canvas of the screen size in design pixels, at its `Left` and `Top`, and the canvas has a `RenderTransform` of scale `k × zoom` around its top-left corner. A root that is not a `Window` is wrapped in a window of the screen size in design pixels. Neither MGUI nor `MGWindow.Scale` changes.
- **The preview starts at the asset's `preview_resolution`.** A button changes the preview only: the asset is not written nor marked modified.
- **The zoom scales the drawn screen**, by the same transform.
- **Picking, the selection frame, dragging and resizing follow the scale.** Element bounds are mapped through the layout; a mouse movement is divided by the draw scale and rounded before it is sent as a move or a resize, so documents keep design pixels.

## Consequences

- The author sees a screen as the game shows it in a window of the chosen size, and can zoom on it.
- The preview depends on the project settings of the editor (`VirtualResolution`); a project without `ScaleUI` previews at scale 1, as before for a root that is not a `Window`.
- At a zoom that is not a whole number the drawn pixels are resampled by MGUI; at 100% the scale is whole.
- Not done: `Export PNG`, which does not export the preview frame; writing the chosen resolution into the `.uiscreen`; bitmap fonts in the preview.
- The status stays Proposed until the author has looked at the preview in the editor at several resolutions and zooms.
