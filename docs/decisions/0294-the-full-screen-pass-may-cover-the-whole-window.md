# ADR-0294: The full-screen pass may cover the whole window

- **Status**: Proposed
- **Date**: 2026-12-07
- **Source**: this chantier: `docs/tasks/window-feedback-pass-tasks.md` (decisions D1 to D6, approved by the author on 2026-12-07)

## Context

ADR-0288 runs a game effect as a full-screen pass with a history, and ADR-0289 extends it to a view drawn into the render target of its own surface, at the size of the rectangle of the view (the virtual size for a buffered virtual resolution, ADR-0087). The `VirtualResolutionPresenter` then shows that target in the window: it clears the whole target bound at the time (the size of the back buffer, `PresentationParameters.BackBufferWidth` by `BackBufferHeight`) to black, then draws the target of the view into `PresentedRect`. The black bands around the image are that clear.

A game may want the effect to cover the whole window, bands included, for as long as the effect lasts, while the bands stay black before and after. With the pass at the virtual size, the effect never touches the bands.

Facts of the code at `main` (`52262d1f`):

- The pass runs after `RenderHdrView` or `RenderView`, on `view.Surface.RenderTarget` or on the scene target, at the size of the rectangle of the view. The presenter runs at step 8 of the view, after the pass.
- `VirtualResolutionPresenter` is the only presenter of the engine that covers the whole window and exposes the rectangle where it puts the image (`PresentedRect`). `TexturePresenter` draws nothing and exposes the target to an interface; `BackBufferPresenter` draws into a sub-rectangle of the back buffer without clearing the rest.
- ADR-0289 states that a view drawn into its own target is never retained, so the frozen frame of ADR-0086 does not apply to it.
- The back buffer is not a `RenderTarget2D`: the pass cannot read it, it can only read a target the presenter drew into.

## Decision

- **D1. A scope in the options, by addition.** `ScreenFeedbackOptions` gets `Scope`, of a new enumeration `ScreenFeedbackScope`: `View` (the default, the behaviour of ADR-0288 and ADR-0289, unchanged) and `Window`. `ScreenFeedbackService` keeps the scope of the effect in progress, from `Start` to `Stop`. Nothing public is renamed or removed; `Start` keeps its signature.
- **D2. The `Window` scope on a view that a `VirtualResolutionPresenter` shows.**
  - The pass no longer runs at the insertion point of ADR-0288 for this view.
  - At step 8, the presenter draws into a target of the pool, at the size of the back buffer, instead of the back buffer. The pass runs on that target, with its history at that size, then the target is copied into the back buffer. The result is the image of the whole window as the presenter produces it (scaled image and bands), then rewritten by the effect.
  - The GPU states are put back as before.
  - The size that counts is the size of the back buffer, the one the presenter clears. In the `Window` scope it replaces the size of the rectangle of the view in the decision of the service (the size of the retained output) and in the release of the history targets on a size change.
  - The `Window` scope on any other view (back buffer as surface, no presenter, a presenter of another type) behaves like `View`. `IViewPresenter`, `TexturePresenter` and `BackBufferPresenter` do not change.
- **D3. A new standard input, `PresentedRect`.** A `float4` (x, y, width, height, in pixels of the target of the pass), set when the effect declares it. In the `Window` scope it is `VirtualResolutionPresenter.PresentedRect`. In the `View` scope it is the whole target, `(0, 0, ViewSize)`. `ViewSize` and `TexelSize` are the size of the target of the pass: the window in the `Window` scope.
- **D4. A window resize during the effect** gives the history back to the pool and starts again from the current image, as a change of the size of the view does today.
- **D5. Retention and frozen frame.** ADR-0086 is unchanged. A view drawn into its own target is never retained (ADR-0289), so the `Window` scope meets no retention and applies to it without any change.
- **D6. This record.** ADR-0288 and ADR-0289 are not rewritten; they point here with a "See also" line.

## Consequences

- A game can make an effect cover the bands for its duration and get them back after `Stop`: outside the effect, the render path of the presenter is the one from before.
- In the `Window` scope the presenter draws into an intermediate target at the size of the window and the result is copied to the back buffer: one more full-window draw and one more full-window copy per tour while the effect is active, and one target pair at the size of the window instead of the virtual size.
- The effect works in window pixels. It finds the image with `PresentedRect`; the image has been scaled by the presenter (linear or point sampling, ADR-0087) before the effect reads it.
- Limits: one effect, one view; no `Window` scope on a view without a `VirtualResolutionPresenter`; a presenter of another type that wants the same must be designed apart.
- Known risk: the size of the window is read from the presentation parameters of the device, like the presenter does; a host that binds a target of another size as the initial target gets the copy at the size of the back buffer.

See also: ADR-0288, ADR-0289, ADR-0087, ADR-0086, ADR-0300 (the `Window` scope applies to the `NativeFit` mode).
