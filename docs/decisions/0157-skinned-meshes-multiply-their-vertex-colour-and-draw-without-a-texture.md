# ADR-0157: Skinned meshes multiply their vertex colour into the base colour and are drawn without a texture

- **Status**: Proposed
- **Date**: 2026-11-23
- **Source**: this chantier: `ai-agent/tasks/skinned-vertex-colour-step-animation-tasks.md` (decisions D1 and D2, arbitrations P2, P3 and P4, tasks T0.1, T1.1 and T1.2)

## Context

A character made of rigid parts (every vertex follows a single bone, most meshes have no texture, the colour comes from the vertices) must be drawn with the lighting of the engine. Verified on the code before the work:

- `GltfRiggedModelReader` read `COLOR_0` into the `Color` field of `VertexPositionTextureNormalTangentWeights` (opaque white when absent), but `skinEffect.fx` had no `COLOR0` input: both draw vertex shaders wrote the constant (1, 1, 1, 1). The PBR pixel shader ignored the vertex colour and the scene depth pass read only the alpha of the texture.
- glTF defines `COLOR_0` in linear space. The engine's vertex colours are display colours, decoded in the shader (ADR-0106); ADR-0112 sets the precedent for converting a linear glTF colour with `c ^ (1 / 2.2)`.
- A mesh without a base colour image had no texture. The colour pass and the scene depth pass of `SkinnedMeshRendererComponent`, and the direct draw of `RiggedModel`, skipped such a mesh, so it was invisible. A 1x1 white texture existed (`RiggedModel.DefaultTexture`, a static bound to the first device that created it) but nothing bound it.
- The skinned effect handles up to 8 directional, 8 point and 8 spot lights plus an ambient; nothing is needed on that side.

## Decision

- **The engine only receives features that make sense in a modern engine (D1), and characters are lit by the real-time lighting of the engine (D2).** No unlit mode is added by this chantier.
- **`COLOR_0` is encoded when read.** `GltfRiggedModelReader` stores `ColorSpace.Encode(color)` in the vertex: the RGB goes through `c ^ (1 / 2.2)` clamped to 0..1, the alpha is unchanged. `ColorSpace` gets the public, additive `Encode(float)` and `Encode(Vector4)`, the inverse of `Decode`. A glTF file therefore shows the colours it would show in another glTF viewer. Code that builds a `VertexPositionTextureNormalTangentWeights` itself must set `Color` to white, because the shader now multiplies it (the glTF reader does it).
- **The vertex colour multiplies the base colour in the four draw techniques** (`RiggedModelDraw`, `RiggedModelDrawDualQuaternion`, `RiggedModelDrawPbr`, `RiggedModelDrawPbrDualQuaternion`), in the glTF order factor x texture x vertex colour. The vertex shaders pass `COLOR0` through. The Blinn-Phong pixel shader keeps its line, which already multiplied the texel by the colour before decoding. The PBR pixel shader multiplies the colour into the base colour after the texture, before the alpha test and before the decode, so the colour is decoded once. The debug technique `RiggedModelNormalDraw` shares the draw vertex shader and also receives the vertex colour.
- **The alpha of the vertex enters the alpha test**, scene depth pass included: the pass tests the texture alpha times the vertex alpha (`VertexAlpha`, a new interpolator of the pre-pass vertex shaders).
- **No technique is added.** Each canonical shader name still maps to a single technique. `ShaderFeature.VertexColor` stays without effect on the choice of technique; the alias tables are unchanged.
- **A mesh without a texture is drawn with a white fallback.** One `internal static RiggedModel.ResolveMeshTexture(mesh, fallback, device)` chooses the texture of a draw: the texture of the mesh, else the fallback when it is not null, not disposed and created by the same device, else null (the mesh is then skipped). The colour pass and the scene depth pass of the renderer and `RiggedModel.Draw` use it. The renderer owns a 1x1 white texture created on its device in `LoadContent` and disposed in `UnloadContent`. The static `RiggedModel.DefaultTexture` stays for compatibility: the renderer sets it when it is null or disposed and clears it when it disposes its own texture; the direct draw of `RiggedModel` uses it as its fallback.
- **The PBR path is unchanged.** It still lends the texture of the mesh to the material around the bind; with the fallback, `BaseColorTexture` of the material is null again after the draw.

## Consequences

- A rigid-part model with `COLOR_0` and no texture is visible, coloured by its vertices and lit. A model without `COLOR_0` keeps its colour (white vertex colour): a pixel test measures the same value as before the change in the eight combinations of skinning mode, material family and colour pipeline.
- A rigged model outside the repository that carries a `COLOR_0` ignored until now changes colour. The four `.glb` files tracked by git (`Soldier.glb`, `kid_idle.glb`, `kid_run.glb`, `kid_walk.glb`) contain no `COLOR_0` (byte search, 2026-11-23), so the existing demos keep their look.
- A skinned mesh without a texture, skipped until now, becomes visible.
- Not covered: the material of a rigged model is still not read from the data (`baseColorFactor` and the PBR factors are not read; the default material of the renderer applies, a script can set `Material` or `PbrMaterial`); the order factor x texture x `COLOR_0` leaves room for it. `LitPbr.fx` (static meshes) does not read a vertex colour. No test covers a fallback texture created by another device: a second `GraphicsDevice` in the test process breaks the shared GL context.
- Tests: reader (raw values for `VEC4`, `VEC3` and normalised bytes, then the encoded value), `ColorSpace.Encode`, text of the shader, and `[GpuFact]` pixel tests that run the real `Flush` of the renderer.
