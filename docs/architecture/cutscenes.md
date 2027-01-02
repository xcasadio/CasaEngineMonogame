# Cutscenes architecture

> **Status:** Implemented
> **Verified against:** `0d8e0c04b`; the version 2 format, the upgrade of version 1 files and the end step of a driven duration (ADR-0392) against `5a4351c74`; the reading of the action values against `099cc7688`; the random branches and delays (ADR-0544) against `a533e0905`; the paths edited in the editor preview against `2aed80cb9`; smooth and eased paths (ADR-0638) against `be594a370`
> **Verification:** code, build, tests, demo, manual check missing
> **Summary:** How a `.cutscene` asset becomes a play: the action data and their format, the director and its states, the coroutine factory that executes each action, validation and save, role bindings, the integration with coroutines, audio and video, and the line between runtime and editor.
> **Code:** `CasaEngine/Framework/Cutscenes/` (`CutsceneDirector`, `CutsceneActionCoroutineFactory`, `CutsceneActionData` and its subclasses, `CutsceneAsset`, `CutsceneValidator`, `CutsceneRoles`, `CutscenePlayParameters`, `CutsceneInputWatch`, `ICutsceneEffectHost`, `CutsceneDebugSnapshot`, `Serialization/CutsceneAssetJsonSerializer`), `CasaEngine/Framework/Assets/Loaders/CutsceneAssetLoader.cs`, `CasaEngine/Framework/Scene/World/WorldRuntimeSystems.cs`, `CasaEngine/Framework/Scene/World/World.cs`, `CasaEngine/Framework/Scene/Entities/Components/CutsceneBindingComponent.cs`, `CasaEngine.EditorServices/Cutscenes/`, `CasaEngine.Editor/Runtime/CutscenePreviewSession.cs`

The usage is in [../engine/cutscenes.md](../engine/cutscenes.md); the editor tool is in [../editor/cutscene-editor.md](../editor/cutscene-editor.md); the field-level reference of the actions is in [../engine/cutscene_commandes_sequentielles_async_coroutine.md](../engine/cutscene_commandes_sequentielles_async_coroutine.md); the requirements are in the spec [cutscene-actions](../../openspec/specs/cutscene-actions/spec.md). Defects named below come from [the review of the cutscenes system](../audits/retrodoc-review-cutscenes.md).

## Solutions and projects

| Project | Content |
|---|---|
| `CasaEngine` (in `CasaEngine.MonoGame.sln`) | `Framework/Cutscenes/` (about 52 files and `Serialization/`): action data, director, factory, validator, input watch, notifications; `CutsceneAssetLoader`; `CutsceneBindingComponent`; the world side (`WorldRuntimeSystems`, `World`) |
| `CasaEngine.EditorServices` (in `CasaEngine.Editor.MonoGame.sln`) | `Cutscenes/`: the edit session, the edit commands, the save guard, the load-fidelity check, the timeline projection, the preview settings, `CutscenePreviewEffectHost`; and the writing of `CutsceneBindingComponent` in `EditorEntityJsonSerializer` |
| `CasaEngine.Editor` | the panels (`CutsceneAssetInspectorPanel`, `CutsceneTimelinePanel`, `CutsceneDetailsPanel`, `CutsceneOutlinerPanel`), `Controls/Cutscenes/`, `Runtime/CutscenePreviewSession` |
| `CasaEngine.Tests` | `Cutscenes/` and `EditorServices/Cutscenes/` |
| `CasaEngine.Demos` | `CutsceneMoveToDemo`, `CutsceneNavigateToDemo`, `CutsceneRolesDemo`, `CutsceneGesturesDemo`, `CutsceneManualClockDemo` |

`CasaEngine.Editor` references `CasaEngine` and `CasaEngine.EditorServices` (`CasaEngine.Editor.csproj`).

## Runtime and editor boundary

