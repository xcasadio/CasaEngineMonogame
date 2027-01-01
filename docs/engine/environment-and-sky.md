# Environment and sky

> **Status:** Implemented
> **Verified against:** `82f80707d`; the linear flags of the environment cubemaps against `df701394f` + this change; the missing panorama warning against `ccf3a9964` + this change; the settings loading warnings against `679b60b7f` + this change; the device states after the sky gradient against `0eaf560ef` + this change; the names of the moved writers against `b265840c3` (code); the limit of the generated skies (ADR-0630) against `1b89d2647` + this change (tests)
> **Verification:** code, build, tests, demo, manual check missing
> **Summary:** The environment block of a world (background, sky cubes, ambient and specular light, image-based lighting, reflection probes), the per-view override, the code-only gradient sky pipeline, the lens flare, what a game sets and where, and what the code does not do.
> **Code:** `CasaEngine/Framework/Rendering/Environment/` (`WorldEnvironmentSettings`, `EnvironmentAsset`, `EnvironmentResolver`, `ResolvedEnvironmentSettings`, `ProceduralSkySettings`, `PhysicalAtmosphereSettings`, `ReflectionProbe`, `ReflectionProbeCollection`, `EnvironmentShaderBinder`, `SkyCubemapRenderer`), `CasaEngine/Framework/Rendering/SkySettings.cs`, `CasaEngine/Framework/Rendering/SkyBackgroundViewPipeline.cs`, `CasaEngine/Framework/Rendering/ProceduralSkyCubeFactory.cs`, `CasaEngine/Framework/Rendering/Draw/SkyPass.cs`, `CasaEngine/Framework/Scene/Entities/Components/LensFlareComponent.cs`, `CasaEngine/Framework/Application/Components/LensFlareRendererComponent.cs`, `CasaEngine.Demos/Demos/EnvironmentShowcaseDemo.cs`, `CasaEngine.Demos/Demos/LensFlareDemo.cs`, `CasaEngine.Demos/Demos/MaterialDemo.cs`

## Objective

A world has an environment: what is drawn behind the scene, and the ambient and reflected light that lit surfaces receive. The environment is one block of settings on the world (`World.EnvironmentSettings`, serialized as the `environment` key of the world file). Each view resolves it into the values the renderers use. A view can replace it with its own settings, which is what the editor previews do.

This guide covers what a game sets, where, and the visible result. How the settings are resolved, cached and consumed is in [the architecture document](../architecture/environment-and-sky.md). The lens flare has its own guide, [lens-flare-component.md](lens-flare-component.md); this page only places it in the system.

There is no OpenSpec spec for this system.

## Concepts

