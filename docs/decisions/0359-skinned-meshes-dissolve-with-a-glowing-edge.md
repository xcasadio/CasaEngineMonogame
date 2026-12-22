# ADR-0359: Skinned meshes dissolve with a glowing edge

- **Status**: Proposed
- **Date**: 2026-12-22
- **Source**: this chantier: [model-dissolve-tasks.md](../tasks/model-dissolve-tasks.md), approved on 2026-12-22 by the coordinator on behalf of the author after an independent verification (reservations R1 to R7 applied); open points P1 to P10 taken at their recommendation, P6 decided by the coordinator (`.vfx` version 8).

## Context

A game wants a body to disappear piece by piece: the surface is eaten by irregular patches whose border glows, and the eaten part grows until nothing is left. The need is generic: a dissolve effect on a skinned mesh, with a glowing edge whose look is set by the content and edited in a `.vfx` asset ([ADR-0324](0324-visual-effect-assets.md)).

What the engine had at `a065f1ec1`:

- `skinEffect.fx` already rejects pixels with `clip`: the legacy alpha test `ApplySkinnedAlphaTest` on `AlphaCutoff` and the `MASK` coverage of `ComputeSkinnedCoverage`. The shadow depth and scene depth pixel shaders go through the same coverage function; the nearest layer depth pass of [ADR-0316](0316-skinned-meshes-can-blend-their-nearest-layer-only.md) reuses the technique of the colour pass. There is no noise, no per-component animated threshold and no edge band.
- The per-component runtime values of `SkinnedMeshComponent` (final tint of [ADR-0295](0295-per-component-tint-and-blend-mode-override-for-skinned-meshes.md), base tint of [ADR-0296](0296-per-component-base-colour-tint-for-skinned-meshes.md), opacity, blend override, layering) travel in `SkinnedMaterialValues`, through `SkinnedMeshRendererComponent.AddMesh`, and are captured with the pose when the body is drawn at the render time of its clock ([ADR-0351](0351-visual-effects-drawn-at-the-render-time-of-their-clock.md)).
- The shadow pass and the scene depth pre-pass always set their technique on the built-in `skinEffect.fx`, whatever the material of the mesh (`DrawRiggedMeshShadowCaster`, `DrawSceneDepthMesh`).
- In a blended mode (`alpha`, `additive`, `subtractive`) a skinned body casts no shadow: `DrawRiggedModelShadowCasters` skips the primitives whose coverage is blended.
- The vertex shader receives the bind position of the vertex, before the bones. When morph targets are active, `SkinnedMeshAnimationRuntime.GetVertexBufferOverride` replaces the vertex buffer by a morphed one: the position received is then the bind position after the morph.
- `Texture3D` is used nowhere in the engine.

Common engines do this effect in the material of the object, not in a post-process: a noise read on the surface, a threshold that rejects pixels, an emissive edge.

