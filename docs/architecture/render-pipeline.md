# Render pipeline architecture

> **Status:** Implemented
> **Verified against:** `19ac21338`; the off-screen shadow casters against `6f76fd28f`; a transparent mesh with a non-finite depth against `92650ce04` + this change; the warning of a refused shadow map against `cc174c6e2` + this change; the choice of the views without allocation against `9e10bd851` + this change; one scene target per view size against `626088161` + this change; the removal of instanced rendering against `f98e3e462` + this change; the names of the moved writers against `b265840c3` (code); the scene captures against `ec91b32e2`; the order of the sprites and the translucent meshes against `0a3fd64d9`; the name of the spatial index against `911b1e7cf` + this change (code); the shared order of the translucent sprites and meshes (ADR-0571) against `866f948c3`; the shared order of the particle effects (ADR-0590) against `7488816f8` + this change (tests)
> **Verification:** code, build, tests, demo, manual check missing
> **Summary:** How the 3D render pipeline works inside: the multi-view loop of `RenderPipeline`, the ordered passes of `ForwardRenderPipeline`, how render items are collected, sorted and drawn, the render targets, the GPU states set and restored, the order of one frame, and the boundary with the camera and view system.
> **Code:** `CasaEngine/Framework/Rendering/` (`RenderPipeline.cs`, `ForwardRenderPipeline.cs`, `IRenderPipeline3D.cs`, `ColorPipelinePlanner.cs`, `HdrTargetEviction.cs`, `LightingContext.cs`, `WorldLightCollector.cs`, `RenderContext.cs`, `RenderFrame.cs`, `RenderFrameFactory.cs`, `RenderStats.cs`, `GraphicsStateGuard.cs`, `GraphicsStateSnapshot.cs`, `IPostTonemapRenderer.cs`, `ISceneDepthQueryRenderer.cs`, `Draw/`, `PostProcess/`, `Shadows/`), `CasaEngine/Framework/Rendering/Environment/` (`ColorPipelineSettings.cs`, `ColorPipelineMode.cs`, `TonemapOperator.cs`, `AntiAliasingMode.cs`), `CasaEngine/Framework/Application/Components/` (`StaticMeshRendererComponent.cs`, `SkinnedMeshRendererComponent.cs`), `CasaEngine/Framework/Application/CasaEngineGame.cs`, `CasaEngine/Framework/Scene/Entities/Components/LightComponent.cs`, `CasaEngine/Content/Shaders/`

This page describes what the code contains. The usage is in [the engine guide](../engine/render-pipeline.md). The views, surfaces, presenters and the render target pool that surround the pipeline are described in [the cameras and views architecture](cameras-and-views.md); this page names them and does not repeat them. There is no OpenSpec spec for this system.

## Solutions and projects

- `CasaEngine.MonoGame.sln` holds the runtime. All the pipeline code is in the `CasaEngine` project (`CasaEngine/CasaEngine.csproj`), namespace `CasaEngine.Framework.Rendering` and its sub-namespaces `.Draw`, `.PostProcess`, `.Shadows`, `.Environment`.
- The pass shaders are `.fx` files under `CasaEngine/Content/Shaders/` (`ShadowDepth.fx`, `SceneDepth.fx`, `Tonemap.fx`, `Bloom.fx`, `Fxaa.fx`, `Ssao.fx`, `SkyCubemap.fx`, `LitForward.fx`, `LitPbr.fx`, `skinEffect.fx`). `BuiltInShaderCatalog` (`CasaEngine/Framework/Rendering/Shaders/BuiltInShaderCatalog.cs`) lists them with their content names. `CasaEngine.Shaders` (`CasaEngine.Shaders/CasaEngine.Shaders.csproj`) carries the `mgfxc` shader compiler files.
- `CasaEngine.Editor.MonoGame.sln` holds the editor, which does not contain pipeline code: it only supplies its own view pipeline (`CasaEngine.Editor/Runtime/Rendering/OverlayViewPipeline.cs`) and the world details panel that edits the settings.
- Tests: `CasaEngine.Tests/Rendering/`. Demos: `CasaEngine.Demos` (`StaticShadowValidationDemo`, `ColorPipelineDemo`, `PbrMaterialDemo`, `SplitScreenDemo`).

## Runtime and editor boundary

- Runtime (`CasaEngine`): everything on this page, including the settings types (`ShadowSettings`, `ColorPipelineSettings`) and their `Load`. Their JSON is written by `WorldEnvironmentJsonWriter`, in `CasaEngine.EditorServices`.
- Editor and tooling: `CasaEngine.Editor/Controls/EntityDetailsPanel.cs` builds the rows of the "Environment" and "Directional Shadows (V1)" categories; `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs` writes the `LightComponent` and the shadow flags of the mesh components; `CasaEngine.EditorServices/EditorAssetJsonSerializer.cs` writes the shadow flags of a material.
- The line: the runtime reads the settings and never depends on an editor type. An editor view that wants the scene and the interface in one pass (`OverlayViewPipeline`) implements `IViewRenderPipeline` only; it does not implement `IScenePhaseViewPipeline`, so the pipeline treats it as a view that renders its interface with the scene (see "Update and render order").

## Dependencies

Found by reading the code and by `rg`; CodeGraph and Serena were not used for this page, so a dependency absent from this list is not proved absent.

