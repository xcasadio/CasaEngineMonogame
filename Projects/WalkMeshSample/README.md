# WalkMeshSample

A walk mesh of two levels, a character you drive with the keyboard and two characters a script drives, on the engine's collision mesh features (ADR-0267 to ADR-0271 and ADR-0282, `docs/engine/walk-mesh.md`). The engine does all the walking: the surface, the steps, the walls, the solids, the segment events and the moves. The only code of the sample is `Projects/CasaEngine.WalkMeshSample`, a small gameplay DLL whose script gives the intentions (no data-only sample can read the keyboard).

## Objective

1. `Meshes/field.collisionMesh` is the collision mesh (binary format version 2), Z up, `ccw`. Seen from above (x to the right, y up, metres): a lower level (z 0) of x -8..0, y -4..4 with a pit (x -4..-2, y -2..2, no floor); a ramp (x 0..4, y -2..2, z 0 to 2) with walls on both sides; a plateau (z 2) of x 4..10; a gate, the plateau strip x 8..10, whose triangles carry the flag 1; a balcony (z 3, x -8..-4, y 2..4) over the lower level, which is a second floor above the first. Three segments (a checkpoint across the ramp, a segment along the west edge of the pit that does not let a walker slide, and the gate line) and six points (four waypoints on the plateau, the two ends of the ladder).
2. `WalkMeshWorld.world` has `space_policy` `identity_3d_z_up` and `character_motion_fixed_step` 1/30: the characters step at a fixed 30 Hz. It names the script `CasaEngine.WalkMeshSample.WalkMeshSampleScript`. Entities: `camera` (a `PerspectiveCameraComponent` that looks at the level with +Z up), `field` (a `CollisionMeshComponent`), `player` (yellow), `follower` (green), `patrol` (blue), `pillar` (grey), `ladder` (a pole that shows the ladder) and `guide` (a long ochre box with no controller, turned a quarter turn about X so that its forward axis is horizontal). Each character is a box whose root is its centre, `ground_offset` 0.4 above its plane, with a `CharacterControllerComponent` (`field_move_mode` `HeadingDeflect`, the heading and deflection mode of ADR-0283, which the segment events, the solids, the jump and the ladder need; `slope_mode` `PerAxis`, orientation to the heading) and a `SolidCylinderComponent`. The player and the patrol raise segment events, the player raises `Pushed` on what it touches.
3. The script (`WalkMeshSampleScript`):
   - `player`: arrow keys or WASD give `SetMoveIntent(intent, MoveIntentSource.Player)`.
   - `patrol`: `MoveTo` through the four waypoints of the collision mesh, for ever.
   - `follower`: `MoveTo` the player (arrival radius plus the radius of the solid of the player) when the player is more than 2.2 m away. There is no path finding: the follower slides along walls and may stay behind one.
   - the gate: its triangles (the ones with the flag 1) are locked at load (`Locator.SetEntryLocked`), so the strip is a wall; `L` unlocks and locks it.
   - the jump: `Space` starts a `JumpMove` 4 m ahead of the heading of the player, to the triangle under the target (no floor under it, no jump). From the lower level it crosses the pit.
   - the ladder: `E` near one end of the ladder starts a `LadderMove` between the two ladder points; up and down keys move along it and an end puts the player on the triangle of that end.
   - `E` elsewhere asks `World.Solids.TryFindInteractionTarget` who is in front of the player (the pillar and the two characters are interactive).
   - the walk: `P` plays the startup cutscene again when it is not playing; each `step` event of the walk plays `Audio/step.sound`.
   - the curved path: `C` plays `Cutscenes/stroll.cutscene` when no cutscene is playing.
   - the log: segment events other than `Touching` and `Facing`, `Pushed` (at most once a second), the triangle of the player when it changes, the lock of the gate, each step of the walk.