- **Environment settings** (`WorldEnvironmentSettings`, `CasaEngine/Framework/Rendering/Environment/`): the mutable block of a world. `World.EnvironmentSettings` is one instance for the life of the world; `World.Load` resets it and reads the `environment` key.
- **Environment type** (`EnvironmentType`): where the sky cube comes from. `None`, `Cubemap`, `PanoramaHdr`, `Procedural`, `PhysicalAtmosphere`.
- **Background mode** (`EnvironmentBackgroundMode`): what fills the view before the scene. `LegacyClearColor` (the clear colour of the view), `SolidColor` (the `BackgroundColor` of the settings), `Environment` (the sky cube drawn as a full-screen background). The type and the background mode are independent: the type says which cube exists, the mode says whether it is shown.
- **Environment asset** (`EnvironmentAsset`, file extension `.environment`): a reusable environment (type, procedural or atmosphere settings, panorama, cubes, ambient) that a world or a reflection probe references by id (`EnvironmentAssetId`). Its loader is `EnvironmentAssetLoader`.
- **Sky cube**: a `TextureCube` built or loaded from the type: a `.dds` cube from the catalog, a cube resampled from a panorama image, a procedural gradient, or a physical-atmosphere approximation. The same cube can be the visible background and the reflection source, or two different cubes can be used.
- **Image-based lighting** (IBL): for `lit-pbr` surfaces the engine derives from the reflection cube a diffuse irradiance cube and a prefiltered specular atlas, once per cube. See [pbr-rendering.md](pbr-rendering.md); how it is generated is in the architecture document.
- **Reflection probe** (`ReflectionProbe`): a local reflection source with a position and a radius, selected by the position of the camera. Probes exist in code only (see [Limitations](#limitations)).
- **Resolved environment** (`ResolvedEnvironmentSettings`): the per-view result of the resolution, read-only.
- **Sky gradient pipeline** (`SkyBackgroundViewPipeline`): a separate, code-only way to draw a gradient sky behind a view, not linked to the world environment.

## Features

- A world-level environment block with a background mode and colour, ambient colour and intensity, specular intensity, an ambient source, and the shadow and colour-pipeline blocks that live in the same JSON object ([shadow-settings.md](shadow-settings.md), [color-pipeline.md](color-pipeline.md)).
- Five environment types, resolved to a sky cube: catalog `.dds` cubes (`background_cubemap_asset_id`, `specular_cubemap_asset_id`), a panorama (`panorama_asset_id`, `.hdr` read as floating point, other formats as 8-bit), a procedural gradient (`procedural_sky`), a physical-atmosphere approximation (`physical_atmosphere`). A `TextureCube` can also be given directly at run time (`BackgroundCubemap`, `SpecularEnvironmentCubemap`).
- A per-view override (`RenderView.EnvironmentOverride`) used by the editor previews.
- An environment asset that supplies the same fields; the world value wins when set, except for the ambient colour and the ambient and specular intensities, which are combined (see [Configuration](#configuration)).
- Image-based lighting for `lit-pbr` materials, generated on the GPU from the reflection cube (irradiance cube, six-band specular atlas, BRDF table).
- Up to two local reflection probes selected and blended by distance to the camera.
- The sky cube is drawn as the background by the forward pipeline of the static mesh renderer, before the opaque pass.
- Seamless cube-map filtering is turned on at start (`OpenGlSeamlessCubeMaps.Enable`, ADR-0319).
- A lens flare component, drawn after the tone curve ([lens-flare-component.md](lens-flare-component.md)).
- A gradient sky pipeline with a sun sprite (`SkyBackgroundViewPipeline`), set on a view from code.

## Prerequisites

- A running `CasaEngineGame`: it enables the seamless cube maps in `Initialize`, creates the renderers and the `RenderPipeline` (which owns the IBL cache), and loads the `SkyCubemap` effect through `StaticMeshRendererComponent.LoadContent`.
- The `IblConvolution` effect is loaded by the game (`RenderPipeline.SetIblConvolutionEffect`). Without it nothing is generated, one warning is logged, and `lit-pbr` keeps its flat ambient.
- For asset-based sources: the cube, panorama or `.environment` file is in the asset catalog (`AssetCatalog`, see [assets.md](assets.md)). An id that is not in the catalog resolves to no cube, silently.
- A panorama is read from the project path through the catalog entry (`PanoramaEnvironmentGenerator`): the file must exist on disk.
- The background cube is drawn only for a world rendered by the static mesh renderer (see [Visible lifecycle](#visible-lifecycle)).

## Configuration

### World file

The `environment` object of a `.world` file is optional; a missing key keeps its default. Keys are read without regard to case (`StringComparison.OrdinalIgnoreCase`). Sample: the complete form written by the editor is in `CasaEngine.Demos/Content/EditorWorld/EditorWorld.world`; a minimal block is in `Projects/WalkMeshSample/WalkMeshWorld.world`:

```json
"environment": {
  "type": "None",
  "background_mode": "SolidColor",
  "background_color": { "r": 20, "g": 20, "b": 28, "a": 255 }
}
```

| Key | Default | Meaning |
|---|---|---|
| `type` | `None` | `EnvironmentType` name. |
| `background_mode` | `LegacyClearColor` | `EnvironmentBackgroundMode` name. |
| `background_color` | `100, 149, 237, 255` (cornflower blue) | Colour used by `SolidColor`. |
| `environment_asset_id` | empty GUID | A `.environment` asset. |
| `procedural_sky` | defaults below | Object, see below. |
| `physical_atmosphere` | defaults below | Object, see below. |
| `panorama_asset_id` | empty GUID | A panorama image (`.hdr` or an 8-bit image). |
| `panorama_cubemap_size` | 256 | Face size of the cube built from the panorama; clamped to 16..1024, a value of zero or less becomes 256. |
| `background_cubemap_asset_id` | empty GUID | Catalog cube drawn as background. |
| `specular_cubemap_asset_id` | empty GUID | Catalog cube used for reflections and IBL. |
| `ambient_color` | `0.05, 0.05, 0.05` (x, y, z) | Linear tint; each channel is raised to 0 if negative or NaN. |
| `ambient_intensity` | 1 | Multiplier; negative or NaN becomes 0. A model may replace the ambient of the world by [its own](light-component.md#the-ambient-of-a-model). |
| `specular_intensity` | 1 | Multiplier; negative or NaN becomes 0. |
| `ambient_source` | `Auto` | `Auto` or `Flat`; written only when not `Auto`. See [lit-ambient-and-ambient-source.md](lit-ambient-and-ambient-source.md). |
| `shadows` | defaults | See [shadow-settings.md](shadow-settings.md). |
| `color_pipeline` | defaults | Written only when not all default. See [color-pipeline.md](color-pipeline.md). |

`ProceduralSkySettings` keys (`procedural_sky`): `zenith_color` (24, 52, 110), `horizon_color` (216, 191, 153), `ground_color` (64, 52, 40), `sky_exponent` 0.75, `ground_exponent` 1.25, `cubemap_size` 128 (clamped to 16..512).

`PhysicalAtmosphereSettings` keys (`physical_atmosphere`): `sun_direction` (x, y, z; default 0.25, 0.85, -0.45 normalised), `space_color` (8, 16, 34), `rayleigh_color` (86, 144, 255), `mie_color` (255, 226, 194), `sunset_color` (255, 170, 112), `ground_color` (52, 46, 40), `atmosphere_density` 1, `rayleigh_density` 1, `mie_density` 0.35, `mie_anisotropy` 0.76, `sun_intensity` 4, `sun_disc_size` 0.02, `ground_falloff` 1.15, `space_falloff` 1.6, `cubemap_size` 128 (clamped to 16..512). Colours are objects with `r`, `g`, `b`, `a` bytes.

`sun_direction` points toward the sun here. See [Limitations](#limitations) for the opposite convention of `SkySettings`.

### Environment asset file

A `.environment` file is a JSON object with `id`, `name`, `type` (missing: `Cubemap`), `procedural_sky`, `physical_atmosphere`, `panorama_asset_id`, `panorama_cubemap_size`, `background_cubemap_asset_id`, `specular_cubemap_asset_id`, `ambient_color`, `ambient_intensity`, `specular_intensity`: the same keys and defaults as the world block (`EnvironmentAssetJsonSerializer`). Unlike the world block, keys are read with the exact case. It has no background mode, no shadows and no colour pipeline.

### How the world block and the asset combine

Resolved by `EnvironmentResolver.Resolve` for each view, from `view.EnvironmentOverride` if set, else `World.EnvironmentSettings`:

- Type: the world `type` unless it is `None`, then the asset `type`, then (for the resolved value) `PanoramaHdr` if there is a panorama, `Cubemap` if there is a background cube, else `None`.
- Panorama, background cube id, specular cube id: the world value if set, else the asset value.
- Background cube: runtime `BackgroundCubemap`, else the cube generated from the type, else the catalog cube. Specular cube: the same order with `SpecularEnvironmentCubemap`; if none is found, the background cube is used.
- Ambient intensity and specular intensity: asset value times world value (an asset missing counts as 1).
- Ambient colour: the world colour alone without an asset. With an asset: the asset colour if the world colour is the default (0.05), else the asset colour times the world colour divided by 0.05, per channel.
- Legacy fallbacks: with `type` `None` and nothing explicit (no asset, panorama, cube, ambient tint or intensity other than the defaults), lighting is the legacy ambient colour (0.05) with intensities 1. A background mode `Environment` with no background cube falls back to the view clear colour.

## Required components

None for the environment block: it belongs to the world and needs no entity. The background cube is drawn by `StaticMeshRendererComponent`, which `CasaEngineGame` creates. A lens flare is a `LensFlareComponent` on an entity ([lens-flare-component.md](lens-flare-component.md)).

## Visible lifecycle

1. `World.Load` resets the environment block to defaults, then reads the `environment` key if present.
2. Each frame, for each view, the render pipeline resolves the environment (cached per view while nothing it depends on changed), clears the view with the resolved colour (the `SolidColor` colour, else the view clear colour), and renders the view.
3. A cube that must be generated (procedural, atmosphere, panorama) is built the first time a view needs it, inside the frame. IBL textures requested by `lit-pbr` materials during a frame are generated at the start of the next frame, so a surface shows the flat ambient for one frame before its IBL appears.
4. With the background mode `Environment` and a background cube, the cube is drawn before opaque geometry as a full-screen quad that follows the camera.
5. Changing a settings value from code takes effect only after `MarkDirty()` on the settings (see [Common errors](#common-errors)).

## C# usage

Set the environment of the current world. The sample is `EnvironmentShowcaseDemo.ApplyEnvironment` (`CasaEngine.Demos/Demos/EnvironmentShowcaseDemo.cs`):

```csharp
var settings = world.EnvironmentSettings;
settings.Type = EnvironmentType.Cubemap;
settings.BackgroundMode = EnvironmentBackgroundMode.Environment;
settings.BackgroundCubemap = environmentCubemap;          // a TextureCube built in code
settings.SpecularEnvironmentCubemap = environmentCubemap;
settings.AmbientColor = new Vector3(0.34f, 0.26f, 0.22f);
settings.AmbientIntensity = 1.25f;
settings.SpecularIntensity = 1.15f;
settings.MarkDirty();                                      // the cached resolution is rebuilt
```

Put the environment back to the defaults when leaving (same demo, `Clean`): `world.EnvironmentSettings.ResetToDefaults(); world.EnvironmentSettings.MarkDirty();`.

Add local reflection probes with a cube supplied at run time (`ColorPipelineDemo`, `CasaEngine.Demos/Demos/ColorPipelineDemo.cs`, near `world.ReflectionProbes.Add`):

```csharp
world.ReflectionProbes.Add(new ReflectionProbe
{
    Name = "Probe A (red)",
    Position = positionA,
    InfluenceRadius = ProbeRadius,
    BlendDistance = ProbeBlendDistance,
    SpecularCubemap = _probeCubes[1],
});
```

Draw a gradient sky behind a view with `SkyBackgroundViewPipeline` (`MaterialDemo`, `CasaEngine.Demos/Demos/MaterialDemo.cs`, `StudioSky` and the camera setup):

```csharp
private static readonly SkySettings StudioSky = new()
{
    ZenithColor = new Color(48, 80, 129),
    HorizonColor = new Color(227, 206, 176),
    GroundColor = new Color(96, 88, 96),
    SunColor = new Color(255, 244, 214),
    SunDirection = Vector3.Normalize(new Vector3(-0.5f, -0.8f, -0.3f)),
    SunSize = 0.04f,
    ReflectionCubeSize = 32,
};

_skyPipeline ??= new SkyBackgroundViewPipeline(StudioSky);
foreach (var view in _game.GameManager.ViewManager.Views)
{
    view.Pipeline = _skyPipeline;
    view.ClearColor = StudioSky.HorizonColor;
    view.Invalidate();
}
```

`ProceduralSkyCubeFactory.CreateReflectionCube(graphicsDevice, StudioSky, 32)` builds a reflection cube from the same `SkySettings` (`MaterialDemo.cs`).

A lens flare is created as in `LensFlareDemo.CreateSunFlare`; the code is in [lens-flare-component.md](lens-flare-component.md).

## Verified examples

Run on 2026-12-23 from a copy of the built `CasaEngine.Demos` output (no build), started from the copy folder, with `CASAENGINE_START_DEMO` and `CASAENGINE_CAPTURE_SCREENSHOT_PATH` (`CasaEngine.Demos/DemosGame.cs`). Each capture was looked at.

| Demo (title) | Shows | Capture |
|---|---|---|
| `EnvironmentShowcaseDemo` ("Environment showcase") | The first warm cubemap as the background (the purple gradient of one face behind the scene), a checker ground, a glossy sphere with a visible reflection, a matte box and a white reflective panel. | ![Environment showcase](../images/engine/environment-and-sky-environment-showcase.png) |
| `LensFlareDemo` ("Lens flare demo") | The sun element at the top left, partly in front of the orange block, and three smaller elements further along the line toward the centre of the view. Taken 9 s after the start. | ![Lens flare demo](../images/engine/environment-and-sky-lens-flare.png) |
| `MaterialDemo` ("Material system demo") | A blue-to-cream sky gradient behind the scene, from `SkyBackgroundViewPipeline`. The white shapes are other materials of the demo, not part of the sky. The sun sprite is not in the view. | ![Sky gradient](../images/engine/environment-and-sky-sky-gradient.png) |

Not run: `ColorPipelineDemo` (reflection probes) and the keys of `EnvironmentShowcaseDemo`. Only the first frames of each demo were captured.

Tests run (`dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --no-build`, filter on the classes of the system: lens flare, IBL, reflection probes, resolved-environment cache, panorama, procedural sky, atmosphere, handle caches, sanitization, scene-phase pipeline, seamless cube maps, BRDF table, ambient source, preview environment): 269 passed, 0 failed.

## Editor integration

Selecting the world root in the hierarchy shows an **Environment** category in the inspector (`EntityDetailsPanel.AddWorldEnvironmentCategory`, `CasaEngine.Editor/Controls/EntityDetailsPanel.cs`). Its rows: Background Mode, Background Color, Environment Asset, Background Cubemap, Reflection Cubemap, Ambient Tint, Ambient Intensity, Ambient Source, Specular Intensity, the colour-pipeline rows (Color Pipeline, Tonemapper, Exposure, bloom, Anti-Aliasing, SSAO rows), and a **Rebuild Environment** button that marks the settings dirty. The cube pickers list `.dds` assets and the asset picker lists `.environment` assets. Each change is one undoable history entry. The world is saved with the `environment` block (`EditorEntityJsonSerializer`, which calls `WorldEnvironmentJsonWriter.Save` of `CasaEngine.EditorServices`).

The inspector has no row for `type`, the panorama, the procedural sky or the physical atmosphere: those are set in the world file or in code. Probes have no editor.

The editor previews (model, material, particle, animation clip, entity asset) give their view a neutral override built by `PreviewEnvironmentFactory.CreateNeutralPreview` (`CasaEngine.Editor/Runtime/Rendering/Environment/PreviewEnvironmentFactory.cs`: type `None`, a solid background colour, legacy ambient), so they do not take the environment of the world.

`LensFlareComponent` has the display name "Lens Flare" and is written by a case of its own in `EditorEntityJsonSerializer` (`SaveLensFlareComponent`). Whether it is offered in the editor component list was not checked.

This document was written from the code and from the demos; the editor was not opened for it. There is no editor guide for this system.

## Constraints

- Call `WorldEnvironmentSettings.MarkDirty()` after changing any setting (including the nested `ProceduralSky`, `PhysicalAtmosphere`, `Shadows` and `ColorPipeline` objects). The property setters do not mark the settings dirty and the resolution is cached per view.
- The ambient colour is a linear tint; the intensities are multipliers. Negative and NaN values are replaced by zero.
- Cube sizes are clamped: panorama 16..1024, procedural and atmosphere 16..512.
- A cube drawn as the background must be a `TextureCube`; a view whose background mode is `Environment` but that has no cube uses the view clear colour.
- The background cube is drawn only by the `SkyPass` of the forward pipeline of `StaticMeshRendererComponent`. It is skipped for a view whose video background was drawn (`ViewBackgroundRendererComponent.DrewBackground`, passed as `RenderContext.SkipSky`).
- The background cube is drawn with the depth test off, so it is placed behind the scene by draw order only: it is drawn before the opaque pass of the static mesh renderer.
- A `.hdr` panorama is decoded as floating point; any other image as 8-bit values divided by 255 (`PanoramaImageData`). The cube of a `.hdr` panorama is announced to the shaders as linear light (`BackgroundCubemapIsLinear`, `SpecularEnvironmentCubemapIsLinear`), so the linear pipeline does not decode it a second time.
- A reflection probe needs a cube: either `SpecularCubemap` set at run time, `SpecularCubemapAssetId`, or an `EnvironmentAssetId` whose asset has a panorama or a cube. At most two probes are used, the two with the highest weight.
- The `Reach` graphics profile has no occlusion query: see [lens-flare-component.md](lens-flare-component.md).

## Limitations

- The probes of a world are not saved or loaded: `World.ReflectionProbes` is neither read nor written by `World.Load` or the editor serializers, there is no probe component and no editor. `ReflectionProbeCollection.Version` is read by nothing. All objects of a view share the same probes, chosen at the position of the camera. D9 in [the review](../audits/retrodoc-review-environment-and-sky.md).
- Loading the `environment` block of a world or an `.environment` file's sky blocks never stops on one value ([ADR-0500](../decisions/0500-a-bad-value-in-a-data-file-is-named-refused-only-when-it-has-no-meaning.md)): a wrong value (an unknown enumeration name, a malformed GUID) keeps the default, a value the settings correct is corrected, and a block that is not an object gives the default settings. Each case logs a warning that names the block and the key, not the world. The exponents and densities of the sky and atmosphere are not bounded. The other keys of an `.environment` file still throw on a wrong value; `EnvironmentAssetLoader` catches the error and logs it with the file name.
- Settings changed without `MarkDirty()` are not seen by views that already resolved them. `World.EnvironmentSettings` is one instance, and `World.Load` does not change its version, so a world loaded again in place can keep the cached environment of a view. D3 in [the review](../audits/retrodoc-review-environment-and-sky.md), left as a question for the author.
- `SkyBackgroundViewPipeline` puts back the blend, depth, rasterizer and first sampler state after its `SpriteBatch` calls; its `SpriteBatch` and textures are released by `Dispose`, which the code that made the pipeline calls. It is not linked to `World.EnvironmentSettings` and cannot be serialized. D1 and D7 in [the review](../audits/retrodoc-review-environment-and-sky.md).
- Only the four most recently displayed procedural or atmosphere sky cubes are kept, plus every cube displayed by the last drawing; older ones are freed with their IBL textures and built again if shown again. The cubes of panorama files, reflection probes included, are all kept ([ADR-0630](../decisions/0630-idle-render-targets-and-old-generated-skies-are-freed.md)). The cost of building is paid again then.
- A new cube from a panorama, procedural or atmosphere source is built on the CPU while the view is rendered (the first frame, and each time the settings change). D5 in [the review](../audits/retrodoc-review-environment-and-sky.md).
- If the `IblConvolution` generation fails for a cube, it is not retried and the PBR ambient stays flat for that cube; the result texture of a failed generation is not disposed. D8 in [the review](../audits/retrodoc-review-environment-and-sky.md).
- `SkyCubemapRenderer` does not check that its effect has the `SkyCubemap` technique when it is created. D6 in [the review](../audits/retrodoc-review-environment-and-sky.md).
- Two sun conventions: `SkySettings.SunDirection` points from the sun toward the scene (like `DirectionalLight.Direction`); `PhysicalAtmosphereSettings.SunDirection` points toward the sun. D12 in [the review](../audits/retrodoc-review-environment-and-sky.md), left as a question for the author.
- Seamless cube maps are enabled by a call to `opengl32.dll` only; elsewhere a warning is logged and edges may show lines. D13 in [the review](../audits/retrodoc-review-environment-and-sky.md).
- `LegacySkyCube.fx` is compiled with the engine content but no code loads it. D10 in [the review](../audits/retrodoc-review-environment-and-sky.md).
- The occlusion measures of a lens flare are kept for views that are no longer rendered. D11 in [the review](../audits/retrodoc-review-environment-and-sky.md).
- Two sky generators and two sky drawers coexist (`ProceduralSkyCubeFactory` with `SkySettings` against `ProceduralSkySettings` with the environment generator; `SkyBackgroundViewPipeline` against `SkyPass`): X1 and X2 in [the review](../audits/retrodoc-review-environment-and-sky.md).
- The `.environment` asset can be loaded and referenced, and `EditorAssetWriterService.SaveAsset` writes one, but no screen of the editor creates or edits it, so without a tool of your own the file is written by hand. D15 in [the review](../audits/retrodoc-review-environment-and-sky.md).
- A panorama whose file does not exist gives no cube and a warning with its path, once; the failure is remembered for the life of the asset content manager (`PanoramaEnvironmentGenerator.BuildCubemap`) and the background falls back to the clear colour. D17 in [the review](../audits/retrodoc-review-environment-and-sky.md).
- Not verified: the image-based lighting itself (`IblConvolution.fx` and the PBR shader parts, which belong to the materials and shaders system), the look of the physical atmosphere and procedural cubes in a running view, the reflection probes in a running demo, and the editor panel (not opened).

## Performance

- Resolution is cached per view; a cache hit does no allocation. With probes in the world, the probe blend is recomputed at every call, without allocation (stack buffer).
- Costs the game controls: the cube size (a cube is `cube size squared times 6` texels of `Vector4`, filled on the CPU), the number of distinct settings values over the game (each new procedural or atmosphere value builds a cube; only the four most recently displayed ones are kept, plus any displayed by the last drawing, and a value used again after that builds its cube and its IBL textures anew), the number of different panorama files and sizes shown (their cubes are all kept), the number of distinct source cubes (each gets an irradiance cube and a 512 by 1536 atlas on the first use), and the number of `lit-pbr` materials that ask for IBL (a request is made once per cube).
- IBL generation reads the render target back to the CPU and writes the result texture again; it is a one-off cost per cube, executed at the start of a frame before any view.
- The gradient sky pipeline recreates a `SpriteBatch` and its textures when `Sky` is set to another instance.
- Lens flare costs are in [lens-flare-component.md](lens-flare-component.md).

## Common errors

- Changing `AmbientColor`, `BackgroundMode` or a cube from code and seeing no change: `MarkDirty()` was not called.
- Choosing `EnvironmentBackgroundMode.Environment` and seeing the clear colour: no background cube was resolved (`type` `None` with no cube, an unknown or uncatalogued id, a panorama file that does not exist, a failed load). The renderer falls back to the clear colour.
- A black or flat PBR ambient: the `IblConvolution` effect is not loaded, the generation failed for that cube (logged once: `[IblCache] The generation of the IBL textures failed ...`), or the cube is not yet generated (first frame).
- A panorama that does not appear: a missing file is logged once with its path and remembered per asset content manager; a decoding error is remembered the same way and logged once (`[PanoramaEnvironmentGenerator] Cannot create cubemap from panorama ...`). In both cases fixing the file takes effect only after the game or editor restarts. A panorama that is not in the catalog is not remembered and can be catalogued later.
- A world file with a wrong enumeration name or GUID in `environment` fails to load (see Limitations).
- Lines along the edges of a cube on a non-Windows OpenGL context: see Limitations (D13).

## Links

- Architecture: [environment-and-sky.md](../architecture/environment-and-sky.md).
- Lens flare guide: [lens-flare-component.md](lens-flare-component.md).
- Earlier page of the environment system: [environment-system-v1.md](environment-system-v1.md).
- Related pages: [color-pipeline.md](color-pipeline.md), [pbr-rendering.md](pbr-rendering.md), [lit-ambient-and-ambient-source.md](lit-ambient-and-ambient-source.md), [shadow-settings.md](shadow-settings.md), [assets.md](assets.md), [world-and-entities.md](world-and-entities.md), [cameras-and-views.md](cameras-and-views.md).
- ADR: [0106](../decisions/0106-display-colours-are-decoded-to-linear-light-for-a-view-that-really-renders-through-the-hdr-target.md), [0110](../decisions/0110-image-based-lighting-is-generated-on-the-gpu-and-the-specular-part-is-a-roughness-atlas.md), [0261](../decisions/0261-a-lens-flare-component-drawn-after-the-tone-curve.md), [0262](../decisions/0262-the-lens-flare-is-occluded-by-an-occlusion-query.md), [0319](../decisions/0319-the-engine-enables-seamless-cube-map-filtering-under-opengl.md).
- Review: [retrodoc-review-environment-and-sky.md](../audits/retrodoc-review-environment-and-sky.md).