- Depends on:
  - MonoGame (`GraphicsDevice`, `RenderTarget2D`, `Effect`, `SpriteBatch`).
  - The view system (S03): `RenderView`, `IViewRenderPipeline`, `IScenePhaseViewPipeline`, `DefaultViewPipeline`, `RenderTargetPool`, `IUICompositionService`, `GraphicsStateGuard`, `IViewPresenter`. See [cameras-and-views.md](cameras-and-views.md).
  - The environment (S11): `EnvironmentResolver`, `ResolvedEnvironmentSettings`, `SkyCubemapRenderer`, `IblCache`, `IblCubeGenerator`.
  - Materials and shaders (S12): `MaterialBase`, `CompiledMaterial`, `RenderQueue`, `ShaderWrapper`, `ShaderBindCache`, `RenderShaderSelector`, `ForwardLightBinder`.
  - Meshes (S13): `StaticModelMesh`, `SubMesh`, `StaticMeshRendererComponent`, `SkinnedMeshRendererComponent`.
  - The frozen frame and screen feedback features: `FrameCapturePlanner`, `FrameRetention` (`FrozenFrames/`), `ScreenFeedbackPass` (`ScreenFeedback/`), both called by `RenderPipeline.Render`.
  - The world: `World.Draw` (frustum query and submission), `EnvironmentSettings`, `Entity`, `SceneComponent`.
- Depended on by: `CasaEngineGame` (creates the pipeline and calls `Render`), the renderers that build a `RenderContext`, the demos, the tests, and the editor (through the `RenderView` and the pipeline interfaces).

```mermaid
flowchart LR
    G[CasaEngineGame] --> RP[RenderPipeline]
    RP --> VP[IViewRenderPipeline / DefaultViewPipeline]
    VP --> SR[StaticMeshRendererComponent]
    VP --> KR[SkinnedMeshRendererComponent]
    SR --> FP[ForwardRenderPipeline]
    FP --> P[ShadowPass, SceneDepthPass, SkyPass, OpaquePass, TransparentPass]
    VP --> TQ[ViewTransparentQueue]
    RP --> PP[BloomRenderer, SsaoRenderer, FxaaRenderer, Tonemap]
    RP --> LP[WorldLightCollector, LightingContext]
```

## Responsibilities

| Type | Duty |
|---|---|
| `RenderPipeline` (`RenderPipeline.cs`) | The loop over the views of a frame: ordering, throttling, surface and clear, the frame data of the view, the call to the view pipeline, the HDR path, the post-processing, the presenter. Owns the HDR, bloom, FXAA, scene depth and SSAO targets and their eviction. |
| `ForwardRenderPipeline` (`ForwardRenderPipeline.cs`) | An ordered list of `RenderPass`: shadow, scene depth, sky, opaque, transparent. Runs them over a sorted `RenderItem` list. One instance per `StaticMeshRendererComponent`. |
| `RenderPass`, `RenderPassType` (`Draw/RenderPass.cs`) | Base of a pass; the shared `DrawItem` (shader resolve, states, material bind, draw). |
| `OpaquePass`, `TransparentPass` (`Draw/OpaqueAndTransparentPasses.cs`) | Draw the queues below and from `RenderQueue.Transparent`. |
| `ShadowPass` (`Draw/ShadowPass.cs`) | Renders the casters into one directional shadow atlas; builds the light matrix (orthographic or perspective). |
| `SceneDepthPass` (`Draw/SceneDepthPass.cs`) | Writes the view depth of the opaque and alpha-tested items into the pre-pass target of the view, when active. |
| `SkyPass` (`Draw/SkyPass.cs`) | Delegates to `SkyCubemapRenderer.Draw` (S11), unless `RenderContext.SkipSky`. |
| `RenderItem`, `SortKeyGenerator`, `RenderItemOrder` (`Draw/`) | The draw unit, the 64-bit state key, and the deterministic ordering (first-appearance ids and submission index as tie-break). |
| `RenderStateCache` (`Draw/RenderStateCache.cs`) | Skips a state change when the same state object is already applied; resets each flush. |
| `ViewTransparentQueue`, `RenderSubmissionOrder` (`Draw/ViewTransparentQueue.cs`) | One transparent list per view for the static and the skinned meshes together, sorted by view depth. |
| `ColorPipelinePlanner` (`ColorPipelinePlanner.cs`) | Pure decision: does the view use the HDR target, and where does the tonemap write. |
| `HdrTargetEviction` (`HdrTargetEviction.cs`) | Pure rule: a tracked target key is released after more than four renders without use. |
| `BloomRenderer`, `SsaoRenderer`, `FxaaRenderer`, `SceneDepthPrepass` (`PostProcess/`) | The post-processing draws and the host of the scene depth target. |
| `LightingContext`, `WorldLightCollector` | The per-view light arrays (8 directional, 8 point, 8 spot), the candidates behind them, the choice of the lights of a layer mask, and their collection from the world. |
| `RenderContext`, `RenderFrame`, `RenderFrameFactory`, `RenderStats` | The per-flush data bundle, the camera data of one view, its factory, the per-view counters. |
| `SceneCaptureService`, `SceneCapturePass`, `SceneCapture`, `SceneCaptureDescription`, `SceneCaptureCamera` (`Captures/`) | The images of the scene a visual effect asks for ([ADR-0568](../decisions/0568-an-effect-captures-the-scene-and-the-view-as-named-images.md)): the requests, which view decides, the targets; the drawing of the chosen entities. |
| `IIsolatedSubmissions` (`Captures/`) | A renderer that sets its pending submissions aside while an image is drawn, then takes them back. |
| `GraphicsStateGuard`, `GraphicsStateSnapshot` | Capture and restore the device state (S03). |

## Entry points

