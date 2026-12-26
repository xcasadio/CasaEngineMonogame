# Screen feedback pass (ADR-0288, ADR-0289, ADR-0294)

> **Status:** Implemented
> **Verified against:** `4696b8f74`; the list of presenters against `2c0093922` + this change; the live reload of a recompiled project effect against `ed0d5c36c` with the change that makes it (not seen in the running editor)
> **Verification:** code, build, tests, demo
> **Summary:** `ScreenFeedbackService` and `ScreenFeedbackComponent` run a full-screen effect supplied by the game at the end of the rendering of the active view, after the interface and the veil. The effect reads the image of the view and its own previous output (a ping-pong history), and the game decides when the effect advances. The pass also runs on a view drawn into the render target of its own surface, such as a buffered virtual resolution view (ADR-0289). The pass can also cover the whole window, bands included, for a view shown by a `VirtualResolutionPresenter` (ADR-0294). This document covers the interface, the scope, the standard inputs, the cadence, eligibility, the target of the pass, the frozen frame and the limits.
> **Code:** `CasaEngine/Framework/Rendering/ScreenFeedback/` (`ScreenFeedbackService`, `ScreenFeedbackOptions`, `ScreenFeedbackScope`, `ScreenFeedbackPlanner`, `ScreenFeedbackPass`), `CasaEngine/Framework/Application/Components/ScreenFeedbackComponent.cs`, `FrameCapturePlanner`, `RenderPipeline.Render`

This is the engine's equivalent of a post-process material with a history buffer: transitions, trails and distortions written as a shader. **Engine = mechanism, game = effect and policy.** The engine draws the effect it is given, binds the standard inputs and keeps the history. It knows nothing of what the effect does. Without an active pass, the render path is the one from before (the demo checks it against a fingerprint of the base commit).

## Interface

`game.ScreenFeedbackComponent.Service` (a `ScreenFeedbackService`):

| Member | Meaning |
|---|---|
| `Start(Effect effect, ScreenFeedbackOptions options = null)` | Turns the pass on with the game's effect. `effect` must not be null. A start while active starts again from an empty history. |
| `Step()` | Applies the effect once, at the next render of the target view. Two calls in one tour count as one. Does nothing when inactive. |
| `Stop()` | Turns the pass off; the live image of the view is shown at the next tour, and the history targets go back to the pool. |
| `IsActive`, `Effect`, `Options`, `Scope`, `StartCount` | State. `Scope` is the scope of the effect in progress. |

`ScreenFeedbackOptions` has one setting, `Scope` (see below); `ScreenFeedbackOptions.Default` is the `View` scope. The parameters of the effect are set by the game on the `Effect` itself, with the usual MonoGame `EffectParameter` API.

## The game's effect asset

The effect is an asset of the project, loaded as an `Effect` by `EffectLoader`, in one of two forms:

- a compiled `.mgfxc`, which the game compiles itself;
- its text source `.fx`, kept editable in the project (ADR-0297). The editor compiles it into `.cache/effects/<path>.cfx` when the project opens and again on every save of the `.fx` or of an included `.fxh`; any other tool that writes a project calls `ProjectEffectCache.Compile`. The runtime loads that derived file and never compiles: a missing or stale one is refused at load with a message that says what to do. See [project-effect-cache.md](project-effect-cache.md).

An effect already passed to `Start` keeps the code it was loaded with, even after a recompilation: acquire it again and call `Start` again.

## Standard inputs

The engine sets each of these parameters if the effect declares it, and ignores the others:

| Parameter | Value |
|---|---|
| `SceneTexture` | The final image of the view at this tour: scene, interface, overlays and veil. |
| `HistoryTexture` | The output of the previous step. At the first step it is bound to the image of the view. |
| `HistoryValid` | False at the first step and after a size change, true afterwards. It may be declared as `bool`, `int` or `float`. |
| `ViewSize` | Width and height of the target of the pass, in pixels: the view in the `View` scope, the window in the `Window` scope. |
| `TexelSize` | One over `ViewSize`. |
| `PresentedRect` | A `float4` (x, y, width, height, in pixels of the target of the pass): where the image of the view is in it. The whole target, `(0, 0, ViewSize)`, in the `View` scope; the rectangle of the presenter in the `Window` scope (ADR-0294). |

