# ADR-0194: Editor remote control for assets and panels, decisions of the plan (backfill)

- **Status**: Proposed
- **Date**: 2026-11-30 (backfill; plan dated 2026-11-14, advice A3 closed 2026-11-15)
- **Source**: `docs/tasks/archive/editor-remote-control-2-tasks.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/editor-remote-control-2-tasks.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-04.md`

## Context

The plan extends the editor remote control to assets (materials, particles, UI screens, sounds), panels and reparenting, and routes the content options of the automation through the command registry. All tasks T0.1 to T4.2 are done; the branch was rebased on `main` `f6f8006a` after the acceptance test, and the triage report notes a fast-forward merge on 2026-11-14, not pushed. Other decisions of the plan are recorded in ADR-0093. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **P2**: MCP: an editor that is discovered but unreachable within the delay is "busy", not "absent" (the server keeps its tool list, the tool answers "busy, retry"); `DisposeAsync` takes the lock; the title loses "[Remote Control]" when the server loop stops.
- **P6**: `component.material_override` (entity, component, `slot` = integer index, material or `null`) and `particle.drop` (target entity) go through the world context, undoable; references checked by P3.
- **E3**: T1.1 (exact names): `EditorRemoteServer` (4 instances, one accept loop per instance), `EditorRemoteControl.Pump` (signals once a server whose loops are all dead), `EditorConnection` with status `Answered`, `Failed`, `NoEditor`, `Busy`, `EditorToolCatalogState` (moved out of `Program`).
- **E4**: T1.2: `EditorWorldOperations.TryReparentEntity` and command `entity.reparent` (`parent_id` absent or `null` = root); accepted deviation from "without Destroy": the move reuses `DetachEntity` / `AttachEntity` (destruction then reactivation, `IsEnabled` and `IsVisible` restored), no runtime code touched; move skipped and logged if it would make a cycle on Undo or Redo.
- **E5**: T2.1 (exact names): `EditorRemoteAssets.Resolve`, `EditorRemoteAssetCommands`, `GameEditor.Remote.cs` (panels read from the tab groups of the dock, panel identifier = type prefix + asset id); no more `GetOrCreate` for the world context.
- **E6**: T2.2 (exact names): `EditorRemoteMaterialCommands` (`material.create`, `material.get`, `material.set_property`, `material.save`), `component.material_override`, `MaterialAssetInspectorPanel.TryApplyPropertyValue`, `EditorWorldOperations.SetMaterialOverride`, `EditorRemoteAssetCreation` (common creation); O2 settled by the code: default material `new MaterialAsset(definitionId)` with the `lit-diffuse` definition.
- **E7**: T2.3 (exact names): `EditorRemoteParticleCommands` (`particle.create`, `particle.get`, `particle.set_property`, `particle.save`, `particle.drop`), `ParticleAssetInspectorPanel.TryApplyPropertyValue`, `EditorWorldOperations.DropParticleAsset`, closed table of keys; `IEditorRemoteHost.SaveAssetCatalog` (`material.create` also saves the catalogue).
- **E8**: T2.4 (exact names): `EditorRemoteScreenCommands` (`screen.get` flat, 1000 nodes at most with `truncated`, `screen.set_property`), host `GetScreenDocument` and `TrySetScreenProperty`; an image must be the id of an asset of the catalogue (an asset name, accepted by the inspector, is refused).
- **E9**: T2.5 (exact names): `EditorRemoteSoundCommands` (`sound.create`, `sound.get`, `sound.set_property`, `sound.save`), closed table of 20 keys with the names of the `.sound` file, `SoundAssetInspectorPanel.ApplyChange` without history, response `undoable: false`.
- **E10**: T3.1: internal executor `EditorRemoteControl.Invoke` on `EditorRemoteDispatcher.ExecuteNow`; deviations: `--open-asset` of a world and of the other types (sprite, animation...) keeps the editor route; after `particle.drop` the dropped component is selected as before (outside history); former routes without bounds removed; end restoration and deletion only if the file still contains what the automation wrote (`_automationWrittenFileContents`), otherwise a `Kept '…'` line; `TryResolveAutomationProjectPath` for P11; defect fixed: the host's `OpenAsset` activates the already open panel instead of reloading from disk.
- **E11**: T4.2, dispositions of the first verifier: F1 FIX (restoration limited to the files actually written, `d66b05f3`), A1 FIX (`Kept` line written in `--diagnostics-out`), A2 FIX (colour keys `colorlifetime`, `coloroverlifetime`, `colorgradient`, `colorgradientpreset` added to the particle table).

## Consequences

- Asset, panel and reparent commands follow a closed set of command names and keys; the sound commands are not undoable (`undoable: false`).
- The automation content options go through the internal executor `EditorRemoteControl.Invoke`, and the editor route is kept for `--open-asset`.
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/editor-remote-control-2-tasks.md`.