4. `Cutscenes/walk.cutscene` is the startup cutscene of the world (`startup_cutscene_asset_id`): one `FollowPath` action (ADR-0401, `docs/engine/cutscene_commandes_sequentielles_async_coroutine.md`) that takes the player from its start round the pit, up the ramp and onto the plateau, sixteen points a metre apart every half second, 7.5 s in all. Each point after the first carries a `step` event (payload `left` or `right`). While the path runs, the engine holds the controller of the player in `Disabled` and puts the player on each point exactly; at the end, the controller is back in its mode, on the triangle under the last point, and the walking keys work again. The path does not set `orient`: the forward axis of a box of this Z-up world is vertical, and `orient: Path` turns the forward axis about the vertical, so the action would fail at its start (the rule of `FaceEntity`).
   `Cutscenes/stroll.cutscene` is the curved path (ADR-0638): the `guide` follows nine points from the lower level up to the plateau with `shape: Smooth` (a curve through the points), `ease: InOut` (it starts and stops gently), `orient: Path` and `turn_seconds` 0.4 (it turns gradually into its way). To compare, open it in the editor and set `shape` to `Linear`.
5. What shows at launch is made of coloured boxes of the world, unlit: the floor of the lower level (slate) with the dark bottom of the pit one metre below it, the ramp (brown), the plateau and the balcony (blue grey), the gate strip (ochre), low red walls along the edges of the surface and the balcony, and the characters, the pillar and the ladder. The boxes are scenery only: the walking follows the collision mesh. The segments, the points, the lock of the gate and the solids have no model; the physics volumes are hidden by default and the debug tool `Physics volumes` draws them with the collision mesh (shared edges green, walls red, a yellow star on the locked triangles, segments cyan, magenta for the one that does not slide, solids orange, violet when interactive).
6. `Images/*.png`, `*.texture`, `Models/*.material` (one per colour), `Meshes/field.collisionMesh` (written by the `CollisionTriangleMeshWriter` of the editor services), `Cutscenes/walk.cutscene`, `Cutscenes/stroll.cutscene`, `Audio/step.wav` (a 60 ms tone that fades out) and `Audio/step.sound`, `WalkMeshWorld.world`, `AssetInfos.json` and `WalkMeshSample.json` are generated by `CasaEngine.Tests/Physics/WalkMeshSampleData.cs`; `Models/box.staticModel` is the copy of the box of `VideoCameraTrackSample`. `WalkMeshSampleDataTests` checks that every committed file equals its generator output, that the data has the shape above, and that the moves the script asks for work on it: the walk up the ramp, the patrol, the gate, the jump over the pit, the ladder, the segment event and the walk of the cutscene (its points on the surface, its steps, the controller given back), driven through the same engine calls. To write the files again after a change: `WALKMESH_SAMPLE_WRITE=<this folder> dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --filter WalkMeshSampleDataTests`.

## Controls

| Action | Keyboard |
|---|---|
| Walk | Arrow keys or WASD (up goes to +y, away from the camera) |
| Jump four metres ahead | Space |
| Take the ladder (near an end), or talk to what is in front | E |
| On the ladder: climb, go down | Up, Down |
| Lock or unlock the gate | L |
| Play the walk again (from its first point) | P |
| Play the curved path of the guide | C |

Close the window to quit.

## Run

Build the solution first, so that the gameplay DLL is copied next to the project file, then, from the repository root:

```bash
dotnet build CasaEngine.MonoGame.sln
dotnet run --project CasaEngine.Launcher -- Projects/WalkMeshSample/WalkMeshSample.json
```

## What to look at

- Once the walk has ended, press `C`: the ochre box leaves the south west corner, rounds the foot of the ramp in a curve, climbs it and stops on the plateau, turning as it goes.

- At start, the player (yellow) walks by itself round the pit, up the ramp and onto the plateau, with a step sound every half second and a `step` line in the log; walking, the jump, the ladder and `E` wait until it stops (`L` and `P` still work). Press `P` to see it again.
- The patrol (blue) walks round the plateau by itself; the follower (green) comes to you and stops short of you.
- Walk into a wall: the character does not stop dead, its heading turns away from the wall in steps (the deflection), and stops after a few turns if it cannot go on.
- Walk up the ramp: the character slows down on the slope (`PerAxis`).
- Walk into the pillar or a character: you are blocked by its circle, and the log tells who pushes whom.
- Cross the checkpoint on the ramp: the log shows `Crossed segment 1`. Go to the strip at the east end of the plateau: it is a wall until you press `L`.
- Jump from the west side of the pit (x about -5) towards +x: you land on the east side.
- Climb the ladder at x -7, y about 1.8: you arrive on the balcony, which is another floor above the lower level.
