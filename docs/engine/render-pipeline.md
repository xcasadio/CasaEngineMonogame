# Render pipeline

> **Status:** Implemented
> **Verified against:** `19ac21338`; the off-screen shadow casters and their demo capture against `6f76fd28f`; a transparent mesh with a non-finite depth against `92650ce04` + this change; the warning of a refused shadow map against `cc174c6e2` + this change; one scene target per view size against `626088161` + this change; the removal of instanced rendering against `f98e3e462` + this change; the captured images against `ec91b32e2`; the order of the sprites and the translucent meshes against `0a3fd64d9`; the child entities of a caster against `f2d00d581` + this change (tests); the shared order of the translucent sprites and meshes (ADR-0571) against `866f948c3`; the shared order of the particle effects (ADR-0590) against `7488816f8` + this change (tests); the idle release of the pooled targets (ADR-0630) against `009047c74` + this change (tests)
> **Verification:** code, build, tests, demo, manual check missing
> **Summary:** What the 3D render pipeline draws for a view and in which order: the passes (shadow, scene depth, sky, opaque, transparent), the draw order inside them, the lights, the shadow and colour settings a game controls, the per-view statistics, and the limits.
> **Code:** `CasaEngine/Framework/Rendering/RenderPipeline.cs`, `ForwardRenderPipeline.cs`, `Draw/` (`RenderPass.cs`, `OpaqueAndTransparentPasses.cs`, `ShadowPass.cs`, `SceneDepthPass.cs`, `SkyPass.cs`, `SortKeyGenerator.cs`, `RenderItemOrder.cs`, `ViewTransparentQueue.cs`), `LightingContext.cs`, `WorldLightCollector.cs`, `RenderStats.cs`, `Shadows/ShadowSettings.cs`, `Environment/ColorPipelineSettings.cs`, `CasaEngine/Framework/Scene/Entities/Components/LightComponent.cs`, `CasaEngine/Framework/Application/Components/StaticMeshRendererComponent.cs`

## Objective

A view of a world is drawn once per frame by the render pipeline. This page tells a game maker what is drawn, in which order, and what can be set: the lights, the shadows, the render queue of a material, the colour pipeline and the statistics of a view. How the pipeline works inside is in [the architecture document](../architecture/render-pipeline.md). Where the picture goes (back buffer, texture, split screen) is the camera and view system, in [cameras-and-views.md](cameras-and-views.md). There is no OpenSpec spec for this system.

## Concepts

- **Render pipeline.** `RenderPipeline` (`CasaEngine/Framework/Rendering/RenderPipeline.cs`) walks the views of the game each frame. For each view it prepares the target, clears it, draws the world through the view pipeline and presents the result.
- **Pass.** `ForwardRenderPipeline` (`CasaEngine/Framework/Rendering/ForwardRenderPipeline.cs`) runs five passes over the 3D meshes of a view, in this order:

  | Pass | Draws | When |
  |---|---|---|
  | `ShadowPass` | The shadow casters into the shadow map | Shadows enabled for the view and a directional light with `CastShadows` |
  | `SceneDepthPass` | The view depth of the opaque meshes | Only when SSAO is active for the view |
  | `SkyPass` | The sky of the environment | The environment has a drawable sky and no picture was drawn behind the view |
  | `OpaquePass` | The opaque and alpha-tested meshes | Always |
  | `TransparentPass` | The transparent and overlay meshes | Not used by the default view pipeline: its transparent meshes are drawn later (see "Visible lifecycle") |

- **Render item.** One mesh part with its material and world matrix (`RenderItem`). The static mesh renderer builds the list of a view and sorts it.
- **Render queue.** `RenderQueue` (`CasaEngine/Framework/Materials/Runtime/MaterialBase.cs`): `Opaque` (2000), `AlphaTest` (2500), `Transparent` (3000), `Overlay` (4000). A material has one; the default is `Opaque`.
- **Lights.** `LightComponent` gives directional, point and spot lights. A view uses at most 8 of each kind (`LightingContext`).
- **Shadow settings.** `ShadowSettings` of the world (the `shadows` object): one shadow map of one directional light per view. See [shadow-settings.md](shadow-settings.md).
- **Colour pipeline.** `ColorPipelineSettings` of the world (the `color_pipeline` object): `Legacy` (default) or `LinearHdr` with tonemapping, bloom, FXAA and SSAO. See [color-pipeline.md](color-pipeline.md).
- **Render statistics.** `RenderStats` of a view (`view.RenderStats`): draw calls, binds, state changes, items and timings of the last frame. `DebugOverlay` shows them.

