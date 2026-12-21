# ADR-0295: Per-component tint and blend mode override for skinned meshes

- **Status**: Accepted
- **Date**: 2026-12-08
- **Source**: this chantier: [skinned-tint-blend-tasks.md](../tasks/skinned-tint-blend-tasks.md); the author approved the plan on 2026-12-08 and chose option (a) for P1.

## Context

A game often changes the look of one model instance, frame by frame, without touching the shared asset: a damage flash, a freeze, a fade-out. Common engines do it with per-instance material parameters animated by the game (a `MaterialPropertyBlock` in Unity, an instance shader parameter in Godot).

CasaEngine could not do it for a skinned mesh:

- `SkinnedMeshComponent.Material` and `PbrMaterial` multiply the albedo (`DiffuseColor`) or add light (`EmissiveColor`); neither makes the colour tend towards another colour. `LitDiffuseMaterial.TintColor` and `TintStrength` are read by no path of the skinned meshes. `MaterialPropertyBlock` only serves static meshes.
- A rigged material is blended only if the asset says so (`BLEND`, with the mode of ADR-0292). A component could not put an opaque model in the transparent queue, nor fade it.

## Decision

- **API.** `SkinnedMeshComponent` gets four additive, runtime-only properties, set by the game code: `Vector3 TintColor` (default `Vector3.One`), `float TintAmount` (default 0, clamped to [0, 1]), `RiggedMaterialBlendMode? BlendModeOverride` (default `null`) and `float Opacity` (default 1, clamped to [0, 1]). They are not serialized (neither `Load` nor the editor serializer) and are hidden from the editor grid. No asset format changes.
- **Transport.** The four values travel in `SkinnedMeshInfo` through a new public overload of `SkinnedMeshRendererComponent.AddMesh`. The two existing overloads keep their signature and pass the neutral values.
- **Tint.** `skinEffect.fx` gets two constants, `SkinnedTintColor` and `SkinnedTintAmount`, not pinned to a register. In the two lit pixel shaders (`RiggedModelDraw` and `RiggedModelDrawPbr`, and their dual-quaternion variants), on the final colour (after lighting, emissive, specular and the shadow tint), just before the premultiplication: `color.rgb = lerp(color.rgb, DecodeColor(SkinnedTintColor), SkinnedTintAmount)`. The alpha is not touched; at `SkinnedTintAmount` = 0 the output is identical to the output without the tint. The shadow, depth, normal and debug techniques are not tinted. The constants are set for every drawn mesh and reset to neutral at the end of the flush and when the transparent queue is cleared. They are not part of the shader parameter guard of the coverage path, so a shader that does not declare them keeps that path.
- **Blend mode.** When `BlendModeOverride` is set, every `OPAQUE` and `MASK` primitive of the component is blended: it goes through the transparent queue with `DepthRead` and takes the cached state of ADR-0292 for the requested mode (`Alpha`, `Additive` or `Subtractive`), with a premultiplied output. `Opacity` multiplies the coverage of the override, so for `Additive` and `Subtractive` it weights the contribution (`dst ± rgb · a · Opacity`).
- **Imported `BLEND` primitives (P1, option (a)).** A primitive already `BLEND` in the asset keeps its own mode, as it does under a material override (ADR-0292), and only receives the tint and the opacity. `BlendModeOverride` changes `OPAQUE` and `MASK` primitives only. A game that wants another mode for such a primitive declares it in the asset. Replacing the mode of all the primitives remains possible later as an additive option, without breaking this rule.
- **Passes.** Every call of `SkinnedMaterialCoverage.Resolve` of the renderer (depth prepass, transparent queue, shadow casters, draw) receives the mode and the opacity of the component. A blended component therefore leaves the depth prepass and does not cast shadows, as every blended mesh does today.
- **Immediate draw.** `RiggedModel.Draw` (no component) resets `SkinnedTintAmount` to 0 and has no per-component mode.

## Consequences

- A game can flash, freeze or fade one skinned model instance without a copy of the asset or of its materials.
- The tint is a linear mix of colours in the shader; it imitates no hardware.
- Opaque to blended switches change the draw order class of the model (transparent queue, sorted by depth) and remove its shadow and its depth prepass contribution while the override is set.
- A blended component draws without its own depth write; a model whose primitives overlap shows them in queue order.
- The texture alpha of an opaque primitive counts in the coverage of a component blend, as it does for a transparent material override (the shader multiplies the override coverage by the texture alpha).
- A primitive that the asset blends takes the opacity through its own coverage; the blend mode of the component never replaces its mode. The demo "Skinned tint and blend" shows both rules on the model of the mesh blend modes demo.
- The four properties are not shown or edited in the editor and are not saved in a world; a game sets them from its code. Adding them to the world format is a separate decision.
- The tint costs one `lerp` per pixel of the lit shaders and two effect parameters set per drawn mesh.
- Not covered: static meshes, serialization and editor editing of the four properties, a tint per primitive or per bone, multiplicative modes, shadows and depth prepass for a blended component.
- The constants add one `float3` and one `float` to the pixel constants of `skinEffect.fx`; `skinEffect.fx` compiles without error in the `OPENGL` build (`ps_3_0`, 2026-12-08), so the constant budget of that profile holds (plan point O1).