- Creation: `CasaEngineGame.Initialize` builds `new RenderPipeline(GraphicsDevice, renderers, SpriteBatch)` with the ordered renderer list `ViewBackgroundRendererComponent`, `MeshRendererComponent`, `SkinnedMeshRendererComponent`, `SpriteRendererComponent`, `ParticleRendererComponent`, `Line3dRendererComponent`, `LensFlareRendererComponent`, `Renderer2DComponent`, then sets `BeforeViewRender`, `Retention` and `ScreenFeedback`.
- Effects: `CasaEngineGame.Initialize`, once the content root is set, loads `Tonemap`, `Bloom`, `Fxaa`, `Ssao` and `IblConvolution` and gives them to `SetTonemapEffect`, `SetBloomEffect`, `SetFxaaEffect`, `SetSsaoEffect`, `SetIblConvolutionEffect`. `TryReloadBuiltInShader` replaces one of them on a hot reload. `StaticMeshRendererComponent.LoadContent` loads `ShadowDepth`, `SceneDepth` and `SkyCubemap` and gives them to its `ForwardRenderPipeline` (`SetShadowShader`, `SetSceneDepthShader`, `SetSkyRenderer`).
- Per frame: `CasaEngineGame.Draw` calls `_renderPipeline.Render(views, elapsedSeconds)` when the `ViewManager` has views, after `ClearVirtualResolutionBands`.
- Debug overlay: `RenderPipeline.DebugOverlay` is assigned by `CasaEngineGame` once the font system exists.
- Disposal: `CasaEngineGame.Dispose(bool)` calls `RenderPipeline.Dispose`.

## Lifecycles

- **`RenderPipeline`.** Created once. Its `_renderIndex` increases at each `Render`. It keeps one scene target per view size (`Color` with `PreserveContents`, see "Memory and ownership"), the shader wrappers, a `BloomRenderer`, a `FxaaRenderer`, a `SsaoRenderer`, a `SceneDepthPrepass`, an `IblCache` and the dictionary of last-use render indices. `Dispose` releases the scene targets, the IBL cache and the IBL generator.
- **`ForwardRenderPipeline`.** Created in the field initialiser of `StaticMeshRendererComponent`; the constructor adds the five passes in order. The shaders arrive at `LoadContent`.
- **Per flush.** `StaticMeshRendererComponent.Flush` resets its `RenderStateCache` and `ShaderBindCache`, builds a `RenderContext`, copies the frame's shadow settings into its own `ForwardShadowResources.Settings`, clears the resources, builds and sorts the `RenderItem` list, runs the pipeline, then (with a view queue) hands the transparent items to the queue and clears its mesh list.
- **Per view.** `ViewTransparentQueue` is cleared before the renderers flush, filled during the static and skinned flushes, drawn once at the slot of the sprites, cleared in `finally`.
- **Scene depth pre-pass.** `RenderHdrView` acquires its target (`BeginSceneDepth` then `SceneDepthPrepass.Activate`), the renderers draw into it, and `Deactivate` plus `RenderTargetPool.Release` run in the `finally` of `RenderHdrView`.

## Update and render order

One frame, in `CasaEngineGame.Draw`: the components with a `DrawOrder` below `MeshComponent` draw, then `RenderPipeline.Render`, then `AfterRenderPipeline`, then the other components (the order of the game loop is in [cameras-and-views.md](cameras-and-views.md)). The pipeline itself is not driven by a scheduler: its order is the order of the calls below, and the renderer order is the order of the list given to its constructor.

`RenderPipeline.Render(views, deltaSeconds)`:

1. `_renderIndex++`. The IBL requests of the previous frame run (`IblCache.Flush`), with no view target bound.
2. For each distinct world of the views: `DrawWorldUIToTextures`, `DrawTileMapSurfacesToTextures`.
3. The initial render target is captured.
4. The views are ordered: enabled and presented render-target views first, then back-buffer views; the ones this render draws are chosen (`ShouldRenderThisFrame`). `SceneCaptureService.Serve` then takes the requested images of a scene that are due, before any view ([ADR-0568](../decisions/0568-an-effect-captures-the-scene-and-the-view-as-named-images.md)): chosen entities drawn into a pooled target by the renderers of the views, with their pending submissions set aside. An image whose drawing or requester fails is given up with one error; the views are drawn all the same.
5. For each view that is due (`ShouldRenderThisFrame`, decided once for the whole render, before the scene captures): `ApplyResolutionScale`; the `FrameCapturePlanner` plan (does the view go through the shared scene target, is it retained, is it a screen feedback target); the `ColorPipelinePlanner` plan; a `GraphicsStateGuard`; the target bound (the pooled HDR target, else the scene or retained target, else the surface of the view); `EnvironmentResolver.Resolve(view)` (with `LinearColorActive` set when the HDR target is used); `WorldLightCollector.Collect`; `RenderStats.Reset`; the clear; the `RenderFrame`; `BeforeViewRender`; then the view pipeline.
6. After the view pipeline: the screen feedback pass, the copy of the scene target to the initial target, the frozen frame bookkeeping, the restoration of the initial target for a render-target view, the debug overlay, the presenter, the `OnDemand` flag, and the guard restores the state.
7. After all views: `ReleaseUnusedHdrTargets`, then the initial target and the full back-buffer viewport are restored.

Inside the view pipeline, the legacy path calls `IViewRenderPipeline.RenderView`; the HDR path calls `RenderHdrView`, which calls `IScenePhaseViewPipeline.RenderScene` when the view pipeline separates the scene from the interface (`SupportsScenePhase`), and `RenderView` otherwise.

```mermaid
flowchart TD
    A[World.Draw: frustum query, items queued in renderers] --> B[Flush ViewBackgroundRenderer]
    B --> C[Flush StaticMeshRenderer]
    C --> C1[build RenderItem list, sort]
    C1 --> C2[ForwardRenderPipeline.Render]
    C2 --> S1[ShadowPass]
    S1 --> CB[PostShadowPassCallback: skinned casters]
    CB --> S2[SceneDepthPass]
    S2 --> S3[SkyPass]
    S3 --> S4[OpaquePass]
    S4 --> S5[TransparentPass: skipped when a view queue exists]
    S5 --> C3[transparent items go to ViewTransparentQueue]
    C3 --> D[Flush SkinnedMeshRenderer]
    D --> E1[SpriteRenderer.FlushOpaque: opaque and cut-out sprites]
    E1 --> E[ViewTransparentQueue.Draw: static and skinned, farthest first]
    E --> E2[SpriteRenderer.FlushFrom: the other sprites]
    E2 --> F[Flush particles, 3D lines]
    F --> G[Flush lens flare, Renderer2D]
    G --> H[UI composition]
```

