# ADR-0441: Gizmo drags are cancellable edits

- **Status**: Accepted
- **Date**: 2026-12-24
- **Source**: this chantier: `openspec/changes/archive/2027-01-01-fix-gizmo-cancel-and-child-bodies/`

## Context

An interrupted gizmo drag (Escape, Play, undo, a remote command, a modal window, a change of tab) left the object moved with no history entry, and Play could save that pose. Component handles already solve this with an interactive edit of the history ([ADR-0398](0398-viewport-component-handles.md)). The author asked for the fix on 2026-12-24.

## Decision

- A gizmo drag is an `IEditorInteractiveEdit` of the history from the press to the release. Cancelling it restores the local poses and records nothing.
- As for handles: Play and a save cancel it before they copy or write anything. A view that loses the pointer and the keyboard cancels it, as does a release it cannot commit; a pointer that only leaves a 2D view does not.
- Escape cancels the drag and keeps the selection; a second press clears the selection.
- A remote command that is not read-only runs on the poses of the press: the drag is cancelled when the command is accepted and resumed when it is refused. Only an edit held by the pointer is concerned, so that the remote handle drags keep theirs.

## Consequences

- Releasing the button outside a 2D view now puts the object back, where it left a move without entry.
- A new way to change a document must go through the history, or call `CancelInteractiveEdit`, or it may read a provisional pose.