- `CasaEngine/Framework/Cutscenes` has no reference to an editor type (the review searched for `Editor`: no result).
- The runtime gives the editor three hooks: `ICutsceneEffectHost` (the audio and screen services of a play, and a veto on the actions that address the game), the notifications (`ActionStarted`, `ActionEnded`, `EventRaised`, `Ended`) and `CutsceneDebugSnapshot`. `CutscenePreviewEffectHost` in `CasaEngine.EditorServices` implements the host. For the dialogue boxes, the host also answers in place of the player (`GetDialogueReadSeconds`), and `CutscenePreviewDialogues` gives the preview world the view its boxes open on, with the time and the design resolution of that view (`IUIRootDriver`, ADR-0569).
- The runtime only reads the JSON (`CutsceneAssetJsonSerializer.Load`); `CutsceneAssetJsonWriter.Save`, in `CasaEngine.EditorServices/Cutscenes`, writes it ([ADR-0527](../decisions/0527-the-runtime-loads-and-the-editor-saves.md)).
- `CutsceneBindingComponent` is editor data and a runtime component: it lives in `CasaEngine`, is loaded with any world that holds it, and is never read to play anything ([ADR-0313](../decisions/0313-cutscenes-are-previewed-in-demo-worlds-that-bind-their-roles.md)); its saving is in `CasaEngine.EditorServices`. Whether that fits the runtime and editor separation of `AGENTS.md` section 9.9 is open (D11).
- The editor refuses to save what would lose data (`CutsceneSaveGuard`, unknown action types, format errors, load losses), because the writer would otherwise drop it (D10).

## Dependencies

Depends on:

- `CoroutineManager` and its instructions (`WaitForSeconds`, `WaitForFrames`) for execution (see [scripting-and-coroutines.md](scripting-and-coroutines.md)).
- `World`, `Entity`, `SceneComponent` for entity lookup and transforms; `CharacterMotionSystem` (`MoveTo`); `NavigationAgentComponent` (`NavigateTo`); `SkinnedMeshComponent` (`PlayClip`, bone sounds); `StaticSpriteComponent`, `VideoSpriteComponent`, `CameraTrackComponent`.
- `AudioService`, `ScreenEffectService`, `GameManager` (screens, worlds, catalogue lookup), `AssetContentManager` (`LoadCopy`, `Acquire<SoundAsset>`), the input managers (`ExitOnInput`).
- `JsonHelper` and Newtonsoft `JObject` for the format.

Depended on by: `World` (startup cutscene, director member), `WorldRuntimeSystems` (update and clear), the editor projects, the demos and the tests. The graph was not used for this document; the references were read in the sources and found with `rg`.

## Responsibilities

| Type | Duty |
|---|---|
| `CutsceneActionData` and 32 subclasses (`<Name>CutsceneActionData`) | Plain data of one action. `Type` is the JSON discriminator; some carry `FormatErrors` (a dictionary key to message) |
| `UnknownCutsceneActionData` | Holds the unrecognised type name; the validator refuses it |
| `CutsceneActionTypes` | The 32 type names (constants) |
| `CutsceneAsset` | `Version`, `RootAction`, `Roles`, `RolesFormatError`; `Load` calls the serializer, `Validate` the validator |
| `CutsceneAssetJsonSerializer` | `Load`, `CanMigrate`; one `LoadX` per type |
| `CutsceneAssetJsonWriter` (`CasaEngine.EditorServices`) | `Save`; one `SaveAction` branch per type |
| `CutsceneValidator` | Static; walks the tree and returns a `CutsceneValidationResult` (messages with a severity and a path such as `root_action.actions[2]`) |
| `CutsceneDirector` | Plays one asset: play identity (`_playToken`), state, role bindings, parameters, recorded start poses, notifications, debug state |
| `CutsceneActionCoroutineFactory` (internal, static) | `ExecuteAction`: a coroutine per action, with one `switch` over the data types; the waiting instructions of the actions |
| `CutsceneRandomDraws` (internal) | The random draws of one play: branch and seconds, from the seed, the rank of the action and its run |
| `CutsceneInputWatch` | The coroutine armed by `ExitOnInput` |
| `CutsceneRoles`, `CutscenePlayParameters` | The rules for `$name` references and parameter names, and which action reads which field |
| `ICutsceneEffectHost` | Supplies the audio and screen services; vetoes game requests; can answer a line that waits for the player |
| `CutsceneDebugSnapshot` | Read-only copy of the debug state |

