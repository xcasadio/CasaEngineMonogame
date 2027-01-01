# ADR-0229: PBR rendering implementation plan, decisions of the plan (backfill)

- **Status**: Superseded by [ADR-0103](0103-pbr-scope-extends-to-bloom-transparency-skinning-and-local-probes.md)
- **Date**: 2026-11-30 (backfill; plan dated: repository state checked on 2026-08-09, archived on 2026-11-14 without execution)
- **Source**: `docs/tasks/archive/pbr-rendering-implementation-plan.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/pbr-rendering-implementation-plan.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-09.md`

## Context

The plan was about adding a metallic-roughness PBR lighting model (`lit-pbr` material, linear/HDR/tonemapping pipeline, GGX BRDF, IBL, faithful glTF import) alongside Blinn-Phong. None of its 14 tasks was executed (all stayed Todo); it was archived on 2026-11-14 without execution and replaced by `pbr-rendering-tasks.md`, so the decisions below are planned, not implemented by this plan. Other decisions of the plan (E1 to E8) are recorded in ADR-0013, amended by ADR-0103. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **E9**: Phase 1 (prerequisite): the scene would be rendered into an HDR RT when `Mode == LinearHdr` (the D3D11 shadow workaround becomes a special case of the same path), Reinhard or ACES tonemapping (Narkowicz approximation) with exposure at presentation, sRGB encoding `pow(c, 1/2.2)` accepted in V1, sRGB decoding `pow(c, 2.2)` of textures and base colors only (never normal maps, metallic-roughness or non-color data), UI composed after the tonemapping.
- **E10**: Direct BRDF: GGX (Trowbridge-Reitz), Smith height-correlated or Schlick-GGX visibility, Schlick Fresnel, `F0 = lerp(0.04, baseColor, metallic)`, perceptual roughness with `alpha = r*r`; shadows sampled like `LitForward.fx` (same parameters and biases); V1 flat ambient `AmbientColor * AmbientIntensity * occlusion`, isolated in a function so that it can be replaced by IBL; unclamped HDR output.
- **E11**: Texture convention: glTF-style packed metallic-roughness (G = roughness, B = metallic), optional occlusion in channel R or as a separate texture like glTF; bounded `LitPbr.fx` techniques (base color, normal map, metallic-roughness, alpha test, instancing, realistic combinations only, list documented in the file).
- **E12**: New additive `ShaderFeature` flags, without renumbering the existing flags (they take part in the sort keys); `lit-pbr` definition with snake_case keys, groups `Textures`, `Surface`, `Rendering`, flags `AssetReference`, `SupportsOverrides`, `AffectsShaderCompilation`, `AffectsTransparency`; per-instance overrides (`MaterialPropertyBlock`) for `base_color`, `metallic`, `roughness`, `emissive_color`.
- **E13**: IBL: diffuse irradiance by cosine convolution into a small cubemap (32 px), specular cubemap prefiltered by roughness (mips, GGX importance sampling, bounded and documented sample count, roughness to mip `roughness * (mipCount - 1)`), BRDF LUT generated once (split-sum); generation at load or on environment change (`IsDirty`/`Version` cycle), with a cache, never per frame; fallback to the flat ambient without a cubemap; `SpecularIntensity` and `AmbientIntensity` remain the artist's multipliers.
- **E14**: glTF import: extract the PBR factors and texture paths (`BaseColorFactor`, `MetallicFactor`, `RoughnessFactor`, `EmissiveFactor`, `AlphaMode`/`AlphaCutoff`, `DoubleSided`); keep `ConvertRoughnessToSpecularPower` as a compatibility path for `lit-diffuse`; PBR import option by default for glTF; coordination with `docs/tasks/gltf-import-migration-tasks.md` (change only the translation of the materials, not the editor import wiring).

## Consequences

- These decisions are those of a plan that was never executed and was replaced by `pbr-rendering-tasks.md`; they describe what the plan intended, not delivered work.
- The plan fixes that existing `ShaderFeature` flags are not renumbered and that `ConvertRoughnessToSpecularPower` stays as a compatibility path for `lit-diffuse`.
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/pbr-rendering-implementation-plan.md`.
