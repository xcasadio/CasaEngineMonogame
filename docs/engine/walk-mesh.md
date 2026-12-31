# Walk mesh

> **Status:** Implemented
> **Verified against:** `bb78b7d43`; surface tag and event sounds against `05448a848`; the duration of a jump against `c8eb3e76f + this change`
> **Verification:** code, tests, manual check missing
> **Summary:** The walk mesh built on the triangle collision field: locator, component, debug draw, heading walking mode, fixed step and MoveTo.
> **Code:** `CasaEngine/Engine/Physics/TriangleMeshCollisionField.cs`, `CasaEngine/Engine/Physics/TriangleMeshLocator.cs`, `CasaEngine/Framework/Scene/Entities/Components/CollisionMeshComponent.cs`, `CasaEngine/Framework/Scene/Entities/Components/CharacterControllerComponent.WalkMesh.cs`, `CasaEngine/Framework/Scene/CharacterMotion/CharacterMotionSystem.cs`

A walk mesh is the walking surface of a world: a `.collisionMesh` asset (triangles joined by their edges, where an edge with no neighbour is a wall), read as one collision field, the `TriangleMeshCollisionField` ([triangle-collision-field.md](triangle-collision-field.md), ADR-0006, ADR-0165). Since [ADR-0282](../decisions/0282-one-triangle-field-with-a-version-2-format-and-stacked-floors.md) the former `.walkmesh` JSON asset and its own field no longer exist: the one field also follows a walker from triangle to triangle (the locator), carries the segments and points of the asset and installs itself through a component. The file keeps the name "walk mesh" for what is built on that field: the heading walking mode of the character controller ([ADR-0268](../decisions/0268-a-character-controller-walks-a-walk-mesh-at-the-fixed-step-of-the-world.md)), the solids, the segment events, the jump and ladder moves and the sample. This page covers the data the walk adds to the field, the locator, the component, the debug draw, the controller mode, the fixed step and `MoveTo`.

## The `.collisionMesh` asset

Binary, asset type `collisionmesh` (inferred from the extension), version 2 of the format described on `CollisionTriangleMeshFormat` and in ADR-0282; version 1 files still load. `CollisionTriangleMeshFormat.Load(path)` reads it, `CollisionTriangleMeshWriter.Save(mesh, path)` (`CasaEngine.EditorServices/Physics`) writes it; a mesh is built in code with `new CollisionTriangleMesh(vertices, triangles, up, tolerance, segments, points)` or from an OBJ file.

```csharp
var vertices = new[] { new Vector3(0, 0, 0), new Vector3(2, 0, 0), new Vector3(2, 2, 0), new Vector3(0, 2, 0) };
var triangles = new[]
{
    new CollisionMeshTriangle(0, 1, 2, -1, -1, 1, flags: 0u),
    new CollisionMeshTriangle(0, 2, 3, 0, -1, -1, flags: 4u),
};
var segments = new[] { new CollisionMeshSegment(5, new Vector3(0, 1, 0), new Vector3(2, 1, 0), "door", active: false, noSlide: true, properties: new Dictionary<string, string> { ["to"] = "north" }) };
var points = new[] { new CollisionMeshPoint(9, new Vector3(1, 1, 0), "spawn") };
var mesh = new CollisionTriangleMesh(vertices, triangles, Vector3.UnitZ, segments: segments, points: points);
CollisionTriangleMeshWriter.Save(mesh, "field.collisionMesh");
```

