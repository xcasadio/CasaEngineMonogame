# ADR-0212: Materials, shaders and effects deep audit, decisions of the plan (backfill)

- **Status**: Accepted
- **Date**: 2026-11-30 (backfill; plan undated)
- **Source**: `docs/tasks/archive/material-shader-deep-audit-tasks.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/material-shader-deep-audit-tasks.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-05.md`

## Context

The plan is an audit then an upgrade of the materials, shaders and effects architecture (sources of truth, capability contract, extensibility, compiled draw path, removal of the legacy and of `BasicEffect`, scalable forward lights, `mgfxc` tooling). The summary states that its 23 tasks in six phases are done, and that the plan records neither a validation note nor an outcome per task; the merge is not stated. ADR-0012 freezes the matrix of the sources of truth without citing this plan, and leaves open four gaps that tasks T02 to T03 handle; no ADR records their resolution. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **E2**: The material hot reload of the editor (`EditorAssetWriterService.AssetSaved` to `Game1.OnEditorAssetSaved` to `CasaEngineGame.ReloadMaterialAsset`, with `MaterialCache`, `MaterialAuthoringAssetCache` and invalidation of the views) is a first-rank architectural contract: it must not be degraded by the overhaul, it stays measurable and reliable; validation: modify a parameter in the editor, check the preview, the reloaded runtime and the invalidated views without manual reload of the project.
- **E3**: Final target without active legacy path: multi-texture `Material`, `MaterialLoader`, `LegacyMaterialAssetAdapter`, double `.material` loaders migrated then removed (T04.02); a transitional compatibility is acceptable only if a following task explicitly removes it.
- **E4**: No new rendering feature and no renderer or runtime component uses `Microsoft.Xna.Framework.Graphics.BasicEffect` any more: migration of `DebugGridComponent`, `Line3dRendererComponent`, `PrimitiveBatch`, `Primitive2D` to CasaEngine effects; evaluate whether `axisComponent.fx` is renamed and generalised into a shared utility shader of coloured 3D primitives (T05.04).
- **E5**: Scalable forward light model: disappearance of `MaxDirectionalLights = 3` and of the slots `DirLight0..2` and of the `float3x3(...)` construction of `Lighting.fxh`; dynamic active count (`activeCount`), configurable cap greater than 3, extensible towards forward+ or clustered; clean and explicit cap if MonoGame or mgfxc prevent a free number (T05.03).
- **E6**: T02.01: a same `ShaderWrapper` shared between several `ShaderVariantKey` must not reuse an obsolete technique on a cache hit; `ShaderVariantLibrary` reapplies the requested technique deterministically, with a regression test first.
- **E7**: T02.02: stable contract or descriptor of the material capabilities, readable by the renderer, consulted first by `RenderFeatureResolver` and `EffectiveShaderResolver`, with legacy fallback if necessary.
- **E8**: T02.03 and T02.04: `MaterialCompiler` and `MaterialInstancePropertyBlockMapper` extensible by definition instead of a `switch` on `definition.Id`; `MaterialDefinitionRegistry` open (built-in definitions extracted from the mechanism, explicit registration API for definitions and associated services); the fate of `TryGetByRuntimeType` (keep, replace or remove) left to be decided at execution; hot reload propagation preserved.
- **E9**: T03.01: `RenderItem` (or an associated object) carries a stable reference to the compiled data useful for the draw (`shader`, `features`, `queue`, `textures`, `states`), without duplicating this information in several derived fields; hot reload maintained during the migration.
- **E10**: T03.02: `CompiledMaterial` must fully represent the reflection or cubemap state loaded by the runtime (today `reflection_texture` stored as `null` in `BuildResolvedTextures`); to be decided: normalise by semantics or by a richer compiled resource type.
- **E11**: T03.03: rule on the role of `MaterialBase.GetFeatures(...)`, `CompiledMaterial.Features`, `RenderFeatureResolver` and the property blocks, then remove or deprecate the redundant APIs that are not consumed.
- **E12**: T04.01: the skinned renderer (`SkinnedMeshRendererComponent`, which hard-codes `skinEffect`, its states and its defaults) reuses the same shader resolution, features and states services as the static rendering, or the plan formalises why the skinned stays a separate path.
- **E13**: T05.01bis, T05.02, T05.05, T05.06: `basicEffect.fx` renamed `LitForward.fx` (ids, aliases, docs, tests); canonical variant policy (`ShaderVariantLibrary.BuildTechniqueName(...)` covers `NormalMap`, `Reflection`, `VertexColor`, `Instanced` or documents why not); utility shaders with explicit role (`SpriteBatch.fx`, `DebugPrimitiveColor.fx`, `DebugSolidColor.fx`, possibly `DebugAxis.fx`) moved out of the scope of the materials architecture; proposed naming convention: materials shaders in semantic PascalCase (`LitForward.fx`, `UnlitTexture.fx`, `SkinnedLit.fx`), debug shaders with prefix `Debug`, 2D or blit shaders with explicit role (`SpriteBatch.fx`, `BlitTexture.fx`), shared includes with suffix `Common` or explicit role (`LightingCommon.fxh`, `VertexStructures.fxh`, `ShaderMacros.fxh`).
- **E14**: T06.01: parsing of the `mgfxc` diagnostics of `CasaEngine.Shaders/ShaderCompiler.ProcessErrorsAndWarnings(...)` fixed (regex and group indexes inconsistent), logic testable without launching `mgfxc`.

## Consequences

- The material hot reload chain is a contract that the overhaul must not degrade, and legacy material paths stay only as transitional compatibility removed by a following task.
- Several items are stated as to be decided at execution (the fate of `TryGetByRuntimeType`, the normalisation of reflection or cubemap state in `CompiledMaterial`, the cap of forward lights if MonoGame or mgfxc prevent a free number).
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/material-shader-deep-audit-tasks.md`.

## Amendment of 2026-12-31: what the code does

- **Source**: the author's acceptance, on 2026-12-31, of a comparison of this record with the code.

- **E5, the light slots and the cap.** The cap of directional lights is the constant 8 (`LightingContext.MaxDirectionalLights`, and the same constant in `Lighting.fxh`), and `Lighting.fxh` still declares the slots `DirLight0` and following, read by index.
- **E13, file names.** The files keep the names `skinEffect.fx`, `Lighting.fxh`, `Structures.fxh` and `Macros.fxh`; the other names proposed were not applied. `basicEffect.fx` did become `LitForward.fx`.
