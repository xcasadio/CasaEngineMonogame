# ADR-0323: Shifting a group of entities is an origin change applied by the world

- **Status**: Proposed
- **Date**: 2026-12-08
- **Source**: this chantier: `docs/tasks/fog-depth-warp-entity-shift-tasks.md` (decisions D10 and D11, arbitrated by the author on 2026-12-07), branch `chantier/fog-depth-warp-entity-shift`.
- Renumbered from ADR-0290 on 2026-12-21 when origin/main was merged (its ADR-0290 is another decision)

## Context

- A game that makes a world wrap around does it with copies of the scenery and by moving the entities of the player across the seam. The engine has no operation that moves a set of entities by a vector in one frame: `CharacterControllerComponent.Teleport` places one character, keeps its ground information and clears nothing else, and nothing translates physics bodies, audio history, particles or moves in progress together.
- Code that runs during `World.Update` (components, systems, proxies, modes, scripts) cannot move entities in the middle of the loop without some entities being updated before the move and others after it. The physics step runs apart, in `PhysicsSystemComponent`, and its callbacks (`SendEvents`) reach gameplay code too.
- The world keeps its entities in a spatial index that the draw query reads. An entity with a static policy is not moved in the index by `World.Update`, and an entity whose root is moved by hand is only re-indexed when its policy asks for dynamic maintenance.
- The position of a scene component is its local position plus the position of its parent component and of the root of its parent entity (`SceneComponent.Position`).

## Decision

- **D10, API.** `World.ShiftEntities(IReadOnlyList<Entity> entities, Vector3 offset)` translates a group of entities of the world by `offset`, as a change of origin. The entities outside the group do not move. The list is copied.
- **D10, when it applies.** Three modes, carried by two internal flags:
  - outside `World.Update`, the shift is applied at once;
  - during `World.Update` (the normal case, from gameplay), the request is queued and applied at the end of `World.Update`, after the loop over the entities and the gameplay proxy of the world, so before the next physics step and before the render; queued requests are applied in the order they were made;
  - during a step of the physics engine, the call throws `InvalidOperationException`. The flag is raised by `PhysicsWorld.Update`, the single place every step goes through (the game's physics component and the editor's preview driver).
- **D10, what a shift translates (this record: the first task of the plan).** The root component of each entity of the group, by adding the offset to its local position, so the child components and the child entities, whose positions are relative to it, move with it; and the spatial index, for static as well as dynamic entities (the bounds are moved explicitly and their dirty state is cleared). An entity listed together with one of its ancestors is not translated again: it follows the ancestor. The other parts of D10 (character controller, moves in progress, physics bodies, audio, particles, locked feet) are added to the same operation by the following tasks of the plan, each one through an internal method that `World` calls, without a new public service interface.
- **D11, moves in progress.** The destinations of `MoveTo` requests of the entities of the group (`CharacterMotionSystem`) are translated with them, because the scenery they aim at is duplicated. An external move in progress (`JumpMove`, `LadderMove`) is translated by an internal method of `CharacterExternalMove`, and its triangle indices are looked up again at the translated positions with the query the controller uses; with no triangle found, the move is cancelled. The current path of a navigation or steering agent of the group is dropped and asked again, since the navigation mesh is not shifted. These rules are applied by the character task of the plan.

## Consequences

- The engine gets one operation for a world that wraps around, without a periodic world in the engine (D2): the game duplicates the scenery and shifts the group of the player at the seam.
- A shift asked from an update is visible only after that update. Code that reads the position of a shifted entity later in the same update still reads the old one; code that must follow the move reads it after `World.Update`.
- A game that calls `ShiftEntities` from a physics callback must queue its own request for the next update: the call is refused there, because a step must not see bodies moved under it.
- A child entity of a member of the group moves with it without being listed; a member listed together with its ancestor is not moved twice. A scene component of an entity that is not under its root component (a component added to the entity list with no parent) is not translated by this record; it is covered by the tasks of the parts that own such components (physics, audio).
- The status stays Proposed until the author has tried the feature.

## Amendment (2027-01-01): a steering agent's target and path points are shifted

D11 said that the current path of a navigation or steering agent is dropped and asked again. A steering agent cannot ask again: its `TargetPosition` and the waypoints of its follow-path behaviours are set by the game. They are fixed places of the scenery, which the game duplicates, so they are translated with the entity, as the fixed destination of a `MoveTo` request is; the current waypoint is kept. Behaviours that follow an entity by name read its position at each update and are not concerned. The navigation agent still drops its path and asks again. A game that translated the target itself after a shift now translates it twice.

Two cases stay with the game. A `TargetPosition` copied from an entity that is **not** in the group is translated although that entity did not move: the agent aims at a wrong point until the game copies the position again. A steering behaviour written by a game that keeps positions is not told about the shift (`OnEntityShifted` and the translation of the waypoints are internal): the game translates them when it shifts.

The status stays Proposed until the author has answered on a trial of the feature. Test: `CasaEngine.Tests/CharacterMotion/EntityShiftCharacterTests.cs`.
