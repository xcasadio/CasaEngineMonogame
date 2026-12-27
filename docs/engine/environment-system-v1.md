# Environment System V1

> **Status:** Implemented
> **Verified against:** `5dce7cc7`
> **Verification:** manual check missing
> **Summary:** Per-world environment (`WorldEnvironmentSettings`), its per-view resolution with an optional override, the shader bindings, the editor authoring and the `EnvironmentShowcaseDemo`; also lists the environment sources and the limits that remain for `lit-diffuse`.
> **Code:** `CasaEngine/Framework/Rendering/Environment/` (`WorldEnvironmentSettings`, `EnvironmentResolver`, `EnvironmentShaderBinder`), `CasaEngine.Demos/Demos/EnvironmentShowcaseDemo.cs`

The usage guide of the whole system (background, sky cubes, probes, configuration keys, limitations) is [environment-and-sky.md](environment-and-sky.md); how it works inside is in [the architecture document](../architecture/environment-and-sky.md). This page keeps the first description of the environment and the limits of the `lit-diffuse` path.

## Overview

The environment system gives each world a global environment, resolved per view, with an optional override for the editor previews.

Main source:
- `World.EnvironmentSettings` (`WorldEnvironmentSettings`)

Runtime resolution:
- `EnvironmentResolver.Resolve(RenderView view)`
- priority: `view.EnvironmentOverride` -> `view.World.EnvironmentSettings`; absent values fall back to the historical behaviour (`EnvironmentBackgroundMode.LegacyClearColor`, ambient `EnvironmentResolver.LegacyAmbientColor`)

Shader bindings:
- `EnvironmentShaderBinder` (`Bind`, `BindImageBasedLighting`)
- `Lighting.fxh`
- `LitForward.fx`, `LitPbr.fx`, `skinEffect.fx`

## Global environment of the world

The world exposes `WorldEnvironmentSettings` as the source for authoring and for the runtime.

Parameters (JSON keys that `WorldEnvironmentJsonWriter.Save` writes):
- `type` (`EnvironmentType`: `None`, `Cubemap`, `PanoramaHdr`, `Procedural`, `PhysicalAtmosphere`)
- `background_mode` (`LegacyClearColor`, `SolidColor`, `Environment`) and `background_color` (fallback)
- `environment_asset_id` (`EnvironmentAsset`)
- `panorama_asset_id`, `panorama_cubemap_size`
- `procedural_sky`, `physical_atmosphere`
- `background_cubemap_asset_id`, `specular_cubemap_asset_id`
- `ambient_color`, `ambient_intensity`, `specular_intensity`
- `ambient_source` (written only when it differs from `Auto`, see `lit-ambient-and-ambient-source.md`)
- `shadows` (see `shadow-settings.md`)
- `color_pipeline` (omitted while every field has its default value, see `color-pipeline.md`)
- `fog` (omitted while every field has its default value, see `fog.md`)
- `depth_warp` (omitted while every field has its default value, see `depth-warp.md`)

The cubemaps can also be runtime `TextureCube` objects assigned directly (`BackgroundCubemap`, `SpecularEnvironmentCubemap`).

At run time these data are resolved from asset ids (`EnvironmentAsset`, `TextureCube`), from a panorama (`PanoramaEnvironmentGenerator`: a `.hdr` file gives a cube of floating-point values), or from a procedural producer (`ProceduralSkyEnvironmentGenerator`, `PhysicalAtmosphereEnvironmentGenerator`). The reflection probes of the world (`World.ReflectionProbes`, `ReflectionProbe`) are selected and blended by `ReflectionProbeResolver` on every call, without a cache.

The result is stored as a `ResolvedEnvironmentSettings` and cached per view by `ResolvedEnvironmentCache`.

## Per-view overrides

Each `RenderView` can define `EnvironmentOverride`.

Current usage:
- the main world viewport of the editor follows the environment of the current world
- the previews (material, model, particles, animation clip, entity) use a dedicated override so that they do not visually inherit the environment of the main world

Concrete implementation:
- `PreviewEnvironmentFactory.CreateNeutralPreview(...)`
- `WorldViewportPanel.SetEnvironmentOverride(...)`
- `GameEditor.GetOrCreateMaterialViewportPanel(...)` (`CasaEngine.Editor/GameEditor.cs`)

## Editor authoring

The editor supports:
- selecting the `WorldRoot` in the hierarchy (`EditorSelectionKind.WorldRoot`)
- a world inspector (`EntityDetailsPanel`) for the environment parameters
  (including the `Fog` and `Depth Warp` sections, see `fog.md` and `depth-warp.md`)
- undo/redo and dirty state through the editor world history
- persistence of the parameters in the world serializer of the editor

## Validation demo

`EnvironmentShowcaseDemo` (title `Environment showcase`, `CasaEngine.Demos/Demos/EnvironmentShowcaseDemo.cs`) is a minimal validation case in `CasaEngine.Demos`.

Goal:
- show that a global cubemap can drive the ambient and specular contribution
- show that the visible background can be switched independently of the lighting

Controls (actions of `demos-input.buttonsMapping`):
- `B` (`Environment.Background`): cubemap background <-> plain colour background
- `E` (`Environment.Cubemap`): switches to another cubemap preset
- `L` (`Environment.Lighting`): turns the ambient and specular contribution of the environment on or off

## Limits for `lit-diffuse`

- The diffuse environment of `LitForward.fx` samples the global cubemap directly by world normal (`Lighting.fxh`, `SAMPLE_CUBEMAP(EnvironmentCubeTexture, normalize(worldNormal))`), without convolution.
- The specular environment of `LitForward.fx` samples the global cubemap along the reflection vector (`SampleEnvironmentReflection`), mixed with the raw cubes of the two selected local probes, without prefiltering by roughness.
- The environment feeds the global ambient and specular; the direct forward light comes from the lights collected from the world through `LightingContext` and `ForwardLightBinder`.
- `lit-pbr` materials (and the PBR techniques of `skinEffect.fx`) also use the IBL convolution (irradiance, roughness atlas, BRDF table, generated once per source cube by `IblCubeGenerator`, `IblCache`), the linear colour pipeline (`color-pipeline.md`) and the prefiltered probes; see `pbr-rendering.md` (ADR-0110).

## Not verified

- The effect of the keys `B`, `E` and `L` was not exercised: the demo was started and its first frame captured, not driven.
- The editor was not opened: the authoring section is read from `EntityDetailsPanel` and `GameEditor`.
- The `lit-diffuse` shading limits are read from `Lighting.fxh` and `LitForward.fx` only; no image was compared.