- The up axis is one of +-X, +-Y, +-Z. A triangle has three vertices, three neighbours (the triangle **index** across the edges v0-v1, v1-v2 and v2-v0; -1 is a wall), a group, a mask, a surface tag and `Flags` (the engine gives them no meaning). The identifier of a triangle is its index.
- The surface tag is the identity of the ground for the sounds of animation events (ADR-0546): an event `sound` with `surfaces` plays the entry whose `surface` equals, without case, the tag of the ground under the entity, read from `LastContact.GroundSurfaceTag` of its character controller, or sampled from the collision field of its world under its root when it has no controller; see [skinned-mesh-animation.md](skinned-mesh-animation.md#sounds-per-surface). `Flags` are never read as a surface.
- The winding is not declared any more: the mesh gives the winding of its triangles. `TriangleMeshCollisionField.HeadingSign` is +1 when most of the surface is counter-clockwise in the heading plane and -1 when it is clockwise (see the controller mode).
- Neighbours must be reciprocal across the same edge, in the opposite direction. Degenerate and vertical triangles are refused. Floors may be stacked: two triangles may overlap horizontally.
- `segments` and `points` are data for the game, with no collision effect: a segment has two different ends, an id (at least 0, unique), a kind, `Active` (true by default), `NoSlide` (false by default) and properties; a point has an id, a position, a kind and properties.
- An invalid file throws an `InvalidDataException` that names the file and the field; an invalid mesh built in code throws an `ArgumentException`.

## The field

`TriangleMeshCollisionField(mesh)` implements `ICollisionField`. `TrySampleGround` gives the height and normal of the plane of the triangle under the point, its tag and `GroundSample.TriangleId` (its index, -1 for a ground that is not a triangle field); `IsWalkable` is false for a triangle that is too steep, inactive, or blocked by a mask; a triangle whose group has its collision disabled is not found at all ([ADR-0327](../decisions/0327-disabled-collision-groups-are-ignored-by-ground-queries.md)). Only planes at the height of the point or below it (within the mesh tolerance), within `maxDropDistance`, count; the nearest wins, then the lowest index: two floors stacked above one another give the floor right under the point. The sampling is O(1) on average and allocation-free. The heading axes are the ones that follow the up axis in the cycle X, Y, Z (`HeadingAxisA`, `HeadingAxisB`).

## The locator

`field.Locator` (`TriangleMeshLocator`) holds what a stateless field cannot, for the heading mode of the controller:

- `TryWalk(fromTriangle, from, to, out WalkResult)` walks from a triangle to a target point, crossing from neighbour to neighbour. It returns the triangle reached and the height of its plane, or the wall edge that stopped the walk, the triangle where it stopped and the side of the wall: +1 when the dot product of the wall edge (in the order of its vertices) and the displacement is at least 0, -1 otherwise (a wall exactly perpendicular gives +1). A point on an edge is inside.
- `SetEntryLocked(triangle, locked)`: entering a locked triangle from a neighbour is a wall; leaving it is not. Entering a triangle whose group has its collision disabled (`SetGroupCollisionEnabled`, ADR-0327) is a wall too. The entry lock is read by this walk only; the activation, the groups and the masks of the field are read by the glide of the field and by the walkable flag of a ground sample. `ResetState`, `CaptureState` and `RestoreState` include the locks.

## The component

`CollisionMeshComponent` has one serialized property, `collision_mesh` (name or id of the catalogued asset).

```json
{ "type": "CollisionMeshComponent", "collision_mesh": "field-collision-mesh" }
```

`InitializeWithWorld` resolves and loads the asset and computes the extent of the entity bounds; both are kept until `Detach`. When the component becomes active (`OnEnable`) it sets the field as `World.CollisionField` and loads the segments and points into `World.SegmentTriggers`. When it becomes inactive (`OnDisable`: the entity or a parent is disabled, the entity leaves the world, the edit world sleeps during a play), or the world is cleared, it removes only what it installed (ADR-0257). A world has one field: if one is already set, or an id of the asset is already used by a segment or a point of the world, the component fails from `OnEnable` with a message that names it and replaces nothing (the entry of the entity fails and is rolled back).

The component also gives its entity an extent (`IEntityExtentSource`, [ADR-0274](../decisions/0274-the-bounds-of-an-entity-count-the-extent-of-its-walk-mesh.md)): the box of the vertices of the asset, taken once at installation and passed through the render position of the space policy of the world, which `Entity.GetBoundingBox` counts. The editor frames and picks the entity there, and the world index finds it there. An entity that draws nothing (a `TransformComponent` root, a light, a camera) takes that extent alone; one that draws has the union of its box and the extent.

`World.SegmentTriggers` (`SegmentTriggerSystem`) holds the segments (ordered by id) and the points; a game adds its own with `Add`, `Move`, `SetActive`, `SetNoSlide` and `Remove`. It is not serialized: `World.Clear` empties it, `World.ClearEntities` leaves it.

## The controller modes

`CharacterControllerSettings.FieldMoveMode` (JSON `field_move_mode`) picks how a `CharacterControllerComponent` moves against `World.CollisionField` ([ADR-0283](../decisions/0283-a-character-controller-picks-footprint-glide-or-heading-moves-by-a-setting.md)):

| Mode | What it does |
|---|---|
| `Footprint` (default) | The four corners of the footprint sample the field, axis by axis (ADR-0045). |
| `TriangleMover` | The glide: a circle slides along the walls through the move query of the triangle field; gravity, jump and dash apply ([triangle-collision-field.md](triangle-collision-field.md)). |
| `HeadingDeflect` | The heading mode described below. Needs a `TriangleMeshCollisionField` in the world; without one the controller runs the `Footprint` path. |

The same asset serves the three. The sections below that name "the heading mode" (the deflection, the segment events, the solids, the jump and the ladder) apply to a controller in `HeadingDeflect` mode only: a controller in another mode raises no segment event, is not blocked by a solid, and `BeginExternalMove` refuses it with an `InvalidOperationException`. The data (segments, points, solids) stay in the world whatever the mode.

## The heading mode

A `CharacterControllerComponent` whose `FieldMoveMode` is `HeadingDeflect` walks the mesh when `World.CollisionField` is a `TriangleMeshCollisionField` ([ADR-0268](../decisions/0268-a-character-controller-walks-a-walk-mesh-at-the-fixed-step-of-the-world.md), in part superseded by ADR-0283: the mode is chosen by the setting, no longer by the type of the field). Grid fields, the bisection and the obstacle probe are unchanged in the other modes.

- **Foot.** No gravity, no footprint-corner follow: the root rests on the plane of the triangle under the centre, plus `GroundOffset`. The up axis and the two horizontal axes are those of the mesh. `CurrentTriangleId` (-1 in the other modes) and `CurrentHeading` are public and part of the state snapshot.
- **Triangle.** `Teleport(position, triangleIndex)` gives the triangle (an index of the mesh); without it (and at the first update, and after `RestoreStateSnapshot`) the controller takes the floor under it: with floors one above the other, the nearest one at or below the foot point, which is the root minus `GroundOffset` (the search starts 0.001 above that point). A root too low for its `GroundOffset` finds no triangle and does not move. An index outside the mesh throws an `ArgumentException` when a triangle field is installed.
- **Heading.** An angle in radians, zero on the first horizontal axis, whose sense follows the winding of the mesh (`HeadingSign`): clockwise seen from +up on a counter-clockwise mesh (direction = a cos h - b sin h), counter-clockwise on a clockwise one (direction = a cos h + b sin h). A clockwise mesh behaves as the exact mirror image of the same counter-clockwise mesh, with headings of equal value; use `TriangleMeshCollisionField.GetHeadingDirection` and `GetHeadingOfDirection` to convert between a heading and a direction. `InputHeadingOffset` is added to the heading, so it turns in the same sense. Without a move intent there is no step. With `OrientToHeading` the controller writes the orientation of the entity.
- **Slope** (`SlopeMode`): `None`, `Uniform` (length times `|n_up| / |n|`) or `PerAxis` (each horizontal component times `|n_up| / sqrt(n_k^2 + n_up^2)`).
- **Deflection.** Three probes (heading plus and minus `ProbeAngle`, and straight ahead) at the radius of the character look for walls (locator) and obstacles (`World.MovementObstacleProbe`, called with the position of each probe). A wall or an obstacle turns the heading by `DeflectStep`, up to `MaxPasses` passes, then the step is refused; `ObstacleContactStops` refuses on any obstacle, `FrontWallDeflects` turns on a wall or obstacle straight ahead. The deflection lasts one step: the next one starts again from the intent. Rules and defaults (45 degrees, 11.25 degrees, 16 passes): ADR-0268. Angles are stored in radians.
- **Input offset.** `InputHeadingOffset` (radians) turns the heading of an intent that comes from the player (`SetMoveIntent(intent, MoveIntentSource.Player)`, `ApplyInputSnapshot`); the other sources are not turned.

```csharp
controller.Teleport(new Vector3(1f, 1f, 0f), triangleId: 0);
controller.SetMoveIntent(new Vector2(0f, 1f), MoveIntentSource.Player);
```

### `Move` and root motion

`Move(displacement)`, which the root motion bridge calls, stays on the mesh ([ADR-0582](../decisions/0582-root-motion-stays-on-the-walk-mesh-and-a-dash-is-refused-there.md)): the horizontal part is walked with the walls, locked triangles, obstacles, solids, push events and deflection of the walk, the part along the up axis is ignored, and the root stays on the plane of the triangle under it. A displacement longer than the radius of the character is cut in steps of at most that length. The heading, the orientation, the velocity and the ground information are not changed, and `InputHeadingOffset` does not apply. It returns the displacement really made, which is zero during an external move or without a triangle under the character. A segment crossed by a `Move` is not reported as `Crossed`.

## The fixed step, the hooks and the up axis

- `World.CharacterMotionFixedTimeStep` (saved as `character_motion_fixed_step` when above 0) sets `CharacterMotionSystem.FixedTimeStep`. With 0 a step is the whole frame.
- `CharacterMotionSystem.BeforeStep` and `AfterStep` (`Action<float>`, the duration of the step) run once per step, the first before the commands and the controllers, the second after them, without allocation.
- `CharacterMotionSystem.CurrentStepLateSeconds`, during a step, is how late that step is on the end of the update: what the accumulator still holds after it (0 in the variable-step mode, and only the steps still to run when `MaxStepsPerFrame` drops the remainder). A game that draws its characters interpolated (ADR-0350, [render-interpolation.md](render-interpolation.md)) validates the step of its clock there:

```csharp
var clock = world.RuntimeSystems.CreateRenderInterpolationClock(fixedStep);
character.RootComponent.AttachRenderInterpolation(clock);
world.CharacterMotion.AfterStep += _ => clock.Commit(world.CharacterMotion.CurrentStepLateSeconds);
```

  `Teleport` resets the interpolation of the character's entity: the jump is not drawn as a movement.
- The simulation space `identity_3d_z_up` has Z up and an identity render. `MoveTo` follows the horizontal axes of the controller, so it works with Z up as with Y up.

## `MoveTo`

`MoveTo(entity, target, options, owner)` goes to a point; `MoveTo(entity, targetEntity, options, owner)` (on `CharacterMotionSystem`) follows an entity whose position is read at each step, and ends without arrival if the target loses its root. `CharacterMoveToOptions.ArrivalRadius` (greater than 0) replaces `StoppingDistance`. `JumpToTargetWithinStep` (heading mode) ends the move by walking the mesh straight to the target when it is under one step away; the triangle of arrival is set, and the jump is refused if a wall is met. `Cancel` ends a request without arrival. There is no path finding.

## Solids and who to talk to

`SolidCylinderComponent` ([ADR-0269](../decisions/0269-solid-cylinders-block-characters-on-a-walk-mesh-and-tell-who-to-talk-to.md)) is a circle on the horizontal plane of the mesh, `radius` wide, with a vertical window of `half_height` around the root of the entity. The component joins `World.Solids` when it becomes active (`OnEnable`) and leaves it when it becomes inactive (`OnDisable`: the entity or a parent is disabled, the entity leaves the world, the edit world sleeps), ADR-0257. JSON: `radius`, `half_height`, `is_solid`, `is_interactive`.

- **Blocking.** Only a controller in the heading mode consults the registry, at the position of each probe of the deflection, after the obstacle probe of the game. The other modes, a grid field and a world without a field ignore it. The reach is the mean of the two radii (`World.Solids.RadiusRule`, or their sum); the radius of the moving character is the one of its own solid, else `CharacterControllerSettings.Radius`.
- **Contact report.** `LastContact.WalkMeshObstacles` lists the entities touched during the step, in the order of the first contact. With `RaisesPushOnContact`, `SolidCylinderComponent.Pushed(solid, pusher)` is raised once per step on each of them after the move.
- **Who to talk to.** `World.Solids.TryFindInteractionTarget(entity, range, coneHalfAngle, maxVerticalGap, out target)` returns the entity with `is_interactive` whose root is the closest in angle to the heading of the character, inside the cone, closer than `range` plus the radius of the character, and within the vertical gap. It needs a controller on the entity and a triangle field in its world; the heading it reads is `CurrentHeading`, which the heading mode writes. An overload that takes the facing and the up axis from the caller, `TryFindInteractionTarget(entity, facing, up, range, coneHalfAngle, maxVerticalGap, out target)`, needs neither a triangle field nor a controller ([ground-regions.md](ground-regions.md#interaction-target-by-facing), ADR-0287).

```csharp
if (world.Solids.TryFindInteractionTarget(player, range: 1.5f, coneHalfAngle: MathF.PI / 4f, maxVerticalGap: 1f, out var target))
{
    StartDialog(target);
}
```

## Segment events

A controller in the heading mode with `raises_segment_events` (`CharacterControllerSettings.RaisesSegmentEvents`, false by default) is evaluated against the active segments of `World.SegmentTriggers` once per step, right after the controllers moved ([ADR-0270](../decisions/0270-trigger-segments-raise-touch-cross-and-facing-events-for-walking-characters.md)). The contact is measured from the position **before** the step, within `Settings.Radius` of the segment, and a crossing is a change of side of the line of the segment between that position and the last point the step tried to reach, even when the step was refused.

```csharp
world.SegmentTriggers.EventRaised += e =>
{
    if (e.Kind == SegmentEventKind.Crossed && e.Segment.Kind == "exit") { LeaveField(e.Segment.Properties["to"]); }
};
```

Events of one segment come in the order `Crossed`, `TouchBegin`, `TouchEnd`, `Touching`, `Facing` (characters in registration order, segments by id). `Facing` uses the heading of the character and `SegmentTriggerSystem.FacingHalfAngle` (90 degrees by default). A touched segment with `no_slide` limits the next step of that character to two deflection passes. Handlers may edit the segments: the change applies from the next step.

## Jump and ladder

`controller.BeginExternalMove(move)` (heading mode only) hands the position of a character to a move until it is completed or `CancelExternalMove()` is called ([ADR-0271](../decisions/0271-a-character-hands-its-position-to-a-jump-or-a-ladder-move.md)). It advances once per step of the controller (the fixed step of the world): no gravity, no ground look-up, no wall, obstacle or deflection, no segment event; the move writes the position and the current triangle.

```csharp
//  Jump of 0.2 s, 1.5 units above the straight line at the middle, landing on triangle 42 (an index).
var jump = JumpMove.WithDuration(root.Position, target, arrivalTriangleId: 42, duration: 0.2f, height: 1.5f);
controller.BeginExternalMove(jump);

//  Climb: forward/backward intent moves along the segment, an end sets its triangle and completes the move.
controller.BeginExternalMove(new LadderMove(bottom, 0, top, 1, LadderIntentAxis.ForwardBackward, speed: 2f));
```

A jump lasts its `duration` in seconds at every update rate ([ADR-0588](../decisions/0588-a-jump-has-a-duration-in-seconds.md)); `Duration` and `ElapsedTime` say where it is. At the end the position is exactly the target and the triangle the one given.

**Moving from a number of steps.** The constructor `new JumpMove(start, target, triangle, stepCount, height)` and `StepCount`/`StepsDone` no longer exist. Replace it with `JumpMove.WithDuration(start, target, triangle, stepCount * stepSeconds, height)`, where `stepSeconds` is the fixed step of the world (`character_motion_fixed_step`); without a fixed step use `1f / 60f`, the duration the steps had at 60 updates per second. Code that read `StepsDone` reads `ElapsedTime`, and progress is `ElapsedTime / Duration`.

A ladder starts from the projection of the character on the segment, advances by `intent * speed * dt`, stands still without intent and, when the intent takes it to an end, puts the character exactly on that end and on its triangle (`ReachedEnd`). `Teleport` and `RestoreStateSnapshot` cancel a move.

## Debug draw

The physics debug view draws the edges shared by two triangles (green, once), the walls (red), a yellow star on the triangles whose entry is locked, the segments (cyan active, magenta active without sliding, grey inactive) and the solids (orange, violet when interactive, grey when not solid).

## Editor preview

Opening a `.collisionMesh` file in the editor shows a read-only preview (the asset preview of ADR-0120, with its own kind): the information lines (up axis, vertex, triangle, group and flagged-triangle, wall edge, segment and point counts, bounds) and a top-down picture of the mesh. The first horizontal axis goes to the right and the second goes up. Triangles are filled from the lowest to the highest, lighter when higher, so stacked floors show the upper one; shared edges are green, walls red, segments cyan (magenta without sliding, grey inactive) and points yellow, like the debug draw. A file that is not a valid collision mesh opens with the loader error (file, field) in the lines and the status line. The picture comes from `CollisionMeshPreviewRasterizer` (`CasaEngine.EditorServices/AssetPreview`), a pure function tested without a window. Nothing is written to the file: a collision mesh is generated by tools, not authored in the editor.

## Sample

`Projects/WalkMeshSample` (README in the folder) puts the pieces together: a generated Z-up collision mesh (version 2) of two levels joined by a ramp, with a pit, a balcony over the lower level and a lockable gate; a character driven by the keyboard, two scripted characters (`MoveTo` a point, `MoveTo` an entity), solids, segments, a jump and a ladder. Its only code is the small gameplay DLL `Projects/CasaEngine.WalkMeshSample`; the data is written by `CasaEngine.Tests/Physics/WalkMeshSampleData.cs` and checked by `WalkMeshSampleDataTests`.

## Limits

- Single precision everywhere; a game measures its tolerance against its own reference.
- One collision field per world.
- No path finding on the mesh; no editing of a collision mesh in the editor.
- Triangles that overlap at the same height are accepted and not reported; the lowest index wins.
- Not re-read at `bb78b7d43`: the `.collisionMesh` asset, the field, the locator, the component, the debug draw and the editor preview. Only the sections tied to the character controller (acquisition of the triangle, heading mode, fixed step and hooks, `MoveTo`, `Teleport`, external moves) were checked against that commit, and the tests run do not cover the asset format, the locator or the editor preview.
