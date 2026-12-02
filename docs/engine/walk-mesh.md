# Walk mesh

> **Status:** Implemented
> **Verified against:** `9c9c5a76` (the closing commit of the walk mesh plan, before its integration)
> **Summary:** The `.walkmesh` asset, `WalkMeshComponent` and the walk mesh collision field, the walk mesh mode of the character controller, solid cylinders and the interaction target, trigger segments, jump and ladder moves.
> **Code:** `CasaEngine/Framework/Scene/WalkMeshes/`, `CasaEngine/Engine/Physics/WalkMeshCollisionField.cs`, `CasaEngine/Framework/Scene/Entities/Components/WalkMeshComponent.cs`, `CasaEngine/Framework/Scene/Entities/Components/CharacterControllerComponent.WalkMesh.cs`

A walk mesh is a walking surface made of triangles joined by their edges. An edge with no neighbour is a wall. The engine reads it as a collision field (ADR-0006) and follows a walker from triangle to triangle. Decisions: [ADR-0249](../decisions/0249-a-walk-mesh-is-a-triangulated-collision-field-installed-by-a-component.md). This page covers the asset, the field, the locator, the component, the debug draw, the controller mode, the fixed step and `MoveTo` ([ADR-0250](../decisions/0250-a-character-controller-walks-a-walk-mesh-at-the-fixed-step-of-the-world.md)); the solids, the segment events and the jump and ladder moves are added by the later records of the same plan.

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

## The controller mode

A `CharacterControllerComponent` walks the mesh when `World.CollisionField` is a walk mesh ([ADR-0250](../decisions/0250-a-character-controller-walks-a-walk-mesh-at-the-fixed-step-of-the-world.md)). Outside this case it is unchanged (grid fields, bisection, obstacle probe).

- **Foot.** No gravity, no footprint-corner follow: the root rests on the plane of the triangle under the centre, plus `GroundOffset`. The up axis and the two horizontal axes are those of the mesh. `CurrentTriangleId` and `CurrentHeading` are public and part of the state snapshot.
- **Triangle.** `Teleport(position, triangleId)` gives the triangle; without it (and at the first update, and after `RestoreStateSnapshot`) the controller takes the one under it. An unknown id throws an `ArgumentException`.
- **Heading.** An angle in radians, zero on the first horizontal axis, whose sense follows the winding of the mesh: clockwise seen from +up on a `ccw` mesh (direction = a cos h - b sin h), counter-clockwise on a `cw` one (direction = a cos h + b sin h). A `cw` mesh behaves as the exact mirror image of the same `ccw` mesh, with headings of equal value; use `WalkMeshCollisionField.GetHeadingDirection` and `GetHeadingOfDirection` to convert between a heading and a direction. `InputHeadingOffset` is added to the heading, so it turns in the same sense. Without a move intent there is no step. With `OrientToHeading` the controller writes the orientation of the entity.
- **Slope** (`SlopeMode`): `None`, `Uniform` (length times `|n_up| / |n|`) or `PerAxis` (each horizontal component times `|n_up| / sqrt(n_k^2 + n_up^2)`).
- **Deflection.** Three probes (heading plus and minus `ProbeAngle`, and straight ahead) at the radius of the character look for walls (locator) and obstacles (`World.MovementObstacleProbe`, called with the position of each probe). A wall or an obstacle turns the heading by `DeflectStep`, up to `MaxPasses` passes, then the step is refused; `ObstacleContactStops` refuses on any obstacle, `FrontWallDeflects` turns on a wall or obstacle straight ahead. The deflection lasts one step: the next one starts again from the intent. Rules and defaults (45 degrees, 11.25 degrees, 16 passes): ADR-0250. Angles are stored in radians.
- **Input offset.** `InputHeadingOffset` (radians) turns the heading of an intent that comes from the player (`SetMoveIntent(intent, MoveIntentSource.Player)`, `ApplyInputSnapshot`); the other sources are not turned.

```csharp
controller.Teleport(new Vector3(1f, 1f, 0f), triangleId: 10);
controller.SetMoveIntent(new Vector2(0f, 1f), MoveIntentSource.Player);
```

## The fixed step, the hooks and the up axis

- `World.CharacterMotionFixedTimeStep` (saved as `character_motion_fixed_step` when above 0) sets `CharacterMotionSystem.FixedTimeStep`. With 0 a step is the whole frame.
- `CharacterMotionSystem.BeforeStep` and `AfterStep` (`Action<float>`, the duration of the step) run once per step, the first before the commands and the controllers, the second after them, without allocation.
- The simulation space `identity_3d_z_up` has Z up and an identity render. `MoveTo` follows the horizontal axes of the controller, so it works with Z up as with Y up.

## `MoveTo`

`MoveTo(entity, target, options, owner)` goes to a point; `MoveTo(entity, targetEntity, options, owner)` (on `CharacterMotionSystem`) follows an entity whose position is read at each step, and ends without arrival if the target loses its root. `CharacterMoveToOptions.ArrivalRadius` (greater than 0) replaces `StoppingDistance`. `JumpToTargetWithinStep` (walk mesh mode) ends the move by walking the mesh straight to the target when it is under one step away; the triangle of arrival is set, and the jump is refused if a wall is met. `Cancel` ends a request without arrival. There is no path finding.

## Solids and who to talk to

`SolidCylinderComponent` ([ADR-0251](../decisions/0251-solid-cylinders-block-characters-on-a-walk-mesh-and-tell-who-to-talk-to.md)) is a circle on the horizontal plane of the mesh, `radius` wide, with a vertical window of `half_height` around the root of the entity. Its entity joins `World.Solids` when it enters the world and leaves it when it leaves. JSON: `radius`, `half_height`, `is_solid`, `is_interactive`.

