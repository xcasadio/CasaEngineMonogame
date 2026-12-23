# World fog

> **Status:** Implemented
> **Verified against:** `063d51f69`
> **Verification:** manual check missing
> **Summary:** The per-world distance fog: the `fog` settings block and its keys, the materials that ignore it, the three modes and the height attenuation, which shaders apply it and which do not, how it is resolved per view, the editor panel and the Fog demo.
> **Code:** `CasaEngine/Framework/Rendering/Environment/FogSettings.cs`, `FogMode.cs`, `WorldEnvironmentSettings.cs`, `EnvironmentResolver.cs`, `EnvironmentShaderBinder.cs` (`BindFog`), `CasaEngine/Content/Shaders/Fog.fxh`, `CasaEngine.Editor/Controls/EntityDetailsPanel.cs`, `CasaEngine.Demos/Demos/FogDemo.cs`

A world can fade what it draws toward a colour with the distance to the eye. The fog is computed per pixel by the shaders, set per world and replaceable per view. A material can ignore it. Decisions: ADR-0321, completed by ADR-0403 (colour intensity and materials without fog). It is off by default: a world without a `fog` block renders exactly as before.

## Settings: the `fog` key

The settings live in `WorldEnvironmentSettings.Fog` (`FogSettings`). They are saved under `fog`, omitted while every field has its default value, and are not part of `EnvironmentAsset`. Keys are read case-insensitively and a key absent from the block keeps its default.

| Field | Key | Default | Effect |
|---|---|---|---|
| `Mode` | `mode` | `Off` | `Off`, `Linear`, `Exponential` or `ExponentialSquared`. |
| `Color` | `color` | (0.5, 0.5, 0.5) | Display colour written as an object `{x, y, z}`, components in [0, 1]. Decoded to linear light where the view needs it (`LinearHdr`), like the ambient colour. |
| `ColorIntensity` | `color_intensity` | 1 | Factor applied to the fog colour after its decoding. Above 1 the fog adds more light, in `LinearHdr` even beyond the display white; below 1 it is darker. A surface gets brighter when the multiplied colour is brighter than its own. At least 0, no maximum. Written only when it is not 1. |
| `Start` | `start` | 10 | Distance where `Linear` starts. |
| `End` | `end` | 100 | Distance where `Linear` reaches its maximum. |
| `Density` | `density` | 0.01 | Density of the two exponential modes. |
| `HeightFalloffEnabled` | `height_falloff_enabled` | false | Thins the fog above `Height`. |
| `Height` | `height` | 0 | World altitude (`y`) at and below which the height attenuation has no effect. |
| `HeightFalloff` | `height_falloff` | 0.1 | Rate of the exponential decrease of the fog above `Height`. |
| `MaxOpacity` | `max_opacity` | 1 | Upper bound of the fog amount, in [0, 1]. Below 1, distant surfaces keep a part of their own colour. |

A non-finite value becomes the default of its field, a negative `start`, `end`, `density`, `height_falloff` or `color_intensity` becomes 0, and `max_opacity` and the colour components are bounded to [0, 1]. The data enforces no constraint between `start` and `end`; the shader guards `end <= start`.

Every `Load`, `ResetToDefaults` and `CopyFrom` of the world settings raises their version, so loading a world without a `fog` block into an object that had fog resolves to `Off`. After changing a field in code, call `MarkDirty()`.

```csharp
var fog = world.EnvironmentSettings.Fog;
fog.Mode = FogMode.Exponential;
fog.Color = new Vector3(0.62f, 0.68f, 0.76f);
fog.Density = 0.035f;
world.EnvironmentSettings.MarkDirty();
```

## What the shader computes

`Fog.fxh` (`ApplyFog(color, positionWS, fogColorScale)`):

- The distance is the spherical distance from the eye to the surface, `length(PositionWS - EyePosition)`, so the fog does not move when the camera turns.
- `Linear`: `(d - start) / (end - start)`. `Exponential`: `1 - exp(-density * d)`. `ExponentialSquared`: `1 - exp(-(density * d)^2)`. The result is bounded to [0, 1] and then multiplied by `MaxOpacity`.
- Height attenuation: the distance is scaled by the mean of `exp(-falloff * max(y - height, 0))` along the segment from the eye to the surface (closed form of the integral), so the fog is full density at and below `height` and thins above it.
- The colour is `lerp(color, FogColor * fogColorScale, factor)`. `fogColorScale` is 1, except in the PBR shader where the diffuse terms are premultiplied by the opacity: it is then that opacity, so a transparent surface keeps its translucency in the fog. Opaque and alpha-tested PBR techniques use 1.
- `FogColor` already holds the colour intensity: `decode(color) * color_intensity` in `LinearHdr`, `color * color_intensity` in `Legacy` (`ResolvedEnvironmentSettings.EffectiveFogColor`). In `LinearHdr` a value above 1 stays in the HDR target until the tonemapping; in `Legacy` the target clamps the result of the blend.
- In `skinEffect.fx` the fog comes after the per-component tint (`TintColor` and `TintAmount`, ADR-0295) and before the optional premultiplication, so a tinted mesh is fogged like any other.
- With `Off`, or with `FogDisabled` at 1, the function returns its input untouched, so the image is identical bit for bit.

