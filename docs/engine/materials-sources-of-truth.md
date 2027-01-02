# Material And Shader Sources Of Truth

> **Status:** Implemented
> **Verified against:** `b254d97dd`
> **Verification:** code, build, tests
> **Summary:** Map of which type is the authoritative source for each piece of material and shader information (schema, values, render state, features, shader id, textures, hot reload scope), with the overlaps that remain.
> **Code:** `CasaEngine/Framework/Materials/`, `CasaEngine/Framework/Rendering/Shaders/`, `CasaEngine/Framework/Rendering/Draw/RenderItem.cs`

Source-of-truth map for the material and shader pipeline.

Decisions: see [ADR-0012](../decisions/0012-materials-shaders-sources-of-truth.md).

## Status legend

- `canonical`: data that should be treated as the authoritative source today
- `derived`: recomputed from canonical data for a later pipeline step
- `cache`: persistent acceleration layer, not a semantic source of truth
- `transitional`: active but overlaps another source and should be reduced later

## Matrix

| Type | Current role | Main consumers | Status |
| --- | --- | --- | --- |
| `MaterialDefinition` | Material schema: property keys, defaults, editor metadata | `MaterialCompiler`, editor registries | canonical |
| `MaterialAsset` | Authoring asset: local values, inheritance, render-state hints | `MaterialCompiler`, editor preview, asset save/hot reload | canonical |
| `MaterialInstanceData` | Authoring per-instance overrides without duplicating the asset | `MaterialInstancePropertyBlockMapper`, `StaticModelComponent` | canonical |
| `CompiledMaterial` | Runtime snapshot of resolved values, textures, queue, render states, shader id/features | `MaterialCache`, tests, partial runtime inspection, and the draw list: `RenderItem.CompiledMaterial` provides the effective shader id, features, cast-shadows flag and rasterizer state read by `RenderStateCache` and `ShadowPass`, looked up by `StaticMeshRendererComponent` in `MaterialCache` from the `MaterialBase` id (null when the material has no cached compilation, then `RenderItem` falls back to `MaterialBase`) | transitional |
| `MaterialBase` | Runtime bindable object that pushes parameters and selects techniques | renderers, `MaterialRuntimeResolver`, static model override resolution | canonical |
| `MaterialPropertyBlock` | Last-mile per-draw runtime overrides | `StaticMeshRendererComponent`, override mapper | canonical |
| `MaterialDefinitionRegistry` | Definition lookup by id or runtime material type; built-in definitions plus `Register(...)` for extra ones | `MaterialCompiler`, serializers, editor metadata | canonical |
| `MaterialCompiler` | Compiles `MaterialAsset` into `CompiledMaterial` and `MaterialBase` | editor preview, runtime loading, caches | canonical |
| `MaterialRenderStateResolver` | Normalizes queue/transparency/explicit GPU states | `MaterialCompiler` | canonical |
| `MaterialCache` | Cache of compiled/runtime materials keyed by asset id | `MaterialRuntimeResolver`, hot reload invalidation | cache |
| `MaterialAuthoringAssetCache` | Cache of authoring material assets | `MaterialRuntimeResolver`, hot reload invalidation | cache |
| `MaterialDependencyIndex` | Tracks parent-child material relationships for invalidation | `CasaEngineGame.ReloadMaterialAsset` | cache |
| `MaterialRuntimeResolver` | Loads runtime materials through caches and compiler | static model/material load paths | derived |
| `RenderFeatureResolver` | Resolves draw features from runtime material + mesh | static and skinned renderers | derived |
| `EffectiveShaderResolver` | Chooses the effective shader content id for a draw | renderers, compiler | derived |
| `ShaderVariantLibrary` | Maps shader + feature set to a concrete technique/wrapper pair; each renderer owns its own instance | `StaticMeshRendererComponent`, `SkinnedMeshRendererComponent` | derived |
| `ShaderWrapper` | Mutable runtime wrapper around an `Effect` and technique binding cache | renderers, materials | derived |

## Information map

| Information | Authoritative source today | Notes |
| --- | --- | --- |
| Material schema and defaults | `MaterialDefinition` | Static registry; built-ins from `BuiltInMaterialDefinitions`, extra definitions through `MaterialDefinitionRegistry.Register(...)` (optional runtime factory and override mapper). A project type has its `.matdef` file as its source: the registry loads it and holds the last valid one ([material-definitions.md](material-definitions.md), ADR-0658) |
| Persisted material values | `MaterialAsset` + parent chain | Resolved in `MaterialCompiler` |
| Persisted per-instance overrides | `MaterialInstanceData` | Safe subset mapped to `MaterialPropertyBlock` |
| Queue / transparency / explicit GPU state | `MaterialAsset` resolved by `MaterialRenderStateResolver` | Reflected into both `CompiledMaterial` and `MaterialBase` |
| Runtime parameter upload | `MaterialBase.Bind(...)` | Still the real draw-time source |
| Runtime technique choice | `MaterialBase.SelectTechnique(...)` plus `ShaderVariantLibrary` | Overlapping/transitional |
| Shader features | `RenderFeatureResolver` in practice | A compiled material starts from `CompiledMaterial.Features`, a code-built one from `ResolveMaterialFeatures`; both go through `RenderFeatureResolver.AdjustToMesh` (tangents, vertex colours) and the result is set on `RenderItem.Features`, which the passes read. `MaterialBase.GetFeatures()` overlaps |
| Effective shader id | `EffectiveShaderResolver` in practice | `CompiledMaterial.EffectiveShader` (`EffectiveShaderReference`) holds the result of `EffectiveShaderResolver.Resolve` |
| Resolved textures | `MaterialBase` at draw time | `CompiledMaterial.Textures` (Texture2D only) holds null for the cubemap key; the cubemap is in `CompiledMaterial.TextureBindings` (kind `TextureCube`), filled only for `LitDiffuseMaterial` |
| Hot reload invalidation scope | `MaterialDependencyIndex` + caches | `CasaEngineGame.ReloadMaterialAsset` is the integration point |

## Current gaps

- `CompiledMaterial` carries render states, features and the effective shader per `RenderItem`, but parameter binding still goes through `MaterialBase`, resolvers and property blocks instead of a single compiled descriptor.
- `MaterialBase.GetFeatures()` is a compatibility wrapper over `RenderFeatureResolver`; asset-backed draw paths use `CompiledMaterial.Features`.
- `ShaderVariantLibrary` and `MaterialBase.SelectTechnique(...)` overlap for technique selection.
- `CompiledMaterial.Textures` does not hold the reflection cubemap (null entry); `TextureBindings` does, for `LitDiffuseMaterial` only.
- Two trackers of shader includes exist (`ShaderDependencyIndex` and the `Dependency:` lines kept by `ProjectEffectCache`; X3), and technique names are written in four places (X4); both are listed as duplicates in [the review](../audits/retrodoc-review-materials-and-shaders.md). Overview of the system: [materials-and-shaders.md](materials-and-shaders.md) and its [architecture](../architecture/materials-and-shaders.md).
