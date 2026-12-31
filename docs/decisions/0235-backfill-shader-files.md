# ADR-0235: Shader files analysis and cleanup, decisions of the plan (backfill)

- **Status**: Accepted
- **Date**: 2026-11-30 (backfill; plan undated)
- **Source**: `docs/tasks/archive/shader-files-tasks.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/shader-files-tasks.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-09.md`

## Context

The plan analyzed `basicEffect.fx`, `skinEffect.fx`, `Lighting.fxh`, `Structures.fxh`, `Common.fxh`, `Macros.fxh` and `UnlitTexture.fx` (`CasaEngine/Content/Shaders/`), the bugs found, and twelve tasks of correction and clean-up. Ten tasks are done and two are cancelled (tasks 9 and 11); the summary does not state a period or a merge. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **E1**: Structure verdicts for the shader files: `Macros.fxh` to keep (essential macros, every `.fx` includes it); `Structures.fxh` to keep and slim down (17 structs out of 29 dead); `Common.fxh` to merge into `Lighting.fxh` (45 lines, a single consumer, coupled to `Lighting.fxh`); `Lighting.fxh` to keep; `basicEffect.fx` to keep (16 techniques); `skinEffect.fx` to keep separate but refactored to use the shared includes; `UnlitTexture.fx` to keep. Conclusion: 7 files to 6.
- **E2**: Removal of the leftovers of the removed fog system (`VSOutputNoFog`, `VSOutputTxNoFog`, `PSInputNoFog`, `PSInputTxNoFog`, `VSOutputTx2NoFog`, `PSInputTx2NoFog`, macro `SetCommonVSOutputParamsNoFog`) and merge of `Common.fxh` (`AddSpecular()`, `ComputeCommonVSOutput()`, macro `SetCommonVSOutputParams`) into `Lighting.fxh` before `ComputeLights`; `Common.fxh` deleted, `#include "Common.fxh"` removed from `basicEffect.fx` (task 7).
- **E3**: Removal of the structs with no reference outside their declaration (task 8): the 9 `PSInput*`, `VSInputTx2`, `VSInputTx2Vc`, `VSInputNmTxWeights`, `VSOutputTx2`, `VSOutputTxEnvMap`; 12 used structs kept.
- **E4**: `skinEffect.fx` joins the shared include system (task 4): `#include "Macros.fxh"`, removal of the local `#if OPENGL` / `VS_SHADERMODEL` / `PS_SHADERMODEL` block, `DECLARE_TEXTURE` and `SAMPLE_TEXTURE` in place of `Texture2D`/`sampler`/`tex2D`.
- **E5**: `skinEffect.fx` aligns with the engine light model (task 5, STRUCT-5): no more `WorldLightPosition`, `LightColor`, `AmbientAmt`, `DiffuseAmt`, `SpecularAmt`, `SpecularSharpness`, `SpecularLightVsTexelInfluence`; same three directional lights and same parameters as `basicEffect.fx`; pixel shader through `ComputeLights()` of `Lighting.fxh`; on the C# side, `SkinnedMeshRendererComponent` passes `DefaultLighting` and calls `Bind(shader)`.
- **E6**: Skinning normals: `WorldInverseTranspose` (`float3x3`) in place of `World` in the two vertex shaders of `skinEffect.fx`, value computed and sent by `SkinnedMeshRendererComponent.cs` (task 3).
- **E7**: One-light variants (task 6): four techniques `BasicEffect_PixelLighting_OneLight...` calling `ComputeLights(..., 1)`; selection either in `LitDiffuseMaterial.Bind()` when `context.Lighting.ActiveDirectionalLightCount == 1`, or by a `ShaderFeature.OneLight` flag handled by `ShaderVariantLibrary` (both are proposed, the plan does not decide).
- **E8**: Task 9 (separate the per-frame `cbPerFrame` b0 and per-object `cbPerObject` b1 cbuffers, macros `BEGIN_PER_FRAME`, `END_PER_FRAME`, `BEGIN_PER_OBJECT`, `END_PER_OBJECT`): cancelled (`REVERTED`) because the MonoGame `Effect` system does not reliably handle several cbuffers; the caveat of the task proposed manual management of constant buffers as a fallback.
- **E9**: Normal mapping (task 10, STRUCT-6): tangent space, structs `VSInputNmTxTan` (tangent `float4`, `.w` sign of the bitangent), `VSOutputPixelLightingTxTan`, `PSInputPixelLightingTxTan`; `DECLARE_TEXTURE(NormalTexture, 1)`; pixel shader `PSBasicPixelLightingTxNorm` (TBN, perturbed normal, then `ComputeLights()`); techniques `BasicEffect_PixelLighting_Texture_NormalMap` and `..._NormalMap_VertexColor`; property `NormalMap` of `LitDiffuseMaterial` that selects the technique; constant `NormalTexture` in `ShaderParameterNames`.
- **E10**: Task 11 (replace `float3x3(...)[i]` by arrays `DirLightDirections[3]`, `DirLightDiffuseColors[3]`, `DirLightSpecularColors[3]`): cancelled (`REVERTED`) because array parameters cause a name offset with the MonoGame `Effect.Parameters`; the caveat proposed setting the elements one by one as a fallback.
- **E11**: Task 12: `skinEffect.fx` receives a premultiplied `ViewProjection` (and not `WorldViewProj`, because `pos` is already in world space at the time of the computation) in place of separate `View` and `Projection`; `SkinnedMeshRendererComponent.cs` sends `ViewProjection`.

## Consequences

- Tasks 9 (separate cbuffers) and 11 (light arrays) were cancelled because of how the MonoGame `Effect` system handles cbuffers and array parameters.
- `Common.fxh` is merged into `Lighting.fxh` and deleted; `skinEffect.fx` uses the shared includes and the engine light model.
- The choice between selecting the one-light variant in `LitDiffuseMaterial.Bind()` or through `ShaderFeature.OneLight` was not settled by the plan.
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/shader-files-tasks.md`.

## Amendment of 2026-12-31: what the code does

- **Source**: the author's acceptance, on 2026-12-31, of a comparison of this record with the code.

- **E11, `skinEffect.fx` keeps `WorldViewProj`.** The shader declares `WorldViewProj` and `SkinnedMeshRendererComponent` sends the mesh world matrix times the view projection.
- **E9, no `PSInputPixelLightingTxTan`.** The normal map pixel shader takes `VSOutputPixelLightingTxTan` (`LitForward.fx`).
