# Play in the editor

> **Status:** Implemented
> **Verified against:** `ec1996176`; draw errors against `e249e3dc2` + this change; scripts that fail outside Play against `4ad79fe46` + this change (tests, not seen in the running editor)
> **Verification:** code, build, tests, editor, manual check missing
> **Summary:** How to run the open world or the full game inside the world viewport: the two modes and the launch arguments, start, pause and stop, what a game may do to the display, what the editor refuses during a session, what is restored at the end, the remote commands and the `--play-smoke` automation, with the defects the review found.
> **Code:** `CasaEngine.Editor/PlayMode/` (`EditorPlaySessionController`, `EditorGameHost`), `CasaEngine.EditorServices/PlayMode/` (`EditorPlayModeService`, `EditorPlayOptions`, `EditorPlayOptionsStore`, `EditorWorldPlaySnapshot`, `EditorWorldSleepService`), `CasaEngine.Editor/GameEditor.cs` (`StartPlayMode`, `StopPlayMode`, `TogglePlayModePause`), `CasaEngine.Editor/Controls/WorldViewportPanel.cs`, `CasaEngine.Editor/Remote/EditorRemoteViewCommands.cs`, `CasaEngine.Editor/History/EditorHistoryService.cs`

Play runs the game in the viewport, without leaving the editor, in one of two modes ([ADR-0400](../decisions/0400-play-the-open-world-or-the-full-game.md)): **Open world** plays the world open in the editor, **Full game** plays the game from its first world, as the launcher does. The editor never plays the edited world itself: it plays a copy, and puts the edited world aside until Stop. How the copy, the sleep and the restore work inside is in [the architecture page](../architecture/play-in-editor-guide.md).

## Objective

Test the level being edited, or the whole game around it, with its real gameplay (game instance, scripts, physics, player controllers, animations), unsaved changes included, and come back to the edited world. Proof: `EditorPlaySessionController.StartSession` copies the edited world, starts the game instance of the project and asks for the first world of the mode; `StopSession` ends the game and reinstalls the edit world.

## Prerequisites

- A project open, and for the open world mode a current world loaded in the editor runtime. Without a world, that mode writes the warning `Play mode: no world is loaded in the editor runtime.` and does not start; the full game starts, and Stop leaves no world open.
- Gameplay scripts that build, if the project sets a gameplay C# project. See [Scripts and Play](#scripts-and-play).
- No play session already running: a second Play does nothing.
- For the full game, a first world: `FirstWorldLoaded` of the project, or a world the game instance asks for in `OnStart`. Without one the full game does not start, and the log says why.

## Access

Play is on the toolbar of the **World Viewport** panel, in the row that also holds the gizmo and view buttons; the Arguments box is on the second row, after the gizmo settings. The two buttons are toggles drawn with the Play and Pause icons. They have no text on screen; `Play` and `Pause` are only the labels the code falls back to when an icon is missing (`WorldViewportPanel`, `CreateGizmoToggleButton`). The toolbar is built when the panel shows the gizmo toolbar (`ShowGizmoToolbar`). The Play and Pause toggles have no tooltip (the Grid and Camera preview buttons next to them have one).

## Interface

