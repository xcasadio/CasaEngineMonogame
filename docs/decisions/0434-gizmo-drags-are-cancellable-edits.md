# ADR-0434: Gizmo drags are cancellable edits

- **Status**: Proposed
- **Date**: 2026-12-24
- **Source**: this chantier: `openspec/changes/fix-gizmo-cancel-and-child-bodies/`

## Context

An interrupted gizmo drag (Escape, Play, undo, a remote command, a modal window, a change of tab) left the object moved with no history entry, and Play could save that pose. Component handles already solve this with an interactive edit of the history ([ADR-0398](0398-viewport-component-handles.md)). The author asked for the fix on 2026-12-24.

## Decision

- A gizmo drag is an `IEditorInteractiveEdit` of the history from the press to the release. Cancelling it restores the local poses and records nothing.
- As for handles: Play and a save cancel it before they copy or write anything, and a view that loses the pointer cancels it.
- Escape cancels the drag and keeps the selection; a second press clears the selection.
- A remote command that is not read-only cancels it before it runs. It cancels only an edit held by the pointer, so that the remote handle drags keep theirs.

## Consequences

- Leaving a 2D view during a drag now puts the object back.
- A new way to change a document must go through the history, or call `CancelInteractiveEdit`, or it may read a provisional pose.
