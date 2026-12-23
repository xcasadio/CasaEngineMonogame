# Triangle collision field

> **Status:** Implemented
> **Verified against:** `9b5972c23`
> **Verification:** manual check missing
> **Summary:** An analytic collision field made of edge-linked triangles (floors, ramps, platforms, floors stacked above one another), its binary `.collisionMesh` asset (version 2: flags, segments and points), a stateful move query and the character controller modes that use it.
> **Code:** `CasaEngine/Engine/Physics/TriangleMeshCollisionField*.cs`, `CollisionTriangleMesh*.cs`, `CollisionTriangleEdges.cs`, `NearestGroundTieBreak.cs`, `ITriangleFieldMover`, `CasaEngine.EditorServices/Physics/CollisionTriangleMeshWriter.cs`, `CharacterControllerComponent`

A `TriangleMeshCollisionField` (`CasaEngine/Engine/Physics`) is a `World.CollisionField` made of triangles linked by
their edges: floors, ramps and platforms side by side. It is analytic: it never creates a physics body (ADR-0006). It
answers `ICollisionField.TrySampleGround` like `HeightGridCollisionField`, and also offers a stateful move query,
`ITriangleFieldMover`.

Decisions: [ADR-0165](../decisions/0165-a-triangle-mesh-collision-field-is-an-analytic-field-with-neighbours.md)
(field and query), [ADR-0166](../decisions/0166-a-collision-triangle-mesh-is-a-versioned-binary-asset.md)
(mesh and file), [ADR-0167](../decisions/0167-the-state-of-a-triangle-field-lives-in-the-field.md)
(dynamic state), [ADR-0168](../decisions/0168-a-character-controller-moves-on-a-triangle-field-as-a-circle.md)
(character controller), [ADR-0282](../decisions/0282-one-triangle-field-with-a-version-2-format-and-stacked-floors.md)
(version 2 of the file, stacked floors, segments and points), [ADR-0326](../decisions/0326-nearest-floor-query-of-the-triangle-field.md)
(nearest floor query and its controller option), [ADR-0327](../decisions/0327-disabled-collision-groups-are-ignored-by-ground-queries.md)
(collision state of the groups), [ADR-0328](../decisions/0328-fallback-triangles-of-the-nearest-floor-query.md)
(fallback triangles), [ADR-0332](../decisions/0332-fallback-edges-and-triangle-order-tie-break.md) (fallback edges
and tie-break by triangle order). The walking by heading, the solids and the segment events
are described in [walk-mesh.md](walk-mesh.md).

## Data: `CollisionTriangleMesh`

- Immutable mesh, validated at construction: vertices, triangles (three vertices, three neighbours, group, 8-bit
  mask, surface tag, a u32 of `Flags` the engine gives no meaning), optional segments and points (data for the
  game and for the segment events, `CollisionMeshSegment` and `CollisionMeshPoint`), up axis (±X, ±Y or ±Z, `Vector3.Up` by default) and absolute tolerance
  (`DefaultTolerance` = `1e-4`, in world units).
- Neighbour k of a triangle is the triangle across the edge from vertex k to vertex (k + 1) % 3, or -1.
  `CollisionTriangleMeshNeighbours.Compute` derives them from shared vertices.
- Floors may be stacked (ADR-0282): two triangles may overlap horizontally, at the same height or not. The identifier
  of a triangle is its index. A point on a shared edge or vertex belongs to the triangle with the lowest index.
- One mesh can serve several fields: the dynamic state lives in the field.

## `.collisionMesh` file

- Versioned little-endian binary format, documented on `CollisionTriangleMeshFormat` (ADR-0166, ADR-0282). Version 2 is
  written; it adds the flags of the triangles, a section of segments and a section of points (kinds and properties in
  the string table). Version 1 is still read (no flags, no segment, no point); any other version is refused.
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

`TrySampleGround` returns the height, normal, tag and index (`GroundSample.TriangleId`) of the triangle under the point, whatever its state. A triangle qualifies when the point is not below its plane by more than the mesh tolerance and not higher than `maxDropDistance` above it; with floors stacked, the qualifying triangle with the smallest drop wins, the lowest index on a tie.
`IsWalkable` is true when the slope is walkable (`MaxWalkableSlope`, 45° by default), the triangle and its group are
active and, for the mask overload, `triangle mask & MaskFilter & actor mask` is 0. A triangle whose group has its
collision disabled is skipped, as if absent (see "Dynamic state").

### Nearest floor (ADR-0326)

`TrySampleNearestGround(position, maxAbove, maxBelow, walkabilityMask, out sample)` returns the floor nearest to the
height of the position, above or below it. With delta = height of the position - height of the plane, a triangle that
holds the position horizontally qualifies when `-maxAbove <= delta <= maxBelow`; the smallest `|delta|` wins, then on a
tie the floor below (`delta >= 0`), then the lowest index. The sample is filled like the one of `TrySampleGround`.
A negative or undefined bound throws `ArgumentOutOfRangeException`; `float.MaxValue` means no limit. The query is on the
triangle field only (`ICollisionField` does not change) and is allocation-free.

