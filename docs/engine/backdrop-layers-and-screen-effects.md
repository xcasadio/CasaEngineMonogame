# 2D backdrop layers and screen effects

> **Status:** Implemented
> **Verified against:** `4696b8f74`; the removal of the frame fade (ADR-0392) against `5a4351c74`
> **Verification:** code, build, tests, demo, manual check missing
> **Summary:** Entry point of the system that draws what lies behind, between and over a 2D scene without being an entity: scrolling layers, cellular layers, effect quads, the screen veil (fade and wipe), the screen feedback pass and the frozen frame. For each feature it says what it is for, which service the game drives and when, and links the page that details it.
> **Code:** `CasaEngine/Framework/Rendering/ScrollingLayers/`, `CasaEngine/Framework/Rendering/CellularLayers/`, `CasaEngine/Framework/Rendering/EffectQuads/`, `CasaEngine/Framework/Rendering/ScreenEffects/`, `CasaEngine/Framework/Rendering/ScreenFeedback/`, `CasaEngine/Framework/Rendering/FrozenFrames/`, `CasaEngine/Framework/Application/Components/` (`ScrollingLayerComponent`, `CellularLayerComponent`, `EffectQuadComponent`, `ScreenEffectComponent`, `FrozenFrameComponent`, `ScreenFeedbackComponent`), `CasaEngine/Framework/Application/ComponentOrder.cs`

## Objective

Seven independent features, all driven by the game from code, none of them an entity or a component of an entity:

| Feature | What it draws | Page |
|---|---|---|
| Scrolling layers | Full pictures that repeat behind the scene, with camera parallax, auto-scroll and frame animation | [scrolling-layers.md](scrolling-layers.md) |
| Cellular layers | Up to 200 small independent rectangles of a sheet per layer, each with its own drift | [cellular-layers.md](cellular-layers.md) |
| Effect quads | A list of free textured quads pushed by the game | [effect-quads.md](effect-quads.md) |
| Screen veil (screen effects) | A colour over the whole view, or over a band of it, with an optional fade | [screen-effects.md](screen-effects.md) |
| Screen feedback pass | A full-screen shader of the game that reads the image of the view and its own previous output | [screen-feedback-pass.md](screen-feedback-pass.md) |
| Frozen frame | The image of the previous tour, shown frozen | [frozen-frame.md](frozen-frame.md) |
| Screen transitions | Pieces, shaken lines or a window over the whole view, from data | [screen-transitions.md](screen-transitions.md) |

The engine provides the mechanism; the game provides the policy (which layers exist, when a fade starts, when to freeze). This page does not repeat the pages above: it says what they have in common and where they differ. How the pieces are built and ordered inside a frame is in [the architecture document](../architecture/backdrop-layers-and-screen-effects.md). There is no OpenSpec spec for this system.

## Concepts

- **Service.** One class per feature, with no GPU type except the effect of the feedback pass. It holds the data the game pushes and the state that follows. Examples: `ScrollingLayerService`, `ScreenEffectService`.
- **Component.** One `GameComponent` per feature. It resolves textures, advances the service and submits the drawing. A game reaches the service through its component, for example `game.ScrollingLayerComponent.Service`. These are components of the game (`CasaEngineGame`), not components of an entity.
- **Push.** The game does not give the system a position in time. For scrolling and cellular layers it pushes a frame (`SetFrame` with ticks) each time its own logic advanced; effect quads are pushed as a list (`SetFrame` of quads or `SetSheets`) and have no clock. For the screen features it calls the service when it wants a change.
- **Tick.** A whole logic step counted by the game. The layers advance by ticks given with `SetFrame`, never by elapsed time. See the constraints below.
- **Overlay order.** The veil can draw below or above the interface (`ScreenEffectLayer.BelowUI`, `AboveUI`). The frozen frame and the veil above the interface are drawn after the interface, the frozen frame first.

## Features

Every feature is created by `CasaEngineGame` and is inactive until the game uses it.

### Scrolling layers

> **PSX imitation:** this feature reproduces a behaviour of the original game (the scrolling backdrop layers of Alundra: integer parallax, auto-scroll and frame animation advanced one logic tick at a time) and a PlayStation hardware behaviour (the four semi-transparency modes of the GPU, applied to a layer and to its tint). See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), system S18.

