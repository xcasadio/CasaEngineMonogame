# ADR-0403: Fog has a colour intensity and a material can ignore it

- **Status**: Accepted
- **Date**: 2026-12-23
- **Source**: this chantier: OpenSpec change `add-fog-color-intensity` (`openspec/changes/add-fog-color-intensity/design.md`), approved by the author on 2026-12-23. Completes ADR-0321.
- The number is provisional: it is fixed when the branch is integrated.

## Context

- The fog of ADR-0321 blends every surface toward a display colour whose components are in [0, 1]. It can therefore fade a bright surface or lighten it up to the display white, but it cannot add light in `LinearHdr`, and it flattens the texture as soon as the wanted brightening is strong.
- It applies to every surface drawn by a covered shader. A backdrop whose picture already holds its haze receives a second one.
- A constant of an effect keeps its last value until it is written again, and DesktopGL drops the initial values of HLSL constants. `EnvironmentShaderBinder.BindFog` writes the fog constants only when the shader changes.

## Decision

- **Colour intensity.** `FogSettings.ColorIntensity` (key `color_intensity`, default 1) multiplies the fog colour after its decoding: `decode(color) * intensity` in `LinearHdr`, `color * intensity` in `Legacy`. `color` stays a display colour in [0, 1]. The minimum is 0 and there is no maximum; a non-finite value becomes 1. The key is written only when the value is not 1. The multiplication is done once per view, in `ResolvedEnvironmentSettings.EffectiveFogColor`, so no shader changes for it.
- **Materials without fog.** The boolean property `disable_fog` (default false) of the three built-in definitions, `MaterialBase.DisableFog` at run time, exempts everything drawn with the material, static or skinned. The switch is on the material only: there is none on the component, and no per-slot override.
- **Constant.** `Fog.fxh` reads `FogDisabled`. The material writes it in its `Bind` at every draw, 0 included.

Alternatives set aside: colour components above 1 (the colour editor and the file format describe a display colour); a switch on the component (a second place to look for the same answer, and the skinned and static paths would both need a per-draw constant); a second technique without fog (doubles the techniques of four effects).

## Consequences

- An existing world or material is saved byte for byte as before and renders the same image.
- An intensity above 1 with a far `end` brightens distant surfaces and keeps the contrast of their textures.
- In `Legacy` the target clamps the result of the blend to the display white.
- A game shader that includes `Fog.fxh` must declare `FogDisabled`, otherwise it no longer compiles.
- An older engine refuses a material that sets `disable_fog`, because it does not know the property.
- One more constant is written per draw of a built-in material.
- Accepted by the author on 2026-12-23 ("brouillard OK"), after opening a DBZ Legends arena that uses both settings in the editor and playing it.
