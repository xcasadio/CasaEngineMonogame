# ADR-0160: Skinned PBR materials and shared transparency

- **Status**: Accepted
- **Date**: 2026-11-25
- **Source**: this chantier: `docs/tasks/skinned-pbr-transparency-tasks.md` on the preserved `feature/skinned-pbr` branch, decisions D1–D6 and approved proposals P1–P5. The correction-only delivery is tracked by [the integration plan](../tasks/archive/iris-fix-integration-tasks.md).

## Context

The skinned model reader retains a base-colour texture, double-sidedness and an alpha cutoff, but not the complete glTF material. The skinned renderer follows the static renderer's transparent pass, so transparent submeshes from the two renderers cannot be ordered together. The skinning PBR path has direct lighting but lacks the texture channels and environment features available to static PBR materials.

The character's historical FBX materials specify a transparent surface whose exported GLB has lost its opacity. The existing white fallback for skinned meshes without a texture is required by [ADR-0157](0157-skinned-meshes-multiply-their-vertex-colour-and-draw-without-a-texture.md); removing it is not a material or transparency solution. The plan's T0.1 records the conversion diagnosis and its sources.

This decision extends the capabilities and limits recorded by [ADR-0111](0111-a-skinned-mesh-may-carry-a-lit-pbr-material.md), [ADR-0116](0116-a-scene-depth-pre-pass-feeds-screen-space-ambient-occlusion.md) and ADR-0157 without rewriting those historical records.

## Decision

- **Shared transparent ordering.** For each view, render static and skinned opaque geometry before one common transparent sequence. Sort at submesh granularity, back to front by the submesh centre in view space, without the existing distance saturation; resolve ties by deterministic submission order. Preserve the surrounding sky, overlay, interface and post-processing order. No order-independent transparency is added.
- **glTF coverage and overrides.** `OPAQUE` ignores source alpha, `MASK` keeps samples where alpha is greater than or equal to the cutoff, and `BLEND` uses source alpha. Preserve the submesh's own coverage when a material is overridden; apply transparency explicitly specified by the override as well, without multiplying a shared texture twice. `BLEND` takes precedence over `MASK` when combining them. Base-colour factors, textures and `COLOR_0` participate in coverage as specified by the plan.
- **Depth and shadows.** An effectively blended submesh tests depth but does not write it, participate in the scene depth pre-pass or cast shadows, even when its alpha is one. Opaque and masked geometry can write depth and cast shadows, with masked samples subject to their coverage test.
- **Composition.** For skinned glTF `BLEND`, alpha-over applies to the complete lit result, including reflections and emission. Keep the existing static PBR premultiplied composition that preserves reflections and emission; do not silently change its appearance. The skinned diffuse path must use blend state and output conventions that avoid double premultiplication.
- **Opt-in imported PBR.** Retain per-submesh glTF PBR material data and expose an additive component option to use it. The option is off by default, copied with the component and not serialized. Material priority is an explicit `PbrMaterial`, then an explicit `Material`, then imported PBR when enabled, then the existing default. Explicit skinned PBR overrides also gain the capabilities below and may therefore change appearance.
- **PBR capabilities.** Support glTF metallic-roughness factors and textures, normal, occlusion and emissive channels, their samplers and UV selections, and `KHR_materials_specular` factors and textures. Support at least `TEXCOORD_0` and `TEXCOORD_1`, preserve tangent handedness and provide the tangent basis needed by normal maps. Extend skinned PBR to the static renderer's image-based lighting, reflection probes and clear-coat capabilities. Unsupported backend combinations must be reported with asset, material and channel context instead of silently choosing different UVs or disabling a feature.
- **Immediate drawing.** Keep the public `RiggedModel.Draw` signature and existing custom effects. Its integrated shader supports the material rules and may sort within that call; only the view pipeline can interleave transparents across renderers or separate immediate calls.
- **Data conversion.** Preserve source material opacity and other supported properties generally during conversion, without naming or singling out a particular mesh, material or demo. Preserve the white fallback. Correct the affected demo assets from verified source data without changing geometry, skinning, animation or textures.

## Consequences

- Transparent intersections and large or deformed submeshes remain approximate because a single centre is sorted for each submesh. Transparent particles and sprites are outside the shared queue's scope.
- Skinned source coverage remains meaningful with overrides, including the default non-PBR path. A blended surface does not contribute to shadows or SSAO depth, even at alpha one.
- Imported PBR stays disabled by default and introduces no scene-format change. Existing explicit PBR overrides can look different as their lighting features are extended.
- Per-channel UVs and samplers, tangent handedness, both skinning modes, and resource ownership need validation on the actual graphics backends. Other glTF extensions, including transmission and refraction, are outside this decision; clear-coat textures remain outside the existing static support.
- Transparent blending, shadow and depth behaviour, shared ordering, resource state and warmed-up allocations require focused CPU and GPU tests. The immediate draw path has only local ordering and custom effects retain their existing contract.
- The FBX-to-PBR roughness conversion used by the diagnosed assets is empirical, not a physically exact conversion. Invalid results are bounded according to the referenced conversion and reported with context.

## Not built at acceptance

The author accepted this decision on 2027-01-01. The acceptance covers the decision, not its realisation. Checked on the code of `d7474c7ac`:

- **Opt-in imported PBR**: no component option exists; `SkinnedMeshComponent` only takes `Material` and `PbrMaterial`.
- **PBR capabilities**: the skinned PBR shader (`skinEffect.fx`) has a flat ambient. It has no image-based lighting, reflection probes, clear coat, nor metallic-roughness, normal, occlusion, emissive or specular textures; the second UV set is not covered.
- No OpenSpec change carries this rest. The suspended work is on the local branch `feature/skinned-pbr` (see the [integration plan](../tasks/archive/iris-fix-integration-tasks.md)); the transparency and coverage corrections are in the engine.
