# 2D backdrop layers and screen effects architecture

> **Status:** Implemented
> **Verified against:** `4696b8f74`; the removal of the frame fade (ADR-0392) against `5a4351c74`; the loader failures of the backdrop layers against `447c438ed` with the change that catches them; the scrolling layers without a configuration against `99874affb` with the change that holds them; the submission at draw against `91dfda85c` + this change (code)
> **Verification:** code, build, tests, demo
> **Summary:** How the six features (scrolling layers, cellular layers, effect quads, screen veil, screen feedback pass, frozen frame) are split into services without a GPU type and game components, in which order they update and draw inside a frame, which GPU states and render targets they touch, and where they meet the render pipeline and the views.
> **Code:** `CasaEngine/Framework/Rendering/ScrollingLayers/`, `CellularLayers/`, `EffectQuads/`, `ScreenEffects/`, `ScreenFeedback/`, `FrozenFrames/`; `CasaEngine/Framework/Application/Components/` (`ScrollingLayerComponent`, `CellularLayerComponent`, `EffectQuadComponent`, `ScreenEffectComponent`, `FrozenFrameComponent`, `ScreenFeedbackComponent`); `CasaEngine/Framework/Rendering/RenderPipeline.cs` (`Render`, `PresentWithWindowFeedback`), `DefaultUICompositionService.cs`, `IPostUIOverlay.cs`, `PostUIOverlayOrder.cs`; `CasaEngine/Framework/Application/ComponentOrder.cs`, `CasaEngineGame.cs`

The usage of each feature is in [the engine guide](../engine/backdrop-layers-and-screen-effects.md) and its detail pages. This document describes how they are built. One requirement of the spec [sprite-rendering](../../openspec/specs/sprite-rendering/spec.md), « Couches d'arrière-plan et quadrilatères libres », covers the PSX semi-transparency of the layers and the free quad.

## Solutions and projects

- All the code is in the project `CasaEngine/CasaEngine.csproj`, in `CasaEngine.MonoGame.sln`. The directories: `Framework/Rendering/<Feature>/` for the services and their value types, `Framework/Application/Components/` for the components.
- Tests: `CasaEngine.Tests/Rendering/{CellularLayers,EffectQuads,FrozenFrames,ScreenEffects,ScreenFeedback,ScrollingLayers}`, namespaces `CasaEngine.Tests.Rendering.<Feature>`. Demos: `CasaEngine.Demos` (`Layers2dDemo`, `FrozenFrameDemo`, `ScreenFeedbackDemo`); the scripted checks of the last two run in process and write `result=PASS` to the log.

## Runtime and editor boundary

Runtime only. The components run inside the `CasaEngineGame` that the editor hosts (`HostedEditorGameAdapter`; `CasaEngineGame` creates them and updates them), but no project of the editor (`CasaEngine.Editor`, `CasaEngine.EditorServices`) references the six components, nor the services other than `ScreenEffectService`. The editor reaches the veil in three ways: the cutscene action `FadeScreen` listed in `CasaEngine.EditorServices/Cutscenes/CutsceneActionCatalog.cs` writes data that the runtime executes; and the cutscene preview owns its own `ScreenEffectService` (`CutscenePreviewEffectHost.ScreenEffects`) that `CasaEngine.Editor/Runtime/Overlays/CutsceneScreenFadeOverlay.cs` draws without any `ScreenEffectComponent`; and the preview of a visual effect owns another one (`VisualEffectPreviewPlayback.ScreenEffects`), drawn by the same overlay, for the independent veils of its `screen_veil` elements ([ADR-0434](../decisions/0434-screen-fades-step-on-a-game-driven-clock-and-veils-are-independent.md)). Nothing here saves an asset.

## Dependencies

```mermaid
flowchart LR
    Game["game code / gameplay DLL"] -->|"SetFrame, SetOverlay, Step ..."| Svc["Services<br/>(no GPU type)"]
    Svc --> Comp["Game components<br/>(Update order)"]
    Comp -->|"DrawSprite, DrawPsxQuad"| SR["SpriteRendererComponent<br/>(sprite queue)"]
    Comp -->|"RegisterPostUIOverlay"| View["RenderView"]
    View --> UIC["DefaultUICompositionService.Compose"]
    RP["RenderPipeline.Render"] --> UIC
    RP -->|"FrameCapturePlanner, FrameRetention, ScreenFeedbackPass"| Comp
```

