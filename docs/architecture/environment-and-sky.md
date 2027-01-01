# Environment and sky architecture

> **Status:** Implemented
> **Verified against:** `82f80707d`; the linear flags of the environment cubemaps against `df701394f` + this change; the missing panorama warning against `ccf3a9964` + this change; the settings loading warnings against `679b60b7f` + this change; the device states after the sky gradient against `0eaf560ef` + this change; the names of the moved writers against `b265840c3` (code); the limit of the generated skies (ADR-0630) against `1b89d2647` + this change (tests)
> **Verification:** code, build, tests, demo, manual check missing
> **Summary:** How the environment block of a world becomes per-view resolved data, sky cubes, image-based-lighting textures and a background draw: the types that own each step, the cache, the order inside a frame, the GPU states, and the boundary with the render pipeline and the shaders.
> **Code:** `CasaEngine/Framework/Rendering/Environment/` (`EnvironmentResolver`, `ResolvedEnvironmentCache`, `WorldEnvironmentSettings`, `EnvironmentAsset`, `EnvironmentAssetLookup`, `AcquiredAssetHandleCache`, `GeneratedAssetHandleCache`, `PanoramaEnvironmentGenerator`, `ProceduralSkyEnvironmentGenerator`, `PhysicalAtmosphereEnvironmentGenerator`, `ReflectionProbeResolver`, `ReflectionProbeSelector`, `IblCache`, `IblCubeGenerator`, `BrdfLookupTable`, `EnvironmentShaderBinder`, `SkyCubemapRenderer`), `CasaEngine/Framework/Rendering/` (`SkyBackgroundViewPipeline`, `SkySettings`, `ProceduralSkyCubeFactory`, `OpenGlSeamlessCubeMaps`, `LensFlareLayout`, `LensFlareOcclusion`, `RenderPipeline`, `ForwardRenderPipeline`, `DefaultViewPipeline`), `CasaEngine/Framework/Rendering/Draw/SkyPass.cs`, `CasaEngine/Framework/Application/Components/` (`LensFlareRendererComponent`, `StaticMeshRendererComponent`), `CasaEngine/Content/Shaders/` (`SkyCubemap.fx`, `IblConvolution.fx`, `LegacySkyCube.fx`)

This page describes the internals. What a game sets is in [the engine guide](../engine/environment-and-sky.md); the lens flare is also described in [lens-flare-component.md](../engine/lens-flare-component.md). Defects named D1 to D17 and duplicates named X1 to X7 come from [the review](../audits/retrodoc-review-environment-and-sky.md). The render pipeline (S10) and the materials and shaders (S12) are separate systems: this page names their entry points where they touch the environment and does not describe them.

## Solutions and projects

- `CasaEngine` (runtime library, in `CasaEngine.MonoGame.sln` and `CasaEngine.Editor.MonoGame.sln`): everything in the Code line. The shaders are built with the engine content: `CasaEngine/Content/Content.mgcb` lists `SkyCubemap.fx`, `IblConvolution.fx` and `LegacySkyCube.fx`. `BuiltInShaderCatalog` (`CasaEngine/Framework/Rendering/Shaders/`) names `SkyCubemap`, `IblConvolution` and `DebugPrimitiveColor` as runtime shaders; `LegacySkyCube` is not in that catalog.
- `CasaEngine.Editor`: the world inspector category (`Controls/EntityDetailsPanel.cs`, `AddWorldEnvironmentCategory`) and the preview override (`Runtime/Rendering/Environment/PreviewEnvironmentFactory.cs`).
- `CasaEngine.EditorServices`: the world writer (`EditorEntityJsonSerializer.cs`) calls `WorldEnvironmentJsonWriter.Save` (`Rendering/WorldEnvironmentJsonWriter.cs`) and writes the lens flare component (`SaveLensFlareComponent`).
- `CasaEngine.Demos`: `EnvironmentShowcaseDemo`, `LensFlareDemo`, `MaterialDemo`, `ColorPipelineDemo` use the system.
- `CasaEngine.Tests`: the tests of the system are in `CasaEngine.Tests/Rendering/` and `CasaEngine.Tests/Graphics/OpenGlSeamlessCubeMapsGpuTests.cs`.

## Runtime and editor boundary

The environment, its resolution, the cubes, the IBL and the sky drawing are all in the runtime project (`CasaEngine`). The editor only edits `WorldEnvironmentSettings` through the inspector (each edit: setter, then `MarkDirty()`, as one history entry in `ApplyWorldEnvironmentChange`) and gives preview views an override built in the editor project. The world is written by the editor services, not by the runtime: `EditorEntityJsonSerializer` calls `WorldEnvironmentJsonWriter.Save` of `CasaEngine.EditorServices` for the environment block. There is no runtime save of an environment.

