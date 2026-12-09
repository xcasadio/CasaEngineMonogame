# ADR-0284: A game effect runs as a full-screen pass with a history

- **Status**: Accepted
- **Date**: 2026-12-05
- **Source**: this chantier: `docs/tasks/screen-feedback-pass-tasks.md` (decisions D1 to D3, proposals P1 to P6 approved by the author on 2026-12-05)
- **See also**: ADR-0290 (the pass may cover the whole window, bands included); ADR-0293 (the effect may be catalogued as its `.fx` source, loaded from a derived cache)

## Context

A game needs a full-screen transition: at each step, the previous image of the screen is drawn over itself, rotated and scaled around the centre, and blended with itself (average, or the previous image plus a quarter of the transformed one), while a colour multiplier fades it out. The first step starts from the image shown at that moment, and the game sets the rhythm of the steps.

What the engine had before this record:

- Built-in post-processes only (`BloomRenderer`, `FxaaRenderer`, `SsaoRenderer` in `CasaEngine/Framework/Rendering/PostProcess/`), whose effects come from `BuiltInShaderCatalog`. No path draws a game-supplied effect over the whole screen.
- `EffectLoader` loads a compiled `.mgfxc` as an `Effect` asset (`CasaEngine/Framework/Assets/Loaders/EffectLoader.cs`).
- The frozen frame of ADR-0086 keeps the image of the previous tour. When it is on, the view is drawn through a retained target. `FrameCapturePlanner` forces the scene target only for the target view, under these conditions: colour clear, initial target = back buffer, surface = back buffer, non-empty rectangle.
- Free PSX quads (ADR-0068, ADR-0071) blend with fixed-function PSX modes. Their sampling rule assumes a texture at the original resolution, and their entries are depth-tested.

A modern engine builds this kind of effect as a full-screen post-process written as a shader, with a history buffer, not as a grid of quads.

## Decision

- **A generic full-screen pass with a history.** The game supplies an `Effect`, an asset of its project. The engine runs it at the end of the rendering of the target view. It reads the final image of the view and its own previous output (two targets in ping-pong). The blend is computed in the shader, with no PSX blend states. The engine knows nothing of the effect.
- **API.** `ScreenFeedbackService`, held by a game component like `FrozenFrameComponent`, offers:
  - `Start(Effect effect, ScreenFeedbackOptions options)`;
  - `Step()`;
  - `Stop()`;
  - `IsActive`.

  The game sets the parameters of its own effect on the `Effect`.
- **Where.** The pass runs after `RenderHdrView` or `RenderView`, so after the interface, the overlays and the veil, and before the copy to the back buffer.
  - **Eligibility.** The planner forces the scene target only under the conditions of the retention: target view, colour clear, initial target = back buffer, surface = back buffer, non-empty rectangle.
  - **Non-eligible view.** If the pass is active and the target view is not eligible, the pass does nothing: no target is forced, one warning is logged per `Start`, and the live image is shown.
- **One output rule.** After the pass, the last output is copied back into the target the view was drawn into (the scene target, or the retained target when the retention is on). This happens both on a tour that applies a step and on a tour that only shows the last output. The copy to the back buffer and the retention stay as before, so a capture of ADR-0086 is always the image shown.
- **Standard inputs.** The engine sets these on the effect when it declares them:
  - `SceneTexture`: the final image of the view at this tour;
  - `HistoryTexture`: the output of the previous step;
  - `HistoryValid`: false at the first step;
  - `ViewSize`;
  - `TexelSize`.

  The effect writes an opaque colour. The draw is opaque, with no depth test or write and no inherited scissor, and the GPU states are restored. The sampler is the one the effect declares: the result may be smooth and need not reproduce the original grid.
- **History.**
  - **Targets.** Two `Color` targets at the size of the view, taken from `RenderTargetPool` and given back at `Stop` or when the size changes.
  - **First step.** The history is invalid, so the effect starts from `SceneTexture`.
  - **Size change.** A change of size during the effect starts again from an invalid history.
- **Cadence.** The pass applies the effect only on the tours where the game called `Step()`. Two calls in one tour count as one. On the other tours, the last output is shown as it is. `Stop()` gives back the live image of the view at the next tour.
- **No cost when inactive.** Without an active pass, the render path is the one from before: the back buffer is identical to the one of the base commit.

## Consequences

- A game can write any full-screen effect with a feedback loop (transitions, trails, distortions) without engine code of its own. The effect, its parameters and its rhythm stay in the game.
- While the pass is active, the view goes through the scene target, which costs one full-screen draw and one full-screen copy per tour.
- Only one effect at a time, on one view. A stack of chained effects, several views and an editor preview are out of scope.
- Compiling the game's `.fx` into `.mgfxc` is the game's concern; the engine only loads the asset.
- The free PSX quads of ADR-0068 and ADR-0071 and the existing post-processes are unchanged.