What fixes the order:

- The pass order is the order of `_passes` in `ForwardRenderPipeline`, filled by its constructor: shadow, scene depth, sky, opaque, transparent. `AddPass` appends and `InsertPass` inserts before the first pass of a type.
- `PostShadowPassCallback` runs right after the pass of type `RenderPassType.ShadowPass`. `SkinnedMeshRendererComponent` registers its `DrawShadowCasters` there.
- The renderer order is the list given to the `RenderPipeline` constructor. `DefaultViewPipeline.FlushRenderers` flushes in that order; the transparent queue is drawn at the slot of the first `SpriteRendererComponent` that follows the last static or skinned mesh renderer (`DrawTransparentMeshesAmongSprites`, [ADR-0570](../decisions/0570-opaque-sprites-are-drawn-before-translucent-meshes.md)), or right after the last mesh renderer (`lastMeshRenderer`) when there is none. There, `FlushOpaque` draws the sorted sprite queue up to its cut, `ViewTransparentQueue.Draw` merges the meshes with the run of translucent entries that starts there and ends at `GetSharedRunEnd` ([ADR-0571](../decisions/0571-blended-sprites-and-translucent-meshes-share-one-order.md)), and `FlushFrom` draws the rest. Both lists are already sorted by the same order: the merge asks `IsDrawnBefore` for each step and draws the sprites by runs (`FlushRun`). In a view in two resolutions (ADR-0333) the opaque entries are drawn already and the run skips them. The particle renderer that follows the sprites takes part ([ADR-0590](../decisions/0590-a-particle-effect-is-sorted-as-one-object-among-translucent-ones.md)): `PrepareGroups` sorts its groups (one per component or public `Submit`) and uploads the quads of the view once, `ViewTransparentQueue` adds one entry per group, and `DrawGroups` draws the ranges in place. The groups after the last mesh and the last sprite of the run are left to the `Flush` of the particle renderer, at its own slot. A view with no transparent mesh and no particle flushes its sprites in one call.
- In the HDR path (`LinearColorActive`), the renderers that implement `IPostTonemapRenderer` (`LensFlareRendererComponent`, `Renderer2DComponent`) are skipped in the scene phase and flushed by `RenderPipeline.FlushPostTonemapRenderers` after the tonemap, before the UI. A renderer that implements `ISceneDepthQueryRenderer` (the lens flare) is called at its slot in the scene phase, while the scene depth is still bound.
- Within one pass, the draw order is the sorted `RenderItem` order (see "Data flows").

The pipeline marks steps for the frame recorder of the debug tools ([debug-tools.md](debug-tools.md), "Frame steps"): `clear`, `world`, `scene` (with `shadows` inside), `ssao`, `bloom`, `tonemap`, `fxaa`, `ui` and `present`.

Paths that draw or flush outside the order above:

- the off-screen world UI and tile map passes (step 2);
- `IblCache.Flush` and `IblCubeGenerator`, before any view;
- the `BeforeViewRender` hook (physics debug and lens flare preparation in `CasaEngineGame`), before the view pipeline;
- `SkinnedMeshRendererComponent.DrawShadowCasters`, called from the callback after the static shadow pass and again at the start of the skinned flush; the scene depth of the skinned meshes, written at the start of their flush;
- `ViewTransparentQueue.Draw`, which draws the transparent items of every renderer at one point, outside any pass;
- the frozen frame retention and the screen feedback pass, which copy or filter the finished image;
- the debug overlay and the presenter, after the view pipeline, with `SpriteBatch`.

The sky is drawn by `SkyPass` inside the static mesh flush, and `StaticMeshRendererComponent.Flush` has no early return for an empty mesh list, so the sky and the shadow pass run for a view with no static mesh. The skinned flush returns early when it has no mesh.

## Data flows

**Mesh to draw call.** `World.Draw(frame)` queries the spatial index with the `BoundingFrustum` of `frame.ViewProjection` and calls `Entity.Draw`, which calls `StaticMeshRendererComponent.AddMesh` (a `MeshInfo` with the world matrix, the material, the shadow flags and a submission order). At `Flush`, for each `MeshInfo` and each `SubMesh` (or the whole mesh), a `RenderItem` is built: `Material` (override of the slot, else submesh material, else mesh material), `CompiledMaterial`, `EffectiveShaderId`, `Features` (`RenderFeatureResolver.ResolveForMesh`), `DistanceToCamera` (distance from the world translation to the camera), `SubmissionIndex`. `RenderItemOrder.GenerateKey` builds the sort key. The list is sorted with `RenderItemOrder.Comparison` (key, then submission index). Each pass reads the sorted list.

**Sort key.** `SortKeyGenerator.Generate` puts the queue in the top four bits (opaque 0, alpha test 1, transparent 2, overlay 3). For a queue below transparent, the next bits are shader hash, material id and mesh id: a state grouping with no depth. For transparent and overlay, 12 bits of reversed distance (tenths of a unit, clamped at 4095) come first, then the three state fields. `OpaquePass` stops at the first item whose queue is transparent or above; `TransparentPass` finds the first transparent key by binary search (`LowerBound` on `MinKeyFor`).

**Transparent draw.** When a view queue exists (the default view pipeline always gives one), `ForwardRenderPipeline.Render` is called with `deferTransparency` true and skips `TransparentPass`. After the passes, the flush adds each transparent or overlay item to the `ViewTransparentQueue` with its view-space depth (`GetViewDepth`, the Z of the draw centre in view space). The skinned renderer adds its own. `Draw` sorts the entries (non-overlay before overlay, then ascending view Z which puts the farthest first in a right-handed view, then submission order, item index, source order) and calls `DrawTransparent` on the owning renderer, which runs `TransparentPass.DrawTransparentItem`.