```csharp
// The floor nearest to the foot, at most half a unit above it, any distance below it.
if (field.TrySampleNearestGround(foot, 0.5f, float.MaxValue, 0u, out var floor))
{
    var height = floor.GroundHeight;
}
```

A fallback triangle (`SetTriangleFallback`, ADR-0328) touched on its edge loses this query to any other floor that
qualifies; touched inside, it is an ordinary floor. "Touched on its edge": the smallest of the three signed horizontal
distances from the point to the edge lines of the triangle (positive inside) is between `-Tolerance` and `Tolerance`;
above `Tolerance` the point is inside. `TrySampleGround` and `Locate` ignore the flag.

Fallback edges (ADR-0332): only the edges of the triangle's mask count (`SetTriangleFallbackEdges`, `CollisionTriangleEdges`:
`Edge0` = v0-v1, `Edge1` = v1-v2, `Edge2` = v2-v0, `All` by default). A fallback triangle is touched on its edge when the
point is within `Tolerance` of an edge of its mask; near another edge, or inside, it is an ordinary floor. With `All` this
is the rule above; with `None` the fallback flag has no effect.

```csharp
// A filler that yields only along its edge v2-v0, where it meets the real floor.
field.SetTriangleFallback(filler, true);
field.SetTriangleFallbackEdges(filler, CollisionTriangleEdges.Edge2);

// Or from the free flags at load time: bit 0x10 marks a fallback, bits 0x100, 0x200, 0x400 its edges 0, 1, 2.
field.MarkFallbackTrianglesFromFlags(0x10, 0x100, 0x200, 0x400);
```

Tie-break (ADR-0332): `field.NearestGroundTieBreak = NearestGroundTieBreak.TriangleOrder` replaces the tie rule above
(floor below, then lowest index) at an equal `|delta|`: among ordinary floors the first triangle of the mesh wins, above
or below; when only fallback triangles touched on their fallback edge remain, the last one wins. The smallest `|delta|`
still wins first. Default: `BelowThenLowestIndex`. It is a setting of the field, not part of its dynamic state.

## Move query: `ITriangleFieldMover`

- `Locate(position, hint)`: the triangle that contains the point, starting from the given index, or -1. Without a usable hint the nearest floor at or below the height of the point is taken, else the lowest-index triangle that holds it horizontally. A hint that ends on a triangle whose group has its collision disabled falls back to that search, which skips those triangles too.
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
  An inactive triangle is still found by the ground queries, as ground that is not walkable.
- Collision of a group (ADR-0327): `SetGroupCollisionEnabled(group, enabled)`, `IsGroupCollisionEnabled(group)`,
  `IsTriangleCollisionEnabled(triangle)`. A group whose collision is disabled is ignored by every ground query
  (`TrySampleGround`, `TrySampleNearestGround`, `Locate`, so `Move`): the floor under it shows through, like a disabled
  collider. Its triangles cannot be entered (`IsWalkableTriangle`, `CanEnter`) and are walls for
  `TriangleMeshLocator.TryWalk`. Independent of the activation; per group only.
- Fallback triangles (ADR-0328): `SetTriangleFallback(triangle, fallback)`, `IsTriangleFallback(triangle)`, and
  `MarkFallbackTrianglesFromFlags(flagMask)`, which marks every triangle whose free `Flags` share a bit with the mask
  (without clearing the others). Read by `TrySampleNearestGround` only. Runtime state: the `.collisionMesh` format does
  not change, a game marks the triangles after it builds the field.
- Fallback edges (ADR-0332): `SetTriangleFallbackEdges(triangle, edges)`, `GetTriangleFallbackEdges(triangle)` (`All`
  until set; a value outside `All` throws), and `MarkFallbackTrianglesFromFlags(flagMask, edge0FlagMask, edge1FlagMask,
  edge2FlagMask)`, which also rebuilds the edges of every triangle it marks from its free `Flags`. The mask and the
  fallback flag are independent; the one-mask overload does not change the edges.
- Masks: `SetTriangleMask` (8 bits per triangle), the field's `MaskFilter` (0xFF by default), a blocking mask per
  request. The meaning of the bits belongs to the game.
- `ResetState()` restores the initial state. `CaptureState()` returns an immutable snapshot; `RestoreState` applies it
  to a field of the same mesh (same instance, otherwise `ArgumentException`). Both include the collision state of the
  groups, the fallback triangles and their fallback edges (`ResetState` sets every mask back to `All`), not
  `NearestGroundTieBreak`.

