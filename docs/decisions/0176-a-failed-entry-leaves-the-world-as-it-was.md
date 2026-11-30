# ADR-0176: A failed entry leaves the world as it was

- **Status**: Proposed
- **Date**: 2026-11-23
- **Source**: this chantier: `ai-agent/tasks/component-lifecycle-tasks.md` (task A6) and the audit
  `ai-agent/audits/analysis-component-lifecycle.md` (L19, L20, L43). It completes
  [ADR-0173](0173-every-way-an-entity-leaves-a-world-detaches-its-components.md) (every way an entity leaves a world
  detaches its tree) for the entities that never finished entering.
- Renumbered from ADR-0160 on 2026-11-30 when origin/main was merged (its ADR-0160 is another decision)

## Context

The entry of an entity into a world is several steps: `Initialize`, `AttachDetachedComponents`,
`InitializeWithWorld`, bus registration, spatial index, the list, the tree subscriptions, then the `EntityAdded`
notification. A failure leaves any prefix of them done. Verified in the code at `e41939caa`:

- `World.InternalAddEntities` (the queue drained by `LoadContent`, `InitializePlayerControllers`, `Update`): a
  `ScriptTypeResolutionException` was rethrown after the queue had been cleared and snapshotted, so the failing entity
  and every entity after it kept `ListingWorld`, sat in no list and were lost (L19). Any other exception was logged
  and the entity released from the queue only if it was not in the list: an exception thrown by an `EntityAdded`
  handler left the entity listed, and an exception thrown by `InitializeWithWorld` left the bus endpoint when it came
  after the registration (L43).
- No component of a failed entity was detached (L20): a component that acquired something before the throw (the
  video sprite documents that it releases its own player and handle for that reason) was never told, and neither were
  the components of the same entity that had been entered before the throw.
- `World.AddEntityReferenceImmediate` (the editor's add and undo of an entity of the world's list: for a child entity the
  editor goes through `Entity.AddChild`, below) had no `try`: after a throw the entity reference
  stayed in the world, the entity stayed listed and, after the bus registration, registered, while the command that
  failed never reached the undo history (L43).
- `World.OnEntityChildAdded` (the entry of a child added with `Entity.AddChild` to an entity of the world, the editor's
  path under a parent) had no `try` either: `AddChild` had already added the child to the children of its parent and set
  its `Parent`, so after a throw the child stayed under its parent, subscribed and, after the bus registration,
  registered, with its components not detached.

## Decision

- One rollback, `World.RollBackFailedEntry`, safe whatever step threw because each of its steps is idempotent for an
  entity that never reached it: unregister the tree from the message bus, unsubscribe the tree, remove the entity from
  the spatial index and from the entity list, release its listing, stop the coroutines the tree owns, and detach the
  whole tree (`DetachComponentsOfDiscardedEntity`, ADR-0173). The detach tolerates a `Detach` that throws on a
  half-entered component: the failure is logged, the other components are still detached, and the original exception
  is the one that goes up.
- `InternalAddEntities` applies it to the entity that failed. A `ScriptTypeResolutionException` still goes up (with
  the world file name completed, ADR-0075); the entities after the failing one were not tried and are put back at the
  head of the queue, ahead of anything queued meanwhile, so the next drain enters them; the entities before it stay
  entered. Any other exception is still logged and the drain still goes on with the next entity; the entity that
  failed is now rolled back (before, only its listing was released, and only if it was not in the list).
- `AddEntityReferenceImmediate` applies the same rollback, removes the entity reference it had added, and lets the
  exception go up as before: the world is unchanged for that entity and the editor history records nothing.
- `OnEntityChildAdded` applies the same rollback to the child (its whole tree), then takes the child out of its parent
  without raising `ChildRemoved` (an internal `Entity.UndoAddChild`: removed from the children, `Parent` cleared; the
  rollback already did what the world does on a removal) and lets the exception go up to the caller of `AddChild`: the
  parent is untouched and the editor command records nothing.
- The rollback raises `EntityRemoved` (recursively, before the detach, in the order of the removal in `World.Update`) only
  when the `EntityAdded` notification had started for the entity, that is when a handler threw: the handlers that ran
  before it saw the entity and must be told it left, so that the systems that registered it on `EntityAdded`
  (`CharacterMotionSystem`, `UniformGridSteeringSpatialIndex`, the editor panels) do not keep an entity that is not in
  the world. When the notification never started, nothing is raised. A handler that throws on that removal is logged.
- No public member changes.

## Consequences

- A component that threw during its entry, or whose entity failed later, now receives `Detach` once (it never did).
  A component of the same entity that was never entered (its `InitializeWithWorld` never ran) receives `Detach`
  too: every `Detach` override must tolerate that, and the ones of the components of the engine do (they release
  what they hold, null-guarded).
- A world file with one faulty entity no longer loses the entities after it: they are entered by the next drain
  (the next `World.Update`) after the exception was handled by the caller.
- An `EntityAdded` handler that throws now makes the world reject the entity (it is rolled back), where it used to
  stay listed. The handlers that ran before it are told by `EntityRemoved`. The handlers after the throwing one may
  receive an `EntityRemoved` for an entity whose `EntityAdded` they never saw: the subscribers of the engine tolerate
  it (`CharacterMotionSystem` guards both directions with its set of registered entities, the steering index only
  removes what it holds, the editor panels guard with their observed set), and any new subscriber must do the same.
- A component that releases what it acquired before throwing (`VideoSpriteComponent`) is still correct: its
  `Detach` is idempotent. The rule written in `docs/engine/video.md` is updated.
- A failed entry through `AddEntityReferenceImmediate` leaves the entity detached (no owner): putting the same object
  back attaches it again (ADR-0173, `AttachDetachedComponents`).
- A failed entry of a child through `AddChild` leaves the child as it was before the call (no parent, detached): the
  editor's `EnterWorld` with a parent has cleared the destroyed mark before the call and, the exception going up, does
  not give the flags back, as for an entity of the list.
