# Save the game, load it back, delete the slot

> **Status:** Implemented
> **Verified against:** `fef8d7e74`
> **Verification:** code, build, demo, manual check missing
> **Summary:** Run the "Save game demo" of `CasaEngine.Demos`, save the position of a cube to a slot file with F5, load it with F9, see the file the service wrote, restart the demo to find the save again, and delete the slot with Delete. The code that does it is read in `SaveGameDemo`.
> **Code:** `CasaEngine.Demos/Demos/SaveGameDemo.cs` (`CubeSave`, `SaveGame`, `LoadGame`, `DeleteSave`), `CasaEngine/Framework/SaveGames/SaveGameService.cs` (`Save`, `TryLoad<T>`, `Exists`, `Delete`, `ListSlots`), `CasaEngine.Demos/Content/demos-input.buttonsMapping` (`SaveGame.Save`, `SaveGame.Load`, `SaveGame.Delete`)

## Final objective

You have written a save file from a running demo, loaded it back into the live game, found the same save again after a restart, and deleted it. You have read the JSON file the service wrote and the code of the demo that wrote it.

## Difficulty

Beginner, about 10 minutes.

## Prerequisites

- The repository with the .NET 9 SDK (`DotNetVersion` is `9.0` in `Directory.Build.props`).
- `CasaEngine.Demos` built: `dotnet build CasaEngine.MonoGame.sln` builds it. The executable is `CasaEngine.Demos/bin/Debug/net9.0-windows/CasaEngine.Demos.exe` after a Debug build.
- A text editor, to read `demo.sav`.
- No other tutorial is needed. The concepts (slot, data version, formats, results) are in [save-games.md](../engine/save-games.md).

## Starting project or scene

The demo "Save game demo", registered in `CasaEngine.Demos/DemosGame.cs` (`AddDemo(new SaveGameDemo(), ThemeGameplay)`). It is not a project of `Projects/`: it builds its own scene, a ground, a red cube, a yellow marker and a lamp.

The demo writes its slot in a `SaveGames` folder beside the executable (`SaveGameDemo.SaveFolder`, from `AppContext.BaseDirectory`). To leave the build output of the repository as it is, work on a copy of it. In a POSIX shell, from the repository root (`<copy>` is the folder that receives the copy):

```bash
mkdir -p <copy>
cp -r CasaEngine.Demos/bin/Debug/net9.0-windows <copy>/demos
```

The slot file is then `<copy>/demos/SaveGames/demo.sav`. If you run the executable of the repository instead, it is `CasaEngine.Demos/bin/Debug/net9.0-windows/SaveGames/demo.sav`; delete it when you are done (step 11).

Start the demo from its own folder (`<copy>/demos`, or `CasaEngine.Demos/bin/Debug/net9.0-windows` for the repository build). `DemosGame` reads its project file `Content/DemosGame.json` from the current directory (`Path.Combine(Environment.CurrentDirectory, "Content", "DemosGame.json")` in `CasaEngine.Demos/DemosGame.cs`), and `Program` does not change the directory. Started from the repository root, the demo cannot find that file and fails at start-up (read in the code, not run). The replay script started each launch with the working directory set to the folder of the executable (`-WorkingDirectory (Split-Path $Exe)`).

## Ordered steps

1. Start the demo on the copy, from the folder of the executable. The environment variable `CASAENGINE_START_DEMO` opens a demo by its title (`DemosGame.ResolveStartupDemoIndex`).

   ```bash
   cd <copy>/demos
   CASAENGINE_START_DEMO="Save game demo" ./CasaEngine.Demos.exe
   ```

   A window opens on the demo. Without the variable the demo starts on its main screen; choose "Save game demo" there (not replayed: the replay used the variable). A game does not close by itself: close the window when you have finished.
