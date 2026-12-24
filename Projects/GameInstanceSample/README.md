# GameInstanceSample

A small game in two worlds, `RedWorld` and `BlueWorld`, held by one game instance (ADR-0399): a menu, options, a sky set on the views, a player controller made by code, and a count that survives the world changes. It plays the same way with the launcher and in the editor, in both play modes (ADR-0400).

## Objective

1. `GameInstanceSample.json` names the class with `GameInstanceClass`. The engine creates one `SampleGameInstance` per session, starts it before the first world loads, and shuts it down at the end of the session.
2. The number of worlds entered, the name of the player and the sky are fields of that object, never static fields: they go from world to world, and the next session starts from zero.
3. `OnWorldLoaded` gives each world its sky pipeline and its controller. The two worlds hold no script.
4. The menu and the options are two states of `GameManager.ScreenManager`, written in XAML in the code of the sample.
5. The options ask for a window size with `CasaEngineGame.ApplyDisplaySettings`. The game asks the same way everywhere; in the editor the engine keeps the size and leaves the window of the editor alone.

The code is in `Projects/CasaEngine.GameInstanceSample`. Its build copies the DLL next to the project file; the DLL is not versioned.

## Run

Build the solution first, then, from the repository root:

```bash
dotnet build CasaEngine.MonoGame.sln
dotnet run --project CasaEngine.Launcher -- Projects/GameInstanceSample/GameInstanceSample.json
dotnet run --project CasaEngine.Launcher -- Projects/GameInstanceSample/GameInstanceSample.json --world BlueWorld
```

In the editor, open the project, choose `Open world` or `Full game` in the toolbar of the World Viewport, and press Play. `--world BlueWorld` in the `Arguments` box starts the full game in the blue world.

## Controls

- Menu: the mouse, or Tab to go from button to button and Enter to choose.
- Options: the mouse, and the keyboard for the name.
- Arrow keys: move the box.
- Tab: the other world, when the menu is closed.
- Escape: the menu (full game only).

## What to look at

- **Full game**: the menu opens on the first world, `RedWorld`. After Play, the line at the bottom counts the worlds entered; Tab changes world and the count goes on.
- **Open world**: the world open in the editor starts at once, without the menu and without the line at the bottom. Tab still changes world.
- Move a box in `RedWorld` without saving, then play either mode: the game shows the box where you left it, also when you come back to `RedWorld` with Tab.
- Type a name in the options: the line at the bottom follows, in both worlds. Stop and play again: the name is `Player` again and the count starts at 1.
- Quit closes the window with the launcher. In the editor it ends the session and gives the edited world back.
- An unknown name after `--world` writes an error in the log and the first world of the project loads.
