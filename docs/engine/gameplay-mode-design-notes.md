# GameplayMode: design notes

> **Status:** Design only
> **Verified against:** `81ab6c5be`
> **Verification:** code
> **Summary:** Proposals around `GameplayMode` that the code does not contain: an editor view of the active mode and its state, and migration options for the player startup configuration.
> **Code:** none yet; related code is described in [gameplay-mode.md](gameplay-mode.md)

## Editor: show the active mode

Nothing in `CasaEngine.Editor` or `CasaEngine.EditorServices` reads `GameplayState`, `GameplayModeRunner` or `GameplayPhase` (apart from the inspector rows described in `gameplay-mode.md`). Proposed step:

- Show the active mode and the current `GameplayState`.
- Show `Phase`, `Result`, `ElapsedTime`, `Score` and `Lives`.
- Add the objectives only after the objectives step.
- Prepare asset editing only after the asset format is stable.

## Player startup configuration migration: options

The `.gameMode` file does not contain gameplay rules but the default pawn/controller configuration. Migration options considered:

1. Temporarily keep a compatibility class loaded from `.gameMode` to feed `World.InitializePlayerControllers()` (this is the current situation: `PlayerStartupSettings`).
2. Move these fields to the `World` serialization, since the `World` already consumes them directly to initialize the players. Not done.
3. Create a separate asset for the player startup configuration later.

The startup configuration must not be hidden in `GameplayMode`: it describes neither the result, nor the objectives, nor the pause, nor the rules of the mode.

## Proposed remaining items

- Proposed constraint for the upcoming objectives and events (the `GameplayEventBus` bus exists, see `gameplay-mode.md`): avoid costly `World` scans in `Update` and LINQ in `Update` paths.
- Fix or migrate the `hud_classClass` key of the `RpgGameMode.gameMode` file if the HUD actually becomes used.