**Draw of an item.** `RenderPass.DrawItem`: `RenderShaderSelector.Resolve(item)`, `SetVertexBuffer` and `Indices`, `RenderStateCache.Apply` (blend, depth, rasteriser and sampler 0 from the compiled material, else the material, else the defaults), optional technique selection by the material, `ShaderBindCache.BindGlobals`, `Material.Bind`, the `ReceiveShadows` parameter, the property block, then `DrawIndexedPrimitives` once per shader pass (a submesh range, or the whole index buffer as triangles).

**Lights.** `WorldLightCollector.Collect` clears the view's `LightingContext` (`BeginCollection(cameraPosition, effective ambient)`) and visits every entity that is active in the world and visible in the hierarchy: its root component, its component list and its children recursively, calling `IRenderLightSource.AppendLights`. `LightComponent` is the implementation found. `LightingContext` keeps the first 8 directional lights and, for point and spot lights, the 8 best by score (intensity times colour weight divided by `1 + (distance / range)^2`). `RenderFrameFactory.From` puts the context in the `RenderFrame`; the renderers put it in the `RenderContext`; `ForwardLightBinder` binds it (S12).

**Lighting layers** ([ADR-0608](../decisions/0608-lighting-layers-choose-the-lights-of-a-model-and-a-model-can-replace-the-ambient.md)). The public arrays hold the lights of the default layer. Beside them the context keeps up to 64 candidates of each type in the order and with the scores of the collection. A renderer that draws an item of another mask asks `LightingContext.ForLayers`, which chooses the lights of that mask once per view, in a context taken from a pool that each collection gives back whole, and puts it in the `RenderContext` of that draw, before the technique is chosen. `ShaderBindCache` then sends the lights alone again when the chosen context changes, and three ambient constants when the `AmbientOverride` of the model does; a world that sets neither sends what it did before. `ShadowPass.TryCreateShadowLight` takes the first candidate that casts, and its rank is translated for each mask.

**Shadows.** `ShadowSettings` of the view (the environment override, else the world) → `RenderFrame.Shadows` → copied into `ForwardShadowResources.Settings` at each static flush → `ShadowPass`: `Clear`, return if disabled, `TryCreateShadowLight` (first directional light with `CastShadows`, then `CreateDirectionalShadowLight`: matrix, bias, linear depth), ensure the atlas, `AddVisibleLight`, bind the atlas, clear it to white, draw the casters (`EffectiveCastShadows`, queue below transparent) with `ShadowDepth.fx`, first the items of the view and then the off-screen casters (`RenderContext.ShadowCasterItems`) → the atlas and the light matrix reach the lit shaders through `ForwardLightBinder`.

**Off-screen casters.** After the frustum query, `World.Draw` asks `ShadowPass.TryCreateShadowLight` for the light of the view; if there is one, it queries the index with the volume of the map (widened with `DepthWarp.GetCullingBounds` when the depth warp is active) and calls `Entity.SubmitShadowCasters` on the entities the first query did not return. That walk visits the components `Draw` visits; only the mesh components submit, into lists of their own (`StaticMeshRendererComponent` as `ShadowCasterItems`, `SkinnedMeshRendererComponent` as shadow-only casters), which no colour, depth or transparent pass reads. The lists take no submission number and are emptied at the end of the view, or by `ClearSubmissions` when a flush throws. When the skinned renderer flushes before the static one, its casters stay in its own list and the `ViewTransparentQueue` only keeps the renderer as their source, until the static flush has drawn them ([ADR-0429](../decisions/0429-shadow-casters-are-queried-with-the-light-volume-and-kept-out-of-the-colour-passes.md)). The walk is internal: a game component cannot override it.

**Colour.** `ColorPipelineSettings` → `EnvironmentResolver` → `ResolvedEnvironmentSettings` (mode, tonemapper, exposure, bloom, anti-aliasing, SSAO, image colour) → `ColorPipelinePlanner.Plan` → `RenderHdrView`. The planner returns "no HDR target" for `Legacy`, for an empty view rectangle and for a view that keeps its colour buffer (`ClearColorBuffer` false). Otherwise the destination is `RetainedTarget` or `SceneRt` when the capture plan uses the shared scene target, else `InitialTarget` for a back-buffer surface and `ViewSurface` for the others. The HDR target is used only if the tonemap shader is loaded (`HasTonemapShader`, logged once when missing).

**Scene captures.** An effect gives a `SceneCaptureDescription` (its entities or its render group, a camera, a size) to `SceneCaptureService.Request` and holds the `SceneCapture` it returns, until `Release`. `Serve` runs once per render, before the views:

1. The view that decides is the active view of the world of the image, else its first drawn view. It gives the environment, the colour mode and, for the camera of the view, the eye and the projection, read in a `RenderFrame` of `RenderFrameFactory`, camera shake included. An image that uses this camera waits until that view is redrawn in this render.
2. An image is due when the render clock of the effect draws the step of its start, so it appears with the meshes that show it.
3. `SceneCapturePass` sets the submissions of the renderers aside (`IIsolatedSubmissions`), walks the chosen entities itself, flushes the renderers into a pooled target, restores the device state and gives the submissions back, also when the drawing throws. An opaque image gets an alpha of 1. A transparent one is drawn over black, then over white, and `CaptureCoverage.fx` turns the difference into a premultiplied image.
4. An image drawn once is kept until its release; one drawn at every render goes into the same target. The idle targets follow the rule of `HdrTargetEviction`, with counters of their own.

`StaticModelEffectDraw` reads the texture of the image at draw time and tells the effect shader whether it is linear and premultiplied. The texture is a `Color` target in display colours, or a floating-point one in linear light when the deciding view uses `LinearHdr`.

**HDR view (`RenderHdrView`).**