- **Play toggle.** Unchecked while editing. Checked while a session runs, including while it is paused.
- **Mode list** (`Open world`, `Full game`). What Play starts. Greyed out during a session.
- **Arguments box** (second row of the toolbar). The launch arguments the game receives, as after the project file on the command line of the launcher ([launch-arguments.md](../engine/launch-arguments.md)). Quotes keep spaces together. The box stays on one line and scrolls to the caret. Greyed out during a session.
- **Pause toggle.** Checked only while the session is paused. Pressing it with no session does nothing: the toolbar is synchronised back to the editor state after every action.
- **Step button.** Enabled during a session only. It pauses the session, if it runs, and runs one frame.
- **Orange border.** An orange frame (colour 230, 140, 0) surrounds the viewport during the session.
- **Viewport.** It shows the current world of the game through the first camera found in it, also after the game changes world (see [Camera during Play](#camera-during-play)). The editor gizmo is off, the grid (3D and 2D) and the axis triad at the bottom left are not drawn until Stop (pause included), and the editor camera controls do not run until Stop.
- **Hierarchy.** It follows the current world of the runtime (`EntitiesPanel.Update`), so during Play it lists the entities of the world the game shows.

## Panels

- **World Viewport**: the toolbar buttons, the mode and the arguments, the orange border and the played view.
- **Logs** (`panel_output`): the session messages (see [Log messages](#log-messages)).
- **Hierarchy**: the entities of the world currently running, as above.
- **Debug Tools** (`Windows > Debug Tools`, `panel_debug_tools`): the debug tools of the game, under their category with a search field, those a game adds during a session included ([debug-tools.md](../engine/debug-tools.md)). Outside a session, `time.pause`, `time.step`, `time.speed` and the camera tools are disabled and say `No play session is running.`; `physics.debug_draw` is the one setting that applies to the edited world.

## Actions

| Action | How | What the code does |
| --- | --- | --- |
| Start | Check the Play toggle, press `F5` (both follow the mode and the arguments of the toolbar), or the remote command `play.start` (its own `mode` and `arguments`) | `GameEditor.StartPlayMode`: gives up a gesture in progress, rebuilds the gameplay scripts, or all the plugins, if a source is newer ([Scripts and Play](#scripts-and-play)), then `EditorPlayModeService.TryStartPlay`. |
| Pause or resume | Press the Pause toggle (no shortcut), or the remote command `debug.set` on `time.pause` | `TogglePlayModePause`: `Playing` to `Paused` and back. Refused outside a session. |
| Run one frame | Press the Step button | `StepPlayMode`: `EditorPlayModeService.TryStep`, from `Playing` or `Paused`; the session is then `Paused`. |
| Stop | Uncheck the Play toggle, press `Shift+F5`, the remote command `play.stop`, or the game calls `RequestExit` | `StopPlayMode`: `EditorPlayModeService.TryStopPlay`, from `Playing` or `Paused`. An exit the game asks for is done after its update. |
| Read the state | Remote command `play.status` | Returns `editing`, `starting`, `playing`, `paused` or `stopping`, and during a session the mode and the name of the current world. |

`play.start` returns the state `playing`; when the session did not start it fails with `Play mode did not start: see logs.read for the reason.` `play.stop` and `play.status` never fail on the state. There is no `play.*` command to pause: a script pauses with `debug.set` on `time.pause` and runs frames with `debug.run` on `time.step` ([editor-remote-control.md](editor-remote-control.md#debug-tools)).

### Log messages

| Message | When |
| --- | --- |
| `Play mode started on world '<name>'.` | The open world started. |
| `Play mode started: full game, first world '<world>'.` | The full game started. |
| `Play mode: the open world '<name>' is played, not the world '<other>' the game asked for in OnStart.` | The game instance asked for a world in the open world mode, which plays the world of the editor. |
| `Play mode: the game asked to exit.` | The game called `RequestExit`; Stop follows. |
| `Play mode failed to start, the editor is back to the edited world: <exception>` | The game instance or its first world failed at the start, or the full game has no first world (error). Nothing of the session stays. |
| `Play mode stopped, edit world restored.` | The session ended. |
| `Play mode stopped, no world is open.` | The session ended, and no world was open when it started. |
| `Play mode stops: another project is opened.` | A project was chosen in a launcher window that was already open; Stop follows, then the project changes. |
| `The play session could not be stopped: the project is not changed.` | The Stop above failed (error). |
| `Play mode: no world is loaded in the editor runtime.` | Start of the open world with no current world (warning). |
| `Gameplay scripts changed: rebuilding before play...` | Start, with script sources newer than the loaded assembly, in a project without an enabled plugin. |
| `Plugins reloaded.` | Start, after the rebuild of a project that has an enabled plugin. |
| `Play mode canceled: the gameplay code or the world is not ready.` | The build of the scripts or plugins failed, a plugin does not run, or the open world could not be opened and an empty one is shown (error). In the last two cases a line `Play refused:` before it gives the reason, and so does a message box. |
| `Play mode failed to start: <exception>` | An exception before the session: the edited world could not be copied, for instance (error). |
| `Play mode stop reported an error: <exception>` | An exception during stop (error). |
| `Play mode pause reported an error: <exception>` | An exception during pause or resume (error). |
| `Play mode stopped by an unhandled gameplay exception: <exception>` | A script threw during the update (error). |
| `Play mode stopped by an unhandled gameplay draw exception: <exception>` | A script threw during the draw (error). |

Outside Play, a script that fails to draw does not empty the viewport: one error in **Logs** names the entity and the script, gives the stack, and the script is not drawn again until the scripts are compiled again (ADR-0516). Play still runs it and stops on the error.

The start and stop messages of the two modes, the exit asked by the game, the change of project, the missing world and the missing first world were seen in the running editor. The others come from the code.

### What a session does

1. **Copy.** The edited world is serialised once to an in-memory JSON document, the same writer as a saved `.world`. The edit world is not cleared.
2. **Sleep.** The edit world is put to sleep: its active components get `OnDisable`, so its audio listener, voices and registrations are given back, and none of its entities is updated or drawn. See [ADR-0259](../decisions/0259-the-edit-world-sleeps-during-play.md). It is no longer the current world: the game starts without one, as with the launcher.
3. **Policy and host.** The runtime takes the policy of the mode and the time scale 1, and the viewport becomes the window of the game.
4. **Game instance.** When the project sets `GameInstanceClass`, one object is created and started, with the launch arguments and the mode ([game-instance.md](../engine/game-instance.md)).
5. **First world.** The open world plays a world built from the copy. The full game loads the world the game instance asked for, else `FirstWorldLoaded`. It loads on the next update of the hosted runtime, and the viewport is bound to it then, as to each world that follows.
6. **Stop.** Every game sound except the `Editor` bus is stopped, the current world of the game is cleared, whatever its name, the screens close, the game instance shuts down, the worlds the game replaced without clearing them are cleared, and the engine gives its services back (time scale, volumes, mouse cursor, layers and screen effects; the vibration of the pads and the music of `MediaPlayer` stop). The overlays the game registered on the view leave it. The policy returns to `EditorPreview`, the edit world wakes and is current again, the history is active again, and the viewport gets its editor camera and a new interface back. Each step runs even when another one failed.

| | Open world | Full game |
| --- | --- | --- |
| First world | the edited world | the one the game asks for, else `FirstWorldLoaded` |
| Policy | `EditorSimulation` | `EditorFullGame`: the interface mapping and the `FirstScreenName` of the project are used too |
| Look of the viewport (pipeline, clear colour) | the one of the editor | the default one of a game |
| Resolution scale of the viewport | the one of the editor | the one of the editor |
| Demo worlds of a project | played | refused, as in a game that ships |

Whatever the mode, each time the game loads the file of the edited world, it gets the copy, with the unsaved changes; other worlds come from their files.

What the copy contains is what a save would write. Entities that come from an entity asset are reloaded from the `.entity` file on disk, so an unsaved change of such an asset is not visible during Play (limit inherited from the save format, see [the world editor](world-and-entities-editor.md)).

### Camera during Play

At the start, the editor stops a camera look-through in progress, saves the state of the editor camera and gives player 1 and the keyboard focus to the viewport view (`WorldViewportPanel.EnterPlayMode`). During the session, a left click in the viewport activates the view again and gives the keyboard focus back to gameplay (`WorldViewportPanel`, `ActivateThisView`), for instance after a visit to another panel. While the view has the keyboard, Tab, the arrows, Enter and the pad buttons do not navigate in the editor. When a world of the game has loaded, the first one or a next one, the view takes the first `CameraComponent` found on the root entities of the world, or a default camera when there is none, and the cameras are resized to the viewport. At Stop the editor camera state is restored and player 1 is released.

### Pause

Pause stops the simulation clock of the game (`CasaEngineGame.SimulationClock`, [application-and-game-loop.md](../engine/application-and-game-loop.md)); it does not write the time scale, so the value the game set, before or during the pause, is the one it reads and runs with after. While paused:

- The world, its scripts and coroutines, the cutscenes, the physics, the animations, the particles, the interface of the game and its screen effects are still; the picture stays on screen. The game gets no new input ([input.md](../engine/input.md)).
- Every sound of the game is silent, one started during the pause too, and the fades are frozen ([audio.md](../engine/audio.md)). The `Editor` bus keeps playing.

The toggle, the debug tool `time.pause` and the clock the game itself drives are one state: a pause asked by any of them checks the toggle and `play.status` answers `paused`. A game that pauses its own clock in `OnStart` starts paused.

The debug tools of the game answer during a session ([debug-tools.md](../engine/debug-tools.md)): `time.step` runs one frame, `time.speed` slows the game, `camera.*` flies a free camera. Play starts with the physics volumes hidden. Stop lifts the pause and the slow motion, turns the free camera off, gives the physics volumes and the tools what they were before Play.

### Display settings and mouse of a game

A game that calls `CasaEngineGame.ApplyDisplaySettings` during Play reads back the size, the full screen and the vertical synchronisation it asked for, but the window of the editor does not change: the picture keeps the size of the viewport. `CasaEngineGame.HostWindow` is the window of the editor, `ScreenBounds` the rectangle of the viewport in it, and `RequestExit` ends the session, never the editor. A game that reads `Window` or calls `Exit` directly acts on the editor: use these members instead ([game-instance.md](../engine/game-instance.md)).

### Scripts and Play

Play first compares the gameplay C# sources with the loaded assembly. If a source is newer, the scripts are rebuilt and reloaded before the session; a failed build cancels Play and the old assembly stays loaded. The build, the reload of the edited world and the Script row are described in [scripting-and-coroutines-editor.md](scripting-and-coroutines-editor.md) and [the scripting architecture](../architecture/scripting-and-coroutines.md); they are not repeated here.

In a project with an enabled plugin, one module that is out of date is enough: Play builds and reloads all the plugins and the gameplay project together, and empties every undo history, the ones of the open documents included ([editor-plugins.md](editor-plugins.md#build-and-reload)). An unsaved document of a plugin, or an unsaved shared asset edited in the viewport, then refuses the reload and Play.

During a session the rebuild is refused: `Stop the play session before rebuilding the gameplay scripts.`

### Automation: `--play-smoke`

```text
CasaEngine.Editor.exe --project <project.json> --play-smoke --capture-delay 2 --diagnostics-out diag.txt --screenshot-out shot.png
```

The option runs one full session on the loaded world (start, pause, resume, stop) and records `PASS` and `FAIL` lines, with captures `1-edit`, `2-play` and `3-restored` when `--screenshot-out` is given. The lines are written under `Play smoke:` in the diagnostics file. The report also gives the path of the script assembly loaded before and during the session (`baseline scripts:`, `play scripts:`) and the type of the play world proxy (`play world proxy:`). [`Tools/automation-smokes.sh`](../../Tools/automation-smokes.sh) runs it as scenario `s8`. `--play-smoke-mode open-world|full-game` asks for the smoke in that mode (`open-world` is the one of `--play-smoke`); another word is a `FAIL`. In the full game the smoke also checks the policy, the game instance, the first world (when no game instance chooses it), the world the view shows, and after Stop that the world of the game is cleared, the game instance ended, and the edit world is awake and shown. [`Tools/automation-smokes.sh`](../../Tools/automation-smokes.sh) runs it as scenario `s9`. The options of the toolbar are not used by the smoke. See D9 for three checks that cannot fail.

During a session the values of the running entities can be changed in the `Entities` tab of the debug tools panel, or with the remote command `entity.set_live` ([debug-tools.md](../engine/debug-tools.md#inspect-the-entities)). The change acts on the play copy only: Stop throws it away, and the edited world, the files and the history are as before.

## Editable properties

The mode and the arguments of the toolbar. They are kept per project in `.casaeditor/play.editor.json`, written at each change, so they are local to the machine and not part of the project; a file that cannot be read gives the open world without arguments and a warning. A session started by `play.start` or by an automation option does not read nor change them.

Play has no other property. Whether the project builds gameplay scripts is set by the project settings `GameplayDllName` and `GameplayCsprojName`; see [scripting-and-coroutines-editor.md](scripting-and-coroutines-editor.md).

## Workflow

1. Open a project and its world.
2. Choose `Open world` or `Full game`, and type launch arguments if the game reads some.
3. Press `F5` (or check the Play toggle). The viewport shows the game with an orange border; `Play mode started on world '<name>'.` or `Play mode started: full game, first world '<world>'.` is in the Logs panel.
4. Press the Pause toggle to freeze the simulation, press it again to continue.
5. Press `Shift+F5` (or uncheck the Play toggle), or quit from the game. The edit world is back, with its editor camera; `Play mode stopped, edit world restored.` is in the Logs panel.

These steps were run by an agent on 2026-12-24, with scripted mouse and keyboard input sent to the editor window, on copies of `GameInstanceSample` and `RPGDemo`: both modes, two sessions in a row, the arguments, Pause, `F5` and `Shift+F5`, the exit asked by the game and the close of the editor during Play.

## Shortcuts

| Shortcut | Action | Code |
| --- | --- | --- |
| `F5` | `StartPlayMode` | `GameEditor.Update`, keyboard shortcuts |
| `Shift+F5` | `StopPlayMode` | same |

The shortcuts are read only when the editor shell is not capturing the keyboard (`IsEditorShellCapturingKeyboard`), or from the Arguments box, whose text is then used (`TryGetPlayShortcut`). `F5` during a session does nothing. The other editor shortcuts stay read during Play. `Ctrl+Z`, `Ctrl+Shift+Z`, `Ctrl+Y` and `Ctrl+S` are described under [Undo and redo](#undo-and-redo) and [Saving](#saving). `Ctrl+D`, `Ctrl+C`, `Ctrl+X` and `Ctrl+V` call the duplicate, copy, cut and paste actions of `GameEditor`, which act on the active UI screen or cutscene document and do nothing on a world.

## Saving

Saving is refused during a session:

- `Ctrl+S`, `File > Save` and the other paths into `SaveCurrentProject` log the warning `Play mode is active: stop the play session before saving the project.` and write nothing.
- The remote `project.save` is refused with `The editor is in play mode: call play.stop first.`
- Leaving the editor or switching project with modified documents, then choosing to save, first stops the session (`TrySaveAllModifiedDocuments`). Opening a world from the editor also stops the session first.
- Opening the project launcher is refused with `Play mode is active: stop the play session before switching project.` A project chosen in a launcher opened before Play stops the session first.

Neither Start nor Stop changes the modified state of the world: the editor does not touch it.

## Save games of a play session

A game played in the editor, in both modes and in `--play-smoke`, does not touch the saves of the real game. `GameSettings.SaveGames` writes in `%LOCALAPPDATA%\<ProjectName>.editor-play-<key>\SaveGames`, next to the folder of the game; the key comes from the project directory, so two projects of the same name, or two copies of one project, do not share saves. Saves recorded from the editor before this behaviour stay in `%LOCALAPPDATA%\<ProjectName>\SaveGames`: nothing is moved, read or deleted ([ADR-0454](../decisions/0454-a-game-played-in-the-editor-leaves-the-real-saves-and-the-mute-alone.md)). The editor keeps this folder for as long as it runs, so code of a game still alive after Stop writes there too. A game that saves with a service or files of its own is not redirected.

## Undo and redo

The editor history is suspended for the whole session (`EditorHistoryService.IsSuspended`), and the session itself (`StartSession`, `StopSession`) does not clear the undo stacks. A Start that first rebuilds the gameplay scripts does clear the world history and replaces the open world before the session begins (`GameEditor.PrepareWorldsForScriptReload`). With plugins, the reload empties the histories of all the documents too (`GameEditor.ReleasePluginObjects`); see [scripting-and-coroutines-editor.md](scripting-and-coroutines-editor.md).

- `Ctrl+Z`, `Ctrl+Shift+Z` and `Ctrl+Y` do nothing and write nothing: `Undo` and `Redo` return without acting while suspended.
- A command executed through the history is refused with the warning `Edit command '<description>' ignored: the editor history is suspended during a play session.` An Inspector write on an entity, a component or the world goes through that check.
- Documents written through `DocumentInspectorHistory` (Sound, Sprite, StaticModel, Texture) are changed without an entry and without a message; see D7.
- The remote edit commands, `history.undo`, `history.redo`, `world.open` and `world.create` are refused with `The editor is in play mode: call play.stop first.`

The remote refusals of `project.save`, `history.undo`, `entity.create` and `world.open` were seen in the running editor during a session. The keyboard and Inspector refusals come from the code.

## Limitations

The review is [retrodoc-review-play-in-editor-guide.md](../audits/retrodoc-review-play-in-editor-guide.md). The four `question` items are written as what the code does; the author has not decided them.

- **No eject button.** The free camera is a debug tool only (`camera.free`, in the Debug Tools panel).
- **No shortcut for Pause.** A script pauses through `debug.set` on `time.pause`.
- **No first screen in the open world.** `FirstScreenName` opens in the full game only: the open world starts in the middle of the game (ADR-0400).
- **No simulated size.** The picture keeps the size of the viewport whatever size the game asks for.
- **One session.** One game and one edit world at a time.
- **Static fields.** The engine resets no static field of a gameplay assembly between two sessions ([game-instance.md](../engine/game-instance.md)).
- **Sound.** Stop gives back the bus volumes and mutes and the audio mute of the project as they were at Play, so a later save writes nothing of the game. A mute or solo you change in the mixer panel during Play is kept; a bus volume you change there during Play is replaced in the live mixer until your next edit. The Master limiter, and buses or effects the game added, are not restored ([ADR-0454](../decisions/0454-a-game-played-in-the-editor-leaves-the-real-saves-and-the-mute-alone.md)).
- **Settings written directly.** A game that assigns a property of `GameSettings.ProjectSettings` itself changes what the next save of the project writes: Stop restores only the audio mute.
- **Same process.** The game runs inside the editor: a native crash or an endless loop of the game takes the editor with it, unsaved changes included.
- **Shared assets.** The edited world and the played one use the same asset instances: a game that modifies an asset must modify a copy, or the edited world shows the change after Stop.
- **D3** fixed. A start that fails after the copy, in the game or in a handler of the start event, ends the session: the edit world is current and awake again.
- **D5** fixed. The selection is cleared each time the viewport shows another world, so at the start and at Stop: no entity of the game stays selected, and the entity selected before Play must be selected again. Seen in the running editor in both modes on 2026-12-24, by an agent with remote commands.
- **D6** fixed (2026-12-25). Pause stops the simulation clock: see [Pause](#pause).
- **D7** (question). During Play, the four document types listed under Undo and redo are modified without an entry, while the history comment says commands are refused while suspended. See also [editor-inspector.md](editor-inspector.md).
- **D8.** Capturing the world for Play writes the initial local transform of the world references of the edit world (`EditorEntityJsonSerializer.SaveWorld`), so the edit world is not "untouched", and it sleeps during the session. A script rebuild captures the world the same way.
- **D9.** In `--play-smoke`, `play session started`, `world swapped to play copy` and `play world materialized` are always `PASS`; a failure shows only as `FAIL - play never reached running state` after 15 seconds. Only the smoke of the full game checks that the edit world is awake after Stop.
- **D13.** After a click in a panel of the editor during Play, the keys go to that panel and to the game: with no view that has the keyboard focus, the input router gives the game the keyboard of the window. An arrow typed in the search box of the Content Browser also moves the player, and Tab in a drop-down also reaches the game. A click in the viewport gives the keyboard back to the game alone.
- **D10** fixed. A project chosen from a launcher that was already open stops the session before it opens.
- **D11** (question). Stop does not restore the virtual resolution of the edit world nor the window size to its cameras; the view camera is resized by the viewport.
- **Copy limits.** What a save loses is missing from the copy too (entities from `.entity` files, child entities, `IsEnabled`); see the reviews [world editing](../audits/retrodoc-review-world-editing.md) and [world and entities](../audits/retrodoc-review-world-and-entities.md).
- **Not verified.** The fail-stop, the refusals through the keyboard and the Inspector, a real mouse, a real keyboard and a game pad (`manual check missing`).

## Screenshots

The first three were taken on a temporary copy of `SpriteDrawOrderSample`, before the mode list and the Arguments box, with `play.start`, `play.stop` and `capture.window`; the last two on a copy of `GameInstanceSample`.

- [play-in-editor-edit.png](../images/editor/play-in-editor-edit.png): the editor before Play, with the default 3D editor camera, the Play and Pause toggles unchecked.
- [play-in-editor-playing.png](../images/editor/play-in-editor-playing.png): during Play, the orange border, the Play toggle checked, and the three discs seen by the game camera.
- [play-in-editor-logs.png](../images/editor/play-in-editor-logs.png): after Stop, the Logs panel showing the entity destruction lines and `Play mode stopped, edit world restored.`; the start message has scrolled out of the visible rows.

- [play-in-editor-full-game.png](../images/editor/play-in-editor-full-game.png): the full game, with the menu of the sample in the viewport; the mode list and the Arguments box are greyed out.
- [play-in-editor-paused.png](../images/editor/play-in-editor-paused.png): the same game paused, both toggles checked.
- [debug-tools-panel.png](../images/editor/debug-tools-panel.png): during Play on a copy of `SampleProject`, the Step button next to Pause and the Debug Tools panel. The panel was docked by a layout file written into the copy.

## Links

- Architecture: [play-in-editor-guide.md](../architecture/play-in-editor-guide.md).
- Scripts and Play: [scripting-and-coroutines-editor.md](scripting-and-coroutines-editor.md).
- Remote commands: [editor-remote-control.md](editor-remote-control.md). History: [editor-history.md](editor-history.md). Design notes: [play-in-editor-design-notes.md](play-in-editor-design-notes.md).
- ADR: [ADR-0399](../decisions/0399-a-game-instance-lives-across-worlds.md), [ADR-0400](../decisions/0400-play-the-open-world-or-the-full-game.md), [ADR-0018](../decisions/0018-play-in-editor-session-model.md), [ADR-0259](../decisions/0259-the-edit-world-sleeps-during-play.md), [ADR-0293](../decisions/0293-a-world-can-sleep-while-another-plays-and-resume.md).
