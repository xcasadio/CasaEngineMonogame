# ADR-0250: A component's re-entry into a world is safe, and the engine enters a component once

- **Status**: Proposed; its entry rule for `EnterAttachedComponent` (`World != null`) is amended by ADR-0255
- **Date**: 2026-11-23
- **Source**: this chantier: `ai-agent/tasks/component-lifecycle-tasks.md` (decision D4, task A2; completed by tasks A3,
  A4 and A5) and the audit `ai-agent/audits/analysis-component-lifecycle.md` (L5, L6, L7).
- Renumbered from ADR-0159 on 2026-11-30 when origin/main was merged (its ADR-0159 is another decision)

## Context

`EntityComponent.InitializeWithWorld` has no guard, and a component may be entered more than once: a game can call it
on a live component to rebuild it (a consuming project does, in its car visual component), the editor puts the same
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
- **Skinned mesh** (`SkinnedMeshComponent`): `Detach` gives back its animation runtime through the existing
  `ReleaseAnimationRuntime` (the morph vertex buffers, the subscriptions to the runtime's events) next to the hold on its
  mesh asset; the next entry builds a runtime again, subscribed once (audit L31).
- **Ragdoll bridge** (`CharacterControllerRagdollBridgeComponent`): `Detach` leaves the ragdoll state and gives the
  controller back the control mode it had before, while the owner is still known and before the base `Detach`; it does
  nothing when no controller is found, and a later `ExitRagdoll` on the detached bridge returns without throwing (audit L32).
- **Static model** (`StaticModelComponent`): `Detach` gives the asset handle back and forgets the model it took from it,
  so the next entry acquires it again; a model set by code (no handle) is kept. A game that rebuilds a live component
  by calling `InitializeWithWorld` (the consuming project) is unchanged, and a double `Detach` of a generated child finds nothing
  left to give back (audit L41).
- **Audio listener** (`AudioListenerComponent`): a repeated `InitializeWithWorld` that resolves another audio service
  removes the listener from the previous service before taking the new one; the same service keeps its single
  registration (audit L33).
- **Entry by the engine, once** (`Entity`, `SceneComponent`, task A5): the rule of `Entity.AddComponent` is the one rule
  for every way a component is attached to an entity. Once the entity is initialized, the engine initializes the
  component (`Initialize`) and, only when the entity is also in a world, initializes it with that world
  (`InitializeWithWorld`), once. It applies to a component put in the list (`AddComponent`), to a root component
  (`Entity.RootComponent`) and to a scene child (`SceneComponent.AddChildComponent`, according to the state of the
  entity its parent is attached to). An entity that is not initialized yet enters its components itself, through its own
  `Initialize` and `InitializeWithWorld`, so nothing enters twice. Assigning the root already in place does nothing: it
  is neither detached nor entered again (audit L13). A scene component initializes its children through `Initialize`, so
  their guard is set and a later `Initialize` does not run `InitializePrivate` again (audit L14).
- **Cloning never enters.** The copy of a component keeps the owner of the original (`EntityComponent` copy
  constructor), so the copy constructor of `SceneComponent` adds the cloned children by an internal path that attaches
  without entering. A cloned entity carries the `World` of the original without being initialized, so it enters nothing
  either; the duplicate enters, once, when the editor puts it in the world.
- **The editor does not enter what the engine has entered.** `EditorWorldOperations` (list, root and child placements,
  undo and redo of an add) and `EditorParticleSystemComponentService` no longer call `Initialize` and
  `InitializeWithWorld` after the engine did (audit L4, L40): a particle effect is not restarted by a second entry. An
  undo that detaches a component and a redo that puts it back enter it once more, which is one entry per add.
- **Generated sub-components.** `StaticModelComponent` enters the sub-components it generates from its model (it adds
  them without entry, then initializes each once with the world it was entered with), because it builds them during its
  own entry, when the owner may not give a world.
- A game that still calls `InitializeWithWorld` itself on a component it has just added (the consuming project,
  `RaceTrackGeneratorComponent.cs:201-202`) now enters that child twice; the second entry is safe for a
  `StaticModelComponent` (A4) and the call is removed by the games task.

**Applied by** (later tasks of the plan extend this list):

- A2: `PhysicsBaseComponent` and `CollisionComponent` (physics bodies and transform handlers).
- A3: `StaticSpriteComponent` (collision bodies, sprite entry before the owner is known).
- A4: `SkinnedMeshComponent` (animation runtime), `CharacterControllerRagdollBridgeComponent` (ragdoll state and control
  mode), `StaticModelComponent` (model taken from the asset handle), `AudioListenerComponent` (listener in the previous
  audio service).
- A5: `Entity` (root setter, shared entry rule), `SceneComponent` (`AddChildComponent`, copy constructor,
  `InitializePrivate`), `StaticModelComponent` (generated sub-components), `EditorWorldOperations` and
  `EditorParticleSystemComponentService` (no entry on top of the engine's).
