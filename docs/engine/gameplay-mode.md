# GameplayMode in CasaEngine

> **Status:** Partial
> **Verified against:** `81ab6c5be`; creating a mode and choosing its class against `c981ecd8a` + this change
> **Verification:** code, tests
> **Summary:** `GameplayMode` holds the gameplay rules of a `World` (result, pause, restart, objectives, events) and `GameplayModeRunner` runs the active mode; the player startup settings (`.gameMode`) are a separate asset. The editor panel for the live mode state is design only.
> **Code:** `CasaEngine/Framework/Gameplay/` (`GameplayMode`, `GameplayModeRunner`, `GameplayState`, `GameplayContext`, `ObjectiveGameplayMode`, `GameplayModeAsset`, `PlayerStartupSettings`), `World.SetGameplayMode`

## Purpose

`GameplayMode` is responsible for the gameplay rules of a `World`: success or failure of a level, pause, resume, stop and restart, timer, score, lives, simple runtime state, objectives. It does not handle rendering, raw input, physics, low-level audio, the full UI, dialogues or cutscenes: it only receives a limited context (`GameplayContext`). Original decisions: [ADR-0024](../decisions/0024-gameplaymode-v1.md).

There is no `GameMode` class in the code: the player startup configuration (pawn, controller class, HUD) lives in `PlayerStartupSettings` (see below).

What is not built (an editor panel for the active mode and its state, spawn migration paths that were not kept) is in [gameplay-mode-design-notes.md](gameplay-mode-design-notes.md).

## Runtime types

All under `CasaEngine/Framework/Gameplay/`.

| Type | Role |
|---|---|
| `GameplayResult` | `Running`, `Success`, `Failure`, `Cancelled` |
| `GameplayPhase` | `NotStarted`, `Playing`, `Paused`, `Success`, `Failure`, `Stopped` |
| `GameplayState` | `Phase`, `Result`, `ElapsedTime`, `Score`, `Lives`, `Variables` (`Dictionary<string, object>`) |
| `GameplayContext` | `World`, `Events` (`GameplayEventBus`), `CoroutineManager` (= `World.RuntimeSystems.CoroutineManager`). Holds only existing contracts: no `Scene`, audio, input, UI, dialogue or cutscene. |
| `GameplayMode` | Abstract class (not an `ObjectBase`, not an asset). `Initialize(context, state)` then virtual hooks: `OnInitialize`, `Start`, `Update(FrameTime)`, `Pause`, `Resume`, `Stop`, `Restart`, `Abort`, and `EvaluateResult()` (returns `Running` by default). `Context` and `State` are protected. |
| `GameplayModeRunner` | Life cycle of the active mode: `CurrentMode`, `CurrentState`, `Events`, `Start`, `Update`, `Pause`, `Resume`, `Stop`, `Restart`, `Abort`. |
| `ObjectiveGameplayMode` | Abstract mode whose result comes from objectives (`GameplayObjective`). |
| `GameplayObjective` | `Id`, `DisplayName`, `IsCompleted`, `IsFailed`, `Initialize(context)`, `Update(frameTime)`. Two implementations: `CollectItemsObjective`, `SurviveTimerObjective`. |
| `GameplayEventBus` | `Register`/`Unregister` of `IGameplayEventListener`, `Publish(IGameplayEvent)` (direct call of the listeners, in registration order). Provided event: `ItemCollectedEvent` (`Entity`, `ItemId`). |
| `GameplayModeAsset` | `.gameplayMode` asset: `ModeClassName` (JSON key `mode_class_name`) and `CreateMode()`. |

### `GameplayModeRunner`