## Features

- A fixed pass order per view, the same for every mesh renderer: shadow, scene depth, sky, opaque, then transparent.
- A deterministic draw order (ADR-0125): items are grouped by state, ties keep their submission order.
- Transparent meshes of the static and the skinned renderers are drawn together, farthest first by view depth, after the opaque and cut-out sprites and before the blended ones.
- Up to 8 directional, 8 point and 8 spot lights per view. Point and spot lights that do not fit are ranked by intensity, colour and distance, and the weakest are dropped; directional lights beyond the eighth, in collection order, are dropped.
- One directional shadow map per view, in orthographic or perspective projection, with a soft edge filter and a fade. The shadows of skinned meshes go into the same map.
- An optional linear HDR colour pipeline with tonemapping, bloom, FXAA and SSAO.
- Per-view statistics and an optional on-screen overlay.
- Several views per frame; render-texture views are drawn before back-buffer views.
- Images of chosen entities, taken for the visual effects that ask for them before the views are drawn (see [Captured images](visual-effects.md#captured-images)).
- A view can be redrawn every frame, only on request or at a limited rate (`ViewUpdateMode`, see [cameras-and-views.md](cameras-and-views.md)).

## Prerequisites

- A world with a view and a camera (the runtime game creates the default view; see [cameras-and-views.md](cameras-and-views.md)).
- Lights are `LightComponent` entities. No light means an unlit-by-lights scene: the lighting of the view is empty (world ambient only) and the renderer does not invent lights.
- Mesh components (`StaticModelComponent`, `SkinnedMeshComponent`) and materials: see [materials-workflow.md](materials-workflow.md) and [skinned-mesh-animation.md](skinned-mesh-animation.md).
- The effects of the pipeline (`Tonemap`, `Bloom`, `Fxaa`, `Ssao`, `ShadowDepth`, `SceneDepth`) are loaded by the game (`CasaEngineGame`) and the static mesh renderer. A game built on `CasaEngineGame` has them. A pipeline used without them (tests, tools) skips the matching stage: a `LinearHdr` view without the tonemap effect is drawn by the legacy path, with one warning.

## Configuration

What a game or a world file sets, and where it is described:

| What | Where | Detail |
|---|---|---|
| Shadow map | `shadows` object of the world | [shadow-settings.md](shadow-settings.md) |
| Colour pipeline, tonemapper, exposure, bloom, FXAA, SSAO | `color_pipeline` object of the world | [color-pipeline.md](color-pipeline.md) |
| Which light casts | `cast_shadows` of a `LightComponent` (default `false`) | [light-component.md](light-component.md) |
| Which mesh casts or receives | `cast_shadows` and `receive_shadows` of a mesh component and of a material (default `true`); the effective flag is the "and" of both | [light-component.md](light-component.md) |
| When a material is drawn | `queue` of a material: `Opaque`, `AlphaTest`, `Transparent`, `Overlay` | `MaterialAssetJsonSerializer.Load` |
| Per view | `Enabled`, `UpdateMode`, `ResolutionScale`, `ClearColorBuffer`, `ClearDepthBuffer`, `ShowDebugOverlay`, `EnvironmentOverride` of the `RenderView` | [cameras-and-views.md](cameras-and-views.md) |

A shadow appears only when the world has `Shadows.Enabled`, a directional light has `CastShadows`, the caster mesh and its material allow casting, and the receiver mesh and its material allow receiving (`StaticShadowValidationDemo`, class comment).

## Required components

- `LightComponent` (a scene component) for each light. It is the only light source type found: `WorldLightCollector` visits `IRenderLightSource` implementations, and `LightComponent` is the only one in the engine.
- A mesh component on an entity for each drawn mesh.
- A `CameraComponent` for the view. Not part of this system.

`WorldLightCollector` skips an entity that is not active in the world or is hidden in its hierarchy: its lights and those of its children are not used (ADR-0256, comment in the code).

## Visible lifecycle

What one frame does for a view, in order (details in [the architecture document](../architecture/render-pipeline.md)):

1. The view is drawn only if it is enabled, shown, and due (`RealTime` every frame, `OnDemand` when invalidated, `Throttled` at its rate).
2. The target is bound and cleared with the clear colour of the view (the solid background colour of the environment replaces it when the background mode is a solid colour).
3. The lights of the world are collected for the view.
4. The renderers flush in a fixed order: the picture behind the view, the static meshes, the skinned meshes, the sprites, the particles, the 3D lines, the lens flare, the 2D screen renderer. The static mesh flush runs the passes: shadow, scene depth, sky, opaque.
5. The transparent meshes of both mesh renderers are drawn once, sorted farthest first, inside the flush of the sprites: after the opaque and cut-out sprites ([ADR-0570](../decisions/0570-opaque-sprites-are-drawn-before-translucent-meshes.md)), in one order with the translucent sprites that follow them ([ADR-0571](../decisions/0571-blended-sprites-and-translucent-meshes-share-one-order.md)). Each particle system, trail and beam takes part in that order as one object ([ADR-0590](../decisions/0590-a-particle-effect-is-sorted-as-one-object-among-translucent-ones.md)). The order is the sort key, then `draw_order`, then the distance in the view; a mesh has the default key and the order 0, an effect the default key. Without a sprite renderer after the mesh renderers, they are drawn right after the last mesh renderer. Items of the `Overlay` queue come after all the `Transparent` ones and after these sprites and effects. The effects nearer than all these meshes and sprites are drawn by the particle renderer, after the last sprite.
6. In `LinearHdr`, the scene is tonemapped (after SSAO and bloom), then the lens flare and the 2D screen renderer are drawn on the tonemapped image, then the interface. In `Legacy` all renderers are drawn in the target in the list order.
7. The interface is composed, then the debug overlay (if asked) and the presenter.

The sky is drawn inside the static mesh flush: a view with no static mesh still gets its sky and shadow pass.

## C# usage

Namespaces: `CasaEngine.Framework.Rendering`, `CasaEngine.Framework.Rendering.Shadows`, `CasaEngine.Framework.Rendering.Environment`, `CasaEngine.Framework.Scene.Entities.Components`. The snippets come from the demos and compile with them.

A directional light that casts shadows (from `AddDirectionalLight` in `CasaEngine.Demos/DemoSceneLightRig.cs`):

```csharp
var entity = new Entity { Name = entityName };
entity.RootComponent = new LightComponent
{
    Type = LightType.Directional,
    LocalOrientation = CreateOrientationFromForward(direction),
    Color = diffuseColor,
    SpecularColor = specularColor,
    Intensity = intensity,
    CastShadows = castShadows,
};

world.AddEntity(entity);
```

World shadow settings (from `ConfigureSceneLighting` in `CasaEngine.Demos/Demos/StaticShadowValidationDemo.cs`):

```csharp
environmentSettings.Shadows.Enabled = true;
environmentSettings.Shadows.Resolution = 2048;
environmentSettings.Shadows.DepthBias = 0.001f;
environmentSettings.Shadows.NormalBias = 0.002f;
environmentSettings.Shadows.MaxDistance = 48.0f;
environmentSettings.MarkDirty();
```

The colour pipeline of a world (condensed from `ApplyColorPipelineHarness` in `CasaEngine.Demos/DemosGame.cs`):

```csharp
var settings = world.EnvironmentSettings;
settings.ColorPipeline.Mode = ColorPipelineMode.LinearHdr;
settings.ColorPipeline.Tonemapper = TonemapOperator.AcesApprox;
settings.ColorPipeline.Exposure = 1.0f;
settings.MarkDirty();
```

A transparent material (from `CasaEngine.Demos/Demos/ColorPipelineDemo.cs`, the glass sphere):

```csharp
new LitPbrMaterial
{
    Name = "GlassSphere",
    BaseColor = new Color(255, 255, 255, 64),
    Metallic = 0.0f,
    Roughness = 0.05f,
    Queue = RenderQueue.Transparent,
    BlendState = BlendState.AlphaBlend,
    DepthStencilState = DepthStencilState.DepthRead,
}
```

A view that shows its statistics (from `CasaEngine.Demos/Demos/SplitScreenDemo.cs`; the overlay needs the game font system, which `CasaEngineGame` sets up):

```csharp
new RenderView(world, cam1, new BackBufferSurface(rects[0]))
{
    Name = "View 1 (stats heavy)",
    ClearColor = Color.CornflowerBlue,
    ShowDebugOverlay = true,
}
```

A game cannot add its own pass: the `ForwardRenderPipeline` instance is private to `StaticMeshRendererComponent`. The only public hook is `StaticMeshRendererComponent.RegisterPostShadowCallback`, which the skinned mesh renderer uses. It assigns the callback instead of adding to it: a second call replaces the one the skinned mesh renderer registered, and the static meshes then stop receiving the shadows of the skinned meshes (see [the review](../audits/retrodoc-review-render-pipeline.md), D16).

## Verified examples

Run on 2026-12-23 from a copy of the built demo output (no rebuild), on the machine of the author's workspace, 1024 x 768 window:

- `Static shadow validation demo`: ran and captured. The three columns match the demo description. Measurement pixels: with `CASAENGINE_SHADOW_DEMO_VALIDATION=1`, a shadowed receiver pixel read (64, 64, 64) and a lit one (223, 215, 198); with `CASAENGINE_SHADOW_DEMO_MODE=MultiplyLitColor` and `CASAENGINE_SHADOW_DEMO_COLOR=0.25,0.26,0.27` the shadowed pixel read (56, 56, 53).
- `Colour pipeline demo` with `CASAENGINE_DEMO_COLOR_PIPELINE=LinearHdr` and `CASAENGINE_DEMO_BLOOM=1`: ran and captured.
- `Split-screen demo (2 views)`: ran and captured; each view shows its own overlay.
- Tests (`dotnet test --no-build`, classes of the system: sort key, render item, draw order, transparent queue, eviction, planner, settings, shadow pass matrices, lighting context, stats, scene phase pipeline, scene depth, SSAO, FXAA, tonemap, GPU tests): 400 passed, 0 failed (302 and 98 in two runs).

The snippets above were read from the demos that ran; they were not compiled separately.

![The static shadow validation demo: three columns with a shadow on the receiver in the left one only, and in front a ground shadowed by a box out of view.](../images/engine/render-pipeline-static-shadow.png)

Left: the caster shadows the plate and the cube. Centre: `ReceiveShadows` off on the receivers, no shadow. Right: `CastShadows` off on the caster, no shadow. Front: the shadow on the ground is cast by a box above the view, which the camera does not see (ADR-0429).

![The colour pipeline demo in LinearHdr with bloom: a grey ramp, three lit spheres and an emissive plane with a glow.](../images/engine/render-pipeline-linear-hdr-bloom.png)

The grey ramp, three lit spheres and the emissive plane with its glow (bloom). The screen text of the demo is not visible in this capture.

![The split-screen demo: two views, each with its own statistics overlay.](../images/engine/render-pipeline-split-screen-stats.png)

Two views of one world. The overlay of the left view reads `Draws: 9`, `O: 6`, `T: 3`; that of the right view reads `Draws: 9`, `O: 8`, `T: 1`.

## Editor integration

- The world details panel (`CasaEngine.Editor/Controls/EntityDetailsPanel.cs`) has a category "Environment" with the colour pipeline rows ("Color Pipeline", "Tonemapper", "Exposure", "Bloom", "Bloom Threshold", "Bloom Intensity", "Bloom Radius", "Anti-Aliasing", "SSAO", "SSAO Radius", "SSAO Intensity", "SSAO Bias") and a category "Directional Shadows (V1)" with the shadow rows. Not every setting has a row (the image colour settings and the perspective shadow settings do not): see [color-pipeline.md](color-pipeline.md) and [shadow-settings.md](shadow-settings.md).
- `LightComponent` carries `DisplayName("Light")`; the editor adds components through its "Add Component" dialog (`EntityDetailsPanel`).
- The statistics overlay has no editor control found in `CasaEngine.Editor` (`rg` on `ShowDebugOverlay`).
- There is no editor guide for this system. The editor views draw through `OverlayViewPipeline`, which renders the interface with the scene; it gets neither FXAA nor SSAO (see [color-pipeline.md](color-pipeline.md)).

## Constraints

- The pass order is fixed. The renderer order is fixed by `CasaEngineGame`.
- A view that keeps the previous content of its colour buffer (`ClearColorBuffer` false), or has an empty rectangle, never uses the HDR target.
- Lights: 8 directional, 8 point and 8 spot per view and per mask of [lighting layers](light-component.md#lighting-layers); a world that sets no layer has one mask. At most 64 candidates of each type are kept for a view, and past them a warning is logged once when a mask other than the default one is used. A point or spot light of `Range` 0, a light of `Intensity` 0, or a spot of outer angle 0 is not collected.
- One shadow-casting light per view: the first collected directional light with `CastShadows`, whatever its lighting layers. Only the models it reaches receive the shadow; every model casts it.
- Shadow map resolution is a free integer bounded below by 1; the pipeline does not bound it above.
- Opaque and alpha-tested items are grouped by state, not sorted by depth.
- A transparent mesh whose view-space depth is not finite is left out of the image, with one warning that names the mesh and its material.
- The `queue` of a material decides the pass and the shadow casting: casters of the `Transparent` and `Overlay` queues are never drawn into the shadow map.
- A transparent mesh part is sorted by the view depth of its draw centre.
- The pipeline copies the shadow settings of the view (environment override first, then the world) at each flush.

## Limitations

- Shadows: one directional light and one map per view. The `CastShadows` flag of a point or spot light is stored and has no effect: no shadow map is built for them. See [the review](../audits/retrodoc-review-render-pipeline.md), D9.
- If the shadow map cannot be created (no format works), a warning gives the size, the image is drawn without shadows, and that size is not tried again; an oversized `Resolution` leads there.
- Shadow casters outside the camera frustum: when the shadows of the view are active and a directional light casts them, `World.Draw` queries the spatial index a second time with the volume of the shadow map and draws what the camera missed into the shadow map only (static and skinned meshes; ADR-0429). An entity is found by the box the index stores for its root entity, which covers its child entities ([ADR-0575](../decisions/0575-a-root-entity-is-drawn-when-the-bounds-of-its-child-entities-are-in-view.md)). The limit: a component that submits a mesh from its own `Draw` casts no shadow from outside the frustum, only the mesh components do.
- The `Resolution`, bias and colour values of `shadows` and `color_pipeline` are corrected silently when out of range (a negative bias becomes 0, a negative exposure becomes 0); a mode or projection name that does not exist makes the loading throw, with no key name in the message. See D6.
- `TotalCpuMilliseconds` of a view is added to and then overwritten in its `RenderStats`. See D7. `DrawCalls` counts one per drawn item, not one per shader pass.
- `ForwardRenderPipeline.Initialize` is empty and never called; the interface `IRenderPipeline3D` has one implementation and is not used as a type; the pass types `DepthPrePass` and `OverlayPass` have no pass. The documentation comment of `OpaquePass` says front to back, and the draw order is by state. See D11.
- The transparent sort key of `SortKeyGenerator` saturates beyond 409.5 units and measures from the origin of the mesh. It is used only by `TransparentPass.Execute`, which the default view pipeline does not run (it defers transparents to the view queue, which sorts by view depth). See D12.
- Two rules decide whether an item is transparent: `ShadowPass` reads `Material.Queue`, the other passes read the queue of the compiled material when there is one. See D13.
- The primitive count of a draw is the index count divided by 3: only triangle lists draw correctly. See D14.
- Resources: `RenderPipeline.Dispose` does not release its scene target, its 1 x 1 texture or the blend states of bloom and SSAO. See D10.
- The comments "Fully implemented in Phase 5" (`LightingContext`) and "Null until Phase 5" (`RenderContext.Lighting`) are old phase markers; the code is complete.
- Not verified by a run: the effect of a throttled view on the eviction of its HDR target (`HdrTargetEviction.MaxIdleRenders` is counted in renders, not in time). `manual check missing`.
- The shared order of the transparent meshes and the translucent sprites sorts whole objects: two that cross each other are not split. It stops at the first sprite that is not translucent or ignores depth (a film, a veil, a blended tile, a blended free quad, a blended direct `DrawSprite` without the flag): the sprites after it are drawn after the meshes. The whole view is concerned: when such an entry is the first after the opaque sprites, no sprite is sorted with the meshes. An opaque sprite sorted after a film covers the transparent meshes. A translucent sprite sorted before an opaque sprite of a larger key is drawn before the meshes. See [ADR-0570](../decisions/0570-opaque-sprites-are-drawn-before-translucent-meshes.md) and [ADR-0571](../decisions/0571-blended-sprites-and-translucent-meshes-share-one-order.md).
- An effect is wholly in front of a translucent object or wholly behind it: the middle of what it draws decides. Its `draw_order` forces the choice (see [particles.md](particles.md#order-among-the-translucent-objects)).
- A film and a veil cover what is drawn before them. An effect in front of a film is seen when no translucent object is nearer than the effect; otherwise it is drawn before the film, as a transparent mesh is.
- The 3D lines are drawn after that order. A translucent object writes no depth, so a line behind it is drawn over it.
- Sprites, particles and 3D lines are not part of the passes above: they flush after the mesh renderers and are described elsewhere ([sprites.md](sprites.md)).

## Performance

- The cost of a view grows with its items (one draw per item and shader pass), its lights (up to 24 slots) and each optional stage. The HDR target takes 8 bytes per pixel plus a depth-stencil buffer, created once per view size; the stages (bloom, FXAA, SSAO) add targets and full-rectangle draws, with numbers in [color-pipeline.md](color-pipeline.md).
- An image captured by an effect costs one more drawing of its entities, two with a transparent background, once or at every render ([ADR-0568](../decisions/0568-an-effect-captures-the-scene-and-the-view-as-named-images.md)). Its target comes from the pool and is freed after more than four renders without use.
- A render target given back to the pool, after a resize for instance, is disposed once nobody took it for five seconds ([ADR-0630](../decisions/0630-idle-render-targets-and-old-generated-skies-are-freed.md)).
- The shadow map costs `Resolution` x `Resolution` texels (`Single`, with a 24-bit depth buffer) and one draw of every caster per view and frame. The soft edge costs `FilterTaps` map reads per shadowed pixel ([shadow-settings.md](shadow-settings.md)).
- Measure with `RenderStats` (`DrawCalls`, `EffectBinds`, `TextureBinds`, `StateChanges`, `OpaqueItems`, `TransparentItems` and the CPU times) through the overlay.
- Per-frame allocations in the code of the pipeline: `RenderPipeline` reads the current render targets into a new array each call. The rest of the draw path reuses its lists.
- Cheap settings: lower the shadow `Resolution`, keep `FilterRadius` at 0, keep the colour pipeline in `Legacy`, set `CastShadows` to false on meshes and materials that need no shadow, lower the number of lights near a mesh.

## Common errors

- A shadow does not appear: check, in order, `Shadows.Enabled` of the world, `CastShadows` on a directional light (default `false`), `CastShadows` of the caster and its material, `ReceiveShadows` of the receiver and its material, and that the caster is not in the `Transparent` or `Overlay` queue.
- A material set to an unknown `queue` name keeps the `Opaque` queue: `MaterialAssetJsonSerializer.Load` ignores a value that `Enum.TryParse` cannot read, with no message.
- The `LinearHdr` mode has no effect on one view: its `ClearColorBuffer` is false, its rectangle is empty, or the tonemap effect is not loaded (one warning).
- A transparent mesh with a transform that is not finite is not drawn; the rest of the view is, and one warning per mesh names the mesh and its material.
- A world file with an unknown `mode` (shadows or colour pipeline) or `projection` name loads with the default value and a warning ([ADR-0500](../decisions/0500-a-bad-value-in-a-data-file-is-named-refused-only-when-it-has-no-meaning.md)).

## Links

- Architecture: [render-pipeline.md](../architecture/render-pipeline.md).
- Review of the system: [retrodoc-review-render-pipeline.md](../audits/retrodoc-review-render-pipeline.md).
- Views and cameras: [cameras-and-views.md](cameras-and-views.md), [rendering-2d-3d-spaces.md](rendering-2d-3d-spaces.md).
- Colour pipeline: [color-pipeline.md](color-pipeline.md), [pbr-rendering.md](pbr-rendering.md).
- Shadows and lights: [shadow-settings.md](shadow-settings.md), [light-component.md](light-component.md), [lit-ambient-and-ambient-source.md](lit-ambient-and-ambient-source.md).
- Environment and sky: [environment-system-v1.md](environment-system-v1.md).
- Statistics checklist: [render-stats-demo-workflow.md](render-stats-demo-workflow.md).
- Frozen frame and screen feedback: [frozen-frame.md](frozen-frame.md), [screen-feedback-pass.md](screen-feedback-pass.md).
- ADR: [ADR-0105](../decisions/0105-the-linear-hdr-pipeline-renders-the-scene-into-a-pooled-hdr-target-and-tonemaps-before-the-ui.md), [ADR-0116](../decisions/0116-a-scene-depth-pre-pass-feeds-screen-space-ambient-occlusion.md), [ADR-0125](../decisions/0125-the-static-mesh-draw-order-is-fully-deterministic.md), [ADR-0102](../decisions/0102-shadow-settings-mode-colour-filter-fade-and-depth-range.md).
