# ADR-0214: Material system for static mesh rendering, decisions of the plan (backfill)

- **Status**: Accepted (E14 superseded by ADR-0519)
- **Date**: 2026-11-30 (backfill; plan undated)
- **Source**: `docs/tasks/archive/material-tasks.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/material-tasks.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-06.md`

## Context

The plan is an eleven-phase plan (phases 0 to 10) to connect `Material` to the static mesh rendering pipeline. It is marked `[ARCHIVE]`: it describes a pre-migration state of the engine and its own text says not to reuse it as a work plan. No task carries a status except the first box of task 0.1, which is checked; the real migration was carried out by other plans. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **E1**: Backward compatibility: a mesh without a material keeps the legacy rendering (hardcoded `basicEffect`); at phase 5 the legacy path uses a default `LitDiffuseMaterial` with the old values. Each phase is self-contained and testable, and the legacy rendering works as long as a mesh has no material.
- **E2**: `MaterialBase` hierarchy (abstract: `Id`, `Name`, `BlendState`, `DepthStencilState`, `RasterizerState`, `SamplerState` nullable = renderer defaults, `IsTransparent`, `Queue`, `ShaderAssetId`, `Bind(ShaderWrapper, in RenderContext, Matrix world)`, `Load(JObject)`, `Save(JObject)` under `#if EDITOR`), with `UnlitTextureMaterial` (`Albedo`, `AlbedoAssetId`, `Tint`, `Alpha`) and `LitDiffuseMaterial` (`Albedo`, `AlbedoAssetId`, `DiffuseColor`, `EmissiveColor`, `SpecularColor`, `SpecularPower`); `enum RenderQueue` (`Opaque` 2000, `AlphaTest` 2500, `Transparent` 3000, `Overlay` 4000); future `PBRMaterial`, `SkinMaterial`.
- **E3**: `ShaderWrapper`: a wrapper around an `Effect` with a cache of `EffectParameter` by name (`_paramCache`), `GetParameter`, overloaded `SetParameter` (float, Vector2/3/4, Color, Matrix, Texture2D, Matrix[]), `HasParameter`, `SelectTechnique` (fallback: warning log), `ApplyPass`, plus `PassCount` in phase 8; a missing parameter is silent. Name constants in `ShaderParameterNames` (World, WorldViewProj, DiffuseColor, DirLight0..2*, Bones...).
- **E4**: `RenderContext` (struct: `Device`, `GameTime`, `Frame`, `Lighting`, `Stats`) and `RenderStats` (counters `DrawCalls`, `EffectBinds`, `TextureBinds`, `StateChanges`, `OpaqueItems`, `TransparentItems`, `Reset()`), reset at each frame and displayed in the existing debug overlay. New folders `CasaEngine/Framework/Rendering/Shaders/` and `.../Rendering/Draw/`.
- **E5**: Mesh-material link: `StaticModelMesh` gains `Material` (runtime, not serialized) and `MaterialAssetId` (serialized); `TextureAssetId` stays the fallback when `MaterialAssetId == Guid.Empty` (an `UnlitTextureMaterial` is created on the fly at load); `MeshInfo` carries `MaterialBase? Material`.
- **E6**: Multi-material: `SubMesh` class (`IndexStart`, `PrimitiveCount`, `VertexOffset`, `Material`, `MaterialAssetId`); empty `StaticModelMesh.SubMeshes` = the whole mesh is a single submesh; `StaticModelImporter` creates one `SubMesh` per group of faces with the same material; the list is serialized.
- **E7**: `RenderItem` (struct: `Mesh`, `SubMesh?`, `Material`, `World`, `WorldInverseTranspose`, `SortKey`, `DistanceToCamera`); one `RenderItem` per (mesh, submesh, material, world); `Flush` builds the list, then sorts, then draws.
- **E8**: Material as an asset: extension `.material` (`Constants.FileNameExtensions.Material`), `MaterialLoader : IAssetLoader` registered in `AssetLoaderRegistry` for `typeof(MaterialBase)`, JSON with a `type` field, keys `shader_asset_id`, `blend_state`, `depth_stencil_state`, `rasterizer_state`, `sampler_state`, `is_transparent`, `queue`, `albedo_asset_id`, `tint_color`, `alpha`; `ShaderManager` (`GetShader(Guid)`, cache of `ShaderWrapper` by `Guid`); materials are resolved in `StaticModel.Initialize()` or `StaticModelLoader`.
- **E9**: Sorting: `SortKeyGenerator` with a 64-bit key (queue 4 bits, shader hash 16, material hash 16, mesh hash 16, distance 12 for transparent); opaque sorted by shader, then material, then mesh; transparent back-to-front by quantized distance (step of 0.1); transparents drawn after opaques.
- **E10**: `RenderStateCache` (applies blend, depth-stencil, rasterizer, sampler only if they change; defaults `BlendState.Opaque`, `DepthStencilState.Default`, `RasterizerState.CullCounterClockwise`, `SamplerState.AnisotropicClamp`) and `ShaderBindCache` (re-binds global parameters only if the shader changes), with `Reset()`.
- **E11**: Lights: `DirectionalLight` (struct: `Direction`, `DiffuseColor`, `SpecularColor`, `Intensity`); `LightingContext` (`MaxDirectionalLights = 3`, `DirectionalLights`, `ActiveDirectionalLightCount`, `AmbientColor`, `Bind(ShaderWrapper)`); initialized with the 3 hardcoded lights of `StaticMeshRendererComponent`, configurable by the scene or by a `WorldLightingComponent` component; `LitDiffuseMaterial` uses `basicEffect.fx` (techniques `BasicEffect_PixelLighting_Texture` / `BasicEffect_PixelLighting` depending on the texture).
- **E12**: `MaterialPropertyBlock`: per-instance parameter overrides without duplicating the material (`SetFloat`, `SetVector2/3/4`, `SetColor`, `SetTexture`, `SetMatrix`, `TryGet*`, `Apply(ShaderWrapper)`, `Clear`, `IsEmpty`), applied after `material.Bind()`; passed through `MeshInfo` / `RenderItem` and `StaticModelSubMeshComponent.MaterialOverrides` via `AddMesh()`.
- **E13**: Shader variants on two levels: level 1 `ShaderFeature` ([Flags] uint: AlbedoTexture, VertexColor, AlphaTest, Skinned, Instanced, NormalMap, Emissive), `ShaderVariantKey` (`ShaderBaseId`, `Features`), `ShaderVariantLibrary.Get(key)` (strategy: one variant = one compiled `.fx`, or different techniques in the same `.fx`), features deduced automatically from the material and the mesh; level 2 technique convention (`Opaque`, `Opaque_Textured`, `AlphaTest`, `AlphaTest_Textured`, `Transparent`), automatic selection with fallback to `Opaque` plus a warning, mapping of the 16 techniques of `basicEffect.fx` (alias, renaming or configurable mapping in `ShaderManager`), `PassCount` for multi-pass.
- **E14**: Optional instancing: `InstanceData` (World matrix in 4 `VertexElement` BlendWeight), `InstanceBatcher` (groups by mesh and material variant, `DrawInstancedPrimitives`), `INSTANCED` shader variant, indicative threshold of 4 instances before using the batcher, individual draw otherwise.
- **E15**: Advanced pipeline in preparation: `RenderPassType` (DepthPrePass, OpaquePass, TransparentPass, OverlayPass, ShadowPass), `RenderPass`, `OpaquePass` (front-to-back) and `TransparentPass` (back-to-front), `IRenderPipeline3D` interface (distinct from `IViewRenderPipeline`), `ForwardRenderPipeline`; `CastShadows` and `ReceiveShadows` added to `MaterialBase` as placeholders without use.