1. The scene depth pre-pass starts when SSAO is enabled, the view pipeline composes the interface afterwards and the projection is perspective (`M44` is 0).
2. The scene phase (`RenderScene`), or `RenderView` for a pipeline that does not separate the phases (one warning per pipeline type).
3. SSAO, then bloom, on the HDR target.
4. The destination is bound (`BindHdrDestination`) and the tonemap is drawn through `SpriteBatch` with `Tonemap.fx`; with FXAA (and the interface composed afterwards) the tonemap goes into a pooled `Color` target first and `FxaaRenderer` writes the destination.
5. The post-tonemap renderers are flushed with `DepthStencilState.None`, then the UI is composed.
6. In `finally`: the scene depth target and the HDR target go back to the pool.

The effects of each stage on the image are in [the colour pipeline guide](../engine/color-pipeline.md).

## Memory and ownership

- `RenderPipeline` owns `_pixel` (a 1 x 1 texture), the scene targets, the shader wrappers it was given, the three post-processing renderers, the `SceneDepthPrepass`, the `IblCache` and the IBL generator (disposed in `Dispose`).
- A scene target is a `Color` target with a `Depth24Stencil8` buffer and `PreserveContents`. `EnsureSceneRt` keeps one per view size in `_sceneTargets` and sets `_sceneRt` to the one of the view being drawn; once per `Render`, `ReleaseUnusedSceneTargets` disposes the sizes unused for more than four renders (`HdrTargetEviction.IsStale`).
- The HDR scene target, the bloom levels and partners, the FXAA target, the scene depth target and the SSAO targets come from `RenderTargetPool.Shared` and are released to it in `finally` blocks. Their keys (width, height, surface format, depth format) are stamped in `_hdrLastUsedRender`; once per `Render`, `HdrTargetEviction.Sweep` removes the keys unused for more than four renders and trims the free targets of that key from the pool. The sweep classifies a released key by its depth and surface format to pick the counter (`Depth24` means scene depth, a one-channel format without depth means SSAO, `Color` without depth means FXAA, other without depth means bloom, else HDR scene). The shadow atlas has the key of a scene depth target when its resolution equals the view size; a free atlas of that key would be counted as a scene depth disposal (comment in `ReleaseUnusedHdrTargets`). Apart from this sweep, every free target of the pool, whatever took it, is disposed after five seconds without use (`RenderTargetPool.ReleaseIdle`, called by `CasaEngineGame.Update`).
- `ShadowPass` owns the atlas reference: a `Single` (else `Color`) target with `Depth24`, acquired from `RenderTargetPool.Resolve(null)` or created directly, released to the pool when the resolution changes. `ShadowPass` has no `Dispose`.
- The static renderer owns its `ForwardRenderPipeline`, `RenderStateCache`, `ShaderBindCache`, `ForwardShadowResources`, its item list (`_renderItems`, cleared each flush) and its `RenderItemOrder` tables. `RenderItemOrder` and the sort use cached delegates and keep their dictionaries between frames.
- `ViewTransparentQueue` keeps its lists between frames and clears them.
- `LightingContext` arrays are fixed-size and reused by each `BeginCollection`.
- `RenderPipeline.Dispose` does not release `_pixel` or the `BlendState` objects created by `BloomRenderer` and `SsaoRenderer`; `ShadowPass` releases its atlas only on a resolution change. See [the review](../audits/retrodoc-review-render-pipeline.md), D10.

## Threading

No threading found in the pipeline code: no `Thread`, `Task`, `Parallel`, `lock` or `async` in `RenderPipeline.cs`, `ForwardRenderPipeline.cs`, `Draw/`, `PostProcess/`, `Shadows/`, `LightingContext.cs`, `WorldLightCollector.cs`, `HdrTargetEviction.cs` or `ColorPipelinePlanner.cs` (`rg`). Everything runs on the thread that calls `CasaEngineGame.Draw`.

## Events

There are no .NET events. The hooks are delegates and interfaces:

- `RenderPipeline.BeforeViewRender` (`Action<RenderView>`), set by `CasaEngineGame`.
- `ForwardRenderPipeline.PostShadowPassCallback` (`Action<RenderContext>`), set through `StaticMeshRendererComponent.RegisterPostShadowCallback` by `SkinnedMeshRendererComponent`.
- `IPostTonemapRenderer.FlushPostTonemap` and `ISceneDepthQueryRenderer.QuerySceneDepth`, called by the pipeline on the registered renderers.
- `IViewFlushableRenderer.Flush`, called per view by `DefaultViewPipeline`.

## Serialization

The pipeline writes nothing. It reads settings that live in the world:

- `shadows` object (read by `ShadowSettings.Load`, written by `WorldEnvironmentJsonWriter`), keys in [shadow-settings.md](../engine/shadow-settings.md).
- `color_pipeline` object (read by `ColorPipelineSettings.Load`, written by `WorldEnvironmentJsonWriter`), keys in [color-pipeline.md](../engine/color-pipeline.md).
- The light component keys (`light_type`, `color`, `specular_color`, `intensity`, `range`, `inner_cone_angle_degrees`, `outer_cone_angle_degrees`, `cast_shadows`, `lighting_layers`) read by `LightComponent.Load`, written by `EditorEntityJsonSerializer.SaveLightComponent`.
- The mesh component flags `cast_shadows` and `receive_shadows` (`PrimitiveComponent.Load`) and the material keys `queue`, `cast_shadows`, `receive_shadows` (`MaterialAssetJsonSerializer.Load`).

Both settings types normalise on assignment (a negative or non-finite value is replaced); their `Load` keeps the default of a wrong value and warns about a wrong or corrected one with the block and key ([ADR-0500](../decisions/0500-a-bad-value-in-a-data-file-is-named-refused-only-when-it-has-no-meaning.md)).

## Asset pipeline