## Character controller (ADR-0168, ADR-0283)

Setting `CharacterControllerSettings.FieldMoveMode` (JSON key `field_move_mode`):

- `Footprint` (default): the original stage, the four corners of the footprint.
- `TriangleMover`: a circle of radius `Radius`, moved by a single `Move` from the remembered triangle
  (`FieldTriangle`); ground sampled at the centre; actor mask = low byte of `WalkabilityMask`. Off the field, the
  horizontal move is cancelled. `Teleport`, `RestoreStateSnapshot` and a change of field forget the triangle. When the
  field does not implement `ITriangleFieldMover` or does not share the world's up axis, the controller falls back to
  `Footprint`.
- `HeadingDeflect`: the walking mode of the heading, the deflection and the fixed step, which keeps its own triangle
  (`CurrentTriangleId`) and reads the entry locks of the locator; described in [walk-mesh.md](walk-mesh.md). With no
  `TriangleMeshCollisionField` in the world the controller falls back to `Footprint`.

`CharacterControllerSettings.FieldGroundSelection` (JSON key `field_ground_selection`, omitted at its default,
ADR-0326) picks which of stacked floors the `Footprint` mode takes on a triangle field:

- `AtOrBelowProbe` (default): each corner takes the nearest floor at or below a probe one `StepHeight` above the foot.
  With two floors in that band, for example a low deck less than one step above the floor, it takes the upper one.
- `NearestToFoot`: each corner takes the floor nearest to the foot (`TrySampleNearestGround`, at most `StepHeight`
  above it, no limit below), for the horizontal block and for the ground placement, whose acceptance band still
  applies. A character under a low deck stays on the floor; on the deck it is not taken by the floor. A floor that
  rises over another floor, such as a ramp over a floor, is not climbed: the floor under the foot stays the nearest.
  In another mode or with another field the option has no effect and the controller says so once in the log.

The three modes walk the same mesh: against a wall straight ahead the glide stops one radius inside it, the heading mode
turns its heading until the step is free (`CharacterFieldMoveModeTests`).

See also [character-controller-features.md](character-controller-features.md).

## Debugging

`TriangleMeshCollisionField.DrawDebug(IPhysicsDebugDrawer)`, called by the physics debug view
(`PhysicsDebugViewRendererComponent`) for the field installed on the world:

- each edge once, green when both sides can be entered without an actor mask, red otherwise;
- inactive triangles crossed out in grey, triangles whose group has its collision disabled in purple
  (`CollisionDisabledTriangleColor`), fallback triangles in cyan (`FallbackTriangleColor`);
- in yellow, the triangle and circle of the last `RecentMoveCapacity` (8) `Move` calls; `ClearRecentMoves` forgets them.

## Demo

`TriangleCollisionFieldDemo` (Physics theme of `CasaEngine.Demos`): floor, ramp (group 1) and platform; arrows move
the pawn, `TriangleField.ToggleRamp` (R / X) switches the ramp off and on.
`CASAENGINE_TRIANGLE_FIELD_DEMO_AUTOWALK=1` walks the pawn without input: across a ground region, toward two interactive solids (it asks who is in front of it with each orientation), then up the ramp.
`StackedFloorsDemo` ("Stacked floors", Physics theme), a variant on stacked floors: a floor and a low deck 0.25 above it
(group 1), with a strip of fallback triangles along its edge; the pawn walks in `Footprint` mode.
`StackedFloors.Selection` (G / X) switches between `AtOrBelowProbe` (the pawn steps onto the deck) and `NearestToFoot`
(it walks under it); `StackedFloors.DeckCollision` (C / Y) disables and enables the collision of the deck.
`CASAENGINE_STACKED_FLOORS_DEMO_AUTOWALK=1` walks the pawn across the deck area,
`CASAENGINE_STACKED_FLOORS_DEMO_SELECTION=NearestToFoot` and `CASAENGINE_STACKED_FLOORS_DEMO_DECK_OFF=1` change the start state;
the log lines are `[StackedFloorsDemo] ...`.
The demo also shows the ground regions and the interaction target by facing, which work on this field ([ground-regions.md](ground-regions.md)): two regions drawn in yellow, the pawn raises their enter, inside and exit events, and `TriangleField.Interact` (E / Y) names the solid in front of it. The log lines are `[GroundRegion] ...` and `[Interaction] ...`.

## Limits

- Overlapping triangles at the same height are accepted and not reported; the lowest index wins.
- The collision of a group is switched per group, not per triangle; a game that needs one triangle gives it a group of
  its own. A character of the heading mode standing on a triangle when its group is disabled keeps it until it leaves it.
- The fallback flag, the fallback edges and the tie-break are runtime state or settings, not part of the file.
- The debug view marks a fallback triangle with its star whatever its fallback edges.
- The move query is not thread-safe.
