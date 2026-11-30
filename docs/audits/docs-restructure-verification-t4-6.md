# Documentation restructure: verification against the code, t4-6

All eleven documents of the section are done. The last three (`coroutines_specifications.md`, `cutscene_commandes_sequentielles_async_coroutine.md`, `yarn_spinner_integration.md`) were rewritten against the code at `caf1c6e8`; their unbuilt design moved to sibling `-design-notes.md` files. Their new body text is English, except `coroutines_specifications.md` (rewritten in French like the original) and the French "Points d'extension" section of the Yarn document.

| Document | Status | Confirmed | Corrected | Moved to design notes | Unverified |
|---|---|---|---|---|---|
| gameplay-mode.md | Partial | yes | yes | yes (gameplay-mode-design-notes.md) | 0 |
| world-execution-policy.md | Implemented | yes | yes | no | 0 |
| character-controller-features.md | Partial | yes | yes | yes (character-controller-features-design-notes.md) | 0 |
| navigation-engine-features.md | Partial | yes | yes | yes (navigation-engine-features-design-notes.md, old text from line 220, verbatim) | 0 |
| coroutines_specifications.md | Partial | yes | yes | yes (coroutines_specifications-design-notes.md) | 0 |
| cutscene_commandes_sequentielles_async_coroutine.md | Partial | yes | yes | yes (cutscene_commandes_sequentielles_async_coroutine-design-notes.md) | 0 |
| yarn_spinner_integration.md | Partial | yes | yes | yes (yarn_spinner_integration-design-notes.md) | 1 |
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

## coroutines_specifications.md

- Corrected: spec "proposed API" -> real API: `ICoroutineManager` also has `StartCoroutine(routine, owner, name)` and `SetCoroutineName`; `CoroutineManager` adds `ManagerId` and `ThrowCoroutineExceptionsInDebug` (`CoroutineManager.cs`, `ICoroutineManager.cs`).
- Corrected: `CoroutineHandle` "Id/IsValid" -> `ManagerId`, `Slot`, `Generation`, `Invalid`, `IsValid` (`CoroutineHandle.cs`); `CoroutineInstance` is `internal`, its fields differ (`WaitingHandle`, `ResumeFrameIndex`, `Fault`, `Name`).
- Corrected: `CoroutineDebugInfo` also has `Handle` and `State` (`Running`, `Waiting`, `Stopped`, `Completed`, `Faulted`); `Id` is the slot; `IsPaused` is true when waiting.
- Corrected: `CoroutineUpdateContext` has a second constructor from `FrameTime`; `WaitForFrames` and `WaitForSeconds` expose `RemainingFrames` and `RemainingTime`; `WaitForSeconds` completes at a remaining time of at most 1e-6.
- Corrected: "Component helpers" -> `EntityComponent.StartCoroutine/StopCoroutine/StopAllCoroutines` are `protected` and the start throws when the component is not on an entity in a world; `Entity` has public equivalents; `Entity.Destroy()`, `World` entity removal (`World.cs`), `EntityComponent.Detach()` and `WorldRuntimeSystems.Clear()` stop coroutines; entity destruction also covers the component tree and child entities.
- Corrected: update order -> `WorldRuntimeSystems.Update` runs the coroutine manager first, then the cutscene play clock, then `CharacterMotion`; `World.Update(float)` builds a `FrameTime` with scale 1.
- Corrected: exception handling and strict mode (`CreateExceptionMessage`; `ThrowCoroutineExceptionsInDebug` rethrows after cleanup); an invalid or foreign handle yield warns (throws in strict mode), a self-wait always throws.
- Confirmed: the validated V1 decisions (world-scoped manager, `FrameTime`, pause by `TimeScale = 0`, ownership, handle generation, single `Update` phase); the test classes listed under "Tests" exist in `CasaEngine.Tests/Scripting/Coroutines/`; `CoroutineDemo` exists.
- Moved: `CoroutineUpdatePhase` and future waits, `CoroutineOwnerPolicy`, V2/V3 wait list, editor window `Debug > Coroutines`, JSON "script" alternative for saved sequences, `ISequenceCommand` layer, pooling options -> coroutines_specifications-design-notes.md (none exists in the code).
- Unverified: none.
- History removed: implementation plan (6 steps), "decisions to validate" list (answered by the validated decisions), minimal architecture sketch and scheduler pseudo-code (replaced by the real behaviour), DO/DON'T lists (the true points kept under "Règles d'usage"), usage examples for dialogue and cutscene.

## cutscene_commandes_sequentielles_async_coroutine.md

