# ADR-0182: Cutscene editor structure editing by mouse, decisions of the plan (backfill)

- **Status**: Proposed
- **Date**: 2026-11-30 (backfill; plan dated 2026-11-18, closed 2026-11-19)
- **Source**: `docs/tasks/archive/cutscene-editor-structure-tasks.md` at `8db18fc9` (`git show 8db18fc9:docs/tasks/archive/cutscene-editor-structure-tasks.md`); decisions listed in `docs/audits/docs-restructure-decision-coverage-03.md`

## Context

The plan (slice E of the cutscene editor) built and reorganised a cutscene by mouse in the editor (move by drag and drop, wrap, ungroup, cut, copy, paste, context menu shared by the tree and the timeline), without changing the `.cutscene` format. It was closed on 2026-11-19 with the author's acceptance test accepted; the plan summary says it was not merged at the date of the verified state (2026-11-18) and that the triage report indicates merged into `main` and pushed. Its other decisions are recorded in ADR-0140. These decisions were taken in the plan and had no record. This record copies them as the plan states them; whether each one still holds in the code was not checked.

## Decision

- **E1**: Public and internal APIs introduced (exact names): `MoveCutsceneActionCommand` (static `GetRefusal` with an overload on the root), `WrapCutsceneActionCommand` (`GetRefusal`, `IsContainerType`), `UngroupCutsceneActionCommand` (`GetRefusal`), `CutsceneClipboard` (`HasContent`, `ContentType`, `GetCopyRefusal`, `TryCopy`, `CreatePaste`, `Clear`), `CutsceneDropTargetResolver.Resolve(root, dragged, rows, x, y, visibleArea)` with `CutsceneDropRow`, `CutsceneDropArea`, `CutsceneDropKind` (`None`, `Before`, `After`, `Into`), `CutsceneDropTarget`; in the editor: `MoveAction`, `MoveSelectedActionUp/Down`, `WrapSelectedAction`, `UngroupSelectedAction`, `CopySelectedAction`, `CutSelectedAction`, `PasteAction`, property `Clipboard` of the document, `Get…Refusal` queries, `CutsceneActionMenu.Create(window, document, onResult)`, `CutsceneEditOperation.ParseList` (public type), `EditorAutomationOptions.CutsceneEditOperations`, `TryUndo` and `TryRedo` extracted from `ExecuteUndo` and `ExecuteRedo`. (ADR-0140 only cites "additive types (commands, clipboard, destination resolver)", without the names.)
- **E2**: Deviation from the plan, T2.3: the bounds of a header do not account for scrolling (measured); the screen-to-layout `ConvertCoordinateSpace` is not used; the panel computes rows, visible area (`ScrollViewer.ContentViewport`) and pointer on screen; drag code in the partial file `CutsceneOutlinerPanel.Drag.cs` (`partial` class), menu and automation `draghover` in `CutsceneOutlinerPanel.Automation.cs`; the drag is finished before `MoveAction`; `DragStart` marked handled (`SetHandledBy`).
- **E4**: Reading precisions of P5, T1.4: the band of the last row stops at its bottom (the ordinate equal to the bottom gives the end of the root); depth of the "after" marker of an expanded container with children = that of its children; end of the root = depth of the root plus one; dragged root or absent row = destination refused; `CutsceneDropArea`: left and top edges included, right and bottom excluded.
- **E5**: Copy does not modify the document: it is refused neither without a history context nor during a play session; cut is refused in those cases; cut checks the three refusals before copying; history entry `Cut {type}`; `HasUnknownOrFormatError` goes from private to internal; the loop over the load losses of `GetDuplicateRefusal` is repeated in `GetCopyRefusal` (the root must be accepted).

## Consequences

- The names of the move, wrap, ungroup, clipboard and drop-target types and of the document operations listed in E1 are fixed.
- Drop-target resolution follows the edge and depth rules of E4, and copy and cut differ in what refuses them (E5).
- Remaining work and open points of the plan are kept in its summary, `docs/tasks/archive/cutscene-editor-structure-tasks.md`.
