# Play in the editor architecture

> **Status:** Implemented
> **Verified against:** `93c158860`
> **Verification:** code, build, tests, editor, manual check missing
> **Summary:** How a play session is built: the state machine, the controller that copies the edit world, puts it to sleep and reinstalls it, the engine calls it relies on, the viewport camera relay, the suspended history, the lifecycle and the failure cases.
> **Code:** `CasaEngine.Editor/PlayMode/EditorPlaySessionController.cs`, `CasaEngine.EditorServices/PlayMode/` (`EditorPlayModeService`, `IEditorPlaySessionController`, `EditorPlayModeState`, `EditorPlayModeStateChangedEventArgs`, `EditorWorldPlaySnapshot`, `EditorWorldSleepService`), `CasaEngine.Editor/GameEditor.cs`, `CasaEngine.Editor/Controls/WorldViewportPanel.cs`, `CasaEngine/Framework/Application/GameManager.cs` (`RestoreWorld`, `SetWorldToLoad`, `TimeScale`), `CasaEngine/Framework/Scene/World/World.cs` (`Sleep`, `Wake`)

The usage is in [the editor guide](../editor/play-in-editor.md). The review of this system is [retrodoc-review-play-in-editor-guide.md](../audits/retrodoc-review-play-in-editor-guide.md); its defects are written in the rubric that describes the behaviour.

## Solutions and projects

Both solutions are involved. `CasaEngine.Editor.MonoGame.sln` holds the editor side; `CasaEngine.MonoGame.sln` holds the engine.

| Project | What it holds for Play |
| --- | --- |
| `CasaEngine.EditorServices` | `PlayMode/`: the state machine (`EditorPlayModeService`), the controller interface (`IEditorPlaySessionController`), the world copy (`EditorWorldPlaySnapshot`) and the sleep and close helpers (`EditorWorldSleepService`). No UI type. |
| `CasaEngine.Editor` | `PlayMode/EditorPlaySessionController.cs` (the implementation of the interface, `internal`), the orchestration in `GameEditor`, the viewport in `Controls/WorldViewportPanel.cs`, the history in `History/EditorHistoryService.cs`, the remote commands in `Remote/`. |
| `CasaEngine` | `GameManager` (`SetWorldToLoad`, `RestoreWorld`, `TimeScale`), `World.Sleep` and `World.Wake`, `GameplayExecutionPolicies.EditorPreview` and `EditorSimulation`. |
| `CasaEngine.Tests` | `Editor/EditorPlaySessionControllerTests.cs`, `EditorServices/EditorPlayModeServiceTests.cs`, `EditorWorldPlaySnapshotTests.cs`, `EditorWorldSleepServiceTests.cs`. |

## Runtime and editor boundary

The engine knows nothing of Play as a session. It offers a world that can be installed fully loaded (`GameManager.RestoreWorld`), a sleeping state of a world, a time scale and two execution policies. The session is an editor object: `EditorPlaySessionController` is `internal` to `CasaEngine.Editor`, and the state machine in `CasaEngine.EditorServices` reaches it only through `IEditorPlaySessionController`.

`World.Sleep`, `World.Wake`, `World.IsAsleep` and `World.Clear` are public (the first three since [ADR-0293](../decisions/0293-a-world-can-sleep-while-another-plays-and-resume.md) (D2, "Sleeping is public"; first introduced by [ADR-0259](../decisions/0259-the-edit-world-sleeps-during-play.md))), so `CasaEngine.Editor` can call them without a service. `EditorWorldSleepService` stays the call point of the editor and groups `CloseWorlds`. D12: the class summary of `EditorWorldSleepService` still says that the engine keeps the sleeping state and the clearing sequence internal and that the service reaches it through `InternalsVisibleTo`, which no longer matches `World` ([review](../audits/retrodoc-review-play-in-editor-guide.md)). `GameManager.RestoreWorld` is public and lives in the runtime although its documentation says it serves the editor ([ADR-0018](../decisions/0018-play-in-editor-session-model.md), additive API).

## Dependencies

```mermaid
flowchart LR
  GE[GameEditor] --> PMS[EditorPlayModeService]
  PMS --> IC[IEditorPlaySessionController]
  IC -. implemented by .-> C[EditorPlaySessionController]
  C --> SNAP[EditorWorldPlaySnapshot]
  C --> SLEEP[EditorWorldSleepService]
  C --> GM[GameManager]
  SNAP --> SER[EditorEntityJsonSerializer.SaveWorld]
  GE --> VP[WorldViewportPanel]
  GE --> HIST[EditorHistoryService]
```

`GameEditor` owns the service and the controller and wires them (`PlayModeService` property). The controller takes a `Func<CasaEngineGame>`, so it reads the hosted runtime at each call. The graph above is read from the code; CodeGraph was not queried.

