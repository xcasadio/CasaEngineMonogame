# ADR-0177: The editor enters an entity before restoring its flags

- **Status**: Proposed
- **Date**: 2026-11-23
- **Source**: this chantier: `ai-agent/tasks/component-lifecycle-tasks.md` (task A7) and the audit
  `ai-agent/audits/analysis-component-lifecycle.md` (L22, L23). It builds on
  [ADR-0173](0173-every-way-an-entity-leaves-a-world-detaches-its-components.md) (the delete destroys the entity before
  removing it), [ADR-0174](0174-entity-isenabled-notifies-only-a-change.md) (an activation notifies only a change) and
  [ADR-0175](0175-a-components-re-entry-into-a-world-is-safe-and-the-engine-enters-a-component-once.md) (a disabled
  entity builds no body when it enters).
- Renumbered from ADR-0161 on 2026-11-30 when origin/main was merged (its ADR-0161 is another decision)

## Context

Verified in the code at `83211f37b`:

- `EditorWorldEditingService.AddEntity` and `AttachEntity` called `Entity.ReActivate()` before the entity entered the
  world: the components received `OnEnabledValueChange` before `Initialize` and `InitializeWithWorld` (twice for a root
  entity, because `AttachEntity` called `ReActivate` and then `AddEntity` called it again; once for a child) (L22). A
  component that reads state built on entry in that notification throws (the static sprite did, L42).
- `ReActivate` sets `IsEnabled` and `IsVisible` to true. An entity saved hidden (`is_visible: false`), or disabled, became
  visible and enabled after an add, a drop of an asset, a duplicate, the undo of a delete (in the entity list and in
  the view) (L23). `EditorWorldOperations.MoveEntity` worked around it for the move only, by saving the flags and
  setting them back after the entry.
- `WorldViewportPanel` (`DeleteEntities`, the asset drop) called `AttachEntity` and `DetachEntity` directly, outside
  `EditorWorldOperations`.
- `ReActivate` also cleared `Entity.ToBeRemoved`. Without it, an entity that was destroyed by a delete and comes back by
  an undo is removed again by the removal loop of the next `World.Update`.

## Decision

- One common path in `CasaEngine.EditorServices`, testable without a GPU, enters and leaves entities for every editor
  command:
  - `EditorWorldEditingService.LeaveWorld(world, entity)` removes the entity as `DetachEntity` does (destroyed first,
    ADR-0173) and returns the `EntityActivationFlags` (enabled, visible) it had before its destruction.
  - `EditorWorldEditingService.EnterWorld(world, entity, parent, flags)` clears the destroyed mark, enters the entity
    (the world's list, or `parent.AddChild`) with the flags it has, and only then sets the given flags. Without flags
    the entity keeps its own (a fresh entity, an asset loaded hidden). The visible flag is set before the enabled flag.
  - `EntityWorldPlacement` holds an entity and its place for an undoable command: `Leave` saves the flags, `Enter`
    gives back the saved flags, or keeps the entity's own before the first exit. It serves both directions of the
    history: undo of a delete restores the flags of the delete; undo of an add, a duplicate or a drop keeps the flags
    the entity had when it was removed, and the redo restores them after the re-entry.
- `EditorWorldOperations` (add, duplicate, delete, move) and `WorldViewportPanel` (`DeleteEntities`, the asset drop) use
  it. The move leaves and enters in one step with the flags returned, so it no longer saves them by hand.
- `Entity.ReActivate` is unchanged. A new internal member, `Entity.ClearToBeRemoved`, clears the destroyed mark without
  touching the flags.
- The existing public members `AddEntity` and `AttachEntity` of `EditorWorldEditingService` keep their signatures and
  their result (the entity is enabled and visible), now set after the entry instead of before it. `DetachEntity` is
  unchanged.

## Consequences

- A component receives `InitializeWithWorld` before any activation notification on every editor path. A fresh add
  receives none (the flags do not change); the undo of a delete tells the components of an enabled entity about the
  activation once, after the re-entry.
- A hidden entity stays hidden after an add, an undo of a delete, a duplicate, a move and a drop of a hidden asset; a
  disabled entity stays disabled. An entity that enters disabled has no physics body and no static sprite collision
  (ADR-0174, ADR-0175); it gets them when it is enabled. A restored `IsEnabled = false` on an entity that was already
  disabled before its destruction tells nothing to the components (the entity did not change), the entry builds
  nothing for it.
- A component that reads `IsVisible` when it is enabled sees the restored visibility.
- Only the editor changes; no game depends on it.
- The legacy `AddEntity` and `AttachEntity` still force the entity enabled and visible; the editor commands no longer
  call them.
