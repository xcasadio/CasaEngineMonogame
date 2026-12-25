# Play in the editor architecture

> **Status:** Implemented
> **Verified against:** `ec1996176`; draw errors against `e249e3dc2` + this change
> **Verification:** code, build, tests, editor, manual check missing
> **Summary:** How a play session is built: the state machine, the two modes and their options, the controller that copies the edit world, puts it to sleep and reinstalls it, the host that shows the game in the viewport, the engine calls it relies on, the suspended history, the lifecycle and the failure cases.
> **Code:** `CasaEngine.Editor/PlayMode/` (`EditorPlaySessionController`, `EditorGameHost`), `CasaEngine.EditorServices/PlayMode/` (`EditorPlayModeService`, `IEditorPlaySessionController`, `EditorPlayModeState`, `EditorPlayModeStateChangedEventArgs`, `EditorPlayOptions`, `EditorPlayOptionsStore`, `EditorGameSessionService`, `EditorPlaySaveGameFolder`, `EditorWorldPlaySnapshot`, `EditorWorldSleepService`), `CasaEngine/Framework/Application/GameSession.cs`, `CasaEngine.Editor/GameEditor.cs`, `CasaEngine.Editor/Controls/WorldViewportPanel.cs`, `CasaEngine/Framework/Application/GameManager.cs` (`RestoreWorld`, `SetWorldToLoad`, `TimeScale`), `CasaEngine/Framework/Scene/World/World.cs` (`Sleep`, `Wake`)

The usage is in [the editor guide](../editor/play-in-editor.md). The review of this system is [retrodoc-review-play-in-editor-guide.md](../audits/retrodoc-review-play-in-editor-guide.md); its defects are written in the rubric that describes the behaviour.

## Solutions and projects

Both solutions are involved. `CasaEngine.Editor.MonoGame.sln` holds the editor side; `CasaEngine.MonoGame.sln` holds the engine.

| Project | What it holds for Play |
| --- | --- |
| `CasaEngine.EditorServices` | `PlayMode/`: the state machine (`EditorPlayModeService`), the controller interface (`IEditorPlaySessionController`), the play options and their file (`EditorPlayOptions`, `EditorPlayOptionsStore`), the world copy (`EditorWorldPlaySnapshot`), the sleep and close helpers (`EditorWorldSleepService`) and the way to the internal session of the engine (`EditorGameSessionService`). No UI type. |
| `CasaEngine.Editor` | `PlayMode/EditorPlaySessionController.cs` (the implementation of the interface, `internal`) and `EditorGameHost.cs` (the `IGameHost` of the viewport), the orchestration in `GameEditor`, the viewport in `Controls/WorldViewportPanel.cs`, the history in `History/EditorHistoryService.cs`, the remote commands in `Remote/`. |
| `CasaEngine` | `GameManager` (`SetWorldToLoad`, `RestoreWorld`, `TimeScale`), `World.Sleep` and `World.Wake`, `GameplayExecutionPolicies.EditorPreview`, `EditorSimulation` and `EditorFullGame`, and the session of a hosted game (`IGameHost`, `GameSession`, [application-and-game-loop.md](application-and-game-loop.md)). |
| `CasaEngine.Tests` | `Editor/EditorPlaySessionControllerTests.cs`, `EditorHostedPlaySessionTests.cs` (both modes, stop, failed start), `EditorGameHostTests.cs`, `GameInstanceSamplePlayTests.cs`, `EditorServices/EditorPlayModeServiceTests.cs`, `EditorWorldPlaySnapshotTests.cs`, `EditorWorldSleepServiceTests.cs`. |

## Runtime and editor boundary

The engine knows a session of a game in a host (`BeginGameSession`, `StartGameInstance`, `EndGameSession`, internal), nothing of the edited world. It offers a world that can be installed fully loaded (`GameManager.RestoreWorld`), a sleeping state of a world, a time scale and the execution policies. The session is an editor object: `EditorPlaySessionController` is `internal` to `CasaEngine.Editor`, and the state machine in `CasaEngine.EditorServices` reaches it only through `IEditorPlaySessionController`.