## Dependencies

```mermaid
flowchart LR
    World["World.EnvironmentSettings (WorldEnvironmentSettings)"] --> Resolver["EnvironmentResolver.Resolve"]
    View["RenderView.EnvironmentOverride"] --> Resolver
    Asset[".environment (EnvironmentAsset)"] --> Resolver
    Resolver --> Cache["ResolvedEnvironmentCache (per view)"]
    Resolver --> Gen["Panorama / Procedural / PhysicalAtmosphere generators"]
    Resolver --> Probes["ReflectionProbeResolver"]
    Gen --> Handles["GeneratedAssetHandleCache / AssetContentManager"]
    Cache --> Frame["RenderFrame.Environment"]
    Frame --> Sky["SkyPass + SkyCubemapRenderer"]
    Frame --> Binder["EnvironmentShaderBinder"]
    Binder --> Ibl["IblCache"]
    Ibl --> IblGen["IblCubeGenerator (IblConvolution.fx)"]
```

- The system depends on: the world and views (`World`, `RenderView`), the asset content manager and catalog (`AssetContentManager`, `AssetCatalog`, `AssetHandle<T>`), MonoGame (`TextureCube`, `Effect`, `SpriteBatch`, `OcclusionQuery`), `StbImageSharp` (panorama decoding), Newtonsoft JSON (`JObject`), and the colour pipeline (`ColorSpace.Decode`, `ColorPipelineSettings`, `ShadowSettings`).
- What depends on it: the render pipeline resolves the environment for each view and owns the `IblCache` (`RenderPipeline`); the static mesh renderer owns the sky renderer; the material binders call `EnvironmentShaderBinder.Bind`; `WorldLightCollector.Collect` takes the ambient colour of the lighting context from `ResolvedEnvironmentSettings.EffectiveAmbientColor`; the editor and the demos set the settings.
- Ownership of the neighbouring types: `ColorPipelineSettings`, `TonemapOperator`, `ColorPipelineMode` and `AntiAliasingMode` are in the `Environment/` folder but belong to the colour pipeline of the render pipeline (S10); `ShadowSettings` is a field of `WorldEnvironmentSettings` and is serialized with it, but belongs to the shadow system (S10). `WorldEnvironmentSettings.ColorPipeline` and `.Shadows` are read by `RenderPipeline.Render` before the environment is resolved.
- Reading limits: the call graph of this page comes from reading the code and from text searches. CodeGraph and Serena were not run for it, so a missing caller in this page is not a proof of absence.

## Responsibilities

| Type | Duty |
|---|---|
| `WorldEnvironmentSettings` | The world's mutable settings; JSON `Load` (written by `WorldEnvironmentJsonWriter` of the editor services); a version counter and a dirty flag that only `MarkDirty()` changes. |
| `EnvironmentAsset`, `EnvironmentAssetJsonSerializer`, `EnvironmentAssetLoader` | The reusable `.environment` asset and its loader (`CasaEngine/Framework/Assets/Loaders/EnvironmentAssetLoader.cs`). |
| `ProceduralSkySettings`, `PhysicalAtmosphereSettings` and their `...JsonSerializer` (internal) | Sky parameters and their keys. |
| `EnvironmentResolver` | Merges override or world, asset and legacy fallbacks into a `ResolvedEnvironmentSettings`; asks the generators for cubes; stores the result in the view cache. |
| `ResolvedEnvironmentCache` (internal, one per `RenderView`) | Decides whether a stored result is still valid. |
| `EnvironmentAssetLookup`, `AcquiredAssetHandleCache<T>` | Loads an `EnvironmentAsset` or a `TextureCube` from the catalog and keeps one handle per id and per content manager. |
| `PanoramaEnvironmentGenerator`, `ProceduralSkyEnvironmentGenerator`, `PhysicalAtmosphereEnvironmentGenerator` (internal) | Build a `Vector4` cube on the CPU; the id of the generated cube is derived from the inputs. |
| `GeneratedAssetHandleCache<T>` | One handle per generated id per content manager; failed ids are remembered. |
| `ReflectionProbe`, `ReflectionProbeCollection`, `ReflectionProbeSelector`, `ReflectionProbeResolver` | Probe data, selection of the two heaviest probes by distance to the camera, resolution of their cubes. |
| `ResolvedEnvironmentSettings` | The per-view read-only result, also carrying the colour pipeline values read by S10. |
| `EnvironmentShaderBinder` | Binds the environment, probe and IBL values and textures on a shader; registers an IBL request when the textures are missing. |
| `IblCache`, `IblCubeGenerator`, `BrdfLookupTable` | Request queue and storage of the irradiance cube, the specular atlas and the BRDF table; GPU convolution (`IblConvolution.fx`); CPU integration of the BRDF table. |
| `SkyPass`, `SkyCubemapRenderer`, `SkyCubemap.fx` | Draw the background cube. `SkyPass` is a pass of S10; the renderer and the shader are this system's. |
| `SkySettings`, `ProceduralSkyCubeFactory`, `SkyBackgroundViewPipeline` | A second, code-only sky: gradient settings, a CPU reflection cube, and a view pipeline that draws a gradient and a sun sprite. |
| `LensFlareComponent`, `LensFlareElement`, `LensFlareLayout`, `LensFlareOcclusion`, `LensFlareRendererComponent` | The lens flare (see [lens-flare-component.md](../engine/lens-flare-component.md)). |
| `EnvironmentLightingResolver` | Public static helper that clears a `LightingContext` and sets its ambient colour from a resolved environment. No code of the repository calls it (text search in `CasaEngine`, `CasaEngine.Editor`, `CasaEngine.Demos`, `CasaEngine.Tests`). D16 in [the review](../audits/retrodoc-review-environment-and-sky.md). |
| `OpenGlSeamlessCubeMaps` | Enables `GL_TEXTURE_CUBE_MAP_SEAMLESS` through `opengl32.dll` calls. |

