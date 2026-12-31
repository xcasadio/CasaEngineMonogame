# ADR-0271: A character hands its position to a jump or a ladder move

- **Status**: Accepted
- **Date**: 2026-11-30
- **Source**: this chantier: `docs/tasks/walk-mesh-tasks.md` (decision D2, settled with the author on 2026-11-30; proposal P11, approved by the author on 2026-11-30), branch `chantier/walk-mesh`. Follows ADR-0268 (the walk mesh mode and the fixed step) and ADR-0270 (the segment events).
- Renumbered from ADR-0168 on 2026-12-04 when origin/main was merged (its ADR-0168 is another decision)
- Amended by ADR-0283 on 2026-12-04: "walk mesh" below means the `.collisionMesh` field (`TriangleMeshCollisionField`, ADR-0282) and the "walk mesh mode" is the `HeadingDeflect` mode of the controller; `BeginExternalMove` is refused for a controller in another mode, and a triangle id is a triangle index. The decision is unchanged.
- Amended by [ADR-0588](0588-a-jump-has-a-duration-in-seconds.md) on 2026-12-31: a jump is given a duration in seconds through `JumpMove.WithDuration`, not a number of steps; the constructor with `stepCount` is removed.

## Context

- On a walk mesh the controller moves a character by its own rules: gravity is off, the foot rests on the plane under the center, walls and obstacles deflect the heading (ADR-0268). A jump to a point and a climb along a ladder do not follow these rules: the character leaves the plane, ignores walls, and moves along a line that the game defines.
- Both must advance at the fixed step of the world (ADR-0268, D4), end on a known triangle, and leave the game free to read where the character is at each step.

## Decision

- **External move mode of the controller.** `CharacterControllerComponent.BeginExternalMove(CharacterExternalMove)` hands the position to a move until it is completed or `CancelExternalMove()` is called. While it is active, each update of the controller that runs a step (so each fixed step of the motion system) calls the move, which writes the root position and the current triangle id; the controller applies no gravity, looks up no ground, tests no wall or obstacle, deflects nothing, and leaves heading, orientation, movement state and ground information as they are. It publishes the displacement of the step (`LastActualDisplacement`, the contact report without curtailed axes and without obstacles, `Velocity` as displacement over step) and raises no `Pushed`. A disabled controller (`ControlMode.Disabled`) runs no step and the move waits.
- **One move at a time, used once.** `BeginExternalMove` throws an `InvalidOperationException` when the world has no walk mesh, the character has no root, a move is already active or the move was already used; an `ArgumentException` when the move names a triangle the walk mesh does not know. `Teleport` and `RestoreStateSnapshot` cancel the active move. The move is not part of the state snapshot.
- **Closed hierarchy.** `CharacterExternalMove` has an internal constructor and internal members: `JumpMove` and `LadderMove` are the moves of the engine; a game that wants another displacement uses `Teleport` or its own `Update`.
- **`JumpMove(start, target, arrivalTriangleId, stepCount, height)`.** At step `k` of `N` the position is `start + (target - start) * k / N`, plus `4 * height * t * (1 - t)` along the up axis of the walk mesh with `t = k / N`. At step `N` the position is exactly `target` and the current triangle is `arrivalTriangleId`; before that the triangle does not change (the walk mesh is not consulted along the arc, so no wall stops a jump). `StepsDone` and `IsCompleted` are readable.
- **`LadderMove(from, fromTriangleId, to, toTriangleId, intentAxis, speed)`.** The character starts from the projection of its position on the segment. At each step the parameter along the segment moves by `intent * speed * dt / length`, where the intent is the second component of the move intent for `LadderIntentAxis.ForwardBackward` (positive forward) or the first one for `LeftRight`, positive toward `to`; no intent, no motion. When the intent pushes the parameter to an end (and only then: standing at an end without intent keeps the move active) the position becomes exactly that end, the current triangle the triangle of that end, and the move is completed (`ReachedEnd` says which). In between the triangle does not change. The move reads the intent whatever its source (`MoveIntentSource`).
- **No segment events during a move.** The step data the segment system reads (ADR-0270) is not set by an external move, so its controller is left alone while the move lasts.

## Consequences

- A game can script a jump or a climb with the same step as the walks, read the result through `LastActualDisplacement`, `CurrentTriangleId` and the move itself, and chain its own action when `IsCompleted` turns true (for instance from `AfterStep`).
- A jump that ends outside the mesh or on another floor than the one named by `arrivalTriangleId` is the game's responsibility: the engine writes the target as given and does not check that the triangle's plane is under it.
- Segments crossed during a jump or a climb raise nothing, and neither do obstacles: this follows the plan (no deviation) and is to be confirmed by the game against its own reference.
- No debug draw is added for the moves (they are not collision data); the position they write is seen through the usual debug draw of the walk mesh and the character.
- The status stays Proposed until the author has tried it (D5).
