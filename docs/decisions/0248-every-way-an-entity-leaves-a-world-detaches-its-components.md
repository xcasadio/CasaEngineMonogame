# ADR-0248: Every way an entity leaves a world detaches its components; re-entry attaches them again

- **Status**: Proposed
- **Date**: 2026-11-23
- **Source**: this chantier: `ai-agent/tasks/component-lifecycle-tasks.md` (task A1) and the audit
  `ai-agent/audits/analysis-component-lifecycle.md` (L1, L2, L3, L16, L26, L30). It extends
  [ADR-0037](0037-counted-handles-replace-load-and-categories.md) (the whole tree of a discarded entity is
  detached) without superseding it.
- Renumbered from ADR-0157 on 2026-11-30 when origin/main was merged (its ADR-0157 is another decision)

## Context

ADR-0037 made `World.DetachComponentsOfDiscardedEntity` detach the whole tree of an entity the world throws away (root
component, scene components under it, component list, child entities). Only two paths used it: `World.ClearEntities`
and the removal of a destroyed root entity in `World.Update`. Verified in the code at `abcb2942b`:

- `World.RemoveEntityImmediate` (the editor's delete, the undo of an add, the removal that precedes a reparent of a
  root) called `Entity.Destroy` and nothing else: a tile map kept its buffers and collision objects, a looping
  `SoundEmitterComponent` kept playing, an `AudioListenerComponent` stayed registered.
- `Entity.RemoveChild` raised `ChildRemoved`; the world's handler only unsubscribed the tree: nothing was detached, the
  child kept its endpoint on the message bus and its coroutines.
- `Entity.Destroy` on a child entity raised flags only: the world's removal loop scans root entities, so the child
  stayed under its parent, was updated every frame and was never detached.
- An entity added as a child of an entity of the world was not registered on the message bus.
- `Detach` sets `Owner` to null and nothing set it again: an entity put back into a world (undo of a delete, a move)
  re-entered with components that had no owner, and `StaticSpriteComponent` and `AnimatedSpriteComponent` read
  `Owner` in `InitializeWithWorld` and `OnEnabledValueChange`.
- `Entity.OnEnabledValueChange` told every component of the entity, attached or not.

## Decision

- Every way an entity leaves a world detaches its tree once: `RemoveEntityImmediate` calls
  `DetachComponentsOfDiscardedEntity` after `Destroy`; the world's `ChildRemoved` handler unregisters the child from the
  message bus (recursively), stops the coroutines the child owns itself and detaches its tree.
- A child entity that is destroyed is noted by the world at `Destroy` (an internal member, `OnChildEntityDestroyed`)
  in a kept list; the next `World.Update` removes it from its parent, which detaches it. An entry is ignored when the
  entity is no longer under a parent, is no longer destroyed (re-activated by an undo) or is no longer observed by the
  world (an ancestor left it in the meantime): nothing is detached twice, and no tree is walked each frame.
- Re-entry: an internal member of `Entity`, `AttachDetachedComponents`, attaches again every component of the tree
  that has no owner (root component with its cascade, list, child entities). `InternalAddEntities`,
  `AddEntityReferenceImmediate` and the `ChildAdded` handler call it before `InitializeWithWorld`.
- The `ChildAdded` handler registers the added entity on the message bus (L16). The spatial index still does not index
  child entities (ADR-0152).
- `Entity.OnEnabledValueChange` tells only the components attached to that entity (`Owner == this`): a detached
  component gets no activation notice.
- `EditorWorldEditingService.DetachEntity` destroys a child entity before removing it from its parent, so that its
  components receive the deactivation while still attached, then the removal detaches them.
- No public member changes: the new members are `internal`.

## Consequences

- An editor delete releases what the components hold (tile map buffers, voices, listeners); the undo takes them back
  through `Attach` then `InitializeWithWorld`.
- A child removed from an entity of the world is detached; a destroyed child disappears at the next update of the world.
- A component that no longer has an owner is not told about activation changes. A game that calls
  `InitializeWithWorld` on a live component to rebuild it (a consuming project) is not affected.
- An entity put under a parent that is not in a world keeps its detached state until that parent enters one.
- The editor still calls `ReActivate` before re-entry; it then reaches detached components, which receive nothing
  (planned follow-up: task A7 of the plan). The components' own re-entry safety (physics, sprites) is covered by tasks
  A2 and A3 of the same plan.
- A world dropped without being cleared, and an entry that fails half-way, are not covered here (tasks A6 and A8).
