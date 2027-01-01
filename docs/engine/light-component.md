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

## Lighting layers

A light reaches the models that share at least one lighting layer with it ([ADR-0608](../decisions/0608-lighting-layers-choose-the-lights-of-a-model-and-a-model-can-replace-the-ambient.md)).

- `LightComponent` has `LightingLayers`, and so have the components derived from `PrimitiveComponent` (`StaticModelComponent`, `SkinnedMeshComponent`). It is a mask of 16 layers, `Layer1` to `Layer16`, with `None` and `All`. `Default` is `Layer1`.
- Nothing has to be set: every light and every model is on the first layer, so every light reaches every model.
- To give a character its own light, put both on a layer: `LightingLayers.Layer2`. The character then leaves the lights of the first layer, the sun included. Keep `Layer1 | Layer2` on the character to add its light to the others.
- A model on `None` receives no light; its ambient remains.
- The parts of a static model follow the component of the model.
- The layers are only about the light a model receives. The ambient does not follow them: see [The ambient of a model](#the-ambient-of-a-model). Neither does the shadow a model casts.
- The shadow of the sun is received by the models the sun reaches. A character taken off the layer of the sun shows none, and still casts its own on the floor; `CastShadows` turns that off.

```csharp
hero.LightingLayers = LightingLayers.Layer1 | LightingLayers.Layer2; // the sun and the light of the hero
heroLight.LightingLayers = LightingLayers.Layer2;                    // reaches the hero only
```

The ceiling of 8 lights of each type counts per layer mask and per view: two characters on two layers can each have 8 directional lights. The lights are chosen once for each different mask of a view. Each change of mask between two draws sends the lights to the shader again, so give the same mask to the models that are lit alike.

The demo `Lighting layers` shows three identical characters, each on its layer.

![Three identical characters on one floor: a warm one, one lit by a green lamp and a blue one; their shadows are on the floor](../images/engine/lighting-layers.png)

## The ambient of a model

`AmbientOverride` of a model component is a display colour that replaces the ambient of the world for that model: its colour, its intensity and the diffuse light of its environment map. `Color.Black` is no ambient at all, and `null`, the default, keeps the one of the world.

- The reflections of the environment map do not change.
- A `lit-diffuse` material shows an ambient only when its `ambient_color` is not black, which is its default. A material without lighting never shows one.

![The Inspector of a skinned mesh: under Rendering, Lighting Layers shows 2 and Ambient Override a ticked box with a blue colour](../images/editor/editor-inspector-model-lighting.png)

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
- A light and a model component also write `lighting_layers` when it is not the default: the names of the layers separated by commas (`"Layer1, Layer3"`), `"All"` or `"None"`. A model component writes `ambient_override`, a colour object, when it has one. A value that cannot be read gives a warning and the default.
- `RenderPipeline` does not depend directly on `LightComponent`.
- The runtime collection goes through `IRenderLightSource`, then `WorldLightCollector`.
- `LightingContext` carries only the visible lights; the forward GPU binding goes through `ForwardLightBinder`.

## Limits of the shadow workflow

- The forward pipeline supports one directional shadow map: the one of the first active directional light whose `CastShadows` is `true` (`ShadowPass`), whatever its lighting layers, when `Shadows.Enabled` is true. Leave `CastShadows` off on a light reserved to some layers, or to `None`: placed before the sun in the world, it would take the shadow map from it. A model lit by a directional light of its own gets no shadow from it.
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
