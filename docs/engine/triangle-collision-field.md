# Triangle collision field

> **Status:** Implemented
> **Verified against:** `4b947e4c`
> **Summary:** An analytic collision field made of edge-linked triangles (floors, ramps, platforms), its binary `.collisionMesh` asset, a stateful move query and the character controller mode that uses it.
> **Code:** `CasaEngine/Engine/Physics/TriangleMeshCollisionField*.cs`, `CollisionTriangleMesh*.cs`, `ITriangleFieldMover`, `CasaEngine.EditorServices/Physics/CollisionTriangleMeshWriter.cs`, `CharacterControllerComponent`

A `TriangleMeshCollisionField` (`CasaEngine/Engine/Physics`) is a `World.CollisionField` made of triangles linked by
their edges: floors, ramps and platforms side by side. It is analytic: it never creates a physics body (ADR-0006). It
answers `ICollisionField.TrySampleGround` like `HeightGridCollisionField`, and also offers a stateful move query,
`ITriangleFieldMover`.

Decisions: [ADR-0165](../decisions/0165-a-triangle-mesh-collision-field-is-an-analytic-field-with-neighbours.md)
(field and query), [ADR-0166](../decisions/0166-a-collision-triangle-mesh-is-a-versioned-binary-asset.md)
(mesh and file), [ADR-0167](../decisions/0167-the-state-of-a-triangle-field-lives-in-the-field.md)
(dynamic state), [ADR-0168](../decisions/0168-a-character-controller-moves-on-a-triangle-field-as-a-circle.md)
(character controller).

## Data: `CollisionTriangleMesh`

- Immutable mesh, validated at construction: vertices, triangles (three vertices, three neighbours, group, 8-bit
  mask, surface tag), up axis (±X, ±Y or ±Z, `Vector3.Up` by default) and absolute tolerance
  (`DefaultTolerance` = `1e-4`, in world units).
- Neighbour k of a triangle is the triangle across the edge from vertex k to vertex (k + 1) % 3, or -1.
  `CollisionTriangleMeshNeighbours.Compute` derives them from shared vertices.
- One surface per horizontal point (version 1): two triangles that overlap horizontally are rejected. A point on a
  shared edge or vertex belongs to the triangle with the lowest index.
- One mesh can serve several fields: the dynamic state lives in the field.

## `.collisionMesh` file

- Versioned little-endian binary format, documented on `CollisionTriangleMeshFormat` (ADR-0166).
- Reading: `CollisionTriangleMeshFormat.Load`/`Read`; an error throws an `InvalidDataException` naming the file and the
  faulty field.
- Asset loading: `CollisionTriangleMeshLoader`, registered by `AssetLoaderRegistry` for the `CollisionTriangleMesh` type.
- Writing: `CollisionTriangleMeshWriter`, editor side (`CasaEngine.EditorServices/Physics`).

## Installing a field on a world

```csharp
var mesh = assetContentManager.LoadFromFile<CollisionTriangleMesh>(@"Fields\level.collisionMesh");
world.CollisionField = new TriangleMeshCollisionField(mesh);
```

`World.CollisionField` is not serialized. `World.ClearEntities()` keeps the field and its state; `World.Clear()` drops
it. The game restores the state with `CaptureState`/`RestoreState` (see below).

## Ground sampling

`TrySampleGround` returns the height, normal and tag of the triangle under the point, whatever its state, when the point is not below the ground by more than the mesh tolerance and not higher than `maxDropDistance` above it.
`IsWalkable` is true when the slope is walkable (`MaxWalkableSlope`, 45° by default), the triangle and its group are
active and, for the mask overload, `triangle mask & MaskFilter & actor mask` is 0.

## Move query: `ITriangleFieldMover`