2. Look at the scene: a red cube at the centre of a checkered ground and, at the back, a dark grey lamp. No yellow marker is visible. The slot file does not exist yet; the folder `SaveGames` does not exist either (nothing is created before the first save).
3. Hold the Right arrow for a moment: the cube moves to the right. The arrows are bound to `Move.Left`, `Move.Right`, `Move.Up` and `Move.Down` (see [Required C#](#required-c)).
4. Press F5 (`SaveGame.Save`): the lamp turns green and a flat yellow marker appears under the cube, at the saved position. The file `SaveGames/demo.sav` now exists beside the executable. Its first lines are in [Expected result](#expected-result).
5. Hold the Down arrow for a moment: the cube leaves the marker. The marker shows what the file holds.
6. Press F9 (`SaveGame.Load`): the cube jumps back onto the marker.
7. Open `<copy>/demos/SaveGames/demo.sav` in a text editor. It is readable JSON: `data` holds `x` and `z`, the two values `CubeSave.Serialize` writes. Do not edit it yet.
8. Close the window and start the demo again with the command of step 1. The cube is already on the marker, the lamp is green: `SaveGameDemo.Initialize` calls `Exists` and, when the slot is there, `LoadGame`.
9. Press Delete (`SaveGame.Delete`): the lamp turns grey, the marker disappears, and `demo.sav` is gone from the folder. The cube stays where it is: deleting a slot does not move it. F9 would now change nothing (`LoadGame` returns on `NotFound`; read in the code, not run).
10. Optional, the trust rule. Press F5 again, close the window, and in `demo.sav` change `"x"` to `99.0`. Start the demo again. The cube stays at its starting place and no marker is shown: `LoadGame` refuses a position outside the ground (the ground is 16 units wide, `GroundHalfSize` is 8). The lamp stays grey, although the file exists (see [Verification method](#verification-method)).
11. Clean up: press Delete in the demo, or remove `demo.sav`, then remove the copy.

Slots in a list: the demo has one slot, `demo`, and does not list slots. The listing call, `ListSlots`, is shown in the [engine guide](../engine/save-games.md#c-usage); this tutorial did not run it.

Replay of the steps, on a copy of the Debug build output of `CasaEngine.Demos` (see the journal below for what each launch did):

- Not replayed as typed: the keys. The replay started the executable with the environment variables of the [Screenshots](#screenshots) route and sent the keys to its window with the Win32 call `keybd_event` from a script kept outside the repository (hold Right 800 ms, F5, hold Down 800 ms, and so on). Only the hold times and the order are known; the exact distances moved are not.
- Not replayed: choosing the demo on the main screen, closing the window by hand, reading `demo.sav` in a text editor (the replay read it from the shell), and the steps as one continuous session: the replay used four launches, each one closed by the capture of the demo.

Replay journal, four launches:

- Launch 1: no `SaveGames` folder. Keys: Right 800 ms, F5, Down 800 ms. Result: `demo.sav` written, lamp green, marker at the saved position, cube moved below it (steps 3 to 5). The file held `"x": 4.08089542388916`, `"z": 0.0`.
- Launch 2: same copy, the file of launch 1 present. Keys: Up 800 ms, F9. Result: cube on the marker, lamp green (step 6). The start-up load of step 8 is shown by launch 3.
- Launch 3: same file. Keys: Delete. Result: no movement key was sent, and the cube is at the saved position at the capture, which shows the file was loaded at start (step 8); lamp grey, marker hidden, `SaveGames` folder empty (step 9).
- Launch 4: a `demo.sav` written by hand with `"x": 99.0`, no keys. Result: cube at the centre, lamp grey, no marker, file still there (step 10).

## Editor actions

Not applicable: the demo runs without the editor, and the save-game service has no editor tool.

## Required C#

Nothing to write: the code is in the demo. The three parts, in `CasaEngine.Demos/Demos/SaveGameDemo.cs`:

- The save object, `CubeSave`: it implements `ISaveGameData`. `Serialize` writes `x` then `z` when saving and overwrites them when loading. `LatestDataVersion` is 1.

  ```csharp
  private sealed class CubeSave : ISaveGameData
  {
      public float X;
      public float Z;
      public int LatestDataVersion => 1;

      public void Serialize(SaveGameArchive archive)
      {
          archive.Value("x", ref X);
          archive.Value("z", ref Z);
      }
  }
  ```

- The service: `new SaveGameService(SaveFolder)` in `Initialize`, on a folder beside the executable, not the per-user folder that `GameSettings.SaveGames` uses.
- The calls, on a key press only (`Update` reads `DemoInput.WasPressed(_game, "SaveGame.Save")`, `"SaveGame.Load"`, `"SaveGame.Delete"`):

  ```csharp
  SaveGameSaveResult result = _saves!.Save(SlotName, save, SaveGameFormat.Json);   // SaveGame
  SaveGameLoadResult result = _saves!.TryLoad(SlotName, out CubeSave save);        // LoadGame
  SaveGameSaveResult result = _saves!.Delete(SlotName);                            // DeleteSave
  ```

  `SlotName` is `"demo"`. After `TryLoad`, `LoadGame` checks that `save.X` and `save.Z` are within `GroundHalfSize - 0.5` of zero before it moves the cube, and applies both values or neither.

The keys come from `CasaEngine.Demos/Content/demos-input.buttonsMapping`: `SaveGame.Save` is F5 (gamepad A), `SaveGame.Load` is F9 (gamepad B), `SaveGame.Delete` is Delete (gamepad Y); `Move.Left`, `Move.Right`, `Move.Up` and `Move.Down` are the arrow keys. The gamepad buttons were not tried.

## Expected result

After step 4 and step 5 (launch 1 of the replay): green lamp, yellow marker at the saved place, cube moved away from it.

![The cube has moved away from the yellow marker after a save: the lamp is green](../images/tutorials/save-games-saved.png)

After step 6 (launch 2): the cube is back on the marker.

![The cube on the yellow marker after a load](../images/tutorials/save-games-loaded.png)

After step 9 (launch 3): grey lamp, no marker, the cube where it was.

![Grey lamp and no marker after the slot is deleted](../images/tutorials/save-games-deleted.png)

The file written by the first launch, `SaveGames/demo.sav` (UTF-8, JSON, indented):

```json
{
  "container": "casaengine-savegame",
  "containerVersion": 1,
  "dataVersion": 1,
  "metadata": {},
  "data": {
    "x": 4.08089542388916,
    "z": 0.0
  }
}
```

`metadata` is empty because the demo passes none to `Save`.

## Verification method

- After a save, look for `SaveGames/demo.sav` beside the executable and read it. After a delete, the file is gone (launch 3: the folder was empty).
- The lamp is green when the demo has loaded or saved a slot, grey after a delete. It is not a reading of the file: at start, `Initialize` only changes it when `LoadGame` succeeds. With a file that exists but is refused (a position outside the ground in step 10, a corrupted file, a file written by a newer version), the lamp stays grey and the marker hidden while the file exists, which contradicts the text of the demo ("The lamp at the back is green while the slot file exists"). This is defect D4 of [the review](../audits/retrodoc-review-save-games-guide.md). Step 10 was replayed (launch 4) and showed it for the case of a position outside the ground; the corrupted and newer-version cases were read in the code, not run.
- A refused load is logged by the service. A refusal of content or version reads `Save-game slot '<path>' load refused: …` (`SaveGameService`). A slot file that is too large reads `Save-game read refused for '<path>'`, and an input-output failure reads `Save-game read failed for '<path>'` (`SaveGameFileStorage`). A missing slot (`NotFound`) is not logged. The refusal of an out-of-ground position by the demo itself is silent. The replay did not read the log for launch 4 beyond searching it for `Save-game`, which found nothing.
- Change a value in the JSON to a text (for example `"x": "a"`): the service answers `InvalidData`; the demo then leaves the cube where it is. Not run.

## Screenshots

Three screenshots, taken by automation on 2026-12-23 and listed in [../images/README.md](../images/README.md): the demo started with `CASAENGINE_START_DEMO` and `CASAENGINE_CAPTURE_SCREENSHOT_PATH` (route C of its "What the automation can capture"), with the keys sent by a script kept outside the repository. The demo writes the picture of its back buffer (1024x768) after the delay of `CASAENGINE_CAPTURE_SCREENSHOT_DELAY_MS`, then closes. Replaying the row of a screenshot takes the capture again only with the same key script; the rows give its keys and hold times.

No manual screenshot is needed. The captures show the 3D scene only: the sheet of the demo (title, controls, highlights) is not in them.

## Links

- Engine guide: [save-games.md](../engine/save-games.md).
- Decision: [ADR-0044](../decisions/0044-runtime-save-games.md).
- Review: [retrodoc-review-save-games-guide.md](../audits/retrodoc-review-save-games-guide.md): D4 touches steps 8 and 10; D1 to D3 are in the engine guide.
- Demo code: `CasaEngine.Demos/Demos/SaveGameDemo.cs`; its entry in the demo list: `CasaEngine.Demos/DemosGame.cs`; the demos in general: [demos-main-menu.md](../engine/demos-main-menu.md).
