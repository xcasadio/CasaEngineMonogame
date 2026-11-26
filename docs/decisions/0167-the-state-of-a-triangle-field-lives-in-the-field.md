# ADR-0167: The dynamic state of a triangle field lives in the field, is filtered by actor mask, and is restored by snapshot

- **Status**: Accepted
- **Date**: 2026-11-26
- **Source**: this chantier: `ai-agent/tasks/triangle-collision-field-tasks.md` (tasks T4.1 and T4.2; decisions D5, D7, D9 and D10)

## Context

- ADR-0165 adds `TriangleMeshCollisionField` over an immutable, shareable `CollisionTriangleMesh` (ADR-0166).
- A game needs to change, at run time, which parts of a walkable area may be used: open or close a passage (one triangle or a group of triangles), and let one class of actor through where another is blocked (for example the player and the others).
- `World.CollisionField` is not serialized with the world (`World.cs`): a field comes from code or converted data. The state of a field must still be recoverable, for example when a game saves or reloads an area.

## Decision

- The state is per field, never in the mesh: an active flag per triangle, an active flag per group, a current 8-bit mask per triangle (starting as the mask of the mesh), and a field-wide `MaskFilter` (starting at 0xFF). Two fields over one mesh never share state.
- A triangle is enabled when it and its group are both active.
- An actor class is an 8-bit blocking mask passed with each query (`TriangleFieldMoveRequest.BlockingMask`, or the mask overload of `ICollisionField.TrySampleGround`). A triangle blocks the actor when `(triangle mask & MaskFilter & actor mask) != 0`. A mask of 0 is never blocked by masks.
- A triangle may be entered when it is not steeper than `MaxWalkableSlope`, is enabled, and does not block the actor. Sampling still reports the ground of a disabled or blocking triangle, with `IsWalkable` false; the triangle a mover starts on never blocks it.
- `CaptureState()` returns an immutable `TriangleMeshCollisionFieldState` copy (activation, masks, filter); `RestoreState` accepts a state captured over the same mesh instance and throws otherwise; `ResetState()` restores the initial state. The state is not serialized by the engine: the owner of the field (the world's game code) captures and restores it.
- Changing the state allocates nothing; capturing allocates the copy.

## Consequences

- A game opens a door by activating a group, and lets only some actors through by setting masks, the filter, and a mask per actor class.
- The engine does not define the meaning of the mask bits; a game or a converter does.
- Saving the state of a field to disk, if a game needs it, is done by the game from the snapshot accessors.
