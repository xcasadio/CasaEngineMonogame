# ADR-0197: Remote editing of entity assets, decisions of the plan (backfill)

- **Status**: Proposed
- **Date**: 2026-11-30 (backfill; plan dated 2026-11-19)
- **Source**: `docs/tasks/archive/entity-asset-remote-tasks.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/entity-asset-remote-tasks.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-05.md`

## Context

The plan extends the remote control commands (`casa-editor` CLI, MCP server) to the editing of a `.entity` asset through the existing editor panel (open, read, modify, add and remove a component, undo, redo, save, create). It was requested, approved, executed and archived on 2026-11-19; all tasks T0.1 to T4.1 are done. The engine `main` was advanced locally from `1ed32d862` to `be750e7db` with the push blocked (O7), and `origin/main` was integrated afterwards by `origin-main-integration-2-tasks.md`. Other decisions of the plan are recorded in ADR-0145. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **D6**: Creation with a folder written with `..`: "Refuse `..`"; done by T1.4 of the plan `origin-main-integration-2-tasks.md` (`b47f0a552`), extended to segments that are empty or end with a dot or a space (O6) (change of behaviour of the four creation commands; ADR-0145 does not mention it).
- **P6**: Creation of an empty `.entity` asset, in the order `Prepare`, `FileMode.CreateNew` reservation, writing by `EditorAssetWriterService.SaveAsset`, catalogue entry, catalogue saved; on any exception after the reservation, entry removed and file deleted; `EditorRemoteEntityAssets.Create` static with delegates; not undoable (ADR-0145 covers the empty asset, the order and the cleanup; `EditorRemoteEntityAssets.Create` and its delegates have no ADR).
- **P8**: `IEditorRemoteHost` gains `GetEntityAsset(assetId)`, `GetEntityAssetLoadedFile(assetId)`, `IsEntityAssetModified(assetId)`, `SelectEntityAssetComponent(assetId, component)`, `CreateEntityAsset(file, out assetId, out error)`; new `CasaEngine.Editor/Remote/EditorRemoteEntityAssets.cs`; `RemoteTestHost` extended; no change in `Tools/`, `EntityAssetEditorPanel`, `EditorWorldOperations`.
- **E2**: T1.3, hardening of the common helper: after `TryGetAssetHistoryContext`, it requires `context.Kind == EditorHistoryContextKind.Entity`, otherwise `failed`, so that no entity edit enters the history of another panel.
- **E4**: O5: the panel of a `.entity` saves the entity as its initialisation left it; existing behaviour, no fix, no decision of the author on the behaviour of the panel.
- **E5**: Advice A1 of the verification (P3, inherited): `entity_asset.create` with `Entities/../Entities` succeeds and catalogues a non-normalised path (cause in `EditorRemoteAssetCreation.Prepare`, shared): DEFER, then handled by D6.

## Consequences

- The four creation commands refuse `..` in the folder and segments that are empty or end with a dot or a space.
- Entity asset edits are accepted only when the history context kind is `EditorHistoryContextKind.Entity`, and `.entity` creation is not undoable.
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/entity-asset-remote-tasks.md`.
