# ADR-0321: Fog settings are a world environment block resolved per view

- **Status**: Proposed
- **Date**: 2026-12-07
- **Source**: this chantier: `docs/tasks/fog-depth-warp-entity-shift-tasks.md` (decisions D3 and D5 to D7, arbitrated by the author on 2026-12-07), branch `chantier/fog-depth-warp-entity-shift`. Replaces in part ADR-0236 E14.
- Renumbered from ADR-0288 on 2026-12-21 when origin/main was merged (its ADR-0288 is another decision)

## Context

- The engine has no fog. ADR-0236 E14 postponed a linear fog and described, for a future realization, an opt-in block (colour, near, far, disabled by default) applied at the end of the pixel shader, with its constants carried by `ForwardLightBinder`.
- `WorldEnvironmentSettings` holds the environment of a world. `ColorPipelineSettings` is the precedent of an optional world-owned block: it has `IsDefault`, it is omitted at save time while every field has its default value, and it is not part of `EnvironmentAsset`. `RenderView.EnvironmentOverride` replaces the world settings for one view, and `EnvironmentResolver.Resolve` caches the resolved value per view.
- The resolved-environment cache is reused while the source is clean and its `Version` is unchanged. `ResetToDefaults`, `Load` and `CopyFrom` of a clean source did not change the version, so loading a world without a block into an object that had one would keep the previous resolution.
- A display colour is decoded to linear light in C# when `LinearColorActive` is set (`EffectiveAmbientColor`), and that flag is set after the cache is read.

## Decision

- **D5, data.** A world-owned `fog` block in `WorldEnvironmentSettings`, on the model of `ColorPipelineSettings`: `FogSettings` with `IsDefault`, `Load`, `Save`, `CopyFrom` and `ResetToDefaults`. The block is omitted at save time while it is default and a stale key is removed; it is not part of `EnvironmentAsset`. Fog is off by default.
  - Keys: `mode` (`Off`, `Linear`, `Exponential`, `ExponentialSquared`), `color`, `start`, `end`, `density`, `height_falloff_enabled`, `height`, `height_falloff`, `max_opacity`. Keys are read case-insensitively; a key absent from the block keeps its default.
  - `color` is a display colour written as an object `{x, y, z}` like `ambient_color`, with components in [0, 1].
  - Defaults: mode `Off`, colour (0.5, 0.5, 0.5), start 10, end 100, density 0.01, height falloff disabled, height 0, height falloff 0.1, max opacity 1.
  - Normalization: a non-finite value becomes the default of the field, a negative `start`, `end`, `density` or `height_falloff` becomes 0, `max_opacity` and the colour components are clamped to [0, 1] (a non-finite colour component becomes 0), `height` is any finite value. The data enforces no constraint between `start` and `end`: the shader guards `end <= start`.
  - Every `Load`, `ResetToDefaults` and `CopyFrom` increments the version of the settings, whatever the content, so the per-view cache always resolves again. `Load` gets it through `ResetToDefaults`. The convention "change a field, then `MarkDirty`" is unchanged.
- **D5, resolution.** `ResolvedEnvironmentSettings` carries the fog fields, copied by `EnvironmentResolver.Resolve` from `view.EnvironmentOverride ?? world.EnvironmentSettings`, so fog is set per world and per view. `EffectiveFogColor` decodes the display colour when `LinearColorActive` is true, after the cache is read. `CreateLegacy` and the default value are fog-neutral (`Off`, max opacity 1).
- **D6, distance and composition (applied by the shader tasks of the plan).** The distance is the spherical distance to the eye, `length(PositionWS - EyePosition)`. The height attenuation is an exponential of `PositionWS.y` integrated along the ray. Where a shader premultiplies its diffuse terms by the opacity (the PBR shader), the fog colour is scaled by that same factor before the blend, `color = lerp(color, FogColor * diffuseOpacity, f)`; elsewhere `color = lerp(color, FogColor, f)`, applied before any premultiplication step. With the mode `Off`, `f = 0` and the output is unchanged.
- **D7, coverage (applied by the shader tasks of the plan).** Fog applies per pixel in the pixel-lit forward lit techniques, the colour techniques of the PBR shader, the colour techniques of the skinned shader and the unlit textured shader. It does not apply to the vertex-lit forward techniques (no code selects them), to `RiggedModel.DrawImmediateMesh` (reached only by a test), to the instanced static path (no producer sets its feature flag), to particles, sprites, tilemaps, 3D lines or the image background. The cubemap sky is not fogged and has no horizon blend setting: the sky stays untouched (decided 2026-12-08).
- **ADR-0236 E14.** The decision of E14 that fog was left unimplemented, and its sketch of a block with `FogEnabled` and constants in `ForwardLightBinder`, is superseded by this record; the rest of ADR-0236 is unchanged.

## Consequences

- An existing world is saved byte for byte as before: the `fog` key appears only when a field differs from its default. A world saved with fog and loaded by an engine that does not know the key ignores it.
- This record adds data and its resolution only: no shader reads the values yet, so there is no visual effect until the shader tasks of the plan land.
- The version now moves on every load, reset and copy, so a view resolved before such a call resolves again on its next frame. The cost is one resolution per such call, not per frame.
- `max_opacity` below 1 keeps a floor of unfogged colour at any distance.
- The status stays Proposed until the author has tried the feature.