## Entry points

- Playing: `CutsceneDirector.Play(asset)`, `Play(asset, roles)`, `Play(asset, roles, parameters)`.
- The world's director: `World.CutsceneDirector` is `RuntimeSystems.CutsceneDirector`, built with the `WorldRuntimeSystems`. Extra directors: `WorldRuntimeSystems.CreateCutsceneDirector()` and `CreateCutsceneDirector(int stepsPerSecond)`, released with `ReleaseCutsceneDirector`.
- Startup: `World.Load` only reads `StartupCutsceneAssetId` (key `startup_cutscene_asset_id`). `World.BeginPlay`, called by `GameManager` once it has loaded the content of a new current world, ends with `StartStartupCutscene`, which loads the asset with `AssetContentManager.LoadCopy<CutsceneAsset>` and calls `Play`. `BeginPlay` returns at once under a `GameplayExecutionPolicy` whose `RunBeginPlay` is false (`EditorPreview`, `EditorLivePreview`; `Runtime` and `EditorSimulation` run it), and it raises the first exception of an `OnBeginPlay` callback before `StartStartupCutscene`, so the cutscene is not started then.
- Loading: `AssetLoaderRegistry` registers `CutsceneAssetLoader` for `CutsceneAsset`; it reads the file extension `.cutscene`.
- `ExitOnInput`: `GameManager.FindCutsceneAsset` finds the next cutscene, and the watch calls `Play` on it.

## Lifecycles

```mermaid
stateDiagram-v2
    [*] --> Idle
    Idle --> Invalid: Play, validation error
    Idle --> Playing: Play, valid
    Playing --> Completed: root action ended
    Playing --> Failed: an action failed
    Playing --> Stopped: Stop, replacing Play, World.Clear
    Failed --> Failed: Stop keeps Failed
    Completed --> Playing: Play
    Stopped --> Playing: Play
    Invalid --> Playing: Play
```

The state is `CutsceneRuntimeState`. Details by step:

1. **`PlayCore`.** A null asset throws; a released director throws `InvalidOperationException`. A play in progress, or a failed play whose `Ended` is still owed, is stopped first; if an `Ended` handler started a newer play meanwhile, that play stands and this call returns. Then `_playToken` is incremented, the play clock is zeroed, role bindings, parameters and poses are cleared and the caller's dictionaries are copied (ordinal comparison). `asset.Validate()` runs, then `ReportUnboundRoles`, `ReportMissingParameters` and, for a game-driven director, `ReportWorldTimeActions`, which add errors to the same result.
2. **Invalid.** If the result has an error, bindings are cleared, the state is `Invalid`, no coroutine starts and `Ended` is not raised.
3. **Valid.** `RecordRolePoses` stores the local position and orientation of the root component of each bound entity. The state is `Playing`, and `RunAsset` starts with `StartCoroutineOnNextUpdate`, owner = the director, name `Cutscene:<asset name>`.
4. **`RunAsset`.** It yields the root action coroutine. When it returns, a stale token ends it silently; otherwise `Playing` becomes `Completed`, a `Failed` play stops what it still owns, and `RaiseEnded` runs.
5. **`RaiseEnded`.** Once per play (`_endRaised`): stops the input watch, clears bindings, parameters and poses, then calls the `Ended` handlers inside a try. A handler exception is logged with its context and rethrown only if `CoroutineManager.ThrowCoroutineExceptionsInDebug` is set.
6. **`Stop`.** `StopOwnedWork` stops every coroutine owned by the director, cancels the motion requests made for it and the active navigation agents; the state becomes `Stopped` unless the play had failed; `RaiseEnded`.
7. **Failure.** An action calls `FailPlay` (logs `Cutscene action failed: <reason>`, then `MarkRuntimeFailure`); `NavigateTo` does the same. `MarkRuntimeFailure` ignores a stale token. The coroutines go on, so that a `Parallel` waits for its earlier branches, but the play clock stops, signals are refused and the director no longer poses the camera tracks it drives: an action that waits for one of these must check `IsPlayAborted` after each wait, or the play never raises `Ended`.
8. **Extra directors** are created and released through `WorldRuntimeSystems`, which keeps them in a list (`_extraCutsceneDirectors`) and walks it by index up to the count read at the start of a pass; `Release` stops the director at once and removes it from the list at once when no pass is running; during a pass (`_walkDepth` above 0) the removal is left for the end of the outermost pass.