## Responsibilities

| Type | Duty |
| --- | --- |
| `EditorPlayModeState` | `Editing`, `Starting`, `Playing`, `Paused`, `Stopping`. |
| `EditorPlayModeService` | Decides which transition is allowed. A refused transition returns `false` and throws nothing. Raises `StateChanged`. |
| `IEditorPlaySessionController` | `StartSession`, `StopSession`, `SetPaused`. |
| `EditorPlaySessionController` | The work: copy, sleep, policy, install, stop, wake, restore, pause. Holds the edit world and the play world. |
| `EditorWorldPlaySnapshot` | `Capture` (world to `JObject` through `EditorEntityJsonSerializer.SaveWorld`) and `CreatePlayWorld` (a new `World` built with `Load`). |
| `EditorWorldSleepService` | `Sleep`, `Wake`, and `CloseWorlds` for the close of the editor. |
| `GameEditor` | Subscribes to the controller events, suspends the history, enters and leaves the viewport Play mode, rebuilds scripts, fail-stops. |
| `WorldViewportPanel` | `EnterPlayMode`, `BindPlayWorldCamera`, `ExitPlayMode`, the orange border, the toolbar toggles. |
| `EditorHistoryService` | `IsSuspended`, `RefuseWhileSuspended`, `Undo` and `Redo`. |

## Entry points

- `GameEditor.StartPlayMode`, `StopPlayMode` and `TogglePlayModePause`, called by the viewport toolbar events (`PlayRequested`, `StopRequested`, `PauseToggleRequested`), by `F5` and `Shift+F5` in `GameEditor.Update`, by the remote host (`GameEditor.Remote.cs`, `StartPlay` and `StopPlay`), and by the `--play-smoke` phases.
- `EditorPlayModeService.TryStartPlay`, `TryStopPlay`, `TryPause`, `TryResume`, `TogglePlayStop`, `TogglePause`.
- The service and the controller are created on first use, in the `PlayModeService` property of `GameEditor`.

## Lifecycles

### State machine

`Editing -> Starting -> Playing <-> Paused -> Stopping -> Editing`. `TryStartPlay` sets `Starting`, calls `StartSession`, then `Playing`, or back to `Editing` when it returns `false` or throws (the exception is rethrown). `TryStopPlay` accepts `Playing` and `Paused`, sets `Stopping`, calls `StopSession`, and sets `Editing` in a `finally`, even when the teardown throws, so the editor is never stuck in `Stopping`.

### Start

`StartSession`:

1. Reads the current world of `GameManager`; with none, logs a warning and returns `false`.
2. Keeps it as the edit world and builds the play world with `EditorWorldPlaySnapshot.CreatePlayWorld(editWorld)` (same `FileName`). The entities of the play world are created later, when the runtime loads it.
3. `EditorWorldSleepService.Sleep(editWorld)`: before the play world takes its place, so only one world has an active listener.
4. Sets `ExecutionPolicy` to `EditorSimulation`, `TimeScale` to 1, and `SetWorldToLoad(playWorld)`.
5. Logs `Play mode started on world '<name>'.` and raises `SessionStarted`.

`GameEditor.OnPlaySessionStarted` handles the event: stops a camera look-through, sets `IsSuspended` on the history, calls `WorldViewportPanel.EnterPlayMode` (saves the editor camera state, assigns player 1 and the keyboard focus to the view, sets the view active, orange border), and subscribes `OnPlayWorldLoaded` to `GameManager.WorldLoaded`. The play world loads in the next `GameManager.UpdateWorld`; `WorldLoaded` fires, the handler unsubscribes itself and calls `BindPlayWorldCamera`.

### Stop

`StopSession` stops every sound except the `Editor` bus and clears the play world (`try`). In a `finally` it sets `TimeScale` to 1 and the policy to `EditorPreview`; then, in a nested `try/finally`, wakes the edit world and calls `GameManager.RestoreWorld(editWorld)`. It forgets both worlds, logs `Play mode stopped, edit world restored.` and raises `SessionStopped`. `OnPlaySessionStopped` removes the history suspension and the `WorldLoaded` subscription, and calls `ExitPlayMode`, which releases player 1, gives the view its editor camera, restores the saved camera controller state and resets the camera input.

`RestoreWorld` clears the pending load, installs the world and raises the world change; it does not run `LoadContent` or `BeginPlay` and does not clear the world it replaces (the caller owns it, [ADR-0253](../decisions/0253-the-engine-clears-the-current-world-when-the-game-closes.md)). It does not restore the virtual resolution nor rebuild the views (D11): the resolution stays the one of the last world loaded, and a window size changed during Play reaches the cameras of the edit world only for the view camera, which `ExitPlayMode` resizes. [ADR-0293](../decisions/0293-a-world-can-sleep-while-another-plays-and-resume.md) states that Editor Play and Stop are unchanged by `ResumeWorld`.

