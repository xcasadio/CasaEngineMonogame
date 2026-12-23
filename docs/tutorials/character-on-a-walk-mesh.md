# Character on a walk mesh

> **Status:** Implemented
> **Verified against:** `bb78b7d43`
> **Verification:** code, build, demo, manual check missing
> **Summary:** Run `WalkMeshSample` from a temporary copy, read the scene (a player, a follower and a patrol walking a two-level walk mesh), check in the log that the engine put the player on a triangle, then raise the player in the world file and learn why its root height and its `ground_offset` must change together.
> **Code:** `Projects/WalkMeshSample`, `Projects/CasaEngine.WalkMeshSample/WalkMeshSampleScript.cs`, `CasaEngine/Framework/Scene/Entities/Components/CharacterControllerComponent.WalkMesh.cs` (`AcquireWalkMeshTriangle`), `CasaEngine/Framework/Scene/Entities/Components/CharacterControllerSettings.cs` (`ground_offset`), `CasaEngine.Launcher/Program.cs`

## Final objective

You have a window with a walk mesh drawn in wire, three characters on it, and a log line that says the player stands on a triangle. You raised the player by editing its two height values, saw it rise, and know the mistake that leaves it where it was.

## Difficulty

Beginner, about 15 minutes for the steps that were replayed. Driving the character with the keyboard adds a few minutes (not replayed, see step 4).

## Prerequisites