- Unity: the *Alpha Clip Threshold* block of the master stack rejects a pixel whose alpha is under the threshold ([HDRP, Lit Master Stack reference](https://docs.unity3d.com/Packages/com.unity.render-pipelines.high-definition@16.0/manual/lit-master-stack-reference.html); [URP, Canvas Shader Graph](https://docs.unity3d.com/Packages/com.unity.render-pipelines.universal@16.0/manual/canvas-shader.html)); the *Simple Noise* node gives a value noise in [0, 1] ([Simple Noise node](https://docs.unity3d.com/Packages/com.unity.shadergraph@14.0/manual/Simple-Noise-Node.html)); the *Step* node compares a value with a threshold ([Step node](https://docs.unity3d.com/Packages/com.unity.shadergraph@14.0/manual/Step-Node.html)). No official page read describes the whole assembly in one example.
- Unreal: a *Masked* material has an *Opacity Mask* input cut at *Opacity Mask Clip Value* ([Material Inputs](https://dev.epicgames.com/documentation/en-us/unreal-engine/material-inputs-in-unreal-engine)); *Dither Opacity Mask* and *DitherTemporalAA* soften the edge with temporal anti-aliasing ([Material Properties](https://dev.epicgames.com/documentation/en-us/unreal-engine/unreal-engine-material-properties); [Stylized Rendering Materials, 4.27](https://dev.epicgames.com/documentation/en-us/unreal-engine/stylized-rendering-materials?application_version=4.27)).
- Godot: a `fragment` function can `discard`, at a cost on the depth pre-pass ([Shading language](https://docs.godotengine.org/en/stable/tutorials/shaders/shader_reference/shading_language.html)); `ALPHA_SCISSOR_THRESHOLD` rejects under an alpha threshold and `EMISSION` accepts values above 1 ([Spatial shaders](https://docs.godotengine.org/en/stable/tutorials/shaders/shader_reference/spatial_shader.html)).

## Decision

- **Option A: the dissolve is built into the skinned mesh shader.** `skinEffect.fx` gets the effect, driven by per-component runtime values like the tints of ADR-0295 and ADR-0296, and animated by `bound_meshes` tracks of a `.vfx`.
- **Shader law.** For every pixel of the lit techniques and of the depth techniques, when the amount `a` is above 0:
  - `p = bind position x S + offset(seed)`, where `S` is `dissolve_noise_cells` divided by the largest dimension of the bind box of the whole model, computed once, at the first draw of a skinned model, not at load, then kept while its meshes do not change (P2);
  - `n = noise(p)` in [0, 1), a 3D value noise computed in the shader: a hash of the eight lattice corners without `sin`, a smoothed trilinear interpolation, one octave (P1, P3);
  - `a >= 1`: the pixel is rejected; otherwise `n < a`: rejected; `a <= n < a + w`: the pixel takes the edge colour; otherwise it is unchanged.
- **Edge (P4).** The edge **replaces** the final colour by `DecodeColor(edge colour)`, after the final tint of ADR-0295 and before the premultiplication. It is neither lit nor tinted; its coverage is the coverage of the surface (the opacity applies). The depth techniques only reject.
- **Neutral.** The test of the amount carries `[branch]`, checked in the compiled output: at `a = 0` the branch is not taken and the output is the output before this change.
- **Constants.** `SkinnedDissolveAmount` (`float`), `SkinnedDissolveEdgeColor` (`float3`), `SkinnedDissolveEdgeWidth` (`float`), `SkinnedDissolveNoise` (`float4`: scale, offset xyz), not pinned to a register and outside the `HasParameter` guard of the coverage path. A `float3` interpolator of the bind position is added to the colour, shadow depth and scene depth vertex outputs.
- **All passes that draw the surface reject the same pixels (P8).** The colour pass, the nearest layer depth pass, the shadow pass and the scene depth pre-pass all receive the values. In a blended mode the body casts no shadow, as before: the rule then holds for the scene depth pre-pass and the nearest layer only. A separate shadow threshold is not offered.
- **Runtime API.** `SkinnedMeshComponent` gets five runtime-only properties, not serialized, hidden from the editor grid, copied by the copy constructor:

  | Property | Default | Bounds |
  |---|---|---|
  | `float DissolveAmount` | 0 | [0, 1], NaN to 0 |
  | `Vector3 DissolveEdgeColor` | (1, 1, 1) | components >= 0, no upper bound, non-finite to 0 (rule of ADR-0296) |
  | `float DissolveEdgeWidth` | 0 | [0, 1], NaN to 0 |
  | `float DissolveNoiseCells` | 8 | > 0; a value <= 0 or non-finite throws on assignment |
  | `uint DissolveSeed` | 0 | none |

- **Transport (P5).** A public `readonly struct SkinnedDissolve` groups the five values; one new public overload of `SkinnedMeshRendererComponent.AddMesh` takes it as its last argument, and the existing overloads pass `SkinnedDissolve.None`. `SkinnedMaterialValues` carries it, so the capture at render time and the cut of a placement follow it. The amount is reset to 0 where the tints are reset; the immediate draw `RiggedModel.Draw` resets `SkinnedDissolveAmount` to 0.
- **`.vfx`.** Three tracks of `bound_meshes`: `dissolve_amount` (`Number`, [0, 1]), `dissolve_edge_color` (`Color`, components >= 0, above 1 allowed), `dissolve_edge_width` (`Number`, [0, 1]); and an element key `dissolve_noise_cells` (number > 0, written only when it differs from 8). They are allowed on `bound_meshes` only. The seed is the seed of the effect instance plus the index of the element, as for particles. The values are recorded when the element starts and restored when it ends, unless `keep_at_end`. The dissolve tracks set no implicit blend mode ([ADR-0338](0338-bound-mesh-opacity-defaults-to-alpha-blending.md) is unchanged).
- **Version 8 (P6).** A file that uses one of these keys is written in version 8, a single constant `DissolveVersion`, set last in `Save` since it is the highest; existing files are read and written back byte for byte. The parallel chantier of mesh motion takes versions 6 and 7; the reader accepts 6 and 7 without the new keys until it is merged. If this chantier is merged first, the merge chooses between keeping 8 with a gap that the reader accepts, or renumbering to 6.
- No material or model format changes.

### Rejected options

- **B, a project `.fx` effect as the material of a skinned mesh, driven by a generic shader parameter track.** The path exists only in part and is not proven on a skinned mesh: the material of a `SkinnedMeshComponent` is a runtime `LitDiffuseMaterial`, not serialized; the technique is chosen by the material from its own shader; every project effect would redeclare the skinning, the coverage and the lighting; no per-instance parameters exist for skinned meshes; a parameter track named by a string is less editable than a typed track. Above all, the shadow pass and the scene depth pre-pass do not go through the shader of the material: they set their technique on the built-in `skinEffect.fx`. With B an eaten body would keep a whole shadow and a whole depth, unless both paths were rebuilt, which contradicts P8. That is a rendering architecture chantier much larger than the need. B stays possible later without breaking A.
- **Extending `MaterialPropertyBlock` to skinned meshes.** It is only another transport: the shader code still has to be written in `skinEffect.fx`, and ADR-0295 and ADR-0296 already chose the per-component transport.
- **C, a screen-space mask in a post-process.** It needs a target per entity, the noise slides when the camera moves, and neither the shadow nor the depth follow.

## Consequences

- A `.vfx` can make any skinned body dissolve, in the opaque path and in every blend mode, with an editable edge; the editor of effects inherits the tracks from the property table.
- One more effect in the built-in shader: a cost per pixel while the amount is above 0, none otherwise as long as the compiled branch stays a real branch. Every other surface effect would need its own constants.
- Known limits:
  - **Morph targets (P9):** the noise is read on the position the vertex shader receives, after the morph; it slides on the parts a morph moves. No separate bind position in this chantier.
  - **Meshes in different vertex spaces (P2):** a model made of meshes whose vertices are in different spaces has a discontinuous noise between them.
  - **One octave (P3):** a second one only if the recipe asks for it and the `ps_3_0` budget allows it.
  - **Hard edge:** no temporal dithering, the engine has no TAA.
  - **Eaten part not linear in the amount (P10):** a value noise is not uniformly distributed; the curve is measured during the recipe and shaped by the keys and the interpolation of the track.
  - **No shadow in a blended mode (P8),** as before this chantier.
  - **Version 8 can be renumbered at the merge (P6).** A renumbering touches the constant and `CurrentVersion`, the order in `Save`, the tests that check the version, the `"version"` of the sample, `docs/engine/visual-effects.md` and this record.
- Deferred: dissolve of static meshes and trails, a project noise texture or a noise read on the UVs, a soft or additive edge, a separate shadow threshold, serialization of the values in a world, a dedicated cutscene action.

See also: [ADR-0295](0295-per-component-tint-and-blend-mode-override-for-skinned-meshes.md), [ADR-0296](0296-per-component-base-colour-tint-for-skinned-meshes.md), [ADR-0316](0316-skinned-meshes-can-blend-their-nearest-layer-only.md), [ADR-0324](0324-visual-effect-assets.md), [ADR-0338](0338-bound-mesh-opacity-defaults-to-alpha-blending.md), [ADR-0351](0351-visual-effects-drawn-at-the-render-time-of-their-clock.md).