### Pause

`SetPaused(true)` sets `TimeScale` to 0 and calls `PauseAllExceptBus(Editor)`; `SetPaused(false)` sets 1 and `ResumeAllExceptBus(Editor)`. `UpdateWorld` still increments the frame index and calls `CurrentWorld.Update` with a zero scaled step, so what advances during Pause is decided by what reads scaled or unscaled time: physics stops, coroutines that yield `null` advance by frame index, and the view UI, the world UI, the screen effects and the audio service are fed the unscaled game time (D6, question).

### Close of the editor

`GameEditor.Dispose` calls `CloseEditorWorlds`: `EditorPlaySessionController.GetWorldsToClose` returns the edit world and the play world during a session, otherwise the current world and no play world; `EditorWorldSleepService.CloseWorlds` clears the play world first, then the edit world (a sleeping world gives no second `OnDisable`), logs `CloseWorlds: cleared the <role> world '<name>'.` for each, and the controller forgets its worlds (`ReleaseWorlds`).

## Update and render order

The hosted runtime updates in `GameEditor.Update`: remote commands pump, then `_editorRuntime.UpdateHost`. In `Draw`, `WorldViewportPanel.PrepareForHostDraw` rebinds the views to the current world before `DrawHost`, because the runtime renders its views during `DrawHost`, before `DrawViewport` runs; without the rebind a view would render for one frame the previous world, which can be already cleared after a Stop. As a second guard, `PhysicsDebugViewRendererComponent.RenderForView` returns when the view's world has no physics world (a world cleared by a swap or a Stop, or not loaded yet), so the debug render does not fault on that transient state. `DrawViewport` during Play re-imposes the play camera on the render view each frame and keeps the gizmo off.

The play-smoke actions run in `Update` before the hosted update, at the point a toolbar click or `F5` would.

## Data flows

`edit World -> EditorEntityJsonSerializer.SaveWorld -> JObject -> new World().Load(JObject) -> GameManager.SetWorldToLoad -> LoadContent and BeginPlay on the next UpdateWorld`. The reverse path does not exist: nothing flows from the play world back to the edit world. The camera flow is `GameManager.WorldLoaded -> GameEditor.OnPlayWorldLoaded -> WorldViewportPanel.BindPlayWorldCamera -> RenderView.Camera`.

`BindPlayWorldCamera` takes the first `CameraComponent` of the root entities of the world, else `CreateDefaultCamera()`, without testing whether it is active; `DefaultRuntimeViewBootstrapper.BootstrapViews` does the same search with LINQ. Two copies of one rule: X1 in the review.

D2 (major): the binding runs once per session, because the handler unsubscribes on its first call. After a script changes world by name, `_playModeCamera` is still the camera of the first play world, already cleared, and `DrawViewport` keeps imposing it.

D8: `Capture` calls `SaveWorld`, which writes `InitialLocalTransform` into each world reference of the edit world, so the capture is not read-only, contrary to the comment of `EditorWorldPlaySnapshot`. The same capture runs for a script reload (`PrepareWorldsForScriptReload`).

## Memory and ownership

- The edit world is held by the controller from Start to Stop and is never cleared by the session. A script rebuild that precedes the session (`GameEditor.PrepareWorldsForScriptReload`) clears the open world and the world history, and installs a reloaded copy: the world cleared there is not the edit world of the session, which is the reloaded one. The play world is created by the controller and cleared by it at Stop.
- D1 (major): a world loaded by name during the session (`GameManager.ChangeWorld`, which `UpdateWorld` handles by clearing the current world and loading a copy) is neither the play world nor the edit world. At Stop, `RestoreWorld` replaces it without clearing, and at the close of the editor `GetWorldsToClose` does not return it. The case is named in ADR-0259 (L17) and in the archived plan `component-lifecycle-tasks.md`.
- The sounds of a cleared world are cut by `StopAllExceptBus`. Assets only the play world held are freed at the next real world change (`RestoreWorld` does not collect), deduced from the code and not measured.
- D5: `EditorSelection` is not cleared at Stop, so an entity of the cleared play world can stay selected.

## Threading

No threading found in `PlayMode/`. Everything runs on the editor game thread; the remote commands are queued and run in `Update` (`_remoteControl.Pump`). The script rebuild runs `dotnet build` out of process, synchronously, before Play ([scripting architecture](scripting-and-coroutines.md)).

## Events