- Depend on: `SpriteRendererComponent` and `RenderSortKey2D`, `SpriteBlendMode`, `RenderPass2D` (`CasaEngine/Framework/Rendering/Depth/`) for the quads; `AssetContentManager` for textures (counted handles, ADR-0037); `ViewManager.ActiveView` and `RenderView` for the veil, the frozen frame and the feedback pass; `RenderTargetPool.Shared` for the feedback history targets.
- Depended on by: `RenderPipeline` reads `FrozenFrameComponent.Retention` and `ScreenFeedbackComponent.Pass` (assigned in `CasaEngineGame`, lines that set `_renderPipeline.Retention` and `_renderPipeline.ScreenFeedback`); `CutsceneActionCoroutineFactory` and the data-driven UI screens call `ScreenEffectService`; `SpriteRendererComponent` (S07) draws what the layers and the veil queue. Source of the graph: reading and `rg`; the graph tools were not used for the call lists.

## Responsibilities

| Type | Duty |
|---|---|
| `ScrollingLayerService` | Layer definitions, tint, per-layer tick state (V-animation, auto-scroll, wrapped offsets), push contract, pure geometry (`ComputeParallaxOffset`, `WrapOffset`, `CoveringOriginStart`, `CoveringOriginCount`). |
| `CellularLayerService` | Layer and cell definitions, per-cell state, the wave counter (`_waveTick`) and `WaveLut`, push contract, pure formulas (`ComputeWaveDraw`, `ComputePhase`, `ComputeSourceV`, `ComputePeriodStepOr`). |
| `EffectQuadService`, `EffectQuad` | Sheet ids and the last pushed list of quad values. |
| `ScreenEffectService` | Veil state: colour, alpha, blend, layer, coverage and edge, ramp in seconds or in updates; `GetCoveredArea`. |
| `FrozenFrameService` | Request, image state, visibility, registration rule. |
| `ScreenFeedbackService` | Effect, options, pending step, output state; `Decide` calls `ScreenFeedbackPlanner`. |
| `ScrollingLayerComponent`, `CellularLayerComponent`, `EffectQuadComponent` | Resolve textures, advance the service, build the sort keys and submit to `SpriteRendererComponent`. |
| `ScreenEffectComponent` | Owns the 1 x 1 pixel texture, submits the veil (below the interface) or registers as `IPostUIOverlay` (above it). |
| `FrozenFrameComponent` | Registers as overlay (order `PostUIOverlayOrder.FrozenFrame`, -100), draws the captured image, keeps `FrameRetention` in step with the active view. |
| `ScreenTransitionComponent` | Registers as overlay while a transition is shown (order `PostUIOverlayOrder.ScreenTransition`, -50, or `ScreenTransitionFrame`, 50, for a window), draws it from the captured image ([screen-transitions.md](../engine/screen-transitions.md), ADR-0456). |
| `ScreenFeedbackComponent` | Points `ScreenFeedbackPass` at the active view and releases its targets when the pass is inactive. It draws nothing. |
| `FrameCapturePlanner` | Pure decision (internal): scene target or not, retain, copy or fail, feedback eligibility. It decides the render path of every view, with or without a frozen frame. |
| `FrameRetention` | GPU side of the frozen frame: the retained and captured `RenderTarget2D`. |
| `ScreenFeedbackPass`, `ScreenFeedbackPlanner` | GPU side and pure decision of the feedback pass. |

The six components derive from `Microsoft.Xna.Framework.GameComponent`, not from `SceneComponent`: none is an entity component ([ADR-0616](../decisions/0616-screen-effects-are-not-an-entity-component.md) keeps it so for the screen effects). The three layer and quad components and `ScreenEffectComponent` are `DrawableGameComponent`s. `ScreenEffectComponent` and `FrozenFrameComponent` also implement `IPostUIOverlay`.

## Entry points

- Creation: `CasaEngineGame` builds the six components (properties `ScreenEffectComponent` ... `ScreenFeedbackComponent`); each constructor creates its service, sets its `UpdateOrder` and adds itself to `game.Components`. `FrozenFrameComponent` creates its `FrameRetention`; `ScreenFeedbackComponent` creates its `ScreenFeedbackPass`.
- Use: `game.<Name>Component.Service` (and `CellularLayerComponent.RandomSource`, `ScreenEffectComponent.SetOverlayPicture`).
- Render: `RenderPipeline.Render` builds a `FrameCapturePlan` per view (`FrameCapturePlanner.Plan`), asks the retention and the feedback pass for their part, and calls `IUICompositionService.Compose`.

