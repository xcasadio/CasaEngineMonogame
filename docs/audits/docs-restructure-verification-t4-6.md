# Documentation restructure: verification against the code, t4-6

Three documents of the section are NOT done and were left untouched: `coroutines_specifications.md` (1349 lines), `cutscene_commandes_sequentielles_async_coroutine.md` (2159 lines), `yarn_spinner_integration.md` (1511 lines). They have no header block yet.

| Document | Status | Confirmed | Corrected | Moved to design notes | Unverified |
|---|---|---|---|---|---|
| gameplay-mode.md | Partial | yes | yes | yes (gameplay-mode-design-notes.md) | 0 |
| world-execution-policy.md | Implemented | yes | yes | no | 0 |
| character-controller-features.md | Partial | yes | yes | yes (character-controller-features-design-notes.md) | 0 |
| navigation-engine-features.md | Partial | yes | yes | yes (navigation-engine-features-design-notes.md, old text from line 220, verbatim) | 0 |
| coroutines_specifications.md | NOT DONE | - | - | - | - |
| cutscene_commandes_sequentielles_async_coroutine.md | NOT DONE | - | - | - | - |
| yarn_spinner_integration.md | NOT DONE | - | - | - | - |
| dialogue-choices-and-bitmap-fonts.md | Implemented | yes | yes | no | 0 |
| world-message-bus-migration-notes.md | Implemented | yes | yes | no | 0 |
| player-input.md | Implemented | yes | yes | no | 0 |
| gameplay-possession.md | Implemented | yes | yes | no | 0 |

## gameplay-mode.md

- Corrected: "GameMode class to replace" proposal -> V1 is built: `GameplayMode`, `GameplayModeRunner`, `GameplayState` (also `Variables`), `GameplayContext` (also `Events`), `ObjectiveGameplayMode`, `GameplayObjective`, `GameplayEventBus`, `GameplayModeAsset` (`CasaEngine/Framework/Gameplay/`); `World.SetGameplayMode`, `GameplayModeAssetId` (`gameplay_mode_asset_id`), runner updated first in `World.Update`, stopped in `World.Clear`.
- Corrected: world key `game_mode_asset_id` -> the world also reads and the editor writes `player_startup_settings_asset_id` (`World.Load`, `EditorEntityJsonSerializer`).
- Moved: editor panel for the live mode state, unchosen spawn-config migration options, remaining constraints -> gameplay-mode-design-notes.md.
- History removed: "Constats", "Critique de l'actuel GameMode", implementation steps 0-6, "decisions not to take", test plan (decisions are in ADR-0024).

## world-execution-policy.md

- Corrected: `EditorLivePreview` "is EditorPreview except UpdatePhysicsEngine" -> `UpdatePhysicsEngine` is false in both (`GameplayExecutionPolicy.cs`).
- Corrected: "skeletal animation not covered" -> `SkinnedMeshComponent` also gates `AnimationFinished`/`AnimationLooped` on `RaiseGameplayNotifications` (not `AnimationEventTriggered`).
- Corrected: "fixed 1/60, one per call" -> `FixedTimeStep` default 1/60, `MaxSubSteps` default 1 (`PhysicsEngineSettings`, `BepuPhysicsEngine.Update`).
- History removed: "now", "new boolean".

## character-controller-features.md

- Corrected: required `CapsuleCollisionComponent` -> `CollisionComponent` with a Box or Capsule fixture (`ValidateDependencies`, `TryFindCharacterFixture`).
- Corrected: `IPhysicsWorldContext`/`PhysicsWorldContext` -> `IPhysicsWorld` (`World.PhysicsWorld`); sweeps exist (`ShapeSweep`, `ShapeSweepPenetrating`).
- Corrected: `Teleport` "forces a physics resync" -> sets root position then `Stop()`.
- Corrected: settings table lacked `WalkabilityMask`, `MaxFallSpeed`, defaults and JSON keys; commands lacked `SetVerticalVelocity`, `SetExternalVerticalDisplacement`, `IsVerticalOwnedExternally`, snapshots (`CharacterControllerSettings.cs`, `CharacterControllerComponent.cs`).
- Added: the controller is updated by `CharacterMotionSystem` (`IWorldSystemDrivenComponent`, `Entity.Update`).
- Moved: remaining exclusions, depenetration, debug draw, 2D/rigid-body controllers -> character-controller-features-design-notes.md.
- History removed: "Critique du brouillon", implementation order, acceptance criteria, E3.c prerequisites 1-3 with stale line numbers (behaviour kept: footprint, field, skin shrink, ADR-0045/0047 text).

