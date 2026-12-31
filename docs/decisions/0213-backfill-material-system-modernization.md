# ADR-0213: Material system modernization, decisions of the plan (backfill)

- **Status**: Accepted
- **Date**: 2026-11-30 (backfill; plan undated)
- **Source**: `docs/tasks/archive/material-system-modernization-tasks.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/material-system-modernization-tasks.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-05.md`

## Context

The plan evolves CasaEngine towards modern materials (shader variants in the normal path, unique runtime features, real `RenderStats`, separation `MaterialAsset` / `CompiledMaterial` / overrides, a base for the material editor and the hot reload) without breaking the pipeline during the migration. The summary states that its 38 tasks in eight phases are done, and that the plan records neither a validation note nor a hash per task; the merge is not stated. ADR-0012 freezes the roles of the resulting types without citing this plan. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **E1**: Shader variants plugged into the normal rendering path: `EffectiveShaderResolver` determines the effective shader even if `ShaderAssetId` is empty, with stable fallbacks for `LitDiffuseMaterial` and `UnlitTextureMaterial`; `legacyShader` is no longer the main path; technique aliases declared for `basicEffect` and `UnlitTexture`, with fallback if a permutation is missing.
- **E2**: Runtime features computed by a single `RenderFeatureResolver` (material + mesh + draw path): `ShaderFeature` completed (`Transparent`, covering `NormalMap`, `AlphaTest`, `Skinned`, `Instanced`, `VertexColor`); material features (`BaseColorTexture`, `NormalMap`, `Emissive`, `AlphaTest`, `Transparent`) structural without mixing the artistic values; `Skinned`, `Instanced`, `VertexColor` raised from the real draw data, a material alone does not declare features that belong to the mesh or to the pass; wired into `StaticMeshRendererComponent` and the skinned path.
- **E3**: Real `RenderStats` per view: stats that survive the local `Flush()` and are accessible to the view pipeline, `OpaqueItems`, `TransparentItems` and `TextureBinds` fed (in addition to `EffectBinds` and `StateChanges`), display in `DebugOverlay` (draw calls, effect binds, texture binds, state changes, opaque and transparent counters), readable in split-screen; validation on `SplitScreenDemo` or `ViewManagerSandbox`.
- **E5**: Migration without breaking compatibility: serialization format of `MaterialAsset` in `.material`, readable and stable; legacy adapter `.material` to `MaterialAsset` (the old `MaterialBase` JSON stay readable); `MaterialAsset` compiled to the current runtime materials so that the current renderer consumes them; the static model import creates `MaterialAsset` instead of `LitDiffuseMaterial`, keeping the GUIDs and the content browser workflow.
- **E6**: Editor: registry of property definitions to generate the UI (groups `Surface`, `Normals`, `PBR`, `Emission`, `UV`, `Advanced`), generated MGUI inspector without an inspector per runtime class, override markers and reset per property (parent and child inheritance), hot reload by invalidation of the `MaterialCache` at save or reload, minimal preview (sphere, cube, plane) with a simple light preset.
- **E8**: T08.00: centralised resolution of the pipeline states linked to transparency, authoring and runtime coherence between `MaterialAsset`, render queue, blend state, depth state and textured or untextured variants, property `AffectsTransparency` fixed where it did not respect the architecture.
- **E9**: Do not confuse material variant (parent and child asset), shader variant (technique permutation) and override per rendered object; keep `MaterialPropertyBlock` as a runtime tool even with `MaterialInstanceData` above it.

## Consequences

- `.material` files stay readable, with the old `MaterialBase` JSON read through a legacy adapter, and the static model import creates `MaterialAsset` while keeping GUIDs and the content browser workflow.
- Features are computed by a single `RenderFeatureResolver`, and the effective shader is determined by `EffectiveShaderResolver` even without a `ShaderAssetId`.
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/material-system-modernization-tasks.md`.

## Amendment of 2026-12-31: what the code does

- **Source**: the author's acceptance, on 2026-12-31, of a comparison of this record with the code.

- **E6, inspector groups.** The groups are `Surface`, `Textures`, `Lighting`, `Rendering` and `Advanced` (`MaterialPropertyGroup`); the built-in definitions use the first four.
- **E5, the old material documents are no longer read.** `MaterialAssetJsonSerializer.Load` refuses a document with `type` and no `definition_id` ([ADR-0527](0527-the-runtime-loads-and-the-editor-saves.md)).
- **E2, instancing.** The instanced rendering was removed ([ADR-0519](0519-the-unused-instanced-rendering-is-removed.md)).