## Update and render order

The cutscene system draws nothing itself. Its order is the order of `WorldRuntimeSystems.Update`, called from `World.Update` before the entity loop:

1. Each extra director records `PreUpdateToken`.
2. `CoroutineManager.Update`: every action coroutine of the world's director and of the extra directors on the world clock runs.
3. `CutsceneDirector.AdvancePlayClock`, then the same for each extra director that is not on a game-driven clock.
4. `CharacterMotion.Update` (after the coroutines, so a `MoveTo` requested during the update takes effect in it).

The clock advances after the coroutine update, so the first step of a play sees `PlayElapsedSeconds` = 0 and `PlayElapsedFrames` = 0. It advances only when the play running now is the one running before the update and is still `Playing`.

A game-driven director is outside that order: `Step()` runs its own `CoroutineManager` (created with `RunsStartedCoroutinesInSameUpdate`) once with a delta of 1 / `StepsPerSecond`, then advances the clock, and `PlayElapsedSeconds` is the step count over the rate, never accumulated. Sprite moves and tints, clips, videos and camera tracks advance later, in the update of their component (the entity loop of the same `World.Update`). The order of the draw is that of the components involved, not of the cutscene.

## Data flows

```mermaid
flowchart LR
    F[.cutscene file] -->|CutsceneAssetLoader| A[CutsceneAsset]
    A -->|Serializer.Load| T[CutsceneActionData tree]
    T -->|Validate| V[CutsceneValidationResult]
    G[Game code] -->|Play asset, roles, parameters| D[CutsceneDirector]
    V --> D
    D -->|StartCoroutineOnNextUpdate| C[ExecuteAction coroutines]
    C -->|world services| W[Entities, audio, screen, game]
    D -->|notifications| H[Handlers]
```

- **Load.** `CutsceneAssetLoader.LoadAsset` parses the file with `JsonHelper.ParseObject` and calls `CutsceneAsset.Load`, which calls `CutsceneAssetJsonSerializer.Load`. Any exception is logged with the file name and the loader returns null; `AssetContentManager` turns null into an `InvalidOperationException`.
- **Interpretation.** `ExecuteAction` raises `ActionStarted`, runs the `switch` for the action, and raises `ActionEnded` at the end of the switch (not for a failing action, nor for a stopped, failed or replaced play).
- **Containers.** `Sequence` yields each child's `ExecuteAction` enumerator and checks `IsPlayAborted` after each. `At` is a `WaitFor` then the same loop. `Wait` is the same `WaitFor`: delays are written with `At` and `Wait` holds an end ([ADR-0542](../decisions/0542-cutscene-delays-are-written-with-at.md), [Writing delays](../engine/cutscenes.md#writing-delays)). `Parallel` starts each child as a coroutine of the director (name `Cutscene.Parallel[i]`) and waits for the handles in order. `Repeat` drives each child by hand, to see whether a frame passed, and fails an endless lap with none. `RandomChoice` draws the index of a child, then yields it like a `Sequence` of one action.
- **Random draws ([ADR-0544](../decisions/0544-cutscenes-draw-branches-and-delays-from-the-seed-of-the-play.md)).** `PlayCore` sets `PlayRandomSeed` and builds a `CutsceneRandomDraws` when the tree holds an action that draws or a `PlayEffect`: a rank and a run counter per such action, the `PlayEffect` actions being ranked apart. `TryDrawBranch`, `TryDrawSeconds` and `TryDrawEffectSeed` ask it for the next value, computed by `SeededDraw` (`CasaEngine/Core/Randomization/`, shared with the screen transitions) without any generator state. They refuse a stale play token, so an `ActionStarted` handler that plays the cutscene again does not take a draw of the new play. The editor reads the first draws of a seed with `FirstBranch` and `FirstSeconds`, which count nothing.
- **Roles.** `CutsceneRoles.IsRoleReference` tests the `$` prefix; the factory resolves the name through `CutsceneDirector.GetBoundEntity` when the action starts and checks, by reference, that the entity is still in the world. The ten actions that had an `entity` field, the gestures, `toward` and `PlaySound` accept a role.
- **Events.** `Event` calls `RaiseEvent`, which builds a `CutsceneEventNotification` (name, payload, action, play clock) and calls `EventRaised` if the play is not aborted.

