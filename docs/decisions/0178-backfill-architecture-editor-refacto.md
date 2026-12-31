# ADR-0178: Runtime and editor authoring separation refactor, decisions of the plan (backfill)

- **Status**: Accepted
- **Date**: 2026-11-30 (backfill; plan dated state observed on 2026-03-20, the only date written in the plan)
- **Source**: `docs/tasks/archive/architecture-editor-refacto-tasks.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/architecture-editor-refacto-tasks.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-01.md`

## Context

The plan separates the runtime `CasaEngine` from the editor authoring (`CasaEngine.EditorServices`, `CasaEngine.Editor`), without a horizontal rewrite. The summary says ARCH-EDIT-002 to 012 are done and ARCH-EDIT-001 remains not done; the plan states no branch or merge. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **E2**: `CasaEngine` = runtime only: asset loading and reading, game loop, rendering, input, gameplay, physics, neutral runtime contracts. Forbidden: direct reference to `GizmoTools`, asset creation/deletion/renaming services, authoring save of `World`, `Entity`, `Material`, `AssetInfo`, editor session state (`ProjectFileOpened`, selection, layout, gizmo state).
- **E3**: `CasaEngine.EditorServices` = authoring layer: project authoring, mutable asset catalog, editor writers and serializers, adaptation of runtime objects for gizmos and selection, editor session state. Key rule: everything used to create, save, rename, delete, reimport, select or manipulate for editing lives here.
- **E4**: `CasaEngine.Editor` = editor composition root: UI and panel orchestration, binding with `EditorServices`, `GizmoTools` integration, user commands.
- **E5**: `CasaEngine.EditorServices` is the default destination project; a new authoring project is created only if `EditorServices` becomes objectively too large or creates an unresolvable cyclic dependency (notes for the agent).
- **E6**: ARCH-EDIT-002: `CasaEngine.csproj` no longer references `GizmoTools`; `ITransformableObject` remains the only boundary on the engine side, the gizmo adaptation is done on the editor side.
- **E7**: ARCH-EDIT-003: editor selection and mutations leave `World` ("WithEditor" vocabulary removed from the runtime), through a dedicated editor facade.
- **E8**: ARCH-EDIT-004 and 005: `AssetCatalog` becomes a read-only runtime registry (`Load`, `Get`, `GetByFileName`, `AssetInfos`, possibly `IsLoaded`); `EditorAssetCatalogService` owns `Add`, `Remove`, `Rename`, `Save`, `Clear`, disk deletion and events; `AssetContentManager` becomes a pure runtime loader/cache without subscription to mutations.
- **E9**: ARCH-EDIT-006: `ProjectSettingsHelper` and `ProjectSettings` runtime only; `ProjectFileOpened` leaves `ProjectSettings` and the open project state moves to `EditorProjectAuthoringService` or to a dedicated editor session.
- **E10**: ARCH-EDIT-007 to 009: the authoring save of `World`, `Entity`, components, assets, materials and graphics leaves the runtime for editor serializers (`EditorWorldWriter`, `EditorEntityWriter`, `EditorEntityJsonSerializer`, `EditorAssetJsonSerializer`, `EditorJsonSaveHelper`); dependency direction: the editor serializes, the runtime loads; `JsonSaveExtensions.Editor.cs` excluded from `CasaEngine.csproj`.
- **E11**: Compatibility of the `.world`, `.entity`, `AssetInfos.json` formats and of the existing assets preserved.
- **E12**: A `Save` API that serves a real runtime persistence is kept, renamed or clearly documented so that it is no longer confused with asset saving.
- **E13**: ARCH-EDIT-010 to 012: the `#if EDITOR` of the shared runtime are replaced by services or policies (`GameplayExecutionPolicy`, `EngineRuntimeContext`); `IGameplayProxy.Save` removed from the contract; `EditorServices`, `Editor` and `SimpleEditor` no longer define `EDITOR`.

## Consequences

- Authoring concerns (catalog mutation, saving, editor session, gizmo adaptation) are assigned to `CasaEngine.EditorServices` and `CasaEngine.Editor`; the runtime keeps loading and execution only.
- The `.world`, `.entity` and `AssetInfos.json` formats and the existing assets stay compatible.
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/architecture-editor-refacto-tasks.md`.

## Amendment of 2026-12-31: what the code does

- **Source**: the author's acceptance, on 2026-12-31, of a comparison of this record with the code.

- **E3, two types live in the editor executable.** `EditorSelection` (`CasaEngine.Editor`) and `GizmoTransformableAdapter` (`CasaEngine.Editor/Runtime/DebugTools`) are not in `CasaEngine.EditorServices`. The runtime does not depend on either.