## Consequences

- The plan proposes these types and rules; it is archived as a pre-migration description and its decisions are stated in its own conditional tense ("proposes"), not as delivered facts.
- The plan fixes, for a mesh without a material, the legacy rendering with `basicEffect`, and `TextureAssetId` as the fallback when `MaterialAssetId == Guid.Empty`.
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/material-tasks.md`.

## Amendment of 2026-12-31: what the code does

- **Source**: the author's acceptance, on 2026-12-31, of a comparison of this record with the code.

What the code does today, for the clauses that changed:

- **E2.** The texture identifier of `UnlitTextureMaterial` and `LitDiffuseMaterial` is `BasColorAssetId`, not `AlbedoAssetId`; the runtime saves no material document ([ADR-0527](0527-the-runtime-loads-and-the-editor-saves.md)).
- **E5.** The fallback of `StaticModelMaterialResolver` creates a `LitDiffuseMaterial`, not an `UnlitTextureMaterial`.
- **E8.** The loader is `MaterialAssetLoader`, registered for `MaterialAsset`; the old documents with `type` are refused.
- **E11.** `LightingContext.MaxDirectionalLights` is 8, and there is no `WorldLightingComponent`. `basicEffect.fx` is now `LitForward.fx`.
- **E14 and the `Instanced` flag of E13.** The instanced rendering was removed ([ADR-0519](0519-the-unused-instanced-rendering-is-removed.md)).