- The repository, with the .NET 9 SDK (`DotNetVersion` is `9.0` in `Directory.Build.props`).
- The Launcher built: `dotnet build CasaEngine.MonoGame.sln` builds it with the engine, and with the gameplay DLL of the sample (`Projects/CasaEngine.WalkMeshSample`), which the Launcher loads next to the project file.
- A text editor.
- The ideas of the heading mode (a character walks on a triangle and rests on it at `ground_offset`) are in [character-motion.md](../engine/character-motion.md#heading-mode-on-a-walk-mesh) and [walk-mesh.md](../engine/walk-mesh.md#the-heading-mode).

## Starting project or scene

`Projects/WalkMeshSample` (its `README.md` describes it): a collision mesh of two levels (`Meshes/field.collisionMesh`), a world `WalkMeshWorld.world` with `space_policy` `identity_3d_z_up` and `character_motion_fixed_step` 1/30, and the entities `camera`, `field`, `player` (yellow), `follower` (green), `patrol` (blue), `pillar` (grey) and `ladder`. Each character has a `CharacterControllerComponent` in `HeadingDeflect` mode. The sample's gameplay script gives the intentions; the engine does the walking.

Work on a copy outside the repository, so that the sample stays as it is. In a POSIX shell, from the repository root (`<copy>` is the folder that receives the copy):

```bash
mkdir -p <copy>
cp -r Projects/WalkMeshSample <copy>/
```

## Ordered steps

1. Run the sample on the copy, from the folder where you want `log.txt` written (the log goes to the working directory of the process). With the Launcher built in Debug:

   ```bash
   <repository>/CasaEngine.Launcher/bin/Debug/net9.0-windows/CasaEngine.Launcher.exe <copy>/WalkMeshSample/WalkMeshSample.json
   ```

   A window titled `Walk Mesh Sample` opens (976x579 with its title bar). A game does not close by itself: close the window when you have looked at it. The equivalent `dotnet run --project CasaEngine.Launcher -- <copy>/WalkMeshSample/WalkMeshSample.json` rebuilds the Launcher first; it was not replayed.
2. Look at the scene (see [Expected result](#expected-result)). The yellow box and the green box are at the lower left, the pillar at the east edge of the lower level, next to the ramp, the pole of the ladder at the top left, the blue patrol on the plateau at the right. Wait a few seconds: the blue patrol moves from waypoint to waypoint, by itself, and the green follower, which starts three metres from the player, walks to it and then waits.
3. Open `log.txt`, written in the folder you started from. Near its end it holds the lines of the script, each written after a time stamp (the long time format of the machine) and `[Info] ` (`FileLogger`):

   ```text
   WalkMeshSample: the gate is locked.
   WalkMeshSample: 64 triangles, 4 waypoints, gate locked. Arrows or WASD walk, Space jumps four metres ahead, E climbs the ladder or talks, L locks or unlocks the gate.
   WalkMeshSample: the player is on triangle 0.
   ```

   The last line is the proof that the engine acquired a triangle under the player: the script logs it when the triangle of the player changes (the first value it reads is 0).
4. Drive the player. Arrow keys or WASD walk, `Space` jumps four metres ahead, `E` takes the ladder near one of its ends or talks to what is in front, `L` locks or unlocks the gate. Not replayed: the capture automation sends no keys to the window.
5. Open `<copy>/WalkMeshSample/WalkMeshWorld.world` in a text editor and find the entity named `player`. Two numbers decide its height:
   - the `z` of the `position` of its root component (line 119 of the file: `"z": 0.4`);
   - the `ground_offset` of its `settings` (line 159: `"ground_offset": 0.4,`), the height of the root above the triangle plane.
6. Change both to 1.4: `"z": 1.4` on line 119 and `"ground_offset": 1.4,` on line 159. Save, and run the command of step 1 again. The yellow box is now higher on the screen than before, standing 1 m above its first place.
7. The trap, seen on the replay. Put line 119 back to `"z": 0.4` and keep `"ground_offset": 1.4,` (or `4.0`). The picture is the one of step 2: the box did not rise, and `log.txt` has no line `the player is on triangle`. The root is lower than the plane plus `ground_offset`, so the search for a triangle finds none and the character does not move, silently, with no message in the log (D10 in [the review](../audits/retrodoc-review-character-motion.md)): see [Required C#](#required-c) for where the search is. Raise the root with the offset, or neither.

Replay of the steps: 1, 2, 3, 5 and 6 on a fresh copy, step 7 on earlier copies of the same file (the edit of `ground_offset` alone, with 1.4 and with 4.0, and the edit of both). The command of step 1 was replayed as written with the built Launcher (the path form, not through `dotnet run`); the window title and the log lines are the ones above. The file edits of step 6 were made with a line-numbered `sed` on the copy, which gives the same file as a text editor: `diff --strip-trailing-cr` against the sample shows only lines 119 and 159. Step 4 was not replayed.

## Editor actions

Not applicable: the steps edit the world file by hand and start the Launcher; no editor operation is used. There is no editor guide for character motion; the component is edited in the Inspector as a generic component, which was not tried for this tutorial.

## Required C#

The reader writes no code. The script that gives the intentions is `Projects/CasaEngine.WalkMeshSample/WalkMeshSampleScript.cs`; read it for the calls the keys make (`SetMoveIntent` for the keys, `BeginExternalMove` with a `JumpMove` or a `LadderMove`, `World.CharacterMotion.MoveTo` for the follower and the patrol). The rule of step 7 is in `CharacterControllerComponent.AcquireWalkMeshTriangle` (`CasaEngine/Framework/Scene/Entities/Components/CharacterControllerComponent.WalkMesh.cs`): the search starts 0.001 above the foot point, which is the root minus `GroundOffset`, and takes the triangle plane at or below it. The same rule is stated in [character-motion.md](../engine/character-motion.md#common-errors).

## Expected result

Replayed result, on the Launcher window (976x579 including the title bar):

- Step 2, the starting scene. The yellow box is the player, the green box the follower, the blue box the patrol, on the wire of the walk mesh (green: shared edges, red: walls, yellow star: the locked triangles of the gate, magenta: the segment that lets nobody slide). ![The scene at start](../images/tutorials/character-motion-start.png)
- A few seconds later, the patrol has moved (its blue box is not where it was). The follower has already joined the player at the start, because the script sends it to the player with `MoveTo` as soon as they are more than `FollowDistance` apart, then it waits; the player has not moved, because no key is pressed. ![The scene six seconds later](../images/tutorials/character-motion-later.png)
- Step 6, root and `ground_offset` at 1.4: the yellow box is about 28 pixels higher on the screen than at the start. ![The player raised by one metre](../images/tutorials/character-motion-player-raised.png)

## Verification method

- Compare the window with the pictures above after each run.
- `log.txt` holds `the player is on triangle <n>` when a heading controller found its triangle. After step 6 it holds the line once; after the edit of `ground_offset` alone it holds none.
- By data: `diff --strip-trailing-cr <sample>/WalkMeshWorld.world <copy>/WalkMeshSample/WalkMeshWorld.world` shows only the two lines of step 6. The command `git diff --no-index` was not replayed.

## Screenshots

The three pictures above are real captures of the Launcher window, taken on the replay. They were taken by a script that starts the Launcher, waits 8 seconds (14 seconds for the second one) and copies the window; the Launcher has no capture option of its own. The script is kept outside the repository: the rows of the table of [../images/README.md](../images/README.md) describe the scenario of each capture but do not replay it.

Not taken, to do by hand: a picture of a character during a walk, a jump or the ladder, because the keys cannot be sent by the automation.

## Links

- Engine guide: [character-motion.md](../engine/character-motion.md), [character-controller-features.md](../engine/character-controller-features.md), [walk-mesh.md](../engine/walk-mesh.md).
- Architecture: [character-motion.md](../architecture/character-motion.md).
- Review of the system: [retrodoc-review-character-motion.md](../audits/retrodoc-review-character-motion.md).
- The sample: `Projects/WalkMeshSample/README.md`.
