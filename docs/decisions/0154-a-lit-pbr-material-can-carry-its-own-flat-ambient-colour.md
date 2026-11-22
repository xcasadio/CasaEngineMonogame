# ADR-0154: A lit-pbr material can carry its own flat ambient colour

- **Status**: Proposed
- **Date**: 2026-11-21
- **Source**: this chantier: `ai-agent/tasks/render-fidelity-tasks.md`, decision D1 and point P2, task T1 (requested by the RacingGame plan `ai-agent/tasks/rgce-render-fidelity-tasks.md` of the game repository, slices F1 to F3, on the author's answers of 2026-11-21)
- Renumbered from ADR-0146 on 2026-11-22 when origin/main was merged (its ADR-0146 is another decision)

## Context

- The original RacingGame gives some materials (terrain, decor) a flat ambient of their own: the ambient colour of the material multiplies the texture of the material and is added to the pixel, whatever the light. `lit-diffuse` has a key `ambient_color` that plays this role (it multiplies the ambient term of the world); `lit-pbr` has no equivalent: its ambient comes only from the world (flat ambient or IBL) and is multiplied by the occlusion of the material.
- In `LitPbr.fx` (`ShadePbr`) `linearBaseColor` is the decoded base colour, the base texture and the detail texture already applied (`SamplePbrBaseColor`). The occlusion multiplies only the ambient diffuse and specular parts (`ComputePbrAmbient`). The pixel is the sum of the direct diffuse, the direct specular, the ambient diffuse, the ambient specular and the emissive, then `ApplyShadowTint` applies the tint of the `MultiplyLitColor` mode (ADR-0102) to all of it except the emissive.
- The uniform name `MaterialAmbientColor` already exists in `LitForward.fx` and `skinEffect.fx`, where it multiplies the ambient term of the world. A `lit-pbr` material on a skinned mesh is drawn by `skinEffect.fx`: writing that name from `LitPbrMaterial.Bind` would change its lighting.
- The scalar and colour keys of `lit-pbr` added after the first version follow one pattern (ADR-0115, ADR-0117, ADR-0126): a definition key, a name in `ShaderParameterNames`, a property of `LitPbrMaterial` written by `Bind` every bind, a line in `MaterialCompiler.CreateLitPbrMaterial`, a constant of `LitPbr.fx` without a reserved slot, and no shader permutation.
- The `.material` serializer writes every value that is set, zero included (`MaterialAssetJsonSerializer`, `MaterialAsset`): a material that never sets a key writes nothing for it.

## Decision

- **Key.** `lit-pbr` gains `ambient_color`: a three-component colour (`Vector3`), a display colour like `base_color` and `emissive_color`, default (0, 0, 0), group Lighting, shown in the editor by a colour picker. It has no flag: no per-instance override and no `AffectsShaderCompilation`. `LitPbrMaterial.AmbientColor` carries it and `MaterialCompiler` reads it.
- **Uniform.** `Bind` writes the constant `PbrMaterialAmbientColor` (`ShaderParameterNames.PbrMaterialAmbientColor`) every bind. The name differs from `MaterialAmbientColor` on purpose (see Context). The constant has no reserved `_cb` slot, and there is no shader permutation, no `ShaderFeature` and no change to `RenderFeatureResolver`.
- **Shader.** In `ShadePbr`, after the sum of the terms and after `ApplyShadowTint`, when the sum of the three components of `PbrMaterialAmbientColor` is above 0: `materialAmbient = linearBaseColor * DecodeColor(PbrMaterialAmbientColor) * diffuseOpacity`, multiplied by `ComputeShadowTint(lightResult.ShadowFactor)` in the `MultiplyLitColor` mode, then `color += materialAmbient`. At (0, 0, 0) the branch does not run and the pixel is the one of a material without the key. The term is placed after the tint on purpose: a branch between the sum and `ApplyShadowTint` changes the code the compiler writes for the tint (it stops reducing the lit colour minus the emissive to the sum without the emissive), and the pixels of a material without the key then differ from the ones of the previous shader in the last bit, on a shadowed pixel with a non-zero emissive in the `MultiplyLitColor` mode.
- **Reading of the base.** The term multiplies the decoded base colour of the pixel, the detail texture included, whatever the `metallic` value. It does not multiply the diffuse part of the physical model (which `metallic` would cancel): it is the ambient of a material from before the PBR, not a physical term.
- **Occlusion and shadow.** The occlusion of the material does not apply to it (it serves to cut the light of the sky on a material while it keeps its own ambient). It receives the tint of the `MultiplyLitColor` mode like the rest of the lit pixel (the shader multiplies it by the tint, which gives the same product as a term added before `ApplyShadowTint`); in the default shadow mode it is not shadowed.
- **Serialization.** No change. A `.material` file that does not set the key carries no node for it and reads as (0, 0, 0); a (0, 0, 0) set explicitly is written like any other value.
- **Documentation.** `docs/engine/pbr-rendering.md` and `docs/engine/materials-workflow.md`.

## Consequences

- Additive: a material file without the key reads (0, 0, 0), compiles to the same features and the same technique, and renders as before; the guard of the shader skips the new code at the default, it does not rely on a calculation that would give the same value.
- The term is not physical: it adds light that no source emits, on metals as on dielectrics, and on a face turned away from every light. It is meant to reproduce an original material, not to light a new scene.
- In the default shadow mode the term is not shadowed, so a surface in shadow keeps it whole; only the `MultiplyLitColor` mode darkens it.
- Limits: the skinned path (`skinEffect.fx`) is not covered, so a `lit-pbr` material on a skinned mesh ignores the key; `lit-diffuse` and the ambient of the world are unchanged. The editor lists the key under the Emission category of the `lit-pbr` material (`MaterialDefinitionEditorRegistry`), as a colour picker, without code of its own.
- One more `DecodeColor` call in `ShadePbr`: the tests that count the occurrences in `LitPbr.fx` expect five.