- Corrected: "V1 limited to Wait, Sequence, Parallel" and the dated "implemented state" -> 24 actions in `CutsceneActionTypes` (`NavigateTo`, audio, screen, frame, video, world, sprite, `Repeat`, `At`, `ExitOnInput` included), each with its JSON keys from `CutsceneAssetJsonSerializer`.
- Corrected: `MoveTo` is not run by a `CharacterControllerMoveToDriverComponent` any more -> `CharacterMotion.MoveTo` with `CharacterControlMode.Cutscene`, owner = the director, cancelled by `CharacterMotion.CancelOwner` (`CutsceneActionCoroutineFactory.TryStartMoveTo`, `CutsceneDirector.Stop`).
- Corrected: "runtime does not use navigation / NavigateTo to implement" -> `NavigateTo` is built, with its preconditions, states and failure reasons (`TryStartNavigateTo`, `NavigateToCutsceneInstruction`).
- Corrected: "read-only editor, no edition, no timeline" -> the editor edits, previews and has a timeline (`CasaEngine.EditorServices/Cutscenes/`, `CasaEngine.Editor/Controls/Cutscene*Panel.cs`, docs/editor/cutscene-editor.md); removed the "editing is not done: the read-only inspector shows it" sentences of the sprite, repeat, exit and video sections.
- Corrected: director API (`Play`, `Stop`, `IsPlaying`, `GetDebugSnapshot`) -> also `Ended`, `ActionStarted`, `ActionEnded`, `PlayElapsedSeconds/Frames`, `EffectHost` (`ICutsceneEffectHost`), `CutsceneRuntimeState` with `Invalid` and `Failed`; the snapshot has five navigation-action fields.
- Corrected: validator rules -> the real rules for all actions (`CutsceneValidator.cs`); the `.cutscene` asset type is inferred from the extension (`AssetInfo.InferAssetType`).
- Added: `startup_cutscene_asset_id` (`World.StartupCutsceneAssetId`, `StartStartupCutscene`) and the `WorldRuntimeSystems` update order.
- Confirmed (spot-checked against code): the ADR-0129 sections (field types, colour array form and 4-entry saver, zero-frame guard of `Repeat`, `At` semantics, `ExitOnInput` watch arming, failure messages), `PlayVideoSprite` and `StartVideoSprite` behaviour (`TryGetVideoSpriteEntity`, `PlayGeneration`, `Play(hideWhenEnded: true)`), sprite move and tint rules (`StaticSpriteComponent`). The "measured frames" figures and the frame-order paragraph of `ExitOnInput` were not re-measured; they come from tests that exist (`ExitOnInputCutsceneActionTests`, `PlayVideoSpriteCutsceneActionTests`, `StartVideoSpriteCutsceneActionTests`).
- Moved: entity-binding future, `FollowEntity` and out-of-scope list, `CutsceneContext`, authority during a cutscene, character-movement approaches, animation, dialogue, input, camera, wait/async/await, `CutsceneApi`, `CutsceneRunner` with `Task`, parallel with tasks, coroutine vs async, skip and `CompleteImmediately`, state restoration, C# script builder, full example, recommended command lists -> cutscene_commandes_sequentielles_async_coroutine-design-notes.md (none of the named types exists).
- Unverified: none.
- History removed: "Décisions V1 validées" (kept in ADR-0020), "État implémenté au 2026-05-23" with test counts, "Analyse des prérequis V2" (eight prerequisites, now mostly built), "Sample de cutscene : faisabilité" (the demos exist), implementation order (7 steps), final summary.

## yarn_spinner_integration.md