- `Start(mode, context)`: calls `Stop()` on the previous mode, creates a new `GameplayState`, calls `mode.Initialize` then `mode.Start()`, then sets `Phase = Playing` and `Result = Running`.
- `Update(frameTime)`: has no effect outside the `Playing` phase. Otherwise adds `frameTime.DeltaTime` to `ElapsedTime`, calls `mode.Update`, then `EvaluateResult()`: `Success` sets the phase to `Success`, `Failure` to `Failure`, `Cancelled` to `Stopped`.
- `Pause()` (from `Playing`) and `Resume()` (from `Paused`) change the phase, then call `mode.Pause()` / `mode.Resume()`.
- `Stop()` calls `mode.Stop()` then clears `CurrentMode` and `CurrentState`.
- `Restart()` sets `ElapsedTime` to 0, `Result` to `Running` and `Phase` to `Playing`, then calls `mode.Restart()`. `Abort()` calls `mode.Abort()` then sets `Result = Cancelled` and `Phase = Stopped`. The effects of `Restart()` on the mode, and what a `Cancelled` result does not do, are in [Limitations](#limitations).
- The runner calls neither rendering, physics, UI nor entity scripts.

### `ObjectiveGameplayMode`

The subclass adds objectives to the protected `Objectives` list (public read-only view: `ActiveObjectives`). `OnInitialize` calls `Initialize(Context)` on each objective and registers on the event bus those that are `IGameplayEventListener`; `Stop` unregisters them. `Update` updates each objective. `EvaluateResult` returns `Failure` as soon as an objective has failed, `Running` while an objective is not completed, `Success` when all are completed, and `Running` when there is no objective.

`CollectItemsObjective` (`RequiredCount`, `RequiredItemId`, `CurrentCount`) counts the `ItemCollectedEvent`s (filtered by `RequiredItemId`, case-insensitive, when it is set) or the calls to `OnItemCollected()`. `SurviveTimerObjective` (`Duration`) completes when the accumulated time of its `Update` calls reaches `Duration`.

## Integration in `World`

- `World.GameplayModeRunner` (created with the world) and `World.GameplayEvents` (the bus of the runner).
- `World.SetGameplayMode(GameplayMode)` starts a mode from code: `GameplayModeRunner.Start(mode, new GameplayContext(this, GameplayModeRunner.Events))`.
- `World.GameplayModeAssetId` (JSON key `gameplay_mode_asset_id`): at `BeginPlay`, `StartGameplayModeAsset` acquires the `GameplayModeAsset`, calls `CreateMode()` (the class name is resolved by `ElementFactory.CreateScriptObject<GameplayMode>`, so it is a class of the gameplay assembly, ADR-0075) and starts the mode if it is not null. An empty id starts nothing.
- `World.Update(FrameTime)` calls `GameplayModeRunner.Update(frameTime)` first, before `InternalAddEntities()`, `RuntimeSystems.Update(frameTime)` and the update of the entities.
- `World.Clear()` calls `GameplayModeRunner.Stop()` before `RuntimeSystems.Clear()`.

## Player startup settings (`.gameMode`)

`PlayerStartupSettings` (extension `.gameMode`, loader `AssetLoader<PlayerStartupSettings>`) holds: `DefaultPawnAssetId` (`default_pawn_asset_id`), `PlayerControllerClass` (`player_controller_class`, full name of a class of the gameplay assembly, ADR-0075; empty = the `PlayerController` of the engine), `AIControllerClass` (`ai_controller_class`, optional when read, default `AIController`) and `HUDClass` (`hud_class`, or the older key `hud_classClass` when read). A short or unknown class name in `player_controller_class` throws `ScriptTypeResolutionException`; `AIControllerClass` and `HUDClass` are never resolved (see [Limitations](#limitations)). `World.InitializePlayerControllers()` consumes these settings (see [gameplay-possession.md](gameplay-possession.md)).

The world references this file by `PlayerStartupSettingsAssetId`. The world reads the JSON key `player_startup_settings_asset_id`, and also the older key `game_mode_asset_id` (when both exist, `player_startup_settings_asset_id` wins: `World.Load` reads it last); the editor writes only `player_startup_settings_asset_id`. `World.LoadPlayerStartupSettings()` (public) reloads the settings. The only `.gameMode` file in the repository is `Projects/RPGDemo/RpgGameMode.gameMode` (key `hud_classClass`, empty `player_controller_class`).

## Examples

A survival mode (failure if the player dies, success after a duration); the gameplay code calls `OnPlayerDead()`:

```csharp
public sealed class SurvivalGameplayMode : GameplayMode
{
    private readonly float _duration;
    private bool _playerDead;

    public SurvivalGameplayMode(float duration)
    {
        _duration = duration;
    }

    public void OnPlayerDead()
    {
        _playerDead = true;
    }

    public override GameplayResult EvaluateResult()
    {
        if (_playerDead)
        {
            return GameplayResult.Failure;
        }

        if (State.ElapsedTime >= _duration)
        {
            return GameplayResult.Success;
        }

        return GameplayResult.Running;
    }
}
```

Start from code: `world.SetGameplayMode(new SurvivalGameplayMode(60f));`. `Projects/CasaEngine.RPGDemo/GameModes/RPGActionGameMode.cs` is a `GameplayMode` whose `EvaluateResult` has no rule yet (the "player dead" test is commented out); no `.gameplayMode` asset of the repository references it.

## Editing in the world inspector

The editor inspector (`EntityDetailsPanel`, [ADR-0077](../decisions/0077-the-world-inspector-edits-the-world-game-mode.md)) shows, for the selected world and below the "Script" row:

- **Game Mode**: `World.PlayerStartupSettingsAssetId`, chosen among the `.gameMode` assets only. Changing it reloads the settings of the world (`World.LoadPlayerStartupSettings`) when the world has a `Game`.
- **Default Pawn**: `DefaultPawnAssetId` of the mode of the world, chosen among the `.entity` assets only. The pawn belongs to the `.gameMode`, shared by all the worlds that use it: a text under the rows says so, and the row is greyed out when the world has no mode.
- **Gameplay Mode**: `World.GameplayModeAssetId`, chosen among the `.gameplayMode` assets only. Read only when the game starts: nothing to reload.
- **Mode Class**: `ModeClassName` of that `.gameplayMode`, chosen among the `GameplayMode` classes of the loaded project and plugin assemblies; a name that does not resolve is kept and flagged. The engine provides no concrete mode class.

A `.gameplayMode` is created in the Content Browser (**Create Gameplay Mode** on a folder, [world-editing.md](../editor/world-editing.md#create-and-set-a-gameplay-mode)).

Each choice goes through the history and can be undone. Game Mode and Gameplay Mode are saved with the world. The `.gameMode` of an edited pawn and the `.gameplayMode` of an edited class are written only when the project is saved, by `PendingGameModeEdits` (`CasaEngine.Editor/Controls/`): keys `id`, `name`, `default_pawn_asset_id`, `player_controller_class`, `ai_controller_class`, `hud_class` (the older key `hud_classClass` is still read and no longer written, `EditorAssetJsonSerializer`). Leaving the current world without saving drops the changes (the original pawn and class are put back); a script reload keeps them; a write that fails is logged (warning) and its entry is kept. A mode that left the project (deleted, or its creation undone in the Content Browser) is not written and does not fail the save; its change is kept in memory and written if the asset comes back before the world is left, the world then counting as modified again ([ADR-0536](../decisions/0536-an-asset-that-left-the-project-is-not-saved.md)).

## Limitations

The defects below come from the review [retrodoc-review-world-and-entities.md](../audits/retrodoc-review-world-and-entities.md).

- **Restart does not reset the objectives (D15).** `GameplayMode.Restart` is an empty virtual method and `ObjectiveGameplayMode` does not override it, so `GameplayModeRunner.Restart()` resets only `ElapsedTime`, `Result` and `Phase`. `IsCompleted`, `CurrentCount` and the elapsed time of the objectives keep their values, and the next `Update` can return `Success` at once.
- **A cancelled mode is not stopped (D15).** When `EvaluateResult()` returns `Cancelled`, the runner sets the phase to `Stopped` but does not call `mode.Stop()`: an `ObjectiveGameplayMode` keeps its listeners on the event bus. See [the review](../audits/retrodoc-review-world-and-entities.md), D15.
- **Controller and HUD class names (D16).** `PlayerStartupSettings.AIControllerClass` defaults to the short name `AIController`, while `PlayerControllerClass` is a full name. Only `player_controller_class` is resolved by the runtime (`World.CreateLocalPlayerController`); no runtime code reads `AIControllerClass` or `HUDClass`, which the editor serializer writes (`EditorAssetJsonSerializer`). See [the review](../audits/retrodoc-review-world-and-entities.md), D16.
- **Reload of a world (D12).** `World.Load` keeps the player startup settings id, the older game mode id and the gameplay mode id of the previous document when the new document has no such key. See [the review](../audits/retrodoc-review-world-and-entities.md), D12.

## Tests

`CasaEngine.Tests/Gameplay/GameplayModeRunnerTests.cs`: start, terminal transitions, pause/resume, stop, restart, `World.SetGameplayMode`, reading of the historical shape of `.gameMode`, result of an `ObjectiveGameplayMode`, events, creation by `GameplayModeAsset`. Editor: `CasaEngine.Tests/Editor/EntityDetailsGameModeRowsTests.cs`, `EntityDetailsDefaultPawnRowTests.cs`, `PendingGameModeEditsTests.cs`.