The constants (`FogMode`, `FogColor`, `FogDistanceParameters`, `FogHeightParameters`) are written by `EnvironmentShaderBinder.BindFog`, called by `ShaderBindCache.BindGlobals`; while the mode is `Off` only the mode is written. `FogDisabled` is a constant of the material: each `Bind` of `LitDiffuseMaterial`, `LitPbrMaterial` and `UnlitTextureMaterial` writes it at every draw, 0 included, so an exempted object does not change the next one.

To brighten a distant surface without washing out its texture, use a strong intensity with a far `end`: the fog amount stays small, so the surface keeps most of its own colour while the fog adds light. With a colour close to the mean colour `m` of the surface, `Linear`, `start` 0 and an intensity `k`, the mean colour at distance `d` is `m * (1 + (k - 1) * d / end)`.

## Coverage

| Applied | Not applied |
|---|---|
| The pixel-lit forward techniques of `LitForward.fx` (`LitForward_PixelLighting_*`); every colour technique of `LitPbr.fx`; the two colour pixel shaders of `skinEffect.fx` (Blinn-Phong and PBR); both techniques of `UnlitTexture.fx`, so also the 3D quads drawn with it, such as the surface of `TileMapSurfaceComponent` and the panel of `WorldUIComponent`. | The vertex-lit techniques of `LitForward.fx` (nothing selects them); `RiggedModel.DrawImmediateMesh` (reached only by a test); the instanced static path (no producer enables it); the depth, shadow, normal and debug passes; particles, sprites, tilemaps drawn by the sprite path (`TileMapComponent`), 3D lines and the image background. |

The cubemap sky is not covered, by decision (ADR-0321): it stays untouched, with no blend toward the fog colour near the horizon. Match the sky colour at the horizon to the fog colour in the sky content if the seam shows.

## Materials without fog

The property `disable_fog` of the three built-in definitions (`MaterialBase.DisableFog`, false by default) removes the fog from everything drawn with that material, static or skinned, whatever the settings of the world. Use it for a backdrop whose picture already holds its haze. There is no per-slot override: an exempted object uses its own material.

A game shader that includes `Fog.fxh` must declare `float FogDisabled` before the include. A custom `MaterialBase` drawn with one of the built-in shaders must write it in its `Bind` (`ShaderParameterNames.FogDisabled`, 0 or 1), as the built-in materials do: the constant keeps the value of the previous draw.

## Per view

`EnvironmentResolver.Resolve` copies the fog fields from `view.EnvironmentOverride ?? world.EnvironmentSettings` into `ResolvedEnvironmentSettings`, so a view can set its own fog by overriding the environment (the override replaces the settings as a whole). `EffectiveFogColor` is the colour decoded for the view.

## Editor

Selecting the world root in the hierarchy shows a `Fog` section in the inspector (`EntityDetailsPanel.BuildWorldPropertyEditors`) with mode, colour, colour intensity, start, end, density, height attenuation, height, height falloff and max opacity. Every change goes through the editor history (undo and redo) and marks the settings dirty, so it is visible at once in the viewport and saved with the world. `Disable Fog` is a check box of the material inspector, section `Advanced` ([materials-and-shaders-editor.md](../editor/materials-and-shaders-editor.md)).

## Fog demo

`FogDemo` (title `Fog`, theme Rendering) draws a ground and eight columns of objects that recede in four rows: lit diffuse, opaque PBR, alpha-tested PBR (base colour texture with an alpha of 0.5), transparent PBR, unlit, two skinned characters (Blinn-Phong and PBR) and unlit with a material that ignores the fog. Keys (actions of `demos-input.buttonsMapping`): `M` goes through the modes, `H` toggles the height attenuation, `F` picks the field (start, end, density, height, height falloff, max opacity, colour, colour intensity), and `Page Up` / `Page Down` (or the numpad `+` / `-`) raise or lower it (the colour field goes through four colours). The values read in the corner of the screen. Harness variables: `CASAENGINE_FOG_DEMO_MODE` (`off`, `linear`, `exponential`, `exponentialsquared`) and `CASAENGINE_FOG_DEMO_HEIGHT=1`.