## Editing paths in the editor preview

All of it is editor code ([ADR-0638](../decisions/0638-cutscene-paths-are-edited-in-the-preview-and-can-be-smooth.md)); the runtime gains `CutscenePath`, the computation of a path of timed points. A `FollowPath` with a `shape`, an `ease` or a turn time is played through it, and the editor draws its lines with the same class, so that the curve shown is the curve played; a path without those fields keeps its linear computation.

- The preview view has its own handle source, `CutsceneViewportHandles`, on the contracts of the viewport handles (`IViewportHandleContent`, `IViewportHandleSource`); the World Viewport keeps its own.
- A content (`FollowPathHandleContent`, `AnimateTransformHandleContent`) moves a draft during a drag and writes the action on release, as one history entry of the document.
- `CutscenePreviewSession.StartPoses` records the pose of the entity of a movement action from `ActionStarted`, which the director raises before the action writes anything. The poses are forgotten with the measured durations when the document changes, and with the preview world.

## Memory and ownership

- The director owns its dictionaries (`_roleBindings`, `_playParameters`, `_rolePoses`), kept and cleared, not recreated, and `_activeNavigationAgents`. The caller's dictionaries are copied.
- The asset is given by the caller. The world loads the startup asset as a copy (`LoadCopy`) that the play owns ([ADR-0037](../decisions/0037-counted-handles-replace-load-and-categories.md)). `PlaySound` and `PlayMusic` acquire the `SoundAsset` handle inside `WithSoundAsset`, for the duration of the call only.
- Coroutines are owned by the director (owner object); `StopAllCoroutines(this)` ends them. `IsOwnerInactive` never suspends a coroutine whose owner is a director.
- The play clock and states are plain fields. `GetDebugSnapshot` returns a copy: an array of messages (or an empty array) and a new list of coroutine infos.
- State that outlives a play on purpose: a sprite move or tint and a video started by `StartVideoSprite` live on their component; a clip started by `PlayClip` keeps playing on its mesh.

## Threading

No threading found in `CasaEngine/Framework/Cutscenes`: no `Task`, `lock`, `Thread` or async code. The director, the factory and the coroutines run on the game thread, inside the world update (`Step()` on the thread that calls it).

## Events

| Event | Declared on | Raised by |
|---|---|---|
| `Ended` (`EventHandler<CutsceneEndedEventArgs>`) | `CutsceneDirector` | `RaiseEnded`: `Completed`, `Failed` or `Stopped`, at most once per started play |
| `ActionStarted`, `ActionEnded` (`CutsceneActionNotificationHandler`, `in` struct) | `CutsceneDirector` | `ExecuteAction` through `RaiseActionStarted` and `RaiseActionEnded` |
| `EventRaised` (`CutsceneEventHandler`, `in` struct) | `CutsceneDirector` | the `Event` action |

