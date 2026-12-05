# Screen feedback pass (ADR-0284)

> **Status:** Implemented
> **Verified against:** `0f541351`
> **Summary:** `ScreenFeedbackService` and `ScreenFeedbackComponent` run a full-screen effect supplied by the game at the end of the rendering of the active view, after the interface and the veil. The effect reads the image of the view and its own previous output (a ping-pong history), and the game decides when the effect advances. This document covers the interface, the standard inputs, the cadence, eligibility, the frozen frame and the limits.
> **Code:** `CasaEngine/Framework/Rendering/ScreenFeedback/` (`ScreenFeedbackService`, `ScreenFeedbackOptions`, `ScreenFeedbackPlanner`, `ScreenFeedbackPass`), `CasaEngine/Framework/Application/Components/ScreenFeedbackComponent.cs`, `FrameCapturePlanner`, `RenderPipeline.Render`

This is the engine's equivalent of a post-process material with a history buffer: transitions, trails and distortions written as a shader. **Engine = mechanism, game = effect and policy.** The engine draws the effect it is given, binds the standard inputs and keeps the history. It knows nothing of what the effect does. Without an active pass, the render path is the one from before (the demo checks it against a fingerprint of the base commit).

## Interface

`game.ScreenFeedbackComponent.Service` (a `ScreenFeedbackService`):

| Member | Meaning |
|---|---|
| `Start(Effect effect, ScreenFeedbackOptions options = null)` | Turns the pass on with the game's effect. `effect` must not be null. A start while active starts again from an empty history. |
| `Step()` | Applies the effect once, at the next render of the target view. Two calls in one tour count as one. Does nothing when inactive. |
| `Stop()` | Turns the pass off; the live image of the view is shown at the next tour, and the history targets go back to the pool. |
| `IsActive`, `Effect`, `Options`, `StartCount` | State. |

`ScreenFeedbackOptions` has no setting yet (`ScreenFeedbackOptions.Default`). The parameters of the effect are set by the game on the `Effect` itself, with the usual MonoGame `EffectParameter` API.

The effect is an asset of the project: a compiled `.mgfxc` loaded as an `Effect` (`EffectLoader`). Compiling the `.fx` is the game's concern.

## Standard inputs

The engine sets each of these parameters if the effect declares it, and ignores the others:

| Parameter | Value |
|---|---|
| `SceneTexture` | The final image of the view at this tour: scene, interface, overlays and veil. |
| `HistoryTexture` | The output of the previous step. At the first step it is bound to the image of the view. |
| `HistoryValid` | False at the first step and after a size change, true afterwards. It may be declared as `bool`, `int` or `float`. |
| `ViewSize` | Width and height of the view, in pixels. |
| `TexelSize` | One over `ViewSize`. |

The effect is drawn as a pixel shader through `SpriteBatch`, with the image of the view as texture 0, like FXAA. It writes an opaque colour: the draw is opaque, with no depth test or write and no inherited scissor, and the GPU states are restored afterwards. The effect declares its own samplers, so it chooses point or linear sampling. Any blend between history and image is computed in the shader.

## Cadence

- The effect is applied only on the tours where the game called `Step()`.
- On the other tours the last output is shown as it is: the screen does not step back, and the effect does not advance twice.
- The game keeps its own rhythm, for example one step every two frames of a 60 Hz original, whatever the rendering rate.

## Eligibility and output

- **Target view.** The pass runs on the active view only.
- **Conditions.** That view must clear its colour, be drawn into the back buffer (as surface and as initial target) and have a non-empty rectangle. These are the conditions of the frozen frame retention.
- **Ineligible view.** If the active view does not meet them, the pass does nothing, the live image is shown, and one warning is logged per `Start`.
- **Scene target.** While the pass is active, the eligible view is drawn through the scene target.
- **Copy back.** On every tour, after the pass, the last output is copied back into the target the view was drawn into: the scene target, or the retained target of the frozen frame. The copy to the back buffer is the one from before.
- **Frozen frame.** The frozen frame of ADR-0086 can run at the same time. A capture taken during the pass is the image that was shown.

## Example

```csharp
// Start: the effect is a project asset (.mgfxc), the game owns its parameters.
var feedback = game.ScreenFeedbackComponent.Service;
feedback.Start(transitionEffect);

// Each time the effect should advance (the game's rhythm):
transitionEffect.Parameters["Angle"]?.SetValue(angle);
transitionEffect.Parameters["Scale"]?.SetValue(scale);
feedback.Step();

// At the end:
feedback.Stop();
```

`Angle` and `Scale` stand for the game's own parameters. Only the five inputs above are set by the engine.

## Proof

The "Screen feedback demo" (`CasaEngine.Demos/Demos/ScreenFeedbackDemo.cs`, proof shader `CasaEngine.Demos/Content/Shaders/ScreenFeedbackProof.fx`) runs in the Legacy and in the linear HDR pipeline. Choose the pipeline with `CASAENGINE_DEMO_COLOR_PIPELINE`.

- **Prediction.** Every step is predicted from the back buffer read at the tour before it. Pixels whose source lies within 1/64 texel of a texel boundary are excluded. Pixels on a 0.5/0.5 rounding tie are compared at ±1. Every other pixel matches exactly.
- **Checks.** The demo also checks:
  - held tours;
  - a capture taken during the pass;
  - `Stop`;
  - a restart;
  - the back buffer without the pass, against a fingerprint of the base commit (`CASAENGINE_SCREEN_FEEDBACK_REFERENCE_HASH`).
- **Unit and GPU tests.** `ScreenFeedbackServiceTests`, `FrameCapturePlannerTests`, `ScreenFeedbackPassGpuTests`, `ScreenFeedbackPipelineGpuTests`.

## Limits

- One effect at a time, on one view: there is no stack of chained effects and no editor preview.
- While active, the pass costs one full-screen draw on a step tour and one full-screen copy on every tour.
- The history targets are `Color` targets at the size of the view, taken from `RenderTargetPool`. A change of size starts again from an empty history.
- The image the effect reads includes the interface and the veil of the view.
