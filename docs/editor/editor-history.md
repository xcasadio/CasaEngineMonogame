# Global Editor History

> **Status:** Implemented
> **Verified against:** `76fcbb6ca`
> **Verification:** code, build, tests, manual check missing
> **Summary:** The global undo/redo system of the editor shell: one history stack per authoring context, grouping rules, dirty tracking, reversible content browser operations and how to plug a new panel in.
> **Code:** `EditorHistoryService`, `EditorHistoryContext`, `EditorDirtyStateService`, `CasaEngine.EditorServices/History/`

This document describes the global undo/redo system used by the editor shell.

## Goals

- Route undo/redo by active authoring context instead of by UI widget.
- Keep one history entry per user intent.
- Preserve dirty state independently from save operations.
- Make new editable panels plug into the same model without inventing a parallel stack.

## History Contexts

The editor uses one history stack per authoring context (`EditorHistoryContext`, kind `EditorHistoryContextKind`):

- `World`;
- one stack per open document of each document kind: `UIScreen`, `Material`, `Entity`, `Animation2d`, `Sprite`, `AnimationClip`, `Particle`, `TileMap`, `AudioMixer` (`.audioMixer`, see [audio-mixer-panel.md](audio-mixer-panel.md)), `Texture`, `StaticModel`, `Cutscene`, `Sound`; the asset preview has no context;
- one shared `ContentBrowser` tooling context.

`EditorHistoryService.IsSuspended` turns `Execute`, `Undo` and `Redo` off; the editor sets it during a Play session ([play-in-editor.md](play-in-editor.md)).

The shell resolves the active stack from the active dock panel (`EditorHistoryService.SetActiveContext`) and routes `Ctrl+Z`, `Ctrl+Y`, `Ctrl+Shift+Z` and the `Edit` menu to it (`GameEditor`). The shell side (document tables, close questions, panel release) is described in [editor-shell.md](../architecture/editor-shell.md).

While typing in an inspector property field, those shortcuts undo and redo the local draft. After validation, they act on the active document even if the field still has focus. If undo or redo rebuilds the inspector, focus stays on the same property when that row and its editor still exist. Inspector search, other text boxes, context menus and modal overlays retain keyboard capture ([ADR-0372](../decisions/0372-route-inspector-history-by-text-draft.md)).

## Core Types

The shared history abstractions live in the editor services layer:

- `CasaEngine.EditorServices.History.IEditorCommand`
- `CasaEngine.EditorServices.History.EditorHistoryStack`
- `CasaEngine.EditorServices.History.EditorCompositeCommand`
- `CasaEngine.EditorServices.History.EditorDelegateCommand`
- `CasaEngine.EditorServices.History.EditorHistoryTransactionScope`

The shell-level routing lives in:

- `CasaEngine.Editor.History.EditorHistoryService`
- `CasaEngine.Editor.History.EditorHistoryContext`
- `CasaEngine.Editor.History.EditorDirtyStateService`

## Grouping Rules

The editor records one command per user intent.

Examples:

- A gizmo drag becomes one reversible transform command.
- A slider drag and a colour pick are gestures (`BeginGesture`, `EndGesture`): everything executed until the end is one entry per context. `CancelGesture` takes the changes back and adds no entry; a cancelled or unchanged colour pick uses it.
- A committed text edit becomes one history entry, not one entry per keystroke.
- Multi-property UI resize and drag interactions are grouped.
- Content browser operations batch all impacted filesystem and asset-catalog changes into one command.

### Interactive edits

A handle dragged in the world viewport changes its document at every frame and has no entry until the button is released ([ADR-0398](../decisions/0398-viewport-component-handles.md)). Its owner declares it with `EditorHistoryService.BeginInteractiveEdit(IEditorInteractiveEdit)` and closes it with `EndInteractiveEdit` before it executes its command. At most one edit is open.

A drag of the gizmo is such an edit too, from the press to the release ([ADR-0441](../decisions/0441-gizmo-drags-are-cancellable-edits.md)): cancelling it restores the poses of the press. An accepted remote command that is not read-only cancels it as well, and only it.

While an edit is open:

| What happens | Effect |
|---|---|
| `Undo`, `Redo`, remote `history.undo` and `history.redo` | the edit is cancelled, no entry is undone or redone |
| `Execute`, `Clear`, `Remove`, `ClearAll` | the edit is cancelled, then the call goes on |
| `IsSuspended` set to true (Play starts) | the edit is cancelled, then the history is suspended |

`CancelInteractiveEdit` cancels it on purpose. Cancelling puts the starting content back and adds no entry. The remote commands then answer `done: false` with `cancelled_edit: true`. A command executed directly on an `EditorHistoryStack`, as the audio mixer panel does, does not go through this rule.

## Dirty State and Save

Dirty tracking is revision-based at the history layer.

- Saving a context marks the current revision as saved.
- Saving does not clear the undo stack.
- A stack keeps 100 entries (`EditorHistoryStack.DefaultCapacity`). Once the oldest ones are dropped, undoing all that remain gives the revision of the newest dropped entry, not the initial one: the document stays modified unless it was saved in that exact state (`EditorDirtyStateServiceTests`).
- Closing a document or unloading a project may clear its stack.
- Clearing a stack does not change whether its document is modified: a modified document stays modified until its next save (for example the World document across a script reload, which clears the World history and keeps the world's edits), an unmodified one stays unmodified. A flow that reloads a document from disk clears its stack and then marks it saved.

Material documents also keep a serialized authoring snapshot so local preview edits remain decoupled from disk writes until save time.

## Content Browser Specifics

The content browser uses reversible file operations backed by:

- `CasaEngine.Editor.ContentBrowser.Services.FileOperationService`
- `CasaEngine.Editor.ContentBrowser.Services.ContentBrowserTrashService`
- `CasaEngine.Editor.ContentBrowser.Services.ReversibleFileOperation`

Key rules:

- Delete is staged through editor trash instead of immediate irreversible removal.
- Move and rename update the asset catalog together with filesystem paths, when the whole operation succeeds (see the Content Browser limitation below).
- Undoing a copy, a duplicate or an import moves the created files to the Content Browser trash, and redo restores them with their catalog entries, over as many cycles as wanted.
- Undo/redo restores current folder and selection through panel view-state snapshots.

## Integrating a New Editable Panel

When adding a new editable panel:

1. Choose the correct history context.
2. Wrap every authoring mutation in an `IEditorCommand` or `EditorDelegateCommand`.
3. Use transactions when an interaction spans multiple low-level changes.
4. Restore panel-local selection or focus after execute and undo when needed.
5. Mark the context saved only from the explicit save flow.
6. Do not route transient UI state such as search text through the global history.

## Validation

Use the bounded smoke checklist in `docs/audits/editor-history-smoke.md` together with a targeted solution build:

- `dotnet build CasaEngine.Editor.MonoGame.sln -clp:"ErrorsOnly;Summary"`
## Limitations

These are defects of the code as read, described in the review [retrodoc-review-editor-shell.md](../audits/retrodoc-review-editor-shell.md):

- Closing an Animation2D document removes its modified state but not its history stack. The reopened document gets the old stack, whose commands target the disposed panel ([D3](../audits/retrodoc-review-editor-shell.md)).
- `EditorHistoryService.Undo` and `Redo` return `false` when the stack did nothing, because a transaction is open or the command refused, in which case the entry stays where it is ([ADR-0523](../decisions/0523-a-refused-history-step-stays-in-the-history.md)). While a Play session suspends the history, `Undo` and `Redo` return `false` without a message (`Execute` logs a warning). `Clear` undoes the pending commands of an open transaction ([D13](../audits/retrodoc-review-editor-shell.md)).
- Content Browser, move of several items: `TryMoveOperation` returns `false` when `TryApplyPathMoves` fails, with the items moved so far left in place, outside the catalog and with no history entry ([D5](../audits/retrodoc-review-content-browser.md)).

## Verification notes

`InteractiveEditTests`, `EditorDirtyStateServiceTests`, `ModifiedDocumentsTests`, `AssetDocumentHistoryContextTests` and `MaterialEditorWorkspaceTests` pass in `CasaEngine.Tests`. No test targets `EditorHistoryStack` alone.

Not verified by hand: the editor was not launched for this document, so the undo and redo behaviour, the Edit menu and the Content Browser operations described above come from the code and the tests only.