Subscribers in this repository: the demos (`CutsceneGesturesDemo`, `CutsceneManualClockDemo`, `CutsceneRolesDemo`), the editor preview (`CutscenePreviewSession`: `Ended`, `ActionStarted`, `ActionEnded`, not `EventRaised`) and the tests. Every raise is guarded by the play token and the state, and every handler exception is logged, not propagated, unless the debug flag is set. A handler may call `Stop` or `Play`.

## Serialization

- Keys written by `Save`: `id`, `name`, `type` (`CutsceneAsset`), `version`, `schema_version`, `roles` (only if non-empty), `root_action`; each action writes `type` and its own keys (snake_case).
- Read: the version (`version`, else `schema_version`, else 1; `CutsceneAssetUpgrader.ReadVersion`) must satisfy `CanMigrate` (`> 0` and `<= CurrentVersion`, which is 2) or `Load` throws `InvalidOperationException`. A version 1 file is upgraded to version 2 JSON before it is read (`CutsceneAssetUpgrader.Upgrade`, a deep copy): its frame actions become actions in seconds, and the asset keeps `UpgradedFrom` and the `UpgradeReport` ([ADR-0392](../decisions/0392-cutscene-durations-are-seconds-and-version-1-files-are-upgraded.md)). `roles` must be a list of strings, otherwise `RolesFormatError` is set for the validator. `root_action` that is not an object reads as absent (D4).
- **One reading style.** Every action reads its values through `ReadString`, `ReadNumber`, `ReadInteger`, `ReadBoolean`, `ReadByte`, `ReadAssetId`, `ReadEnum`, `ReadColor` and `ReadVector3`, which keep a message in the action's `FormatErrors` by key and keep the default value; the validator turns each into an error with the action path.
- An unknown `type` becomes `UnknownCutsceneActionData`; `SaveAction` has no branch for it and writes only the `type` (D10).
- `Save` is the only writer; the editor reaches it through `EditorAssetWriterService.SaveAsset` and `EditorAssetJsonSerializer.TrySerialize`, after the check of `CutsceneSaveGuard` that the inspector panel makes (`CutsceneEditSession` does not call it).
- Version 2 removed the frame actions (`WaitFrames`, `FadeScreenFrames`; [ADR-0392](../decisions/0392-cutscene-durations-are-seconds-and-version-1-files-are-upgraded.md)); otherwise new actions and keys were added without a version bump, so an engine without an action reads it as an unknown type and the validator refuses the cutscene (see the reference page and the ADR). The requirements are in the [spec](../../openspec/specs/cutscene-actions/spec.md).

## Asset pipeline

- The extension `.cutscene` maps to the asset type `cutscene` in the catalogue; the loader is registered in `AssetLoaderRegistry`.
- Games and the world get cutscene assets by id: the world through `StartupCutsceneAssetId`, `ExitOnInput` through `GameManager.FindCutsceneAsset` (name or id, case-insensitive type check) then `LoadCopy`.
- `ShowSprite` checks the catalogue type of its sprite (`"sprite"`) before loading; `OpenScreen`, `PlayVideo`, `ChangeWorld` and `ExitOnInput` check their targets through `GameManager` and fail the play when they are not registered.
- Editor side: `CasaEngine.Editor` opens the `.cutscene` from the content browser and saves through `EditorAssetWriterService.SaveAsset` after the save guard (`CutsceneAssetInspectorPanel`).
- Editor preview controls: `CutsceneTimelinePanel` implements `ITimelineTransport` for the shared playback bar ([timeline-playback.md](../editor/timeline-playback.md), ADR-0550) and forwards to `CutsceneAssetInspectorPanel`, which owns the preview, its speed and its loop. The document starts a looping play again from its `Update` when it completes while playing, so the loop and the `--cutscene-preview-*` options work with the timeline closed.

## Errors