## Lifecycles

- **Services**: created with their component, live as long as the game. Layers and quads are replaced by `SetLayers`, `SetSheets`, `Clear`; `LayersVersion` and `SheetsVersion` only increase and tell the component to resolve again.
- **Layer components**: `Update` resolves textures when the version changed and calls `Advance` if a frame is pending; `Draw`, before the views, submits if at least one frame was pushed ([ADR-0581](../decisions/0581-the-backdrop-layers-and-effect-quads-are-submitted-at-draw.md)). `EffectQuadComponent` does the same without an advance. `Dispose` releases the white texture (scrolling) and the texture handles.
- **Veil**: `Update` advances the ramp, updates the overlay registration; `Draw`, before the views, submits the quad of the scene under a 2D camera. `Dispose` unregisters and frees the pixel.
- **Frozen frame**: `Update` points the retention at the active view, mirrors `RetainLastFrame`, frees the captured target when neither an image nor a request remains, and updates the registration. `FrameRetention.Dispose` frees both targets.
- **Feedback**: `Update` sets the target view and, while the service is inactive, gives the history targets back. `Dispose` of the component disposes the pass.

## Update and render order

Update (per frame), in `CasaEngineGame.Update`:

1. UI views update; `GameManager.UpdateWorld` runs (the game pushes its state here).
2. Game components update by `UpdateOrder` (`ComponentUpdateOrder`): `ScreenEffects`, `ScrollingLayers`, `CellularLayers`, `EffectQuads`, `FrozenFrames`, `ScreenFeedback`, appended in that order at the end of the enum. The enum comments say the relative order of the layers, the quads and the veil does not matter, because they only queue sprites that the sprite pass sorts by `RenderSortKey2D`.

At the start of `CasaEngineGame.Draw`, before the pipeline, the three layer and quad components and the veil (its quad under a 2D camera) submit (draw order `DebugManager`).

Draw (per view), in `RenderPipeline.Render`:

1. `FrameCapturePlanner.Plan` decides the path (scene target, retained target, feedback on surface).
2. Before the scene target is bound: the retained frame, which still holds the previous tour, is copied to the captured target (or the request fails, once).
3. The view draws; `SpriteRendererComponent` flushes the queue, where the layers, quads and the below-interface veil are sorted among the sprites (`RenderPass2D` values: `Background` 0, `Effects` 500, `ScreenEffects` 750, `UI` 1000).
4. Interface composition (`DefaultUICompositionService.Compose`): `view.UIView?.Draw()`, then the overlays registered on the view, in increasing order then registration order: the frozen frame (-100), then the veil above the interface (0).
5. The feedback pass runs on the finished image (`ScreenFeedbackPass.Run`) and copies its output back into the target the view was drawn into.
6. The scene or retained target is copied to the back buffer; the retained frame is marked valid.
7. The presenter runs. In the `Window` scope of the feedback pass, `PresentWithWindowFeedback` runs the presenter into a pooled window-size target, the pass on it, then copies it to the initial target.

Paths that draw or flush outside the sprite queue order: `ScreenEffectComponent.Draw` (overlay) submits and flushes at once with `SpriteRendererComponent.Flush`; `FrozenFrameComponent.Draw`, `FrameRetention.CopyRetainedToCaptured`, `ScreenFeedbackPass.Run` and the scene target copy in `RenderPipeline.Render` use an immediate `SpriteBatch` pass.

## Data flows

```mermaid
flowchart TD
    A["Game pushes SetFrame / SetLayers"] --> B["Service: state per tick"]
    B --> C["Component.Update: Advance; Component.Draw: Submit"]
    C --> D["SpriteRendererComponent queue (RenderSortKey2D)"]
    D --> E["Flush at view render"]
    F["Game: RequestCapture, ShowBase"] --> G["FrameRetention: retained to captured target"]
    G --> H["FrozenFrameComponent.Draw (overlay -100)"]
    I["Game: Start, Step"] --> J["ScreenFeedbackPass: scene + history to output"]
    J --> K["copy back to the view target"]
```