- Shaders: `.fx` files compiled to the content pipeline output and loaded by content name (`BuiltInShaderCatalog`). The pipeline effects are loaded by `CasaEngineGame.Initialize` and `StaticMeshRendererComponent.LoadContent`; a hot reload goes through `CasaEngineGame` to `RenderPipeline.TryReloadBuiltInShader`, which handles the tonemap, bloom, FXAA, SSAO and IBL convolution effects.
- Materials and meshes reach the pipeline as `MaterialBase` and `StaticModelMesh` objects already loaded (S12, S13).
- Render targets are not assets: they are created and pooled at run time.

## Errors

- Missing effect: a view in `LinearHdr` without the tonemap effect is drawn by the legacy path (one warning, `[ColorPipeline]`). A missing bloom effect skips the bloom with one warning, a missing FXAA effect skips the filter (one warning), a missing SSAO effect skips the occlusion (one warning). `SceneDepthPass` and `ShadowPass` do nothing without their shader.
- Format refused by the device: the HDR target falls back (`HalfVector4`, `HdrBlendable`, `Color`), the scene depth target falls back (`Single`, `HalfSingle`, `HalfVector4`) and the SSAO targets (`Single`, `HalfSingle`); each fallback is logged as a warning, and when no format works the pre-pass or SSAO is switched off for good with one warning.
- Shadow atlas: `TryAcquireShadowMapAtlas` catches `ArgumentException`, `InvalidOperationException` and `NotSupportedException` and returns null. When neither format works, a warning gives the size, the image is drawn without shadows, and that size is not tried again (`ShadowPass._refusedResolutions`). `ShadowSettings.Resolution` is bounded below by 1 only. Which of these types MonoGame throws for an oversized map was not verified.
- Transparent depth: `ViewTransparentQueue.AddStatic` and `AddSkinned` leave out a mesh whose view depth is not finite, and warn once per mesh (mesh and material names, not the entity).
- Settings: see "Serialization".
- Programming errors: `SetTonemapEffect` and the other `Set...Effect` methods throw `ArgumentNullException` on a null effect. `BindHdrDestination` throws `InvalidOperationException` for a destination with no case.
- Exceptions of the frame are caught and logged by `CasaEngineGame.Draw` (see [cameras-and-views.md](cameras-and-views.md)).
- Statistics: `RenderStats.Reset` runs before the clear, so `ClearCpuMilliseconds` keeps the time of the clear. `TotalCpuMilliseconds` is added to and then overwritten. See [the review](../audits/retrodoc-review-render-pipeline.md), D7.
- Skinned shadow casters are written into the atlas at two places per view when a static renderer exists: the callback after the static shadow pass (`SkinnedMeshRendererComponent.LoadContent` registers it) and the start of the skinned `Flush` (`DrawShadowCasters`). The atlas is not cleared between the two, so the casters are drawn twice. The second draw happens only when the view also has a visible skinned mesh (`FlushForeground` returns first otherwise); the off-screen casters are then drawn twice too. See [the models review](../audits/retrodoc-review-models.md), D13.

## Extension points

- A new pass: derive `RenderPass`, give it a `RenderPassType`, add it with `ForwardRenderPipeline.AddPass` or `InsertPass`. The only `ForwardRenderPipeline` instance is a private field of `StaticMeshRendererComponent`, so no public member gives a game access to `AddPass`; the only public hook is `StaticMeshRendererComponent.RegisterPostShadowCallback`. It assigns `ForwardRenderPipeline.PostShadowPassCallback` instead of adding to it: a game that calls it replaces the callback of `SkinnedMeshRendererComponent`, and the skinned casters are then written only at the start of the skinned `Flush`, after the static opaque pass has read the atlas, so static meshes lose the shadows of skinned meshes silently. See [the review](../audits/retrodoc-review-render-pipeline.md), D16.
- A new effect pass of the colour pipeline: no extension point; the stages are called by name from `RenderHdrView`.
- A renderer that draws display-ready colours: implement `IPostTonemapRenderer` (the order of the renderer list fixes where it flushes). A renderer that must measure the scene depth: implement `ISceneDepthQueryRenderer`.
- A view pipeline: `IViewRenderPipeline`, plus `IScenePhaseViewPipeline` to take part in the HDR scene phase (see [cameras-and-views.md](cameras-and-views.md)).
- A light source: implement `IRenderLightSource.AppendLights`; `WorldLightCollector` visits scene components and the component list.
- `BeforeViewRender` for per-view work that must queue into the same flush.
- A built-in effect replaced at run time: `RenderPipeline.TryReloadBuiltInShader`.

## Performance constraints

Hot paths: `RenderPipeline.Render`, `StaticMeshRendererComponent.Flush`, the passes, `ViewTransparentQueue.Draw`, `WorldLightCollector.Collect`, the post-processing renderers.

Followed (AGENTS.md section 9.3, 9.4):