A layer is a texture, or a short list of textures for animation, that repeats over a canvas. The game gives the camera scroll each frame; the layer moves by a fraction of it (parallax), may also scroll by itself, and may change picture. An optional full-view tint is drawn with the layers. Service: `game.ScrollingLayerComponent.Service`. Details: [scrolling-layers.md](scrolling-layers.md).

### Cellular layers

> **PSX imitation:** this feature reproduces a behaviour of the original game (the cellular mode of the backdrop layers of Alundra: cell routines, the C library `rand()` and a fixed 320 x 240 screen) and a PlayStation hardware behaviour (the four semi-transparency modes of the GPU, applied to a layer). See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), system S18.

A layer is a list of cells. Each cell is a rectangle cut from a sheet with its own start position, drift, period and parallax. Four cell types: `Normal`, `ScriptTrack` (draws nothing), `FallRespawn` (falls and comes back at the top at a random abscissa) and `WaveX` (position from a lookup table). Service: `game.CellularLayerComponent.Service`; the random numbers come from `game.CellularLayerComponent.RandomSource`. Details: [cellular-layers.md](cellular-layers.md).

### Effect quads

> **PSX imitation:** this feature reproduces a PlayStation hardware behaviour (the free textured quad of the PS1, drawn through `SpriteRendererComponent.DrawPsxQuad`). See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), system S18.

The game pushes the quads of an effect (sheet, texture window, four corners, mode, sort key). The last pushed list is drawn at each update until the game pushes another. Service: `game.EffectQuadComponent.Service`. Details: [effect-quads.md](effect-quads.md).

### Screen veil (fade and wipe)

> **PSX imitation:** this feature reproduces a PlayStation hardware behaviour (the additive and subtractive blend modes of the GPU, which the original fades use) and a behaviour of the original game (a fade drawn above the interface, so that it darkens the interface too). See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), system S18.

One colour over the whole view, or over a band that touches an edge (a wipe), with an optional ramp in seconds or in updates, an alpha channel, a blend mode and a layer (below or above the interface). A picture can replace the plain colour. Cutscene and UI screen actions reach the same service. Service: `game.ScreenEffectComponent.Service`. Details: [screen-effects.md](screen-effects.md).

### Screen feedback pass

The game gives an `Effect` (a shader). At the end of the rendering of the active view, the engine draws it over the image of the view and gives it its own previous output, so the game can write transitions, trails and distortions. The game decides when the effect advances. Service: `game.ScreenFeedbackComponent.Service`. Details: [screen-feedback-pass.md](screen-feedback-pass.md).

### Frozen frame

> **PSX imitation:** this feature reproduces a behaviour of the original game (the image shown is the one drawn by the tour before the request). See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), system S18.

The engine keeps the last composed image of the active view and, when the game asks, shows a copy of it frozen below the veil placed above the interface (the opaque image covers the interface and a veil placed below it). The game releases it. Service: `game.FrozenFrameComponent.Service`. Details: [frozen-frame.md](frozen-frame.md).

## Prerequisites