- `Locate(position, hint)`: the triangle that contains the point, starting from the given index, or -1.
- `Move(TriangleFieldMoveRequest)`: start, target, start triangle (-1 when unknown), radius, blocking mask.
  - The point crosses edges into enterable neighbours (`CanEnter`) and slides along the other edges.
  - With a radius, the circle is pushed out of the nearby blocking edges.
  - The start triangle never blocks: an actor is never trapped.
  - Result: status (`NotOnField`, `Still`, `Moved`, `Slid`, `Blocked`, `Pushed`), position, triangle, ground height,
    normal and tag of the final triangle. The position keeps the height of the target; the ground is in `GroundHeight`.
- Work bounds: `MaxLocateSteps`, `MaxEdgeCrossings`, `MaxSlides`, `MaxPushIterations`, `MaxPushTriangles`.
- The query is not thread-safe: one field per world.

## Dynamic state (ADR-0167)

- Activation: `SetTriangleActive`, `SetGroupActive`; a triangle can be entered only when it and its group are active.
- Masks: `SetTriangleMask` (8 bits per triangle), the field's `MaskFilter` (0xFF by default), a blocking mask per
  request. The meaning of the bits belongs to the game.
- `ResetState()` restores the initial state. `CaptureState()` returns an immutable snapshot; `RestoreState` applies it
  to a field of the same mesh (same instance, otherwise `ArgumentException`).

## Character controller (ADR-0168)

Setting `CharacterControllerSettings.FieldMoveMode` (JSON key `field_move_mode`):

- `Footprint` (default): the original stage, the four corners of the footprint.
- `TriangleMover`: a circle of radius `Radius`, moved by a single `Move` from the remembered triangle
  (`FieldTriangle`); ground sampled at the centre; actor mask = low byte of `WalkabilityMask`. Off the field, the
  horizontal move is cancelled. `Teleport`, `RestoreStateSnapshot` and a change of field forget the triangle. When the
  field does not implement `ITriangleFieldMover` or does not share the world's up axis, the controller falls back to
  `Footprint`.

See also [character-controller-features.md](character-controller-features.md).

## Debugging

`TriangleMeshCollisionField.DrawDebug(IPhysicsDebugDrawer)`, called by the physics debug view
(`PhysicsDebugViewRendererComponent`) for the field installed on the world:

- each edge once, green when both sides can be entered without an actor mask, red otherwise;
- inactive triangles crossed out in grey;
- in yellow, the triangle and circle of the last `RecentMoveCapacity` (8) `Move` calls; `ClearRecentMoves` forgets them.

## Demo

`TriangleCollisionFieldDemo` (Physics theme of `CasaEngine.Demos`): floor, ramp (group 1) and platform; arrows move
the pawn, `TriangleField.ToggleRamp` (R / X) switches the ramp off and on.
`CASAENGINE_TRIANGLE_FIELD_DEMO_AUTOWALK=1` walks the pawn without input: across a ground region, toward two interactive solids (it asks who is in front of it with each orientation), then up the ramp.
The demo also shows the ground regions and the interaction target by facing, which work on this field ([ground-regions.md](ground-regions.md)): two regions drawn in yellow, the pawn raises their enter, inside and exit events, and `TriangleField.Interact` (E / Y) names the solid in front of it. The log lines are `[GroundRegion] ...` and `[Interaction] ...`.

## Editor preview

Opening a `.collisionMesh` file in the editor shows the read-only preview of a walk mesh ([walk-mesh.md](walk-mesh.md#editor-preview)): information lines (up vector, vertex and triangle counts with the number of triangles that carry a mask, group count, wall edges, bounds) and the top-down picture of `WalkMeshPreviewRasterizer.Render(CollisionTriangleMesh, int)`. The picture is seen from the side the up vector points to: with a negative up vector the two horizontal axes are swapped to keep the handedness, and the heights are measured along the up vector. Masks are not drawn: the engine gives them no meaning of its own. A file the format refuses opens with its error in the lines and the status line.

## Limits

- One surface per horizontal point: no bridge over a floor in version 1.
- The move query is not thread-safe.