- The sort uses `List<T>.Sort` with cached delegates (`RenderItemOrder.Comparison`, the queue's `EntryComparison`), and reused tables and lists (`RenderItemOrder`, `_renderItems`, `LightingContext` arrays, `HdrTargetEviction` scratch lists).
- `OpaquePass`, `TransparentPass` and `SceneDepthPass` loop with `for`.
- `RenderStateCache` skips redundant state changes by reference.
- Targets come from a pool and are evicted by a pure rule.
- The post-processing renderers and `SceneDepthPrepass.BeginDraw` save and restore the states they change, and `SceneDepthPrepass` reuses an array for the binding (its comment: `GraphicsStateGuard` allocates one array per capture).

Broken or unchecked ([the review](../audits/retrodoc-review-render-pipeline.md)):

- `RenderPipeline.Render` chooses the worlds and the views with indexed loops (`IsFirstViewOfItsWorld`, `NextViewToRender`), without allocating; it still allocates the array of `GetRenderTargets`.
- `GraphicsStateGuard` reads the render targets at each capture; `RenderPipeline.Render` takes one per view and `ShadowPass.Execute` one per execution (see the S03 review, D14).
- The transparent sort key saturates at 409.5 units and measures from the origin of the mesh (D12), see "Patterns in use" for the second sort.
- The primitive count assumes a triangle list in four places (D14).

## Patterns in use

- **Ordered pass list.** `ForwardRenderPipeline._passes`, with `AddPass`, `InsertPass`, `RemovePass`.
- **Template method.** `RenderPass.Execute` is abstract and `DrawItem` is shared.
- **Pure planner.** `ColorPipelinePlanner`, `FrameCapturePlanner`, `HdrTargetEviction`: decisions with no GPU, tested without one.
- **Pooling and eviction.** `RenderTargetPool.Shared` and the idle-render rule.
- **State cache.** `RenderStateCache` (reference comparison), reset per flush.
- **State key sort.** `SortKeyGenerator` and `RenderItemOrder` (ADR-0125).
- **RAII state guard.** `GraphicsStateGuard`.
- **Settings objects with normalising properties.** `ShadowSettings`, `ColorPipelineSettings`.
- **Dead code.** `IRenderPipeline3D` has one implementation and is used as a type nowhere; `ForwardRenderPipeline.Initialize` is empty and never called; `RenderPassType.DepthPrePass` and `OverlayPass` have no pass; `RenderPipeline.ValidateStatePerView` (debug builds) is never set (D11).
- **Duplicates listed by the review**, stated as facts ([the review](../audits/retrodoc-review-render-pipeline.md)):
  - X1: five classes save and restore the GPU state by hand next to `GraphicsStateGuard` (`BloomRenderer`, `SsaoRenderer`, `FxaaRenderer`, `SceneDepthPrepass`, `ViewTransparentQueue`).
  - X2: the submission of a `RenderItem` is written three times (`RenderPass.DrawItem`, `ShadowPass.DrawShadowCaster`, `SceneDepthPass.DrawItemDepth`).
  - X3: taking a pooled target with a counter and a last-use stamp is written five times (`AcquireHdrTarget`, `AcquireSceneDepthTarget`, `AcquireSsaoTarget`, `AcquireFxaaTarget`, `BloomRenderer.AcquireTarget`).
  - X4: `SetTonemapEffect`, `SetBloomEffect`, `SetFxaaEffect` and `SetSsaoEffect` have the same body.
  - X5: two sorts order the transparent items: the key of `SortKeyGenerator` (read by `TransparentPass.Execute`, used when the renderer is flushed without a view queue) and `ViewTransparentQueue` (view depth of the draw centre); they can give different orders for the same scene.
  - X6: the scored insertion of point and spot lights is written twice in `LightingContext`.
  - X7: the light direction and up vector are built twice in `ShadowPass`.
  - Candidate C1: `ShadowSettings` and `ColorPipelineSettings` read and normalise their values on the same template.
- Two statements of the code that the comments contradict: `RenderPassType.OpaquePass` is documented as front-to-back while `SortKeyGenerator` does not encode depth for opaque items (D11). The comments "Fully implemented in Phase 5" (`LightingContext`) and "Null until Phase 5" (`RenderContext.Lighting`) are stale phase markers: the code is complete and `StaticMeshRendererComponent.Flush` replaces a null lighting by `DefaultLighting`.

## Related ADRs

- [ADR-0102](../decisions/0102-shadow-settings-mode-colour-filter-fade-and-depth-range.md): the shadow settings.
- [ADR-0104](../decisions/0104-a-world-selects-its-colour-pipeline-through-color-pipeline-settings.md): a world selects its colour pipeline.
- [ADR-0105](../decisions/0105-the-linear-hdr-pipeline-renders-the-scene-into-a-pooled-hdr-target-and-tonemaps-before-the-ui.md): the HDR target and the tonemap before the interface.
- [ADR-0106](../decisions/0106-display-colours-are-decoded-to-linear-light-for-a-view-that-really-renders-through-the-hdr-target.md): which views decode colours.
- [ADR-0107](../decisions/0107-screen-sprites-and-text-are-flushed-after-the-tonemapping-in-the-linear-pipeline.md): post-tonemap renderers.
- [ADR-0108](../decisions/0108-bloom-is-a-threshold-and-blur-chain-added-to-the-hdr-scene-before-the-tonemapping.md): bloom.
- [ADR-0110](../decisions/0110-image-based-lighting-is-generated-on-the-gpu-and-the-specular-part-is-a-roughness-atlas.md): image-based lighting generation.
- [ADR-0113](../decisions/0113-pbr-scope-extends-to-clear-coat-screen-space-ambient-occlusion-and-fxaa.md) and [ADR-0114](../decisions/0114-fxaa-filters-the-tonemapped-scene-before-the-post-tonemap-renderers-and-the-interface.md): FXAA and where it sits.
- [ADR-0116](../decisions/0116-a-scene-depth-pre-pass-feeds-screen-space-ambient-occlusion.md): the scene depth pre-pass and SSAO.
- [ADR-0125](../decisions/0125-the-static-mesh-draw-order-is-fully-deterministic.md): the deterministic draw order.
- [ADR-0155](../decisions/0155-the-directional-shadow-can-be-projected-in-perspective-from-a-virtual-light.md): the perspective shadow map.
- [ADR-0156](../decisions/0156-the-colour-pipeline-gains-brightness-contrast-and-colour-offset-settings.md): image colour settings.
- [ADR-0262](../decisions/0262-the-lens-flare-is-occluded-by-an-occlusion-query.md): the scene depth query of the lens flare.
- [ADR-0429](../decisions/0429-shadow-casters-are-queried-with-the-light-volume-and-kept-out-of-the-colour-passes.md): the shadow casters outside the camera frustum.

The review of this system is [retrodoc-review-render-pipeline.md](../audits/retrodoc-review-render-pipeline.md).
