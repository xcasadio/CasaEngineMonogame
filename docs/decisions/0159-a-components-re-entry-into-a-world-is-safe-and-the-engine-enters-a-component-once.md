# ADR-0159: A component's re-entry into a world is safe, and the engine enters a component once

- **Status**: Proposed
- **Date**: 2026-11-23
- **Source**: this chantier: `ai-agent/tasks/component-lifecycle-tasks.md` (decision D4, task A2; completed by tasks A3,
  A4 and A5) and the audit `ai-agent/audits/analysis-component-lifecycle.md` (L5, L6, L7).

## Context

`EntityComponent.InitializeWithWorld` has no guard, and a component may be entered more than once: a game can call it
on a live component to rebuild it (RacingGame does, `LegacyCarVisualComponent.cs:68-72`), the editor puts the same
entity back into a world (undo of a delete, a move), and the engine itself still enters some components twice for one
entry. Decision D4 of the plan: the guard is in the components, each one makes its repeated `InitializeWithWorld` safe;
the engine stops calling it twice itself (tasks A5 and C); the strict pairing comes with the contract of tranche 2.

Verified in `PhysicsBaseComponent` at `9ab107ee3`:

- `InitializeWithWorld` built a set of bodies on every call and destroyed the previous one only under the editor
  policies (`UseExternalViewManagement`): under `Runtime` a second entry doubled the bodies (L5).
- Under the editor policies it subscribed its two transform handlers on every call, never removed them in `Detach`,
  and removed them in its finalizer (L6): after two entries each position change applied the pose twice per handler pair.
- `Detach` destroyed the bodies and skipped `base.Detach()`: `Owner` stayed, the scene children were not detached and the
  coroutines were not stopped (L7), which also defeated the world's "detach once" test (`Owner != null`).
- An entity that entered or re-entered disabled still got bodies at `InitializeWithWorld`.

## Decision

- **Rule.** A component releases what it holds before it acquires again on a repeated `InitializeWithWorld`, and its
  `Detach` releases everything it holds and then runs the base `Detach` (owner cleared, scene children detached,
  coroutines stopped). A release never depends on the owner after the base `Detach`. No cleanup is left to a finalizer.
- **Physics components** (`PhysicsBaseComponent`, so `CollisionComponent`):
  - `InitializeWithWorld` first destroys the bodies it holds, in the physics world that holds them, and removes its
    transform handlers; it then takes the world's physics, subscribes the handlers once under the editor policies, and
    builds the bodies only if the owner entity is enabled. An entity that enters or re-enters disabled has no body;
    enabling it builds them.
  - `CreatePhysicsObject` builds nothing when bodies already exist: a notification that does not change the entity's
    state (the `IsEnabled` of a parent flipping, audit L10) neither duplicates nor rebuilds them. A rebuild is explicit
    (`ReCreatePhysicsObject`, or a new entry).
  - `Detach` removes the handlers, destroys the bodies, forgets the physics world, then calls `base.Detach()`.
  - The finalizer is removed.
- The engine side (it enters a component once) is carried by the tasks listed below.

## Consequences

- No second set of bodies after a second entry, an `IsEnabled` assignment or an editor move, under any execution
  policy; one pair of handlers; `Owner` is `null` after the `Detach` of a physics component.
- A component entered again under another world leaves the bodies in the first world before taking the second.
- A game that rebuilds a live component by calling `InitializeWithWorld` keeps working: the call now rebuilds instead of
  accumulating.
- A disabled entity has no physics body until it is enabled.
- A component that is still attached and not entered (`PhysicsWorld` forgotten by `Detach`) builds nothing until it is
  entered.
- **Static sprite** (`StaticSpriteComponent`): `Detach` removes the collision bodies from the simulation, clears the
  collision data, disposes the bodies (the shape cache gets its references back) and empties the list, before it gives
  its asset handles back and forgets the physics world; a body no longer outlives the component (audit L8, L39). A repeated
  `InitializeWithWorld` gives back the collisions of the previous entry, in the physics world that holds them, before it
  takes the next one. Collisions are built only with sprite data and a physics world, only while the owner entity is
  enabled, and never twice: an entity that enters disabled has none until it is enabled, and an editor delete followed by
  its undo ends with one set of bodies. An activation notification that arrives before the entry, or without an owner,
  does nothing (audit L42).

**Applied by** (later tasks of the plan extend this list):

- A2: `PhysicsBaseComponent` and `CollisionComponent` (physics bodies and transform handlers).
- A3: `StaticSpriteComponent` (collision bodies, sprite entry before the owner is known).