- Layers: ticks and camera in `SetFrame` -> `Advance` (per tick, per layer, per cell) -> offsets or cell draw positions -> `Submit` builds a `RenderSortKey2D` (scrolling: pass, sorting layer, order in layer, stable id; cellular: pass from `Ground`, local offset `-c`, layer id) and calls the scissor-explicit `DrawSprite`.
- Texture: ids in definitions -> `AssetContentManager.Acquire<Texture>` -> `Load` -> `Resource` -> `Texture2D[]` held by the component.
- Quads: `EffectQuad` values -> `DrawPsxQuad` with the window, four corners, `Color.White`, z 0, key and mode unchanged.
- Veil: `ScreenEffectService` state -> `GetCoveredArea` -> one `DrawSprite` of the pixel (or the picture) scaled to the covered area, `ignoresDepth: true`, pass `ScreenEffects`.
- Position: layers, tint and veil are placed in world space from the camera target (`cameraTarget - half view`, with a flip of Y), so the layers follow the camera target the game pushes in `SetFrame`. Only the veil reads the active 2D camera. The veil takes its size from the active 2D camera (`Viewport / Zoom`) or the screen size.

## Memory and ownership

- Services own arrays and structs; the arrays grow only (`EffectQuadService._quads`) or are replaced at `SetLayers`. `Advance` and `Submit` allocate nothing.
- Textures: components hold counted `AssetHandle<Texture>` (ADR-0037) and release them at the next resolution and at `Dispose`. The scrolling component owns a 1 x 1 white texture; the veil component owns a 1 x 1 pixel. An overlay picture is not owned by the veil component.
- Frozen frame: `FrameRetention` owns the retained target (`SurfaceFormat.Color`, `Depth24Stencil8`, `PreserveContents`) while the option is on, and the captured target (`DepthFormat.None`) while an image or a request exists.
- Feedback: `ScreenFeedbackPass` takes two `Color` history targets from `RenderTargetPool.Shared` at the first applied step and gives them back at `Stop`, on a size change or at `Dispose`. In the `Window` scope the pipeline also takes one window-size target per presented tour and releases it.
- Texture handles of truncated animation frames stay held until the next resolution (D9): in `ScrollingLayerComponent.ResolveLayerFrames`, a failure at frame `f >= 1` returns only frame 0, but `LoadTexture` already added the handles of frames 1 to `f`. See [the review](../audits/retrodoc-review-backdrop-layers-and-screen-effects.md), D9.

## Threading

No threading found: no thread, task or lock in these directories. Everything runs on the game thread, in `Update` and in the render of the view.

## Events

No .NET event. Callbacks: `CellularLayerComponent.RandomSource` (`Func<uint>`, set by the game), the `IPostUIOverlay.Draw` registered on a `RenderView` by `ScreenEffectComponent` and `FrozenFrameComponent`, and the loader delegate of `ResolveTextures` (a seam for demos and tests).

## Serialization

Not applicable: no format is read or written by these systems. Definitions are structs built by the game.

## Asset pipeline

Layer and quad pictures are texture assets named by `Guid`. The components acquire them through `AssetContentManager.Acquire<CasaEngine.Framework.Assets.Textures.Texture>` and call `Load`. The effect of the feedback pass is loaded by the game (`EffectLoader`, see [project-effect-cache.md](../engine/project-effect-cache.md)); the pass never compiles. Content of `CasaEngine.Demos/Content/PsxBackdropLayers/` (five PNG) is declared in `CasaEngine.Demos.csproj` and referenced by no code (the review attaches it to another system).

## Errors

