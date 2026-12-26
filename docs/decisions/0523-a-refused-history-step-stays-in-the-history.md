# ADR-0523: A refused history step stays in the history

- **Status**: Accepted
- **Date**: 2026-12-26
- **Source**: this chantier: corrections of the review of 8af617f81 (`openspec/changes/add-model-reimport/tasks.md`, B2)

## Context

`EditorHistoryStack` moved an entry from one side to the other before running it, and `IEditorCommand` has no way to answer that nothing was done. An undo refused by the Content Browser (a path taken by another item) or by a reimport (Play, unsaved document) left the history as if it had run: asking again undid the operation before it.

## Decision

A command whose undo or redo can be refused implements `IRefusableEditorCommand`. The stack keeps a refused entry where it is, `TryUndo` and `TryRedo` answer false with the reason when the command knows it, and the remote `history.undo` and `history.redo` answer `done: false` with it. A command that does not implement the interface behaves as before.

A refusal is *for good* when the step cannot run as the files are: a file it works on was changed, removed or renamed since, a kept copy is gone, or another item took its place. The command then says so (`PermanentRefusal`). Play, an unsaved document and a file another program holds are passing refusals. After an undo or a redo of the editor that was refused for good, the Content Browser asks whether to forget the step. **Forget this step** is not the default button, and Enter and Escape keep the step. Forgetting takes the entry out of the history without running it: no file is touched, and the step before it (or after it, for a redo) is reachable. The remote commands keep the entry, say to use the editor, and take no new argument.

## Consequences

- A refused entry blocks the older entries of its history until the refusal is lifted, or, when it is refused for good, until the user forgets it. No entry is skipped without being asked.
- "For good" describes the files as they are: putting them back by hand lifts the refusal as long as the step was not forgotten. A forgotten step cannot be brought back.
- A composite or a transaction runs `Undo`, which cannot answer: a refusable command inside one keeps the old behaviour.
