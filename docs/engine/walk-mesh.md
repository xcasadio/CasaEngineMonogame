# Walk mesh

A walk mesh is a walking surface made of triangles joined by their edges. An edge with no neighbour is a wall. The engine reads it as a collision field (ADR-0006) and follows a walker from triangle to triangle. Decisions: [ADR-0164](../decisions/0164-a-walk-mesh-is-a-triangulated-collision-field-installed-by-a-component.md). This page covers the asset, the field, the locator, the component and the debug draw; the controller mode, the solids, the segment events and the jump and ladder moves are added by the later records of the same plan.

## The `.walkmesh` asset

JSON, asset type `walkmesh` (inferred from the extension). `WalkMeshAsset.Load(path)` or `WalkMeshAsset.Parse(json, name)`.

```json
{
  "up_axis": "z",
  "winding": "ccw",
  "vertices": [[0, 0, 0], [2, 0, 0], [2, 2, 0], [0, 2, 0]],
  "triangles": [
    { "indices": [0, 1, 2], "neighbors": [-1, -1, 1], "id": 10 },
    { "indices": [0, 2, 3], "neighbors": [0, -1, -1], "id": 11, "flags": 4 }
  ],
  "segments": [
    { "id": 5, "start": [0, 1, 0], "end": [2, 1, 0], "kind": "door", "active": false, "no_slide": true, "properties": { "to": "north" } }
  ],
  "points": [
    { "id": 9, "position": [1, 1, 0], "kind": "spawn" }
  ]
}
```

- `up_axis` is required. `winding` is `ccw` (the default) or `cw`: the vertex order of every triangle seen from the positive side of the up axis in a right-handed frame. A triangle that does not follow it is refused.
- A triangle has three different `indices`, three `neighbors` (the triangle **index** across the edges v0-v1, v1-v2 and v2-v0; -1 is a wall), an `id` (integer from 0, unique; the API speaks in ids) and optional `flags` (the engine gives them no meaning).
- Neighbours must be reciprocal across the same edge, in the opposite direction. Degenerate and vertical triangles are refused.
- `segments` and `points` are data for the game, with no collision effect. A segment has two different ends; `active` is true and `no_slide` false when absent.
- An invalid asset throws an `InvalidDataException` that names the asset, the triangle, segment or point index and the field.

## The field

`WalkMeshCollisionField(asset)` implements `ICollisionField`. `TrySampleGround` gives the height and normal of the plane of the triangle under the point, `IsWalkable` true, the tag `walkmesh:<id>` and `GroundSample.TriangleId` (-1 for a ground that is not a walk mesh). Only planes at the height of the point or below it, within `maxDropDistance`, count; the nearest wins, then the smallest id: two floors stacked above one another give the floor right under the point. The sampling is O(1) on average and allocation-free. The two horizontal axes are the ones that follow the up axis in the cycle X, Y, Z.

## The locator

`field.Locator` (`WalkMeshLocator`) holds what a stateless field cannot:

- `TryWalk(fromTriangleId, from, to, out WalkResult)` walks from a triangle to a target point, crossing from neighbour to neighbour. It returns the triangle reached and the height of its plane, or the wall edge that stopped the walk, the triangle where it stopped and the side of the wall: +1 when the dot product of the wall edge (in the order of its vertices) and the displacement is at least 0, -1 otherwise (a wall exactly perpendicular gives +1). A point on an edge is inside.
- `SetEntryLocked(triangleId, locked)`: entering a locked triangle from a neighbour is a wall; leaving it is not.

## The component

`WalkMeshComponent` has one serialized property, `walk_mesh` (name or id of the catalogued asset).

```json
{ "type": "WalkMeshComponent", "walk_mesh": "field-walk-mesh" }
```

When its entity joins a world it sets the field as `World.CollisionField` and loads the segments and points into `World.SegmentTriggers`. When the entity leaves, or the world is cleared, it removes only what it installed. A world has one field: if one is already set, or an id of the asset is already used by a segment or a point of the world, the component fails with a message that names it and replaces nothing (the world logs the error and does not add the entity).

`World.SegmentTriggers` (`SegmentTriggerSystem`) holds the segments (ordered by id) and the points; a game adds its own with `Add`, `Move`, `SetActive`, `SetNoSlide` and `Remove`. It is not serialized: `World.Clear` empties it, `World.ClearEntities` leaves it.

## Debug draw

The physics debug view draws the edges shared by two triangles (green, once), the walls (red), a yellow star on the triangles whose entry is locked, and the segments (cyan active, magenta active without sliding, grey inactive).

## Limits

- Single precision everywhere; a game measures its tolerance against its own reference.
- One collision field per world.
- No path finding on the mesh; no editing of a walk mesh in the editor.