The probes have a model, a selector and a resolver but no owner of their serialization: `World.ReflectionProbes` is a `ReflectionProbeCollection` filled by code only, not read or written by `World.Load` or the editor serializers, and its `Version` is read by nothing (D9).

## Entry points

- `World.Load` (`CasaEngine/Framework/Scene/World/World.cs`): `EnvironmentSettings.ResetToDefaults()`, then `EnvironmentSettings.Load` if the `environment` key is an object.
- `CasaEngineGame.Initialize`: calls `OpenGlSeamlessCubeMaps.Enable()` first, creates `LensFlareRendererComponent`, creates the renderers and the `RenderPipeline` with the renderer list (video background, static meshes, skinned meshes, sprites, particles, 3D lines, lens flares, 2D), and sets `RenderPipeline.BeforeViewRender` to call `LensFlareRendererComponent.BeginView`. Later, `CasaEngineGame` gives the pipeline the `IblConvolution` effect (`SetIblConvolutionEffect`).
- `StaticMeshRendererComponent.LoadContent`: loads `SkyCubemap`, creates a `SkyCubemapRenderer`, gives it to `ForwardRenderPipeline.SetSkyRenderer`. A hot reload of that effect creates a new `SkyCubemapRenderer` (`TryReloadBuiltInShader`); it then disposes the previous sky effect, the one `Game.Content` loaded, and does not release the previous renderer (D6 of [the review of the models](../audits/retrodoc-review-models.md)).
- `RenderPipeline.Render`: flushes the IBL cache, then for each view calls `EnvironmentResolver.Resolve(view)`.
- `EnvironmentShaderBinder.Bind` and `BindImageBasedLighting`: called from the material binding path (`ShaderBindCache` and the shader binders of S12).
- `LensFlareComponent.OnEnable` / `OnDisable`: register with `LensFlareRendererComponent`.
- `SkyBackgroundViewPipeline`: set as `RenderView.Pipeline` by game code (only `MaterialDemo` does it outside tests).

## Lifecycles