## navigation-engine-features.md

- Corrected: proposed `NavigationSystem` does not exist (`CharacterMotionSystem` updates agents); `NavigationAgentComponent` exists; the grid lies in the X/Z plane (`NavigationGrid2D.GetWorldPosition`).
- Confirmed: TileMap `navigation.*` properties, `GridPathfinder2D`, legacy `PathPlanner` defects (source = target at `PathPlanner.cs` lines 158 and 194, `NodesToPositions` uses `GetNode(i)`, `ClosestNodeToPosition` returns the local index), `PathManager` `DateTime.Today.Ticks`.
- Moved: sections 1-16 of the old text (engine panorama, V1 proposal, V2, V3, roadmap) verbatim -> navigation-engine-features-design-notes.md with a reading note.
- History removed: section 0 audit, the 84-test run result, the renderer analysis (remarks on Renderer2DComponent / Line3dRendererComponent, not re-verified, dropped as audit narrative).

## dialogue-choices-and-bitmap-fonts.md

- Corrected: lifecycle order -> `SelectChoice` sets state `Open` and clears `Choices` before raising `ChoiceSelected` (`DialogueService.SelectChoice`).
- Confirmed: `AddStaticFont` (MGUI submodule), `DialogueScreen` constructors, `DialogueScreenAsset`.
- History removed: "E12.a" title, "added", "gains" wording.

## world-message-bus-migration-notes.md

- Corrected: `MessageManagerRouter` "legacy, obsolete" -> the type no longer exists in the code; `PathPlanner` falls back to a direct `HandleMessage` without a world.
- Corrected: "FSM component implementing IMessageable" -> only `FiniteStateMachine<T>` and `Goal<T>` implement it; no engine component wraps an FSM.
- Added: nothing in the engine calls `DispatchDueMessages`; the caller does.
- History removed: dated notes, sample selection (`CasaEngine.AISamples` is not in the repo).

## player-input.md

- Corrected: wiring is in `World.CreateLocalPlayerController`. History removed: "before the facade", "next steps" (done).

## gameplay-possession.md

- Corrected: `InitializePlayerControllers` returns early when `DefaultPawnAssetId` is empty; the controller class can come from `PlayerControllerClass`; `SpawnEntity<T>(Guid)` = `LoadCopy` + `Clone()` (new `Id` via the `ObjectBase` copy constructor).
- History removed: "breaking changes" section and migration notes (ADR-0027 covers them).

## Decisions without ADR

- Message bus direction (world-scoped `World.MessageBus` instead of a global Buckland dispatcher, simulation-time dispatch, stable deferred queue): no ADR mentions `MessageBus`. Kept in `world-message-bus-migration-notes.md`.
- Dialogue: "the engine carries no Alundra semantics (close mask, Result, control codes); only a generic choice state and a bitmap font registration path": not found in an ADR. Kept in `dialogue-choices-and-bitmap-fonts.md`.

## Index lines

- [gameplay-mode-design-notes.md](gameplay-mode-design-notes.md) — Editor view of the active gameplay mode and unchosen startup-config migration options (design only).
- [character-controller-features-design-notes.md](character-controller-features-design-notes.md) — Character controller features not built: crouch, ladders, prediction, depenetration, debug draw.
- [navigation-engine-features-design-notes.md](navigation-engine-features-design-notes.md) — Navigation panorama and V1/V2/V3 proposals (NavMesh, off-mesh links, crowds); design only.