The effect is drawn as a pixel shader through `SpriteBatch`, with the image of the view as texture 0, like FXAA. It writes an opaque colour: the draw is opaque, with no depth test or write and no inherited scissor, and the GPU states are restored afterwards. The effect declares its own samplers, so it chooses point or linear sampling. Any blend between history and image is computed in the shader.

## Scope (ADR-0294)

`ScreenFeedbackOptions.Scope` chooses the image the pass reads and rewrites:

| Scope | Image |
|---|---|
| `View` (default) | The image of the target view, at the size of its rectangle (the virtual size for a buffered virtual resolution view). The black bands of the presenter stay black. |
| `Window` | The whole window as a `VirtualResolutionPresenter` produces it: the scaled image and the bands around it, at the size of the back buffer. The history has that size. |

In the `Window` scope the pass does not run at the end of the rendering of the view. At the presenter step, the presenter draws into a target of the pool at the size of the back buffer, the pass runs on that target, and the result is copied into the back buffer. After `Stop`, the presenter draws into the back buffer alone, so the bands are black again. Before the first step the presenter also draws alone.

The `Window` scope applies only to a view that meets the own target case and is shown by a `VirtualResolutionPresenter` (the one presenter of the engine that clears the whole window and exposes the rectangle where it poses the image). On any other view (back buffer as surface, no presenter, `TexturePresenter`) it behaves as `View`. A change of size of the window during the effect starts again from an empty history. The frozen frame is not concerned: a view drawn into its own target is never retained.

```csharp
feedback.Start(transitionEffect, new ScreenFeedbackOptions { Scope = ScreenFeedbackScope.Window });
// In the effect: PresentedRect tells where the image of the view is; the bands are outside it.
```

## Cadence

- The effect is applied only on the tours where the game called `Step()`.
- On the other tours the last output is shown as it is: the screen does not step back, and the effect does not advance twice.
- The game keeps its own rhythm, whatever the rendering rate: `Step` advances the effect once per call followed by a render, not by elapsed time.

## Eligibility and output

- **Target view.** The pass runs on the active view only.
- **Conditions.** The view must clear its colour and have a non-empty rectangle, and meet one of two cases:
  - **Back buffer** (ADR-0288): drawn into the back buffer, as surface and as initial target. These are the conditions of the frozen frame retention.
  - **Own target** (ADR-0289): the surface is not the back buffer and has a render target (a `RenderTargetSurface`, as a buffered virtual resolution view has). The initial target does not matter.
- **Ineligible view.** If the active view meets neither case, the pass does nothing, the live image is shown, and one warning per `Start` names both cases.
- **Target of the pass.** In the back buffer case the eligible view is drawn through the scene target while the pass is active. In the own target case nothing is forced: the pass reads and rewrites the render target of the surface, at its size (the virtual size for a buffered view, so the history has that size), after the interface and before the presenter, which then shows the output (and upscales it for a buffered view).
- **Copy back.** On every tour, after the pass, the last output is copied back into the target the view was drawn into: the scene target, the retained target of the frozen frame, or the render target of the surface. The copy to the back buffer, and the presenter, are the ones from before.
- **Frozen frame.** The frozen frame of ADR-0086 can run at the same time in the back buffer case; a capture taken during the pass is the image that was shown. A view drawn into its own target is never retained.

## Example

```csharp
// Start: the effect is a project asset (.mgfxc, or .fx loaded from its derived cache), the game owns its parameters.
var feedback = game.ScreenFeedbackComponent.Service;
feedback.Start(transitionEffect);

// Each time the effect should advance (the game's rhythm):
transitionEffect.Parameters["Angle"]?.SetValue(angle);
transitionEffect.Parameters["Scale"]?.SetValue(scale);
feedback.Step();

// At the end:
feedback.Stop();
```