- The seven components exist as soon as `CasaEngineGame` is built (`CasaEngine/Framework/Application/CasaEngineGame.cs`, properties `ScreenEffectComponent`, `ScrollingLayerComponent`, `CellularLayerComponent`, `EffectQuadComponent`, `FrozenFrameComponent`, `ScreenFeedbackComponent`, `ScreenTransitionComponent`).
- Scrolling layers, cellular layers, effect quads and the veil below the interface draw through `SpriteRendererComponent`; without it nothing is submitted. A scene needs a camera (a `Camera2dComponent` for the veil placement; the layers follow the camera target the game pushes in `SetFrame`).
- Layer pictures and quad sheets are texture assets named by id: the catalog must hold them, or the game must register them (`Layers2dDemo.RegisterTexture` registers textures made in code).
- The screen feedback pass needs an `Effect` compiled by the game (see [screen-feedback-pass.md](screen-feedback-pass.md#the-games-effect-asset)).

## Configuration

Not applicable: none of the seven features has a serialized format. The game describes layers, cells, quads and fades with structs and calls (`ScrollingLayerDefinition`, `CellularLayerDefinition`, `EffectQuad`, ...). The data that other systems write for the veil is in [data-driven-screens.md](data-driven-screens.md) (UI screen actions) and [cutscene_commandes_sequentielles_async_coroutine.md](cutscene_commandes_sequentielles_async_coroutine.md) (cutscene actions).

## Required components

Not applicable: no entity component is involved. The seven game components are listed in Prerequisites. Update order (`ComponentUpdateOrder`): `ScreenEffects`, `ScrollingLayers`, `CellularLayers`, `EffectQuads`, `FrozenFrames`, `ScreenFeedback`, `ScreenTransitions`, all after the components that precede them in the enum.

## Visible lifecycle

1. The game builds its state once (world load): configuration, layers, sheets.
2. Each frame, in `GameManager.UpdateWorld`, the game pushes: `SetFrame` for layers, `SetFrame` or `SetSheets` for quads, `SetOverlay` or `StartFade` for the veil, `Step` for feedback, `RequestCapture` for the frozen frame. `CasaEngineGame.Update` runs `UpdateWorld` before the update of every game component.
3. Each component then updates in the order above: the layers advance and queue their quads, the veil queues its quad (below the interface) or registers as an overlay (above it).
4. The render pipeline draws the view; the interface and the overlays are composed; the feedback pass runs last on the view.
5. The game ends an effect itself: `Clear` for layers, quads and veil, `Stop` for feedback, `Release` for the frozen frame. Nothing is released by the engine.

## C# usage

The layers are described once and pushed each frame. This comes from `Layers2dDemo.Initialize` and `Layers2dDemo.Update` (`CasaEngine.Demos/Demos/Layers2dDemo.cs`):

```csharp
ScrollingLayerService scrolling = game.ScrollingLayerComponent.Service;
scrolling.SetConfiguration(new ScrollingLayerConfiguration(ViewWidth, ViewHeight, ViewWidth, ViewHeight));
scrolling.SetLayers(new[] { /* ScrollingLayerDefinition values */ });

game.CellularLayerComponent.RandomSource = _nextRandom;
game.CellularLayerComponent.Service.SetLayers(new[] { /* CellularLayerDefinition values */ });

// each Update: scroll, ticks since the last push, centre of the view in the world
game.ScrollingLayerComponent.Service.SetFrame(_scrollX, 0, 1, _cameraTarget);
game.CellularLayerComponent.Service.SetFrame(0, 0, 1, _cameraTarget);

// switch a layer off by the id the game gave it
game.CellularLayerComponent.Service.SetLayerActive(SnowLayerId, false);

// when the demo ends
game.ScrollingLayerComponent.Service.Clear();
game.CellularLayerComponent.Service.Clear();
```

The snippets of the veil, the feedback pass and the frozen frame are in their pages: [screen-effects.md](screen-effects.md#2-screeneffectservice), [screen-feedback-pass.md](screen-feedback-pass.md#example) and [frozen-frame.md](frozen-frame.md#the-contract-the-image-of-the-previous-tour).

## Verified examples

- `Layers2dDemo` ("2D layers demo"): a sky, clouds, two rows of hills (scrolling layers) and snow (one cellular layer), driven as above. Ran on 2026-12-23 from a temporary copy of the demo output with `CASAENGINE_START_DEMO="2D layers demo"`.

  ![The 2D layers demo: dark blue sky, two white clouds, a row of blue far hills and a row of dark green near hills](../images/engine/backdrop-layers-and-screen-effects-layers2d.png)

  The capture, 1024 x 768 and taken 3 seconds after the start, shows the sky gradient, two clouds, blue far hills, green near hills and white snow flakes over all of it.
- `FrozenFrameDemo` ("Frozen frame demo"): scripted sequence that checks its own back buffer. Ran: the log of the run ends with `result=PASS`. The capture, 960 x 720, shows the scene during the sequence (two coloured halves, four squares, the red gauge at the top left); it does not by itself show that an image is frozen.

  ![The frozen frame demo: a yellow left half and a blue right half, four squares and a red gauge at the top left](../images/engine/backdrop-layers-and-screen-effects-frozen-frame.png)
- `ScreenFeedbackDemo` ("Screen feedback demo"): scripted sequence through a proof shader, checked against an exact prediction. Ran: the log ends with `result=PASS`. The capture, 640 x 480, shows the scene during the sequence (an orange half and a blue half, four squares, a four-colour marker at the top left); it does not by itself show the effect being applied.

  ![The screen feedback demo: an orange left half and a blue right half, four squares and a four-colour marker at the top left](../images/engine/backdrop-layers-and-screen-effects-screen-feedback.png)
- Tests: 397 tests of `CasaEngine.Tests/Rendering/` (`CellularLayers`, `EffectQuads`, `FrozenFrames`, `ScreenEffects`, `ScreenFeedback`, `ScrollingLayers`) passed on 2026-12-23. They check what is submitted and the state, not the pixels, except the GPU tests of the feedback pass.
- No demo of effect quads exists in `CasaEngine.Demos`.
- Not captured, to take by hand: a frozen frame that stays frozen while the scene changes behind it (it needs a timed capture in the middle of the sequence); the screen feedback effect applied on a step tour; the fade and the wipe of the screen veil (no demo was captured); scrolling layers with a PSX semi-transparency mode (the `PsxBackdropLayers` content, which no demo uses).

## Editor integration

Not applicable: no editor tool or panel exposes these seven features. The editor reaches the veil through the cutscene action `FadeScreen` (`CasaEngine.EditorServices/Cutscenes/CutsceneActionCatalog.cs`) and through the overlay of its cutscene preview (`CasaEngine.Editor/Runtime/Overlays/CutsceneScreenFadeOverlay.cs`), documented in [screen-effects.md](screen-effects.md), and through the `screen_veil` element of a visual effect, edited and previewed in the effect inspector ([visual-effects.md](visual-effects.md#screen-veil)).

## Constraints

- **Time is counted by the game.** The two tick-driven features (scrolling and cellular layers) advance by the ticks the game gives to `SetFrame`, not by elapsed time; effect quads have no clock and follow the pushes and the updates. Converting time to ticks is the game's job; the engine never does it. The veil ramp is in seconds and uses elapsed time (the ramp in updates, `StartFadeFrames`, is removed by [ADR-0392](../decisions/0392-cutscene-durations-are-seconds-and-version-1-files-are-upgraded.md)); the feedback `Step` advances by calls, whatever the elapsed time.
- **Submission is per `Update`, not per drawn frame.** The layers, the quads and the veil below the interface queue their quads in their `Update`; the queue is emptied when the view is flushed. See the limitations.
- **Push before the components run.** The game pushes from `GameManager.UpdateWorld`, which `CasaEngineGame.Update` runs before the update of every game component, so the components read the state of the current frame.
- **A configuration is needed for scrolling layers.** `SetConfiguration` must be called before layers advance.
- **One active view.** The veil, the frozen frame and the feedback pass work on the active view only (`ViewManager.ActiveView`).
- **The game releases.** `Release` (frozen frame), `Stop` (feedback), `Clear` (the others) are the game's duty.

## Limitations

- **A texture id missing from the catalog throws at every update (D1).** In scrolling and cellular layers, `Update` resolves textures with `AssetContentManager.Acquire`; an id absent from the catalog raises an exception, the resolved version is not recorded, and the next `Update` raises it again. Effect quads catch the exception and log once. See [the review](../audits/retrodoc-review-backdrop-layers-and-screen-effects.md), D1.
- **Scrolling layers without `SetConfiguration` divide by zero at every update (D2).** The configuration has no default; with at least one active layer and a canvas size of 0, `Advance` raises `DivideByZeroException` before it clears the pending frame, so the next `Update` calls it again. See [the review](../audits/retrodoc-review-backdrop-layers-and-screen-effects.md), D2.
- **Several updates before one draw submit several times (D3, open question).** The layers, the quads and the veil below the interface are submitted once per `Update`, with the same sort key and depth. With a fixed time step that runs several updates per drawn frame, the copies pile up; for a blend other than opaque, each copy blends with the previous one. The project setting `IsFixedTimeStep` decides this. Whether the engine must support it with these components is not decided. See [the review](../audits/retrodoc-review-backdrop-layers-and-screen-effects.md), D3.
- **The scissor rectangle is read at update time (D4, open question).** `ScrollingLayerComponent`, `CellularLayerComponent` and `EffectQuadComponent` take `GraphicsDevice.ScissorRectangle` in `Update`, outside any render pass, although the doc comment of their `Submit` says the device scissor is never used. The veil below the interface takes the rectangle of the surface for a view drawn into its own target. Whether the device scissor is applied by the rasterizer states used is not checked. See [the review](../audits/retrodoc-review-backdrop-layers-and-screen-effects.md), D4.
- Defects that touch one feature only are in its page: [scrolling-layers.md](scrolling-layers.md#8-known-limits), [cellular-layers.md](cellular-layers.md#12-known-limits), [frozen-frame.md](frozen-frame.md#limits).
- No editor tool, no serialized format, no effect quad demo.
- Defects of the pipeline that these features rely on, from other reviews: [render pipeline review](../audits/retrodoc-review-render-pipeline.md) and [cameras and views review](../audits/retrodoc-review-cameras-and-views.md), see [the architecture document](../architecture/backdrop-layers-and-screen-effects.md#errors).

## Performance

- The layers advance with plain loops on arrays; `Submit` allocates nothing (covering origins are counted, not listed). Texture resolution runs only when the layers version changes.
- The veil, the layers and the quads add entries to the sprite queue: a scrolling layer adds one entry per covering quad (at most 2 x 2 for a canvas twice the view), or two when it has a PSX mode.
- The feedback pass costs one full-screen draw on a step tour and one full-screen copy on every tour while active; the retained frame (frozen frame option) keeps up to two targets at the size of the view (the second exists only while an image or a request does). See [screen-feedback-pass.md](screen-feedback-pass.md#limits) and [frozen-frame.md](frozen-frame.md#limits).

## Common errors

- Forgetting `SetConfiguration` before `SetLayers` and `SetFrame` on scrolling layers: `DivideByZeroException` at every update (D2).
- Naming a texture id the catalog does not hold in a layer: exception at every update (D1); in an effect quad sheet: one warning, quads skipped.
- Cellular layer with `FallRespawn` cells and no `RandomSource`: one warning, cells come back at abscissa 0.
- `StartFade` with a start colour different from the colour on screen: the ramp restarts from the colour given.
- Forgetting `FrozenFrameService.Release`: the screen stays frozen.
- A wipe coverage outside 0 to 1, or an undefined edge: `ArgumentOutOfRangeException`. A null picture for the overlay: `ArgumentNullException`.
- Starting the feedback pass on a view that cannot take it: the live image is shown and one warning is logged per start.

## Links

- Detail pages: [scrolling-layers.md](scrolling-layers.md), [cellular-layers.md](cellular-layers.md), [effect-quads.md](effect-quads.md), [screen-effects.md](screen-effects.md), [screen-feedback-pass.md](screen-feedback-pass.md), [frozen-frame.md](frozen-frame.md).
- Related pages: [sprite-psx-semi-transparency.md](sprite-psx-semi-transparency.md) (PSX modes, free quads), [sprites.md](sprites.md), [data-driven-screens.md](data-driven-screens.md), [project-effect-cache.md](project-effect-cache.md).
- Architecture: [backdrop-layers-and-screen-effects.md](../architecture/backdrop-layers-and-screen-effects.md); [render-pipeline.md](../architecture/render-pipeline.md); [cameras-and-views.md](../architecture/cameras-and-views.md).
- Review: [retrodoc-review-backdrop-layers-and-screen-effects.md](../audits/retrodoc-review-backdrop-layers-and-screen-effects.md).
- ADR: [0033](../decisions/0033-screen-effect-above-ui-layer.md), [0034](../decisions/0034-screen-effect-alpha-and-depthless-veil.md), [0049](../decisions/0049-background-layers-can-be-switched-off-by-identifier.md), [0050](../decisions/0050-cellular-layers-follow-the-originals-period-drawn-position-and-c-rand.md), [0052](../decisions/0052-cellular-wave-counter-truncated-type-0-parallax-and-cell-order.md), [0071](../decisions/0071-the-engine-draws-the-effect-quads-the-game-pushes.md), [0086](../decisions/0086-the-engine-keeps-the-last-frame-and-shows-it-frozen.md), [0288](../decisions/0288-a-game-effect-runs-as-a-full-screen-pass-with-a-history.md).
