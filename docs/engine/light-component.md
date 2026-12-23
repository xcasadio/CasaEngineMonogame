# LightComponent

> **Status:** Implemented
> **Verified against:** `19ac21338`
> **Verification:** code, build, tests, demo, manual check missing
> **Summary:** `LightComponent` authors directional, point and spot lights for the forward renderer, with the shadow flags of lights and rendered components and the single directional shadow map the pipeline supports.
> **Code:** `CasaEngine/Framework/Scene/Entities/Components/LightComponent.cs`, `IRenderLightSource`, `WorldLightCollector`, `LightingContext`, `ForwardLightBinder`, `ShadowPass`

`LightComponent` is the authoring component of the scene lights for forward rendering. How the pipeline uses the lights and draws the shadows is in [render-pipeline.md](render-pipeline.md).

## Authoring

- Add `Light` from `Add Component` in the editor.
- `Type` exposes the three supported modes: `Directional`, `Point`, `Spot`.
- `Directional` and `Spot` use the orientation of the component for their direction.
- `Point` and `Spot` use the position of the component.
- Set `Color`, `SpecularColor` and `Intensity` for every type.
- Set `Range` for `Point` and `Spot` (default 10; a `Point` or `Spot` of `Range` 0 is not added to the light context).
- Set `InnerConeAngleDegrees` (default 20) and `OuterConeAngleDegrees` (default 35, capped at 89) for `Spot`; the inner angle is capped at the outer angle.
- A light of `Intensity` 0 (default 1) is not added to the light context.
- Set `CastShadows` to say whether the light must produce a runtime shadow map.
- `CastShadows` is `false` by default on `LightComponent`, to keep existing scenes unchanged and to avoid a surprise GPU cost.

## Shadow flags of rendered components

- The components derived from `PrimitiveComponent` expose `CastShadows` and `ReceiveShadows`.
- `StaticModelComponent` and `SkinnedMeshComponent` save and restore these two flags through the editor and runtime serialization.
- Both flags are `true` by default on rendered components, which keeps the historical behaviour when no scene overrides them.

## Effective rule: component and material

The renderer applies this rule before each draw call:

```text
effectiveCastShadows = component.CastShadows && material.CastShadows
effectiveReceiveShadows = component.ReceiveShadows && material.ReceiveShadows
```

Casting or receiving can thus be turned off at the instance level or at the material level, without breaking the rest of the pipeline.

## Serialization and runtime

- The component is saved by `EditorEntityJsonSerializer` in the worlds and entities.
- Runtime loading goes through `LightComponent.Load(JObject)`.
- When the world is selected in the editor, the world details panel (`EntityDetailsPanel`, section `Directional Shadows (V1)`) exposes the `Shadows` scene settings; they are described in [shadow-settings.md](shadow-settings.md).
- The component JSON uses the keys `light_type`, `color`, `specular_color`, `intensity`, `range`, `inner_cone_angle_degrees`, `outer_cone_angle_degrees`, `cast_shadows`.
- `RenderPipeline` does not depend directly on `LightComponent`.
- The runtime collection goes through `IRenderLightSource`, then `WorldLightCollector`.
- `LightingContext` carries only the visible lights; the forward GPU binding goes through `ForwardLightBinder`.

## Limits of the shadow workflow

- The forward pipeline supports one directional shadow map: the one of the first active directional light whose `CastShadows` is `true` (`ShadowPass`), when `Shadows.Enabled` is true.
- The directional shadow map follows the camera in whole-texel steps (`ShadowPass.BuildDirectionalShadowViewProjection`): the edges of static shadows do not crawl when the camera moves. The shadow of a moving object still changes texel with it.
- The shadow map stores depth in `SurfaceFormat.Single` to avoid the 8-bit quantisation that shows as self-shadowing bands; the `Color` fallback should only serve hardware that does not support that format.
- Lit forward materials and skinned meshes can receive this shadow map if their effective flags allow it.
- By default (`ShadowMode.OccludeDirectLight`), the global ambient and the environment are not shadowed; only the direct directional light is attenuated (see [shadow-settings.md](shadow-settings.md) for `MultiplyLitColor`).
- `CastShadows` of `Point` and `Spot` lights is carried by `PointLight` and `SpotLight`, but `ShadowPass` does not render a shadow map for them: there is no point or spot shadow. See [the review](../audits/retrodoc-review-render-pipeline.md), D9.
- The casters of a transparent queue are ignored by the shadow pass.

## Quick validation

These commands were not run as written. The static validation scene was run on 2026-12-23 from a copy of the built demo output with the same environment variables (see [render-pipeline.md](render-pipeline.md)).

- Runtime build: `dotnet build .\CasaEngine.MonoGame.sln -nologo -p:WarningLevel=0`
- Editor build: `dotnet build .\CasaEngine.Editor\CasaEngine.Editor.csproj -t:Compile -nologo -p:WarningLevel=0`
- Demos build: `dotnet build .\CasaEngine.Demos\CasaEngine.Demos.csproj -nologo -p:WarningLevel=0`

Dedicated static validation:

```powershell
Push-Location .\CasaEngine.Demos
try {
    $env:CASAENGINE_START_DEMO = 'Static shadow validation demo'
    $env:CASAENGINE_CAPTURE_SCREENSHOT_PATH = 'artifacts/validation/static-shadow-validation-demo.png'
    $env:CASAENGINE_CAPTURE_SCREENSHOT_DELAY_MS = '2000'
    dotnet run --project .\CasaEngine.Demos.csproj --no-build
}
finally {
    Pop-Location
}
```

Skinned validation:

```powershell
Push-Location .\CasaEngine.Demos
try {
    $env:CASAENGINE_START_DEMO = 'Skinned mesh demo'
    $env:CASAENGINE_CAPTURE_SCREENSHOT_PATH = 'artifacts/validation/skinned-shadow-demo.png'
    $env:CASAENGINE_CAPTURE_SCREENSHOT_DELAY_MS = '2000'
    dotnet run --project .\CasaEngine.Demos.csproj --no-build
}
finally {
    Pop-Location
}
```

The automated captures produced by these commands are stored in `CasaEngine.Demos/artifacts/validation/static-shadow-validation-demo.png` and `CasaEngine.Demos/artifacts/validation/skinned-shadow-demo.png`. The skinned validation was not run on 2026-12-23. `manual check missing`