- Corrected: the whole roadmap -> a description of what is built: `YarnDialogueCompiler` (`CasaEngine.Compiler/Dialogue/`), `DialogueAsset` and its JSON keys (`start_node`, `program_base64`, `line_texts`), `DialogueAssetLoader`, `YarnDialogueRunner`, `DialogueService`/`IDialoguePresenter`, `DialogueScreen`.
- Corrected: proposed `YarnDialogueAsset`, `YarnDialogueAssetLoader`, `YarnDialogueImporter`, `YarnDialoguePresenter`, `YarnLineProvider`, `YarnVariableStore`, `YarnCommandDispatcher`, `DialogueContext`, `DialogueStartRequest`, `DialogueValidationResult` -> none exists; the real names are `DialogueAsset`, `DialogueAssetLoader`, `DialogueService` as presenter, `VariableStorage`, `AddCommandHandler`/`RegisterFunction`.
- Corrected: "unhandled command warning logged" -> a `Debug.WriteLine` once per name (`YarnDialogueRunner.OnCommand`), not a `Logs` entry.
- Corrected: "Yarn compilation in the asset pipeline" -> no editor code calls the compiler (rg "yarn" in `CasaEngine.Editor*` and `CasaEngine.EditorServices` finds nothing); only tests call `YarnDialogueCompiler`.
- Added: `OnOptions` is empty in the runner, so options are not presented or selected (limit); the command tokenizer rule (`YarnCommandLine`); `Start` refusal rules; demo `UIOverlayDemo`; tests.
- Confirmed: the "Points d'extension du runner Yarn" section (variable storage, command handlers, functions with compiler declarations, markup, `TryGetLineText` + `YarnLineTextParser`); kept in French. The claim that an undeclared function call inside `<<if>>` compiles is only recorded by ADR-0043 (no test covers it); kept as "l'ADR-0043 note que".
- Moved: modal input (step 6), choices (9), variable save (10), command dispatcher interfaces (12), `StartDialogue` cutscene action (13), localisation (14), save (15), editor tools (16), decisions 2 and 5 (pause gameplay, cutscene vs dialogue first), "what CasaEngine must add" -> yarn_spinner_integration-design-notes.md. Steps 6, 9, 10 and 12 are partly overtaken by the built extension points (noted in the header of the design notes).
- Unverified: the "known French plural defect of Yarn Spinner 3.2.1" (third-party package behaviour, not checkable in this repository); kept in "Limites" prefixed `> **Unverified:**`.
- History removed: preface notes E12.a and E15.a, prerequisites, target architecture tree, steps 0-5, 7, 8, 11 (task list, built), roadmap V1 to V5, "first visual step" definition, decisions 1, 3 and 4 (recorded in ADR-0022), example Yarn file and asset layout, list of consulted sources, final summary.

## Decisions without ADR

- Message bus direction (world-scoped `World.MessageBus` instead of a global Buckland dispatcher, simulation-time dispatch, stable deferred queue): no ADR mentions `MessageBus`. Kept in `world-message-bus-migration-notes.md`.
- Dialogue: "the engine carries no Alundra semantics (close mask, Result, control codes); only a generic choice state and a bitmap font registration path": not found in an ADR. Kept in `dialogue-choices-and-bitmap-fonts.md`.
- Cutscene navigation order: "the first navigation action must be `NavigateTo`, not `FollowEntity`: a fixed destination reuses `NavigationAgentComponent.MoveTo(destination)` without introducing a moving target, periodic repath or a dynamic obstacle policy; `FollowEntity` stays a separate future action that must define when to recompute the path, what to do if the target disappears, and how to tell a voluntary stop, target reached and target unreachable apart." `NavigateTo` exists, no ADR records the choice. Kept in `cutscene_commandes_sequentielles_async_coroutine-design-notes.md`.
- Coroutines: "runtime coroutines are not saved: the state of a saveable sequence belongs to an explicit script system (a list of actions with the current action index and elapsed time), not to the `IEnumerator`" (reasons: compiled iterator state, closures capturing non-serialisable references, code versions, fragile resume). ADR-0021 only mentions the goal "no direct serialization of `IEnumerator`". Kept in `coroutines_specifications.md` ("Sérialisation") and in `coroutines_specifications-design-notes.md`.
- Dialogue architecture: "the narrative runtime must be testable without UI; the dialogue UI is a presentation, not the narrative engine; CasaEngine does not reimplement a dialogue language but wraps Yarn Spinner" (the runner talks to `IDialoguePresenter`). Not found in an ADR. Kept in `yarn_spinner_integration.md` ("Objectif").

## Index lines

- [gameplay-mode-design-notes.md](../engine/gameplay-mode-design-notes.md) — Editor view of the active gameplay mode and unchosen startup-config migration options (design only).
- [character-controller-features-design-notes.md](../engine/character-controller-features-design-notes.md) — Character controller features not built: crouch, ladders, prediction, depenetration, debug draw.
- [navigation-engine-features-design-notes.md](../engine/navigation-engine-features-design-notes.md) — Navigation panorama and V1/V2/V3 proposals (NavMesh, off-mesh links, crowds); design only.
- [coroutines_specifications-design-notes.md](../engine/coroutines_specifications-design-notes.md) — Coroutine features not built: extra update phases, owner policies, more waits, editor window, sequence commands.
- [cutscene_commandes_sequentielles_async_coroutine-design-notes.md](../engine/cutscene_commandes_sequentielles_async_coroutine-design-notes.md) — Cutscene ideas not built: command objects, gameplay commands, async runner, skip, state restoration, bindings; design only.
- [yarn_spinner_integration-design-notes.md](../engine/yarn_spinner_integration-design-notes.md) — Yarn Spinner roadmap not built: options, modal input, variable save, command dispatcher, StartDialogue action, localisation, editor tools.