`Angle` and `Scale` stand for the game's own parameters. Only the six inputs above are set by the engine (`ScreenFeedbackPass.BindInputs`).

## Proof

The "Screen feedback demo" (`CasaEngine.Demos/Demos/ScreenFeedbackDemo.cs`, proof shader `CasaEngine.Demos/Content/Shaders/ScreenFeedbackProof.fx`) runs in the Legacy and in the linear HDR pipeline. Choose the pipeline with `CASAENGINE_DEMO_COLOR_PIPELINE`.

- **Prediction.** Every step is predicted from the back buffer read at the tour before it. Pixels whose source lies within 1/64 texel of a texel boundary are excluded. Pixels on a 0.5/0.5 rounding tie are compared at ±1. Every other pixel matches exactly.
- **Checks.** The demo also checks:
  - held tours;
  - a capture taken during the pass;
  - `Stop`;
  - a restart;
  - the back buffer without the pass, against a fingerprint of the base commit (`CASAENGINE_SCREEN_FEEDBACK_REFERENCE_HASH`).
- **Buffered view.** With `CASAENGINE_DEMO_VIEW=Buffered` the demo plays in a `BufferedFit` view at 320 x 240 and predicts the same steps from the render target of the surface, read in process (the presented back buffer is an upscaled image). The turns and checks of the frozen frame are left out there, since such a view is never retained.
- **Window scope.** With `CASAENGINE_DEMO_VIEW=Buffered` and `CASAENGINE_DEMO_SCOPE=Window` (or `View`) the window is 800 x 480, so the presenter poses the 320 x 240 image at 640 x 480 and leaves bands of 80 pixels. The pass starts with that scope and the demo logs the scope and the rectangle of the presenter. In the `Window` scope the readings are the back buffer at the window size, the same predictions hold at that size, and the checks `W0` to `W2` verify that the bands hold the effect while it lasts and are black before and after; in the `View` scope the check `W3` verifies that they stay black.
- **Unit and GPU tests.** `ScreenFeedbackServiceTests`, `FrameCapturePlannerTests`, `ScreenFeedbackPassGpuTests`, `ScreenFeedbackPipelineGpuTests`, `ScreenFeedbackWindowGpuTests`.

## Limits

- One effect at a time, on one view: there is no stack of chained effects and no editor preview.
- While active, the pass costs one full-screen draw on a step tour and one full-screen copy on every tour. In the `Window` scope it costs, in addition, one full-window draw by the presenter into an intermediate target and one full-window copy into the back buffer on every tour that shows the pass, and the history targets are at the size of the window.
- The history targets are `Color` targets at the size of the view, taken from `RenderTargetPool`. A change of size starts again from an empty history.
- The image the effect reads includes the interface and the veil of the view.
- In the `View` scope the pass runs at the size of the view's target: for a buffered view it is the virtual size, not the window size. Use the `Window` scope to cover the bands.
- The `Window` scope has no effect on a view that is not shown by a `VirtualResolutionPresenter`; there is no window-wide pass for several views.
- `ScreenFeedbackPass.Run` and `RenderPipeline.PresentWithWindowFeedback` save and restore the GPU state by hand, and the history targets come from `RenderTargetPool.Shared`, which is never emptied: both are recorded by other reviews ([render pipeline review](../audits/retrodoc-review-render-pipeline.md) X1, [cameras and views review](../audits/retrodoc-review-cameras-and-views.md) X4 and D6).
- The demo run of 2026-12-23 (`Screen feedback demo`, view `BackBuffer`, default scope, from a temporary copy of the demo output) ended with `result=PASS` in its log. The `Buffered` view and the `Window` scope of the demo were not run. This page is a detail of [the overview](backdrop-layers-and-screen-effects.md).