- **`WorldEnvironmentSettings`**: one instance per `World` for the life of the world. It is changed in place; `ResetToDefaults()` and `Load()` do not change `Version`, and `ResetToDefaults()` clears `IsDirty` (D3). `MarkDirty()` sets `IsDirty` and increments `Version`; `MarkClean()` clears `IsDirty` only. `Clone()` and `CopyFrom()` copy the values; `CopyFrom()` calls `MarkDirty()` or `MarkClean()` after the source's flag.
- **`ResolvedEnvironmentCache`** (one per `RenderView`, created with it): `TryGet` returns the stored value when a value exists, the source (override or world) is not dirty, the override presence, the settings instances and their versions (world and override) and the view clear colour are the same as at `Store` time. The reference test exists because "versions alone do not tell two settings apart" (a comment of `ResolvedEnvironmentCache`). `Store` increments `CacheVersion`.
- **`EnvironmentResolver.Resolve`**: a hit returns the cached value, with the probe blend recomputed whenever the world has probes or the cached value has probe cubes (`WithReflectionProbes`). A miss builds the whole value, stores it and calls `source.MarkClean()`. The `LinearColorActive` flag is not part of the stored value: `RenderPipeline` sets it afterwards on its own copy for a view that really renders through the HDR target.
- **Generated cubes**: created at the first `Resolve` of a view that needs them (inside the frame), held through `GeneratedAssetHandleCache` until `GeneratedSkies.Trim` frees it ([ADR-0630](../decisions/0630-idle-render-targets-and-old-generated-skies-are-freed.md)). A cube that is disposed externally is rebuilt at the next `Acquire`.
- **`IblCache`**: created in the `RenderPipeline` constructor, disposed by `RenderPipeline.Dispose`. An entry is created at the first request for a source cube; it is generated at the next `Flush` and released when its source is disposed (checked at each `Flush`) or when the cache is disposed. A failed generation marks the entry failed forever.
- **`IblCubeGenerator`**: created by `RenderPipeline.SetIblConvolutionEffect` (at start and at each hot reload of the effect, replacing the previous one). It owns no GPU resource between two calls; `Dispose` does nothing.
- **`SkyCubemapRenderer`**: created with the static mesh renderer content, no `Dispose`; one per effect instance.
- **`SkyBackgroundViewPipeline`**: its `SpriteBatch`, gradient texture, optional linear gradient texture and sun texture are created at the first render and recreated when `Sky` is another instance (D7); `Dispose` releases them, and nothing calls it when the pipeline is dropped.
- **`LensFlareComponent`** and its renderer: see the lens flare guide.

## Update and render order