- **Blocking.** Only a controller in walk mesh mode consults the registry, at the position of each probe of the deflection, after the obstacle probe of the game. A grid field or a world without a field ignores it. The reach is the mean of the two radii (`World.Solids.RadiusRule`, or their sum); the radius of the moving character is the one of its own solid, else `CharacterControllerSettings.Radius`.
- **Contact report.** `LastContact.WalkMeshObstacles` lists the entities touched during the step, in the order of the first contact. With `RaisesPushOnContact`, `SolidCylinderComponent.Pushed(solid, pusher)` is raised once per step on each of them after the move.
- **Who to talk to.** `World.Solids.TryFindInteractionTarget(entity, range, coneHalfAngle, maxVerticalGap, out target)` returns the entity with `is_interactive` whose root is the closest in angle to the heading of the character, inside the cone, closer than `range` plus the radius of the character, and within the vertical gap. It needs a controller on the entity and a walk mesh in its world. An overload that takes the facing and the up axis from the caller, `TryFindInteractionTarget(entity, facing, up, range, coneHalfAngle, maxVerticalGap, out target)`, needs neither a walk mesh nor a controller ([ground-regions.md](ground-regions.md#interaction-target-by-facing), ADR-0256).

```csharp
if (world.Solids.TryFindInteractionTarget(player, range: 1.5f, coneHalfAngle: MathF.PI / 4f, maxVerticalGap: 1f, out var target))
{
    StartDialog(target);
}
```

## Segment events

A controller with `raises_segment_events` (`CharacterControllerSettings.RaisesSegmentEvents`, false by default) is evaluated against the active segments of `World.SegmentTriggers` once per step, right after the controllers moved ([ADR-0252](../decisions/0252-trigger-segments-raise-touch-cross-and-facing-events-for-walking-characters.md)). The contact is measured from the position **before** the step, within `Settings.Radius` of the segment, and a crossing is a change of side of the line of the segment between that position and the last point the step tried to reach, even when the step was refused.

```csharp
world.SegmentTriggers.EventRaised += e =>
{
    if (e.Kind == SegmentEventKind.Crossed && e.Segment.Kind == "exit") { LeaveField(e.Segment.Properties["to"]); }
};
```

Events of one segment come in the order `Crossed`, `TouchBegin`, `TouchEnd`, `Touching`, `Facing` (characters in registration order, segments by id). `Facing` uses the heading of the character and `SegmentTriggerSystem.FacingHalfAngle` (90 degrees by default). A touched segment with `no_slide` limits the next step of that character to two deflection passes. Handlers may edit the segments: the change applies from the next step.

## Jump and ladder

`controller.BeginExternalMove(move)` hands the position of a character to a move until it is completed or `CancelExternalMove()` is called ([ADR-0253](../decisions/0253-a-character-hands-its-position-to-a-jump-or-a-ladder-move.md)). It advances once per step of the controller (the fixed step of the world): no gravity, no ground look-up, no wall, obstacle or deflection, no segment event; the move writes the position and the current triangle.

```csharp
//  Jump in 12 steps, 1.5 units above the straight line at the middle, landing on triangle 42.
var jump = new JumpMove(root.Position, target, arrivalTriangleId: 42, stepCount: 12, height: 1.5f);
controller.BeginExternalMove(jump);

//  Climb: forward/backward intent moves along the segment, an end sets its triangle and completes the move.
controller.BeginExternalMove(new LadderMove(bottom, 10, top, 11, LadderIntentAxis.ForwardBackward, speed: 2f));
```

At the last step of a jump the position is exactly the target and the triangle the one given. A ladder starts from the projection of the character on the segment, advances by `intent * speed * dt`, stands still without intent and, when the intent takes it to an end, puts the character exactly on that end and on its triangle (`ReachedEnd`). `Teleport` and `RestoreStateSnapshot` cancel a move.

## Debug draw

The physics debug view draws the edges shared by two triangles (green, once), the walls (red), a yellow star on the triangles whose entry is locked, the segments (cyan active, magenta active without sliding, grey inactive) and the solids (orange, violet when interactive, grey when not solid).

## Editor preview

Opening a `.walkmesh` file in the editor shows a read-only preview (the asset preview of ADR-0120, with its own kind): the information lines (up axis, winding, vertex, triangle, wall edge, segment and point counts, bounds) and a top-down picture of the mesh. The first horizontal axis goes to the right and the second goes up. Triangles are filled from the lowest to the highest, lighter when higher, so stacked floors show the upper one; shared edges are green, walls red, segments cyan (magenta without sliding, grey inactive) and points yellow, like the debug draw. A file that is not a valid walk mesh opens with the loader error (asset name, triangle, field) in the lines and the status line. The picture comes from `WalkMeshPreviewRasterizer` (`CasaEngine.EditorServices/AssetPreview`), a pure function tested without a window. Nothing is written to the file: a walk mesh is generated by tools, not authored in the editor. The same preview opens a `.collisionMesh` ([triangle-collision-field.md](triangle-collision-field.md#editor-preview)).

## Sample

`Projects/WalkMeshSample` (README in the folder) puts the pieces together: a generated Z-up walk mesh of two levels joined by a ramp, with a pit, a balcony over the lower level and a lockable gate; a character driven by the keyboard, two scripted characters (`MoveTo` a point, `MoveTo` an entity), solids, segments, a jump and a ladder. Its only code is the small gameplay DLL `Projects/CasaEngine.WalkMeshSample`; the data is written by `CasaEngine.Tests/Physics/WalkMeshSampleData.cs` and checked by `WalkMeshSampleDataTests`.

## Limits

- Single precision everywhere; a game measures its tolerance against its own reference.
- One collision field per world.
- No path finding on the mesh; no editing of a walk mesh in the editor.
