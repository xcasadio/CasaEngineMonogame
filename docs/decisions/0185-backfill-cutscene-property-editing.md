# ADR-0185: Cutscene property editing in the editor, decisions of the plan (backfill)

- **Status**: Proposed
- **Date**: 2026-11-30 (backfill; plan dated 2026-11-17, acceptance test refused 2026-11-18, closed 2026-11-19)
- **Source**: `docs/tasks/archive/cutscene-property-editing-tasks.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/cutscene-property-editing-tasks.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-03.md`

## Context

The plan was the first slice of the cutscene editor: the `.cutscene` document became editable for the properties of existing actions (undo, redo, modified state, save), the `RootAction` tree remaining the only source of truth. It was written and executed on 2026-11-17, its acceptance test was refused on 2026-11-18 on ergonomics, and it was closed on 2026-11-19; the plan summary does not state whether it was merged (the triage report indicates merged into `main` and pushed). Its other decisions are recorded in ADR-0134. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **E1**: APIs introduced (exact names): `CutsceneActionPropertyEditor`, `CutsceneActionProperty` (`ValidateValue`), `FindProperty`, `GetFormatErrors`, `CutsceneEditSession` (factory `Load(JObject)`, list of losses), `SetCutsceneActionPropertyCommand`, `CutsceneLoadLoss` (record), `CutsceneLoadFidelity.FindLosses(JObject source, CutsceneAsset asset)`, `CutsceneSaveGuard.TryGetBlockingReason(session, out reason)`; in the panel `SetHistoryContextId`, `IsDirty`, `DirtyStateChanged`, `TrySaveLoadedAsset(out string)`, and `TryLoadAsset` returns a `CutsceneEditSession`; case `Cutscene` of `EditorHistoryContext.FromDocument`. (ADR-0134 only cites the enumeration values, the case of `TrySerialize` and `FromDocument`; this is for the other names.)
- **E2**: T1.1: a colour text with three components is accepted as input (opaque), like the loader; the rendered text always has four components; a list is copied on read and on write (`inputs` of `ExitOnInput` is a live read-only list); the only exemptions from an editable property are `Sequence`, `Parallel`, `UnknownCutsceneActionData`.
- **E3**: T1.2: the loss mutators of the session are `internal`; a load loss put back by an undo returns at the end of the list (O4).
- **E5**: T2.1, deviations and choices: Enter recognised even if the event is already marked handled by `MGTextBox`; Enter on a field carrying a format error or a loss validates its value even if the text is unchanged; `IsDirty` comes from the context's modified-state service (no own flag); without a history context or during a play session a modification is refused with a message; `RefreshRuntimeSnapshot` rebuilds the fields only if the runtime part shows something other than a cutscene at rest; the load losses are listed in the Validation section and counted in the status; `TryLoadAsset` logs the exception (`Logs.WriteException`) without changing its return value.
- **E6**: T2.2: wiring of `GameEditor` in five points modelled on Animation2D (opening with `SetHistoryContextId` and `DirtyStateChanged`, title with "*", save of the active document, "save all", closing); the panel itself marks its context as saved; a save refused by the guard is logged twice when the document is active; no test (`GameEditor` cannot be constructed in a test).

## Consequences

- The names of the property editor, edit session, command, load-fidelity and save-guard APIs listed in E1 are fixed.
- Modifications are refused without a history context or during a play session, and `IsDirty` relies on the context's modified-state service.
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/cutscene-property-editing-tasks.md`.