| Event | Declared by | Subscribers |
| --- | --- | --- |
| `SessionStarted`, `SessionStopped` | `EditorPlaySessionController` | `GameEditor.OnPlaySessionStarted`, `OnPlaySessionStopped` |
| `StateChanged` | `EditorPlayModeService` | `GameEditor`, which synchronises the toolbar toggles |
| `GameManager.WorldLoaded` | `GameManager` | `OnPlayWorldLoaded`, subscribed at Start, removed at its first call or at Stop |
| `PlayRequested`, `StopRequested`, `PauseToggleRequested` | `WorldViewportPanel` | `GameEditor` (`StartPlayMode`, `StopPlayMode`, `TogglePlayModePause`) |

D3: an exception thrown by a `SessionStarted` handler leaves the controller half started: `TryStartPlay` sets the state back to `Editing`, but the edit world sleeps, the play world is installed and the policy is `EditorSimulation`. A later `TryStopPlay` is refused, and a later Start would take the play world as the edit world. The trigger is not established.

## Serialization

The play copy uses the `.world` writer and reader, without a file. The format is that of [the world editor](../editor/world-and-entities-editor.md); what the writer loses is lost in the copy (entities that come from `.entity` files, child entities, `IsEnabled`; reviews [world editing](../audits/retrodoc-review-world-editing.md) D1 and [world and entities](../audits/retrodoc-review-world-and-entities.md) D18). Nothing of the session is saved: no file, no project setting. Neither Start nor Stop changes the modified state of the world.

## Asset pipeline

Not applicable: Play adds no asset path. The play world loads through the normal world load of the runtime. An entity from an asset is reloaded from disk by the save format.

## Errors

- A start that finds no world returns `false` with a warning; the service returns to `Editing`.
- A failed script build cancels Play before the service is called (`GameEditor.StartPlayMode`); `StartPlayMode`, `StopPlayMode` and `TogglePlayModePause` catch every exception, log it as an error and resynchronise the toolbar.
- Fail-stop: `GameEditor.Update` and `Draw` catch any exception of `UpdateHost` and `DrawHost` while a session is active, log it and call `StopPlayMode`. The catch applies to engine exceptions too.
- D4: `StartPlayMode` does not look at the state, so `F5` during a session with modified scripts logs a warning and then an error that says Play is canceled while it continues.
- D3 and D10: see Events and the next point. D10 (question): `OpenProjectLauncher` is refused during a session, but `QueueProjectOpen` and `QueueProjectCreate` do not look at it; the gate `_projectSwitchGate` stops Play only when documents are modified and the user chooses to save. What becomes of the held worlds after `OnProjectLoaded` was not read.
- D7 (question): `IsSuspended` makes `Execute` and `RefuseWhileSuspended` refuse with a warning, and `Undo` and `Redo` return `false` silently. `DocumentInspectorHistory.CanRecord` is false while suspended, so the Sound, Sprite, StaticModel and Texture writes are applied untracked.
- D9: three of the checks of `--play-smoke` are written only when the three conditions they test are true, so they cannot fail.

## Extension points

No registry. A different backend for a session would implement `IEditorPlaySessionController`; the tests do so with `RecordingController` (`EditorPlayModeServiceTests`). The editor has only one implementation.

## Performance constraints

Start and Stop run once per user action and may allocate (serialisation, a new world). No per-frame cost is added by the state machine. `SynchronizePlayToolbarState` is called on state changes and after each action, not per frame. `DrawViewport` compares a camera reference each frame during Play.

## Patterns in use

- State machine with refused transitions (`EditorPlayModeService`), and a host interface for the work (`IEditorPlaySessionController`).
- Snapshot and replay: the world is serialised and rebuilt, not cloned.
- Guards by `try/finally`: `StopSession` restores policy, wake and install even when an earlier step throws.
- Duplicates: the search for the first camera of a world exists twice here, in `BindPlayWorldCamera` and in `DefaultRuntimeViewBootstrapper.BootstrapViews`, and a third time in `ActiveCameraSearch.FindFirstActiveCamera` (X1 of the review, which extends X2 of the [application review](../audits/retrodoc-review-application-and-game-loop.md)). `RestoreWorld` after `Wake` and `ResumeWorld` both reinstall a loaded sleeping world (C1, a candidate: [ADR-0293](../decisions/0293-a-world-can-sleep-while-another-plays-and-resume.md) keeps `RestoreWorld` on purpose, and the author has not confirmed a merge).

## Related ADRs

- [ADR-0018](../decisions/0018-play-in-editor-session-model.md): the play-a-copy model, the policy, the camera rule.
- [ADR-0259](../decisions/0259-the-edit-world-sleeps-during-play.md): the edit world sleeps, and the close of the editor.
- [ADR-0293](../decisions/0293-a-world-can-sleep-while-another-plays-and-resume.md): sleeping and resuming worlds; Editor Play and Stop unchanged.
- [ADR-0253](../decisions/0253-the-engine-clears-the-current-world-when-the-game-closes.md): who owns a world passed by reference.
