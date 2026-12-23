# ADR-0254: A static sprite's collision contacts are dispatched like those of the other collideable components

- **Status**: Proposed
- **Date**: 2026-11-23
- **Source**: this chantier: `ai-agent/tasks/component-lifecycle-tasks.md` (task A10, open point O3, decided by the
  author on 2026-11-23). It follows [ADR-0250](0250-a-components-re-entry-into-a-world-is-safe-and-the-engine-enters-a-component-once.md)
  (the static sprite builds and releases its collision bodies with its entry and its `Detach`); it replaces nothing.
- Renumbered from ADR-0163 on 2026-11-30 when origin/main was merged (its ADR-0163 is another decision)

## Context

Verified in the code at `d8379edf6`:

- `StaticSpriteComponent` implements `ICollideableComponent` and builds one ghost body per collision shape of its sprite
  data (`AddCollisions`, `SpriteCollisionHelper.CreateCollisionBody`), with the component as the collider. Its
  `Collisions` property was declared `{ get; }` with no initializer, so it was `null`. `PhysicsBaseComponent`,
  `AnimatedSpriteComponent` and `TileMapComponent` create theirs with `= new()`.
- `BepuPhysicsEngine.SendEvents` adds each new collision to `collision.ColliderA.Collisions` and
  `collision.ColliderB.Collisions` before it notifies the proxies, and removes it from both when the contact ends;
  `ClearCollisionDataOf` removes the contacts of a component that leaves the simulation from the same sets. Any contact
  with the body of a static sprite therefore threw a `NullReferenceException` from the dispatch, whichever step of the
  contact it was (new, ended, or removed with the component).
- The defect predates the component life cycle chantier (it exists at `abcb2942b`). The execution of task A3 met it in a
  test without a GPU, and the editor smoke of task A9 reached it with ordinary content: duplicating a static sprite that
  has a collision shape, then pressing Play, makes the sprite and its duplicate overlap and stops the Play on the exception.
- `PhysicsType` of `ICollideableComponent` has no reader outside the components themselves; the static sprite leaves it
  at its default, as before.

## Decision

- `StaticSpriteComponent.Collisions` is created with the component (`= new()`), like in the three other components that
  hold collisions. The copy constructor does not copy it: a clone starts with its own empty set and never shares the set
  of its source.
- No other path reads a `Collisions` that may be null: `SendEvents` and `ClearCollisionDataOf` are the only readers of the
  set of a collider, and both now find a set. The engine code is not changed.
- No public API changes: the property keeps its type, its name and its getter-only shape.

## Consequences

- A contact with a body of a static sprite is now held in its `Collisions` set and dispatched to the gameplay proxies of
  both entities (`OnHit` once per contact, `OnHitEnded` when it ends, when the other body leaves, or when the sprite is
  detached), as for the other collideable components. It used to throw.
- Games touched, by a search of `Projects/*`, `CasaEngine.Demos`, a consuming project and its gameplay library: none ships a
  static sprite whose sprite data has a collision shape. RPGDemo has no `StaticSpriteComponent` at all (its entities use
  animated sprites; the sprite assets that carry collision shapes are used by them). The sprite samples
  (`OrientedSpriteSample`, `PerspectiveCameraSample`, `SpriteCutsceneSample`, `SpriteDrawOrderSample`,
  `VideoSpriteSample`) and `TopDownElevationDemo` use static sprites whose sprite data has no collision shape, so no body
  is built and nothing changes for them. That consuming project has no static sprite. The change is therefore reachable only from
  content authored in the editor (or in code) that puts a static sprite with a collision shape in a world, which is the
  case that used to throw.
- A static sprite's volumes keep the profile of their collision shape: whether two of them, or one of them and another
  body, produce a contact is still decided by the collision profiles, not by this decision.
