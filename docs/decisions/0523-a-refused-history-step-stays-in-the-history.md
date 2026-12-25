# ADR-0523: A refused history step stays in the history

- **Status**: Accepted
- **Date**: 2026-12-26
- **Source**: this chantier: corrections of the review of 8af617f81 (`openspec/changes/add-model-reimport/tasks.md`, B2)

## Context

`EditorHistoryStack` moved an entry from one side to the other before running it, and `IEditorCommand` has no way to answer that nothing was done. An undo refused by the Content Browser (a path taken by another item) or by a reimport (Play, unsaved document) left the history as if it had run: asking again undid the operation before it.

## Decision

A command whose undo or redo can be refused implements `IRefusableEditorCommand`. The stack keeps a refused entry where it is, `TryUndo` and `TryRedo` answer false with the reason when the command knows it, and the remote `history.undo` and `history.redo` answer `done: false` with it. A command that does not implement the interface behaves as before.

## Consequences

- A refused entry blocks the older entries of its history until the refusal is lifted. No entry is skipped.
- A composite or a transaction runs `Undo`, which cannot answer: a refusable command inside one keeps the old behaviour.