- **Data errors:** validation messages with a path; unbound roles and missing parameters added by `Play`; all make the play `Invalid`, with no `Ended`.
- **Load errors:** an exception from the serializer is logged by the loader; null then becomes an exception in `AssetContentManager.LoadNew`. A startup cutscene that cannot be loaded throws an `InvalidOperationException` from `World.BeginPlay` (raised by `StartStartupCutscene`); an invalid one is logged and not played.
- **Run errors:** `FailPlay` logs and fails the play; `ExecuteAction` has a `default` branch that throws `InvalidOperationException("Unsupported cutscene action data type")`, which the validator prevents from being reached.
- **API misuse:** null arguments throw `ArgumentNullException`; a non-positive rate throws `ArgumentOutOfRangeException`; `Step` misuse and a played released director throw `InvalidOperationException`; releasing a wrong director throws `ArgumentException`.
- **Handlers:** exceptions are logged with the asset name; rethrown in debug mode only.
- Sound failures do not fail a play (D8); `ExitOnInput` converts only `InvalidOperationException` (D9).

## Extension points

- **A new action:** a `<Name>CutsceneActionData` class, a constant in `CutsceneActionTypes`, a branch in `CutsceneAssetJsonSerializer.LoadAction` and in `CutsceneAssetJsonWriter.SaveAction`, its place in the reference cutscene of `CutsceneJsonWriterTests`, validator rules, a `case` in `ExecuteAction`, and the editor catalogue (`CutsceneActionCatalog`, not read for this document). Three methods repeat the list of container types (`ReportMissingParameters`, `ReportWorldTimeActions`, `CutsceneLoadFidelity.GetChildren`): a new container must be added to each (X1, see the duplicates below).
- **Effect host:** implement `ICutsceneEffectHost` and set `CutsceneDirector.EffectHost`.
- **Game-driven clock:** `CreateCutsceneDirector(int)` and `Step()`.
- **`GetWorldTimeReason`:** one `switch` that lists the actions a game-driven director refuses.
- No registry or plug-in mechanism for action types was found: the `switch` statements are the extension points.

## Performance constraints

- The factory runs inside the coroutine update, which is inside `World.Update`. `AGENTS.md` section 9.3 applies. Waits of the world's director allocate a `WaitForSeconds` or `WaitForFrames` instance per wait, and each action makes a new enumerator.
- A draw allocates nothing; the counters of the draws are allocated once per play, and only for a cutscene that draws.
- Known allocations in that path (D5): `Repeat` allocates a `Stack<IEnumerator>` for each child of each lap; `Parallel` allocates a `List<CoroutineHandle>` and a formatted name for each branch each time it starts; the sound actions create a closure in `WithSoundAsset`.
- `Step()` of a game-driven director is documented as allocation-free; `CutsceneInputWatch.Run` is documented as non-allocating per step. Not measured.
- `GetDebugSnapshot` allocates; it is a diagnostic call.
- The editor preview formats a time string about ten times a second (D12).

## Patterns in use

- **Data and executor separation.** Plain data classes (`*CutsceneActionData`) executed by one static factory with a `switch`.
- **Coroutine per action,** composed by yielding enumerators (`Sequence`, `At`) or handles (`Parallel`), with a play token that makes a stale coroutine harmless.
- **Facade.** `CutsceneDirector` is the one entry point; `World` and `WorldRuntimeSystems` own and update it.
- **Host interface** (`ICutsceneEffectHost`) on a real boundary: editor preview versus game.
- **Format errors by key** to keep a malformed optional value until validation.

Duplicates found by the review, stated as facts:

