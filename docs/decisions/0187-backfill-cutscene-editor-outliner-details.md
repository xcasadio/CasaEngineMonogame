# ADR-0187: Cutscene editor action tree and typed details, decisions of the plan (backfill)

- **Status**: Proposed
- **Date**: 2026-11-30 (backfill; plan dated 2026-11-18, closed 2026-11-19)
- **Source**: `docs/tasks/archive/cutscene-editor-outliner-details-tasks.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/cutscene-editor-outliner-details-tasks.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-02.md`

## Context

The plan (slice B of the cutscene editor) replaced the column of text fields of the `.cutscene` document with an action tree (Hierarchy panel) and typed detail fields (Inspector panel), with undoable add, remove and duplicate of actions. It was closed on 2026-11-19 with the author's acceptance test accepted; the plan summary does not state whether it was merged (the triage report indicates merged into `main` and pushed). Its other decisions are recorded in ADR-0136. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **E3**: T1.2: cloning an action and its subtree goes through a `Save` then `Load` round trip of `CutsceneAssetJsonSerializer` on a temporary asset (`SaveAction` is private); an unknown type or a format error is therefore not copied.
- **E4**: T1.3: `CutsceneActionTree` (parent, index, insertion target, path of the form `root_action.actions[1]`), `InsertCutsceneActionCommand`, `RemoveCutsceneActionCommand` (`IEditorCommand`); removal takes the load losses of the subtree out and puts them back at their original index on undo; internal additions `CutsceneEditSession.IndexOfLoadLoss` and `InsertLoadLoss`, `TryCreateDuplicate`, `GetDuplicateRefusal`, `GetRefusal`.
- **E5**: T2.1: the document is the single entry point of modifications: `SelectedAction`, `SelectAction`, `SelectionChanged`, `SetProperty`, `SetProperties` (one entry, internal `CutscenePropertyChange`, `EditorCompositeCommand`), `AddAction`, `DuplicateSelectedAction`, `RemoveSelectedAction`, `DocumentChanged`; the selection is cleared at each `DocumentChanged` if the action is no longer in the tree; a running playback is restarted on the modified asset; the preview session exposes the entity names; without a preview world, the viewport is collapsed in favour of a message.
- **E6**: T2.2: `CutsceneOutlinerPanel` (`SetEditorPanel(document)`) rebuilds the tree on `DocumentChanged` only, keeps expanded nodes and selection by action reference; flat dropdown list prefixed by category (`Sprites / MoveSprite`); right-click menu Duplicate and Delete; cutscene branch added to `GameEditor.OnDockHostActivePanelChanged` (call to `ActivateCutsceneDocument`) so that a click on a tab makes the document and its history active; the tree is added without an extra `MGScrollViewer` (`MGTreeView` carries its own).
- **E7**: T2.3: `CutsceneDetailsPanel`, `CutsceneNumberField`, `CutsceneTextCommitBinding` (in `CasaEngine.Editor/Controls/Cutscenes/`); the pending text of the focused field is committed before any rebuild; a document change with the same action selected fills the fields in place under a flag; internal event `RuntimeDisplayChanged`; minus and plus buttons by steps of 1 (0.1 when the upper bound is 1).
- **E8**: T2.4: `CutsceneDetailsPanel.ChoiceRow` ("(none)", choices, stored value "(missing)" kept, never rewritten); when there is nothing to choose (catalogue without an asset of the type, world without a named entity), the reference stays a text box; the document's property column and `RefreshInspector` (became `RefreshHeader`), `AddActionNode`, `CreateFieldRow`, `CommitField` are removed.
- **E9**: T2.5: options `--cutscene-select-action <path>`, `--cutscene-add-action <Type>`, `--cutscene-reactivate` (count in `HasAutomation`, run in this order, one step per frame, nothing is saved); `CutsceneActionTree.TryResolvePath` and `CountActions`; extended diagnostics.
- **E10**: T2.6: an MGUI defect (`MGTreeView.SelectItem` calls `ScrollIntoView` with a wrong coordinate space, the tree goes all the way to the bottom) is worked around in `CutsceneOutlinerPanel` (offset cancelled, then `EnsureItemVisible`) without modifying MGUI; labels never on two lines (label column at 132 px), x button with the tooltip `Clear value` and a reserved slot, opaque colour written `#RRGGBB` in the summaries, pending text written before `Dispose` of the document when a tab is closed.

## Consequences

- Document changes go through a single entry point (the document), and structure changes are `IEditorCommand` commands with load losses restored at their original index on undo.
- The `MGTreeView` scrolling defect is handled inside `CutsceneOutlinerPanel`; MGUI is not modified.
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/cutscene-editor-outliner-details-tasks.md`.