- **Missing texture id.** `ScrollingLayerComponent`, `CellularLayerComponent` and `EffectQuadComponent` catch a loader that throws (an id absent from the catalog) and log one warning with the cause for each resolution; the layer, frame or sheet is skipped like a null texture.
- **No configuration.** `ScrollingLayerService._configuration` has no default. While `HasCanvas` is false, `Advance` consumes the pending frame, moves no layer and warns once (re-armed by `SetConfiguration`), and `Submit` draws no layer.
- **Swallowed device exception (D5).** `ResolveScissorRectangle`, `GetOrCreateWhiteTexture` and `GetOrCreatePixelTexture` in the four components catch every exception of the `GraphicsDevice` getter and continue without a log, at every `Update`. The stated reason is a game without a device in tests. See [the review](../audits/retrodoc-review-backdrop-layers-and-screen-effects.md), D5.
- **Overwritten injection (D6).** `ResolveTextures` of the scrolling and cellular components does not record the layers version. A caller that supplies its own textures through it has them replaced at the next `Update`, which also resets the per-tick state. `EffectQuadComponent.ResolveTextures` records its version. See [the review](../audits/retrodoc-review-backdrop-layers-and-screen-effects.md), D6.
- **Unwired random source.** `CellularLayerComponent.WarnOnceAndReturnZero` logs one warning (a static flag, once per process) and returns 0.
- Other failures: invalid veil arguments throw `ArgumentOutOfRangeException` or `ArgumentNullException` at the call; a feedback effect `null` throws `ArgumentNullException` in `Start`; an ineligible feedback view logs one warning per start (`RenderPipeline.Render`); a failed frozen capture logs one warning (`FrozenFrameService.FailCapture`).
- **Cellular wave counter (D10, open question).** `SetLayers` sets `_hasBackdrop = true` whatever the length, so an empty layer array makes `_waveTick` advance. The original behaviour for a map without cellular layer is not known. See [the review](../audits/retrodoc-review-backdrop-layers-and-screen-effects.md), D10.
- **Source row wrap (D11, open question).** `ComputeSourceV` wraps the start row on 256; the source rectangle height is not wrapped, so `v + height > 256` reads past the sheet. What the sampler returns there is not checked. See [the review](../audits/retrodoc-review-backdrop-layers-and-screen-effects.md), D11.

## Extension points

No interface or registry. The real seams: the `Func<Guid, Texture2D>` of the three `ResolveTextures` methods and `CellularLayerComponent.RandomSource`; `IPostUIOverlay` and `RenderView.RegisterPostUIOverlay(overlay, order)` for anything that must draw after the interface; `IUICompositionService` on a view (`view.UICompositionService`); the `Effect` given to `ScreenFeedbackService.Start`.

## Performance constraints

Hot paths: `Update` of the components, `Advance`, `Submit`, the render of the view.