- The list of the children of a container is written twice (X1): `CutsceneValidator.GetChildren`, which the runtime uses (`CutsceneDirector` included), and `CutsceneLoadFidelity.GetChildren` in the editor tooling.
- The "catalogued as this asset type" test exists twice (X2): in `ShowSprite` and in `GameManager.IsCataloguedAs`.
- `FaceEntity`, `MoveRelative`, `MoveBy`, `RestoreTransform` and `AnimateTransform` repeat one interpolation loop (X3).
- `MoveToCutsceneActionData` and `NavigateToCutsceneActionData` have the same four properties, and their reading, writing and validation are copied (X4).
- `Wait` and `WaitFrames` differed on purpose (C1), and the review left `FadeScreen` and `FadeScreenFrames` (C2) open as a duplicate candidate; [ADR-0392](../decisions/0392-cutscene-durations-are-seconds-and-version-1-files-are-upgraded.md) removed both frame actions, and a version 1 `FadeScreenFrames` becomes the explicit `FadeScreen` in seconds. The colour-only and the explicit forms of `FadeScreen` still differ in the reading of `blend_mode` (D1).

## Held sounds

`CutsceneDirector` keeps the voices that a `PlaySound` with a `name` starts in a `CutsceneHeldSounds`, a list it reuses: the voice, the `AudioService` that started it (the one of the effect host may change between two steps), the name and the entity. The owner of the voice stays the world. All the stops go through one method, which applies the 10 ms fade.

- `RefreshHeldSounds` forgets the voices that ended, stops the ones whose entity left the world, then gives the pause of the moment. The world calls it at the end of its update (`WorldRuntimeSystems.PoseCameraShots`), and `Step` at its end on a game-driven clock.
- The pause is a state computed again each time, never a reaction to a change: the world sleeps, or the play is on the clock of the world and the time scale of the last update was 0. `World.Sleep` has it applied at once, since a sleeping world is not updated.
- `RaiseEnded` stops what is left. The decision is [ADR-0419](../decisions/0419-cutscenes-hold-named-sounds-and-resident-sounds-loop-a-region.md).

## Dialogue boxes

`CutsceneDialogueBoxes` keeps, by name, the boxes a play opened in `World.DialogueBoxes`. The world owns the boxes; the play only knows which ones are its own, by reference, so a box that the game closed and opened again is not taken for one of the play.

- `ShowDialogue` waits with one instruction, checked at each coroutine update of its director: the player continued (`DialogueScreen.ContinueRequested`), the delay of the host is over, or the box no longer shows the line. It holds no reference to the interface time, so it is the same on both clocks.
- The box stops taking keys in the handler of the press and not at the next check: a second press goes to another box or to the game.
- `RaiseEnded` closes what is left, after everything else and before the `Ended` handlers: a handler of a box that closes may start the next play.
- `CutsceneDialogueLines` finds and parses the line, for the play and for the editor. The decision is [ADR-0569](../decisions/0569-dialogue-boxes-can-be-placed-live-together-and-show-live-values.md).

## Related ADRs

- [ADR-0020](../decisions/0020-cutscenes-v1-on-the-world-coroutine-manager.md): cutscenes v1 on the world coroutine manager.
- [ADR-0037](../decisions/0037-counted-handles-replace-load-and-categories.md): counted asset handles.
- [ADR-0088](../decisions/0088-a-world-starts-a-cutscene-and-cutscenes-count-frames.md): the startup cutscene and the frame-counted actions.
- [ADR-0129](../decisions/0129-cutscene-actions-drive-named-sprite-entities-over-time.md): sprite actions.
- [ADR-0134](../decisions/0134-cutscene-assets-are-edited-in-the-editor-on-their-action-tree.md): editing on the action tree and the save guard.
- [ADR-0302](../decisions/0302-cutscenes-take-roles-run-concurrently-and-raise-events.md): roles, extra directors, events.
- [ADR-0303](../decisions/0303-cutscenes-drive-entity-gestures.md): entity gestures and play parameters.
- [ADR-0304](../decisions/0304-cutscene-directors-may-run-on-a-clock-the-game-advances.md) and [ADR-0306](../decisions/0306-parallel-branches-start-on-the-step-of-a-game-driven-clock.md): the game-driven clock.
- [ADR-0313](../decisions/0313-cutscenes-are-previewed-in-demo-worlds-that-bind-their-roles.md): the binding component and demo worlds.