`World.Sleep`, `World.Wake`, `World.IsAsleep` and `World.Clear` are public (the first three since [ADR-0293](../decisions/0293-a-world-can-sleep-while-another-plays-and-resume.md) (D2, "Sleeping is public"; first introduced by [ADR-0259](../decisions/0259-the-edit-world-sleeps-during-play.md))), so `CasaEngine.Editor` can call them without a service. `EditorWorldSleepService` stays the call point of the editor and groups `CloseWorlds`. D12: the class summary of `EditorWorldSleepService` still says that the engine keeps the sleeping state and the clearing sequence internal and that the service reaches it through `InternalsVisibleTo`, which no longer matches `World` ([review](../audits/retrodoc-review-play-in-editor-guide.md)). `GameManager.RestoreWorld` is public and lives in the runtime although its documentation says it serves the editor ([ADR-0018](../decisions/0018-play-in-editor-session-model.md), additive API).

## Dependencies

```mermaid
flowchart LR
  GE[GameEditor] --> PMS[EditorPlayModeService]
  PMS --> IC[IEditorPlaySessionController]
  IC -. implemented by .-> C[EditorPlaySessionController]
  C --> SNAP[EditorWorldPlaySnapshot]
  C --> SLEEP[EditorWorldSleepService]
  C --> HOST[EditorGameHost]
  C --> GS[EditorGameSessionService]
  GS --> ENG[GameSession of the engine]
  ENG --> HOST
  HOST --> VP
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
| `IEditorPlaySessionController` | `StartSession`, `StopSession`, `SetPaused`, `PausedChanged`. |
| `EditorPlayOptions`, `EditorPlayOptionsStore` | The mode and the launch arguments; their file `.casaeditor/play.editor.json`, one per project; the names `open_world` and `full_game`. |
| `EditorPlaySessionController` | The work: copy, sleep, policy, host, game instance, first world, stop, wake, restore, pause. Holds the edit world and the host; the played world is the current world of the game. |
| `EditorGameHost` | The `IGameHost` of a session: window, rectangle and view of the game, the camera of each world, the look of the view and its return, and the exit the game asks for. |
| `EditorGameSessionService` | The internal calls of the engine session: begin, start the instance, detach the world, replace the file of the edited world, end. |
| `EditorWorldPlaySnapshot` | `Capture` (world to `JObject` through `EditorEntityJsonSerializer.SaveWorld`) and `CreatePlayWorld` (a new `World` built with `Load`). |
| `EditorWorldSleepService` | `Sleep`, `Wake`, and `CloseWorlds` for the close of the editor. |
| `GameEditor` | Subscribes to the controller events, suspends the history, enters and leaves the viewport Play mode, rebuilds scripts, fail-stops. |
| `WorldViewportPanel` | `EnterPlayMode`, `ShowPlayWorld`, `ExitPlayMode`, the orange border, the toolbar toggles, the mode list and the arguments box (`PlayOptionsChanged`). |
| `EditorHistoryService` | `IsSuspended`, `RefuseWhileSuspended`, `Undo` and `Redo`. |

## Entry points

- `GameEditor.StartPlayMode`, `StopPlayMode` and `TogglePlayModePause`, called by the viewport toolbar events (`PlayRequested`, `StopRequested`, `PauseToggleRequested`), by `F5` and `Shift+F5` in `GameEditor.Update`, by the remote host (`GameEditor.Remote.cs`, `StartPlay` and `StopPlay`), and by the `--play-smoke` phases.
- `StartPlayMode` returns at once during a session. The toolbar and `F5` use the options of the project, the remote command its parameters, the smoke its mode; each one runs before `UpdateHost`.
- `EditorPlayModeService.TryStartPlay`, `TryStopPlay`, `TryPause`, `TryResume`, `TogglePlayStop`, `TogglePause`.
- The service and the controller are created on first use, in the `PlayModeService` property of `GameEditor`.

## Lifecycles

### State machine

`Editing -> Starting -> Playing <-> Paused -> Stopping -> Editing`. `TryStartPlay` sets `Starting`, calls `StartSession`, then `Playing`, or back to `Editing` when it returns `false` or throws (the exception is rethrown). `TryStopPlay` accepts `Playing` and `Paused`, sets `Stopping`, calls `StopSession`, and sets `Editing` in a `finally`, even when the teardown throws, so the editor is never stuck in `Stopping`.

### Start

`GameEditor.StartPlayMode` first ends the gesture in progress, then builds and reloads the scripts or plugins that changed (`HandleEditingLifecycle.TryStartPlay`): a refusal there leaves everything as it was. Then `StartSession`:

1. Reads the current world of `GameManager`; a world opened in the same frame is loaded first. With none, the open world is refused: a warning, and `false`. The full game needs none.
2. Captures the edit world once (`EditorWorldPlaySnapshot.Capture`), when there is one, and creates the host (`CreateGameHost`), which notes the look of the view. An error up to here goes up and nothing has changed.
3. `EditorWorldSleepService.Sleep(editWorld)`, then the engine detaches it: `CurrentWorld` is null, as for a game that starts.
4. Sets `ExecutionPolicy` (`EditorFullGame` or `EditorSimulation`), begins the engine session with the host (the mutes of the open mixer documents taken off meanwhile, `OutsideEditorMutes`), makes the file of the edit world come from the copy (`GameManager.WorldSourceOverride`), and sets `TimeScale` to 1.
5. Raises `SessionStarted`. `GameEditor.OnPlaySessionStarted` stops a camera look-through, sets `IsSuspended` on the history and calls `WorldViewportPanel.EnterPlayMode` (saves the editor camera state, assigns player 1 and the keyboard focus to the view, sets the view active, orange border).
6. Starts the game instance of the project, with the launch arguments, the mode and `IsInEditor`.
7. Asks for the first world: a world built from the copy for the open world (a world asked for in `OnStart` is set aside, with a line in the log); for the full game the world asked for in `OnStart`, else `FirstWorldLoaded`.
8. Logs the start. The world loads in the next `GameManager.UpdateWorld`, which binds the view through the host, as for every world that follows.

An error in steps 3 to 7 is logged, `StopSession` runs, and `StartSession` returns `false`: the editor is back to the edited world.

### Stop

`StopSession` runs each step in its own `try`, logs a failure and goes on:

1. Stops every sound except the `Editor` bus.
2. Ends the engine session (`EndGameSession`): the current world of the game is cleared, whatever its name, the screens of the views close, `OnShutdown` runs, the worlds that were current during the session and that nobody cleared are cleared (`GameManager.TakeHostedWorlds`), and the views, screen states, layers, effects, volumes, mutes (buses, music player, `IsAudioMuted` of the project settings), cursor and time scale are given back, with the mutes of the open mixer documents taken off meanwhile and set again after. The vibration of the pads and `MediaPlayer` stop (`GameOutputDevices`).
3. Every world comes from its file again, and the policy is `EditorPreview`.
4. The edit world wakes, and `GameManager.RestoreWorld(editWorld)` installs it. A full game started without an open world has none: `CurrentWorld` stays null.
5. The host gives the view its look back, a new interface, since the end of the session closed the one of the game, and only the post-interface overlays it had at the start. The same is done for each world of the game, as the launcher gives a new view to each.
6. `OnPlaySessionStopped` removes the history suspension and calls `ExitPlayMode`, which shows the edit world, releases player 1, gives the view its editor camera, restores the saved camera controller state and resets the camera input.

A game that calls `RequestExit` only sets `EditorGameHost.IsExitRequested`; `GameEditor.Update` reads it after `UpdateHost` and stops the session, so the game is never ended in the middle of its own update. A project chosen in the launcher window stops the session before it opens (`GameEditor.RunProjectAction`), and is refused when the session does not stop.

`RestoreWorld` clears the pending load, installs the world and raises the world change; it does not run `LoadContent` or `BeginPlay` and does not clear the world it replaces (the caller owns it, [ADR-0253](../decisions/0253-the-engine-clears-the-current-world-when-the-game-closes.md)). It does not restore the virtual resolution nor rebuild the views (D11): the resolution stays the one of the last world loaded, and a window size changed during Play reaches the cameras of the edit world only for the view camera, which `ExitPlayMode` resizes. [ADR-0293](../decisions/0293-a-world-can-sleep-while-another-plays-and-resume.md) states that Editor Play and Stop are unchanged by `ResumeWorld`.

### Pause

`SetPaused` calls `Pause` or `Resume` of `CasaEngineGame.SimulationClock`; the clock stops the loop and suspends the sounds and the pads ([ADR-0486](../decisions/0486-simulation-clock-apart-from-time-scale.md)). The controller listens to `SimulationClock.PausedChanged` for the length of the session and raises its own `PausedChanged`, which `EditorPlayModeService` turns into `Playing` or `Paused`: the toggle, the tool `time.pause` and the game cannot disagree. A pause raised while the session starts is applied once it plays.

Before the session scope opens, `StartSession` enables the debug tools of the game, hides the physics volumes and resets the clock, so that the values the end of the session restores are those. After the end of the session, `StopSession` resets the clock, shows the volumes and enables the tools as they were before Play, each step in its own `try`; the free camera is forgotten by the session itself. An editor closed during a session ends none: `GameEditor.Dispose` calls `ReleaseDebugTools`, which stops listening to the clock and does the same giving back.

### Close of the editor

`GameEditor.Dispose` calls `EditorPlaySessionController.CloseWorlds`. During a session it stops the sounds, clears the world of the game, ends the engine session (so `OnShutdown` runs), then clears the edit world, which sleeps and gives no second `OnDisable`. Otherwise it clears the current world. Each world cleared is logged as `CloseWorlds: cleared the <role> world '<name>'.`, and the controller forgets the session.

## Update and render order

The hosted runtime updates in `GameEditor.Update`: remote commands pump, then `_editorRuntime.UpdateHost`. In `Draw`, `WorldViewportPanel.PrepareForHostDraw` runs before `DrawHost`, because the runtime renders its views during `DrawHost`, before `DrawViewport` runs. Outside Play it binds the view to the current world. During Play it leaves the world of the view alone: the host binds it (`ShowPlayWorld`), and `ExitPlayMode` gives the view the current world back at once. As a second guard, `PhysicsDebugViewRendererComponent.RenderForView` returns when the view's world has no physics world (a world cleared by a swap or a Stop, or not loaded yet), so the debug render does not fault on that transient state. `DrawViewport` during Play keeps the camera the host gave to the view, and the gizmo off.

While a session runs and the view of the game has the keyboard, `GameEditor.LeaveNavigationToGame` suspends the navigation of the editor desktop before its update: otherwise Tab gives the keyboard to a text box of the editor and Enter presses its focused button.

The play-smoke actions run in `Update` before the hosted update, at the point a toolbar click or `F5` would.

## Data flows

`edit World -> EditorEntityJsonSerializer.SaveWorld -> JObject`, once per session, then, each time the game loads the edited world, `JObject -> new World().Load(copy of the JObject) -> LoadContent and BeginPlay`. The reverse path does not exist: nothing flows from the play world back to the edit world. The camera flow is `GameManager.UpdateWorld -> IGameHost.BindWorld -> EditorGameHost -> WorldViewportPanel.ShowPlayWorld and RenderView.Camera`, for every world of the session.

`EditorGameHost.BindWorld` takes the first `CameraComponent` of the root entities of the world, else `CreateDefaultCamera()`, without testing whether it is active; `DefaultRuntimeViewBootstrapper.BootstrapViews` applies the same rule (X1 in the review). It also gives the view a new interface and the look of its mode: the one of the editor for the open world, the default one of a game for the full game.

D8: `Capture` calls `SaveWorld`, which writes `InitialLocalTransform` into each world reference of the edit world, so the capture is not read-only, contrary to the comment of `EditorWorldPlaySnapshot`. The same capture runs for a script reload (`PrepareWorldsForScriptReload`).

## Memory and ownership

- The edit world is held by the controller from Start to Stop and is never cleared by the session. A script rebuild that precedes the session (`GameEditor.PrepareWorldsForScriptReload`) clears the open world and the world history, and installs a reloaded copy: the world cleared there is not the edit world of the session, which is the reloaded one. A world of the game replaced by a load by name is cleared at once; one replaced by a `World` object stays with the game, which may resume it (ADR-0293), and is cleared at the end of the session if the game did not. D1 of the review, a world loaded by name and never cleared, is fixed this way.
- The sounds of a cleared world are cut by `StopAllExceptBus`. Assets only the play world held are freed at the next real world change (`RestoreWorld` does not collect), deduced from the code and not measured.
- D5 of the review is fixed: `WorldViewportPanel.ShowWorld` clears the selection when the view changes world, so no entity of the cleared play world stays selected after Stop.

## Threading

No threading found in `PlayMode/`. Everything runs on the editor game thread; the remote commands are queued and run in `Update` (`_remoteControl.Pump`). The script rebuild runs `dotnet build` out of process, synchronously, before Play ([scripting architecture](scripting-and-coroutines.md)).

## Events

| Event | Declared by | Subscribers |
| --- | --- | --- |
| `SessionStarted`, `SessionStopped` | `EditorPlaySessionController` | `GameEditor.OnPlaySessionStarted`, `OnPlaySessionStopped` |
| `StateChanged` | `EditorPlayModeService` | `GameEditor`, which synchronises the toolbar toggles |
| `PlayOptionsChanged` | `WorldViewportPanel` | `GameEditor.OnPlayOptionsChanged`, which saves the options of the project |
| `PlayRequested`, `StopRequested`, `PauseToggleRequested` | `WorldViewportPanel` | `GameEditor` (`StartPlayMode`, `StopPlayMode`, `TogglePlayModePause`) |

## Serialization

The play copy uses the `.world` writer and reader, without a file. The format is that of [the world editor](../editor/world-and-entities-editor.md); what the writer loses is lost in the copy (entities that come from `.entity` files, child entities, `IsEnabled`; reviews [world editing](../audits/retrodoc-review-world-editing.md) D1 and [world and entities](../audits/retrodoc-review-world-and-entities.md) D18). The session saves nothing of the editor: no file, no project setting. The save games of the game go to a folder of their own, set by `GameEditor` at its start (`EditorPlaySaveGameFolder`, [ADR-0454](../decisions/0454-a-game-played-in-the-editor-leaves-the-real-saves-and-the-mute-alone.md)). The options of the toolbar are, in `.casaeditor/play.editor.json`, which holds a mode and a list of arguments. Neither Start nor Stop changes the modified state of the world.

## Asset pipeline

Not applicable: Play adds no asset path. The play world loads through the normal world load of the runtime. An entity from an asset is reloaded from disk by the save format.

## Errors

- A start that finds no world returns `false` with a warning; the service returns to `Editing`.
- A failed script build cancels Play before the service is called (`GameEditor.StartPlayMode`); `StartPlayMode`, `StopPlayMode` and `TogglePlayModePause` catch every exception, log it as an error and resynchronise the toolbar.
- A start that fails after the copy ends the session: see [Start](#start).
- Fail-stop: `GameEditor.Update` and `Draw` catch any exception of `UpdateHost` and `DrawHost` while a session is active, log it and call `StopPlayMode`. The catch applies to engine exceptions too. An exception of the drawing of the game reaches it because the two Play policies set `PropagatesDrawExceptions` (ADR-0503).
- D10 of the review is fixed: a project opened or created from a launcher that was already open runs through `GameEditor.RunProjectAction`, which stops the session first and leaves the project unchanged when the session does not stop.
- D7 (question): `IsSuspended` makes `Execute` and `RefuseWhileSuspended` refuse with a warning, and `Undo` and `Redo` return `false` silently. `DocumentInspectorHistory.CanRecord` is false while suspended, so the Sound, Sprite, StaticModel and Texture writes are applied untracked.
- D9: three of the checks of `--play-smoke` are written only when the three conditions they test are true, so they cannot fail.

## Extension points

No registry. A different backend for a session would implement `IEditorPlaySessionController`; the tests do so with `RecordingController` (`EditorPlayModeServiceTests`). The editor has only one implementation.

## Performance constraints

Start and Stop run once per user action and may allocate (serialisation, a new world). No per-frame cost is added by the state machine. `SynchronizePlayToolbarState` is called on state changes and after each action, not per frame. During Play, `DrawViewport` only turns the gizmo off and refreshes the texture of the view each frame.

## Patterns in use

- State machine with refused transitions (`EditorPlayModeService`), and a host interface for the work (`IEditorPlaySessionController`).
- Snapshot and replay: the world is serialised and rebuilt, not cloned.
- Each step of Stop in its own `try`: policy, wake and install run even when an earlier step fails.
- Duplicates: the search for the first camera of a world exists twice here, in `EditorGameHost.BindWorld` and in `DefaultRuntimeViewBootstrapper.BootstrapViews`, and a third time in `ActiveCameraSearch.FindFirstActiveCamera` (X1 of the review, which extends X2 of the [application review](../audits/retrodoc-review-application-and-game-loop.md)). `RestoreWorld` after `Wake` and `ResumeWorld` both reinstall a loaded sleeping world (C1, a candidate: [ADR-0293](../decisions/0293-a-world-can-sleep-while-another-plays-and-resume.md) keeps `RestoreWorld` on purpose, and the author has not confirmed a merge).

## Related ADRs

- [ADR-0400](../decisions/0400-play-the-open-world-or-the-full-game.md): the two modes, the host in the viewport, what a game may not change.
- [ADR-0399](../decisions/0399-a-game-instance-lives-across-worlds.md): the game instance and its session.
- [ADR-0454](../decisions/0454-a-game-played-in-the-editor-leaves-the-real-saves-and-the-mute-alone.md): the save folder and the sound of a session.
- [ADR-0018](../decisions/0018-play-in-editor-session-model.md): the play-a-copy model, the policy, the camera rule.
- [ADR-0259](../decisions/0259-the-edit-world-sleeps-during-play.md): the edit world sleeps, and the close of the editor.
- [ADR-0293](../decisions/0293-a-world-can-sleep-while-another-plays-and-resume.md): sleeping and resuming worlds; Editor Play and Stop unchanged.
- [ADR-0253](../decisions/0253-the-engine-clears-the-current-world-when-the-game-closes.md): who owns a world passed by reference.