- Follows AGENTS.md 9.3: plain `for` loops, no LINQ, no per-frame allocation in `Advance` and `Submit` (covering origins are counted), preallocated overlay lists (capacity 4), cached `EffectParameter` lookups in `ScreenFeedbackPass.BindInputs`, cached blend states in the sprite renderer.
- Breaks AGENTS.md 9.10 at every frame: D5 swallows exceptions per `Update`.
- GPU state (AGENTS.md 9.4): `ScreenFeedbackPass.Run` saves and restores blend, depth, rasterizer and two samplers by hand, and the render pipeline restores the rest with a `GraphicsStateGuard`; `FrozenFrameComponent.Draw` calls `SpriteBatch.Begin(..., BlendState.Opaque, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone)` and `End` without reading or restoring the states, so the states that follow in the view are the ones it left (D7). The next overlay, the veil, goes through `SpriteRendererComponent.Flush`, which sets and restores its own. The guard of the view restores them at its end. See [the review](../audits/retrodoc-review-backdrop-layers-and-screen-effects.md), D7.
- Scissor: the layers, the quads and the veil read the device scissor in `Draw` (D4 in [the guide](../engine/backdrop-layers-and-screen-effects.md#limitations)).
- Submission count: the layers, the quads and the veil queue once per drawn frame; the queue is emptied at `Flush`.

## Patterns in use

- **Service plus thin component**, six times (same as `AudioService` and `AudioSystemComponent`, as the code comments say).
- **Push contract with a version**: `LayersVersion` and `SheetsVersion` for texture resolution; `HasPendingFrame` and `PendingTicks` for the frame.
- **Pure decision classes**: `FrameCapturePlanner`, `ScreenFeedbackPlanner`, the static pure functions of the layer services; tested without a GPU.
- **Post-UI overlay**: `IPostUIOverlay` with an order.
- **Duplicates listed by the review** (stated as facts, not fixed):
  - X1: `ResolveScissorRectangle` is written four times (`ScrollingLayerComponent`, `CellularLayerComponent`, `EffectQuadComponent`, `ScreenEffectComponent`); the fix made for the veil (`ResolveOverlayScissor`, commit `43e61d795`) did not reach the three others.
  - X2: texture resolution with counted handles is written three times with differences (only `EffectQuadComponent` catches loader exceptions, records its version and skips a loaded resource).
  - X3: a 1 x 1 white pixel is created in `ScrollingLayerComponent` and in `ScreenEffectComponent`.
  - X4: the two layer services share the push contract and the V-animation cadence loop; the code says they are "a parallel pair, not an extension" and the period rules differ on purpose.
  - X5: an opaque copy of a whole target through `SpriteBatch` is written five times (`FrameRetention`, `ScreenFeedbackPass`, `FrozenFrameComponent`, `RenderPipeline.Render` twice).
  - X6: the choice between the PSX mode and `Blend` is written twice in each layer `Submit`.
  - C1 and C2 (candidates): the frozen frame and the feedback pass both keep a previous image through `FrameCapturePlanner`; the scrolling tint and the veil both place a full-view colour quad.
  - D8: `ScreenFeedbackDecision.CopyOutputToRetainedTarget` is computed by `ScreenFeedbackPlanner` and read only by tests; the pipeline reads `plan.RetainThisFrame`.
  - See [the review](../audits/retrodoc-review-backdrop-layers-and-screen-effects.md), sections 1 and 3.
- **Boundaries with other systems**, from the review:
  - `FrameCapturePlanner.Plan` also holds the shadow rule of the render pipeline and runs for every view. `RenderPipeline.PresentWithWindowFeedback` is the core of the `Window` scope of the feedback pass, in the pipeline. See [the render pipeline architecture](render-pipeline.md).
  - `ScreenEffectComponent.ResolveScreenSpaceFrame` builds an orthographic `RenderFrame`, a view concern: see [the cameras and views architecture](cameras-and-views.md).
  - Defects already recorded by other reviews that touch these features: the hand-saved GPU state of `ScreenFeedbackPass.Run` and `PresentWithWindowFeedback` ([render pipeline review](../audits/retrodoc-review-render-pipeline.md) X1, [cameras and views review](../audits/retrodoc-review-cameras-and-views.md) X4); the history targets taken from `RenderTargetPool.Shared`, never emptied ([cameras and views review](../audits/retrodoc-review-cameras-and-views.md) D6); the retained scene target forced for a retained or feedback view and recreated between views of different sizes ([render pipeline review](../audits/retrodoc-review-render-pipeline.md) D2); the covering quads of a scrolling layer with a PSX mode all sharing one sort key, in two entries each ([sprites review](../audits/retrodoc-review-sprites.md) D29).

## Related ADRs

- [ADR-0033](../decisions/0033-screen-effect-above-ui-layer.md): the veil above the interface and `IPostUIOverlay`.
- [ADR-0034](../decisions/0034-screen-effect-alpha-and-depthless-veil.md): alpha channel and depth-less veil.
- [ADR-0037](../decisions/0037-counted-handles-replace-load-and-categories.md): counted texture handles.
- [ADR-0049](../decisions/0049-background-layers-can-be-switched-off-by-identifier.md): layer mask.
- [ADR-0050](../decisions/0050-cellular-layers-follow-the-originals-period-drawn-position-and-c-rand.md), [ADR-0052](../decisions/0052-cellular-wave-counter-truncated-type-0-parallax-and-cell-order.md): cellular rules.
- [ADR-0053](../decisions/0053-background-layers-draw-per-texel-psx-semi-transparency.md), [ADR-0066](../decisions/0066-scrolling-layer-tint-draws-with-the-psx-mode-of-the-map.md): semi-transparency of layers and tint.
- [ADR-0071](../decisions/0071-the-engine-draws-the-effect-quads-the-game-pushes.md): effect quads.
- [ADR-0086](../decisions/0086-the-engine-keeps-the-last-frame-and-shows-it-frozen.md): frozen frame.
- [ADR-0088](../decisions/0088-a-world-starts-a-cutscene-and-cutscenes-count-frames.md), [ADR-0172](../decisions/0172-a-frame-fade-can-sweep-the-screen-from-an-edge.md), [ADR-0284](../decisions/0284-the-screen-overlay-can-draw-a-picture.md): frame ramp, wipe, picture.
- [ADR-0288](../decisions/0288-a-game-effect-runs-as-a-full-screen-pass-with-a-history.md), [ADR-0289](../decisions/0289-the-full-screen-pass-also-runs-on-a-view-drawn-into-its-own-target.md), [ADR-0294](../decisions/0294-the-full-screen-pass-may-cover-the-whole-window.md): feedback pass, own-target view, window scope.