Order of one frame for a view, as far as it concerns this system (the full order is the render pipeline's):

```mermaid
sequenceDiagram
    participant RP as RenderPipeline.Render
    participant IC as IblCache
    participant ER as EnvironmentResolver
    participant VP as View pipeline
    participant FR as Renderers (flush order)
    RP->>IC: Flush(generator), before any view, no view target bound
    loop each view
        RP->>ER: Resolve(view) (cache hit or build)
        RP->>RP: LinearColorActive = true if the view draws through the HDR target
        RP->>RP: clear (SolidColor colour, else view clear colour)
        RP->>VP: RenderView or RenderScene
        opt SkyBackgroundViewPipeline
            VP->>VP: gradient quad, sun sprite
        end
        VP->>FR: video background, static meshes (SkyPass, then opaque, transparent), skinned, sprites, particles, 3D lines, [lens flare], 2D
        RP->>RP: SSAO, bloom, tonemap, then post-tonemap renderers (lens flare), then the interface
    end
```

- `RenderPipeline.Render` calls `_iblCache.Flush` first, so every IBL request made by binders during the previous frame is generated before any view target is bound (decision P9 of ADR-0110). `IblCache.ViewLoopActive` is false during the flush and true during the view loop; `GeneratedOutsideViewLoop` is meant for tests.
- Per view: resolve, then `LinearColorActive` set, clear, `BeforeViewRender` (calls `LensFlareRendererComponent.BeginView`), then the view pipeline.
- `SkyPass` is the third pass of `ForwardRenderPipeline` (shadow, scene depth, sky, opaque, transparent). It runs inside `StaticMeshRendererComponent.Flush`, so the sky is drawn when the static mesh renderer is flushed, after the video background renderer and before the skinned mesh, sprite, particle, line and 2D renderers.
- `SkyBackgroundViewPipeline.RenderView` and `RenderScene` draw the gradient and the sun, then call the wrapped pipeline. It runs before any renderer of the view. The two skies are independent: a world with a `Environment` background and a view with this pipeline would draw both, the cube over the gradient (X2; not run).
- Draws and flushes outside the order above: the IBL flush at the start of the frame (before the view loop); the lens flare, which in the linear pipeline is flushed after the tonemapping and, if it has `Occlusion`, issues its query at its normal slot in the renderer list (`ISceneDepthQueryRenderer.QuerySceneDepth` called by `DefaultViewPipeline.FlushRenderers`); the generation of cubes inside `Resolve`, which happens in the view loop.
- GPU state. `SkyCubemapRenderer.Draw` saves and restores blend, depth, rasterizer and sampler 0; it sets opaque, no depth, no culling and linear clamp. `IblCubeGenerator` saves and restores render targets, viewport, blend, depth, rasterizer and sampler 0 (`StateScope`) and runs with its own render target. `LensFlareRendererComponent` saves and restores the same states in `DrawRegistered` and `DrawQuerySquare`. `SkyBackgroundViewPipeline.DrawBackground` calls `SpriteBatch.Begin` with opaque then additive blend (`DrawSun`), no depth and no culling; it saves blend, depth, rasterizer and sampler 0 before them and puts them back after, by hand so that nothing is allocated.

## Data flows

1. **Settings to resolved value.** `EnvironmentResolver.Resolve(view)`: `source = view.EnvironmentOverride ?? view.World.EnvironmentSettings`; load the `EnvironmentAsset` of `source.EnvironmentAssetId` (`EnvironmentAssetLookup.TryLoadEnvironmentAsset`); pick the requested type (`source.Type` unless `None`, then the asset's); pick the procedural and atmosphere settings (cloned); pick the panorama id and its size; build the generated cubes asked by the type; pick the background cube (`source.BackgroundCubemap`, else the generated cube, else the catalog cube of the id) and the specular cube (same order; else the background cube); resolve the probe blend; compute the ambient colour (`ResolveAmbientColor`) and the intensities; decide the legacy flags; copy the colour pipeline values; build the struct; store it.
2. **Ambient colour combination.** `ResolveAmbientColor`: no asset, the source colour; an asset and a source colour equal to `LegacyAmbientColor`, the asset colour; otherwise the asset colour times the source colour divided per channel by `LegacyAmbientColor` (a zero channel of the legacy colour returns the source channel). This is the double source of X5.
3. **Cube generation.** Each generator makes a `Vector4` cube of `size` texels per face: for each of the six faces and each texel, a direction (`PanoramaEnvironmentGenerator.GetDirectionForFace`), then a colour (panorama: bilinear lookup in a latitude-longitude image, `GetPanoramaUv`; procedural: `EvaluateColor` zenith, horizon, ground with exponents; atmosphere: `EvaluateColor` with Rayleigh, Mie, sunset, ground, space and a sun disc). Its id is derived from the inputs, so the same inputs reuse the same cube; `GeneratedAssetHandleCache<T>.Acquire` builds on a miss, registers the cube in the content manager and keeps one handle. This build is repeated three times in the code (X3).
4. **Binding.** `EnvironmentShaderBinder.Bind` sets the ambient colour, the intensities, the flags, the cubes and the probe values on a shader. `BindImageBasedLighting` runs only for a shader that declares `HasIbl` (the PBR effect): `IblCache.TryGet(source cube, ...)` returns the irradiance cube, the atlas and the BRDF table if they exist; otherwise it registers a request, sets `HasIbl` to 0 and clears the slots. The probe atlases are requested the same way (`TryGetPrefilteredAtlas`, as non-linear sources).
5. **IBL generation.** `IblCache.Flush`: release entries of disposed sources; for each pending request, `Generate`: create the BRDF table once (`BrdfLookupTable.CreateTexture`, `Size` 64, `SampleCount` 1024, computed on the CPU), `GenerateIrradiance` (a cube of 32 texels per face, six passes of a full-screen quad into a `Vector4` render target, read back with `GetData` and written with `SetData`) and `GeneratePrefiltered` (a 512 by 1536 `Vector4` texture of six bands of 512 by 256, roughness `band / 5`, one render target and six viewports). The atlas is a 2D latitude-longitude texture because the OpenGL chain does not honour the level argument of `texCUBElod` (comment of `IblCubeGenerator`, ADR-0110). The generated textures hold linear light; a source flagged not linear is decoded by `pow(abs(c), 2.2)` in the shader.
6. **Background draw.** `SkyPass.Execute` skips the draw if `RenderContext.SkipSky`, if there is no renderer, or if `CanDraw` is false (`BackgroundMode` is not `Environment` or there is no background cube). `SkyCubemapRenderer.Draw` sets the effect parameters (`InverseViewProjection`, `EyePosition`, `EnvironmentCubeTexture`, `ColorPipelineIsLinear`, `EnvironmentCubeIsLinear`) and draws one quad with `DrawUserIndexedPrimitives`; the vertex shader puts it at clip depth 0.9999 and rebuilds the world direction per pixel; the pixel shader samples the cube and decodes it unless `EnvironmentCubeIsLinear`.
7. **Linear-light flags.** `ResolvedEnvironmentSettings.BackgroundCubemapIsLinear` and `SpecularEnvironmentCubemapIsLinear` are read by `SkyCubemapRenderer.Draw` and by `EnvironmentShaderBinder` (`EnvironmentCubeIsLinear`, and the `sourceIsLinear` argument of `IblCache.TryGet`). `EnvironmentResolver.Resolve` sets each flag true only when that cube is the one built from a `.hdr` panorama (`PanoramaEnvironmentGenerator.IsLinearPanorama`); a cube from an 8-bit image, a catalogue `.dds` or a generated sky stays display-encoded (ADR-0106).
8. **Sun conventions.** `SkySettings.SunDirection` (from the sun to the scene) is negated in `ProceduralSkyCubeFactory.EvaluateColorVector` and `SkyBackgroundViewPipeline.DrawSun`; `PhysicalAtmosphereSettings.SunDirection` (toward the sun) is used as it is in `PhysicalAtmosphereEnvironmentGenerator.EvaluateColor` (D12). The two are not connected to a `DirectionalLight`.

## Memory and ownership

- Held by one handle per id, for the life of the `AssetContentManager` for the catalog assets and until trimmed for the generated cubes ( `AcquiredAssetHandleCache<T>` and `GeneratedAssetHandleCache<T>`, both scoped by a `ConditionalWeakTable` on the manager). A procedural or atmosphere cube is given a new id for each distinct set of settings values. `CasaEngineGame.Draw` calls `GeneratedSkies.Trim` before drawing: beyond four procedural or atmosphere cubes, the least recently displayed ones not displayed since the previous trim are evicted and disposed; panorama cubes are kept and do not count in the four ([ADR-0630](../decisions/0630-idle-render-targets-and-old-generated-skies-are-freed.md)); `EnvironmentResolver` marks the cubes it hands out, and `ResolvedEnvironmentCache` resolves again when one of its cubes is disposed; an IBL entry follows its source, so the irradiance cube and 512 by 1536 atlas of an evicted cube are released at the next `IblCache.Flush`; those of a cube that stays are kept with it.
- `IblCache` owns the irradiance cubes, the atlases and the BRDF table. When a generation throws, `ReleaseEntry` frees what was assigned to the entry, but the result texture created before the failing call is not given back (D8).
- `ResolvedEnvironmentSettings` holds references to cubes and does not own them. It is a struct copied per view; the cache holds one copy.
- Allocation on the resolution path: a cache hit with no probe allocates nothing. A miss clones the procedural and atmosphere settings (two objects) and builds the struct. A cube build allocates a closure (procedural, atmosphere), a 16-byte array for the id, one `Vector4` array per face, then the cube (D5).
- `SkyBackgroundViewPipeline` creates a `SpriteBatch` and textures that only its `Dispose` releases (D7). `SkyCubemapRenderer` uses static vertex and index arrays and one effect, no per-frame allocation except what `foreach` over the effect passes does (not verified, D6).
- `LensFlareRendererComponent` owns its `SpriteBatch`, its `DebugPrimitiveColor` effect clone, its texture handles and its occlusion states; it disposes them in `Dispose`. Occlusion states of a (component, view) pair stay until the component unregisters or `Occlusion` is found off (D11).

## Threading

No threading found in this system: no `Task`, `Thread`, `async`, `Interlocked` or lock in `Environment/`, in the sky files, or in the lens flare files, except one `lock (this)` in `LensFlareRendererComponent.Dispose` around `RemoveGameComponent`. Generation runs on the render thread. `OpenGlSeamlessCubeMaps.Enable` is a state of the GL context and must be called on the thread that owns it (its documentation); `CasaEngineGame.Initialize` calls it.

## Events

No .NET event is declared by this system. Callbacks and registrations:

- `RenderPipeline.BeforeViewRender` (an `Action<RenderView>`), set by `CasaEngineGame.Initialize` to call `PhysicsDebugViewRendererComponent.RenderForView(view)` and `LensFlareRendererComponent.BeginView(view)`.
- `LensFlareComponent` registers with and leaves `LensFlareRendererComponent` in `OnEnable` and `OnDisable`.
- Test seams of `LensFlareRendererComponent`: `TextureResolver`, `QueryFactory`, `QueryEffect`.

## Serialization

- **World**: the `environment` object, written by `WorldEnvironmentJsonWriter.Save` of `CasaEngine.EditorServices` and read by `WorldEnvironmentSettings.Load` (keys and defaults in the [engine guide](../engine/environment-and-sky.md#configuration)). `Load` starts with `ResetToDefaults()`. `ambient_source` and `color_pipeline` are removed from the node when they have their default. `shadows` is always written. The writer writes `type` and `background_mode` as enumeration names, GUIDs as strings, colours as `r`, `g`, `b`, `a`, vectors as `x`, `y`, `z`. `Load` reads keys case-insensitively.
- **`.environment` asset**: `EnvironmentAssetJsonWriter.Save` of `CasaEngine.EditorServices` writes it and `EnvironmentAssetJsonSerializer.Load` reads it (case-sensitive indexer; defaults: type `Cubemap`). `EnvironmentAssetLoader` is registered in `AssetLoaderRegistry` for the type `EnvironmentAsset` and accepts the extension `.environment` (`Constants.FileNameExtensions.Environment`). `EditorAssetWriterService.SaveAsset` writes it; no screen of the editor calls it. D15 in [the review](../audits/retrodoc-review-environment-and-sky.md).
- **Sky settings**: written by `ProceduralSkySettingsJsonWriter` and `PhysicalAtmosphereSettingsJsonWriter` of `CasaEngine.EditorServices`, read by `ProceduralSkySettingsJsonSerializer` and `PhysicalAtmosphereSettingsJsonSerializer` (all internal); each `Load` accepts `null` and returns defaults; the cube sizes are normalised on load.
- `SkySettings` has no serializer. `ReflectionProbe` has none (D9).
- `LensFlareComponent`: loaded by `LensFlareComponent.Load`, written by the editor serializer (keys in the lens flare guide).
- No version field in these JSON objects; a missing key keeps its default. Duplicated writers: `SaveColor` and `SaveVector3` exist in four files (X6); the world and the asset read the same keys in two code paths (X5).
- There is no OpenSpec spec for this system.

## Asset pipeline

- Catalog cubes and `.environment` files: `EnvironmentAssetLookup.TryLoadAsset<T>` returns nothing for an empty id or an id absent from `AssetCatalog`; otherwise `AcquiredAssetHandleCache<T>` loads through `AssetContentManager.Acquire<T>` once and holds the handle; a load that throws is logged and remembered, so it is not retried (the lookup runs every frame for a probe).
- Panoramas: `PanoramaEnvironmentGenerator.ResolvePanoramaPath` finds the catalog entry (runtime context first, then the catalog) and builds the path under the project; a missing catalog entry returns no cube and is not remembered; a missing file is logged once with its path and remembered in `GeneratedAssetHandleCache<T>`; a decoding exception is remembered there and logged once.
- Generated cubes are registered in the `AssetContentManager` under a computed GUID (`Register`), replaced with `Replace` when stale. A stale cube is one that `IsDisposed`.
- `AcquiredAssetHandleCache<T>.TryGetCached` does not check `IsDisposed`; whether a catalog cube can be disposed during a game (hot reload) was not checked (the review's reading limits).
- Shaders: `SkyCubemap.fx` and `IblConvolution.fx` are loaded by content name through the `BuiltInShaderCatalog`. `LegacySkyCube.fx` is compiled by `Content.mgcb` but no C# code loads it (D10); two tests check its source (`ColorPipelineShaderCoverageTests`).

## Errors

- Invalid developer use fails early: `ArgumentNullException` in the resolver, the generators, `IblCubeGenerator` (and `ArgumentException` for an effect without the `Irradiance` or `PrefilterGgx` technique, or a source cube from another device), `SkyBackgroundViewPipeline` (`Sky` null, or a wrapped pipeline without scene phase in `RenderScene`: `InvalidOperationException`). `SkyCubemapRenderer` does not check its technique (D6).
- A bad `environment` value in a world: every value of the `environment`, `shadows`, `color_pipeline`, `fog`, `depth_warp`, `procedural_sky` and `physical_atmosphere` blocks is read through `SettingsBlock` ([ADR-0500](../decisions/0500-a-bad-value-in-a-data-file-is-named-refused-only-when-it-has-no-meaning.md)): absent keeps the current value in silence, wrong keeps it with a warning, corrected by the setter gives a warning; a block that is not an object is warned about by `SettingsBlock.ReadBlock`. The warning names the block and key, not the world. The exponents and densities of the sky are not bounded, and `EnvironmentLightingSanitizer` handles only NaN (not infinity) for the ambient values (X6).
- A bad `.environment` file: `EnvironmentAssetLoader` catches, logs with the file name, returns null.
- IBL: a missing generator logs one warning (`[IblCache] The IblConvolution effect is not loaded...`) and keeps the requests; a failed generation is logged once with the exception message and the entry is never retried.
- Panorama: a decoding failure is logged once and remembered; a missing file is logged once with its path; the failure lasts for the life of the content manager.
- `OpenGlSeamlessCubeMaps.Enable` catches `DllNotFoundException` and `EntryPointNotFoundException`, logs a warning, and continues; it only knows `opengl32.dll` (D13).
- Per-frame logging: none in the draw paths (`Logs` calls are at load, generation and one-off failures).

## Extension points

- A new environment type: add a value to `EnvironmentType`, a settings class with a serializer, a generator, and a branch in `EnvironmentResolver.Resolve`. There is no registry: each existing type is a hard-coded branch.
- A new probe source: `ReflectionProbeResolver.ResolveCubemap` orders the sources (run-time cube, specular id, environment asset).
- A new shader that wants IBL: declare the IBL parameters (`HasIbl` and the texture slots); `EnvironmentShaderBinder.BindImageBasedLighting` binds them only for a shader that has `HasIbl`.
- A new pass for the sky: `ForwardRenderPipeline.InsertPass` and `RenderPass` (S10).
- A new view-level sky: implement `IViewRenderPipeline` (and `IScenePhaseViewPipeline`), as `SkyBackgroundViewPipeline` does.
- No extension point was found for the cube generators or the IBL generator other than editing these classes.

## Performance constraints

AGENTS.md section 9.3 and the rendering rule ("no allocation during rendering") are the references.

- Followed: a cache hit allocates nothing; the probe selection works on a stack buffer; the id of a panorama cube is built on the stack; `IblCache` defers generation out of the view loop and logs only at generation; `ResolvedEnvironmentSettings` is a struct passed by `in`.
- Not followed (all in the frame): cube builds happen during the view loop and allocate (closures, arrays, a file read and image decode for a panorama; D5); `SkyCubemapRenderer.Draw` looks up five effect parameters by name every frame it draws, and enumerates the effect passes with `foreach` (D6; the enumerator's allocation was not checked); `SkyBackgroundViewPipeline` creates resources inside `RenderView` when `Sky` changes (D7); `FindPair` of the lens flare scans a list per flare and view (D11).
- `IblCubeGenerator` allocates (render targets, read-back buffers, the result) by design: its comment says it belongs to the one-off path.
- Costs that scale: the number of distinct source cubes (one irradiance cube and one atlas each), the cube sizes, and the number of views.

## Patterns in use

- **Per-view cache with explicit invalidation**: `ResolvedEnvironmentCache` with `Version`, `IsDirty` and instance identity; there is no change notification, so `MarkDirty()` is a contract of every writer (D3).
- **Request queue flushed at a fixed point**: `IblCache.TryGet` registers, `Flush` executes at the start of the frame.
- **Handle caches scoped by content manager**: `ConditionalWeakTable<AssetContentManager, ...>` in `AcquiredAssetHandleCache<T>` and `GeneratedAssetHandleCache<T>` (structurally the same, X4).
- **Content-derived ids** for generated cubes (a hash of the settings, packed into a GUID).
- **Pure layout functions** for the lens flare (`LensFlareLayout`, `LensFlareOcclusion`), with a small interface (`IVisibilityQuery`) to test the query logic without a device.
- **Legacy fallbacks as flags** (`UsesLegacyClearColor`, `UsesLegacyLighting`) in the resolved value.
- Duplicates listed by the review, as facts:
  - X1: two gradient skies with two settings types and two formulas (`SkySettings` with `ProceduralSkyCubeFactory`; `ProceduralSkySettings` with `ProceduralSkyEnvironmentGenerator`).
  - X2: two ways to draw a sky before the scene (`SkyBackgroundViewPipeline`; `SkyPass` with `SkyCubemapRenderer`).
  - X3: the "six faces, one texel per direction" loop and the `Faces` table written in four files.
  - X4: two handle caches of the same structure.
  - X5: the world block and the asset describe the same fields and are read twice.
  - X6: `SaveColor` and `SaveVector3` copied in four files; `NormalizeNonNegative` copied with a different rule.
  - X7: hand-written save and restore of the device state in several drawers.
  - C1: two projections of a sun on the screen (`SkyBackgroundViewPipeline.DrawSun`, `LensFlareLayout.TryComputeSourcePoint`).
- The IBL generation reads a render target back to the CPU and uploads it again to a texture that is not a render target (documented in the class comment of `IblCubeGenerator`).

## Related ADRs

- [ADR-0106](../decisions/0106-display-colours-are-decoded-to-linear-light-for-a-view-that-really-renders-through-the-hdr-target.md): display colours decoded to linear light; the origin of the linear-cube flags.
- [ADR-0110](../decisions/0110-image-based-lighting-is-generated-on-the-gpu-and-the-specular-part-is-a-roughness-atlas.md): IBL on the GPU, the roughness atlas, the cache, the reflection probes.
- [ADR-0255](../decisions/0255-the-component-life-cycle-contract.md) and [ADR-0257](../decisions/0257-components-register-in-onenable-and-ondisable.md): the register and unregister pair of the lens flare.
- [ADR-0261](../decisions/0261-a-lens-flare-component-drawn-after-the-tone-curve.md) and [ADR-0262](../decisions/0262-the-lens-flare-is-occluded-by-an-occlusion-query.md): the lens flare and its occlusion.
- [ADR-0319](../decisions/0319-the-engine-enables-seamless-cube-map-filtering-under-opengl.md): seamless cube maps.
