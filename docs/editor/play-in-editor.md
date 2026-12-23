# Play in the editor

> **Status:** Implemented
> **Verified against:** `93c158860`
> **Verification:** code, build, tests, editor, manual check missing
> **Summary:** How to run the world being edited inside the world viewport: start, pause and stop a play session on a copy of the world, what the editor refuses while it runs, what is restored at the end, the remote commands and the `--play-smoke` automation, with the defects the review found.
> **Code:** `CasaEngine.Editor/PlayMode/EditorPlaySessionController.cs`, `CasaEngine.EditorServices/PlayMode/` (`EditorPlayModeService`, `EditorWorldPlaySnapshot`, `EditorWorldSleepService`), `CasaEngine.Editor/GameEditor.cs` (`StartPlayMode`, `StopPlayMode`, `TogglePlayModePause`), `CasaEngine.Editor/Controls/WorldViewportPanel.cs`, `CasaEngine.Editor/Remote/EditorRemoteViewCommands.cs`, `CasaEngine.Editor/History/EditorHistoryService.cs`

Play runs the world open in the editor as a game, in the viewport, without leaving the editor. The editor does not play the world itself: it plays a copy, and puts the edited world aside until Stop. How the copy, the sleep and the restore work inside is in [the architecture page](../architecture/play-in-editor-guide.md).

## Objective

Test the level being edited with its real gameplay (scripts, physics, player controllers, animations) and come back to the edited world untouched. Proof: `EditorPlaySessionController.StartSession` plays `EditorWorldPlaySnapshot.CreatePlayWorld(editWorld)` under the `EditorSimulation` policy; `StopSession` reinstalls the edit world.

## Prerequisites

- A project open, with a current world loaded in the editor runtime. Without a world, Play writes the warning `Play mode: no world is loaded in the editor runtime.` and does not start.
- Gameplay scripts that build, if the project sets a gameplay C# project. See [Scripts and Play](#scripts-and-play).
- No play session already running: Play is refused in any state other than editing (`EditorPlayModeService.TryStartPlay`).

## Access

Play is on the toolbar of the **World Viewport** panel, in the row that also holds the gizmo and view buttons. The two buttons are toggles drawn with the Play and Pause icons. They have no text on screen; `Play` and `Pause` are only the labels the code falls back to when an icon is missing (`WorldViewportPanel`, `CreateGizmoToggleButton`). The toolbar is built when the panel shows the gizmo toolbar (`ShowGizmoToolbar`). The Play and Pause toggles have no tooltip (the Grid and Camera preview buttons next to them have one).

## Interface

- **Play toggle.** Unchecked while editing. Checked while a session runs, including while it is paused.
- **Pause toggle.** Checked only while the session is paused. Pressing it with no session does nothing: the toolbar is synchronised back to the editor state after every action.
- **Orange border.** An orange frame (colour 230, 140, 0) surrounds the viewport during the session.
- **Viewport.** It shows the played world through the first camera found in it (see [Camera during Play](#camera-during-play)). The editor gizmo is off, the grid (3D and 2D) and the axis triad at the bottom left are not drawn until Stop (pause included), and the editor camera controls do not run until Stop.
- **Hierarchy.** It follows the current world of the runtime (`EntitiesPanel.Update`), so during Play it lists the entities of the play copy.

## Panels

- **World Viewport**: the toolbar buttons, the orange border and the played view.
- **Logs** (`panel_output`): the session messages (see [Log messages](#log-messages)).
- **Hierarchy**: the entities of the world currently running, as above.

## Actions

| Action | How | What the code does |
| --- | --- | --- |
| Start | Check the Play toggle, press `F5`, or the remote command `play.start` | `GameEditor.StartPlayMode`: rebuilds the gameplay scripts if their sources are newer, then `EditorPlayModeService.TryStartPlay`. |
| Pause or resume | Press the Pause toggle (no shortcut, no remote command) | `TogglePlayModePause`: `Playing` to `Paused` and back. Refused outside a session. |
| Stop | Uncheck the Play toggle, press `Shift+F5`, or the remote command `play.stop` | `StopPlayMode`: `EditorPlayModeService.TryStopPlay`, from `Playing` or `Paused`. |
| Read the state | Remote command `play.status` | Returns `editing`, `starting`, `playing`, `paused` or `stopping`. |

`play.start` returns the state `playing`; when the session did not start it fails with `Play mode did not start: see logs.read for the reason.` `play.stop` and `play.status` never fail on the state. There is no remote pause command (`EditorRemoteViewCommands` registers only `play.status`, `play.start` and `play.stop`).

### Log messages

| Message | When |
| --- | --- |
| `Play mode started on world '<name>'.` | The session started. |
| `Play mode stopped, edit world restored.` | The session ended. |
| `Play mode: no world is loaded in the editor runtime.` | Start with no current world (warning). |
| `Gameplay scripts changed: rebuilding before play...` | Start, with script sources newer than the loaded assembly. |
| `Play mode canceled: gameplay scripts are not buildable.` | The script rebuild failed (error). |
| `Play mode failed to start: <exception>` | An exception during start (error). |
| `Play mode stop reported an error: <exception>` | An exception during stop (error). |
| `Play mode pause reported an error: <exception>` | An exception during pause or resume (error). |
| `Play mode stopped by an unhandled gameplay exception: <exception>` | A script threw during the update (error). |
| `Play mode stopped by an unhandled gameplay draw exception: <exception>` | A script threw during the draw (error). |

The two session messages were seen in the running editor (read with `logs.read`; the stop message is also on the [log screenshot](#screenshots)). The others come from the code.

### What a session does

1. **Copy.** The edited world is serialised to an in-memory JSON document, the same writer as a saved `.world`, and a new world is built from it. The edit world is not cleared.
2. **Sleep.** The edit world is put to sleep: its active components get `OnDisable`, so its audio listener, voices and registrations are given back, and none of its entities is updated or drawn. See [ADR-0259](../decisions/0259-the-edit-world-sleeps-during-play.md).
3. **Policy.** The runtime switches to the `EditorSimulation` policy (begin play, scripts, physics, player controllers on) and the time scale is set to 1.
4. **Install.** The play world is set as the world to load. It loads on the next update of the hosted runtime, and the camera is bound then.
5. **Stop.** Every game sound except the `Editor` bus is stopped, the play world is cleared, the time scale returns to 1, the policy returns to `EditorPreview`, the edit world wakes and is reinstalled as the current world, the history is active again, and the viewport gets its editor camera back as it was.

What the copy contains is what a save would write. Entities that come from an entity asset are reloaded from the `.entity` file on disk, so an unsaved change of such an asset is not visible during Play (limit inherited from the save format, see [the world editor](world-and-entities-editor.md)).

### Camera during Play

At the start, the editor stops a camera look-through in progress, saves the state of the editor camera and gives player 1 and the keyboard focus to the viewport view (`WorldViewportPanel.EnterPlayMode`). During the session, a left click in the viewport activates the view again and gives the keyboard focus back to gameplay (`WorldViewportPanel`, `ActivateThisView`), for instance after a visit to another panel. When the play world has loaded, the view takes the first `CameraComponent` found on the root entities of the world, or a default camera when there is none, and the camera is resized to the viewport. At Stop the editor camera state is restored and player 1 is released.

### Pause

Pause sets the time scale to 0 and pauses every audio voice except those of the `Editor` bus; Resume sets it back to 1 and resumes the voices that Pause paused. What the code does while paused:

- The `Update` of entities and scripts is still called, with a zero time step.
- Physics stops: the physics system returns when the scaled elapsed time is not positive.
- A coroutine that waits one frame still advances, and `WaitForSecondsRealtime` counts real time.
- The UI of the views and of the world, screen fades and audio fades are updated with the unscaled game time.

See D6 in [Limitations](#limitations): the review could not tell what the author expects pause to freeze. There is no frame step.

### Scripts and Play

Play first compares the gameplay C# sources with the loaded assembly. If a source is newer, the scripts are rebuilt and reloaded before the session; a failed build cancels Play and the old assembly stays loaded. The build, the reload of the edited world and the Script row are described in [scripting-and-coroutines-editor.md](scripting-and-coroutines-editor.md) and [the scripting architecture](../architecture/scripting-and-coroutines.md); they are not repeated here. During a session the rebuild is refused: `Stop the play session before rebuilding the gameplay scripts.`

### Automation: `--play-smoke`

```text
CasaEngine.Editor.exe --project <project.json> --play-smoke --capture-delay 2 --diagnostics-out diag.txt --screenshot-out shot.png
```

The option runs one full session on the loaded world (start, pause, resume, stop) and records `PASS` and `FAIL` lines, with captures `1-edit`, `2-play` and `3-restored` when `--screenshot-out` is given. The lines are written under `Play smoke:` in the diagnostics file. The report also gives the path of the script assembly loaded before and during the session (`baseline scripts:`, `play scripts:`) and the type of the play world proxy (`play world proxy:`). [`Tools/automation-smokes.sh`](../../Tools/automation-smokes.sh) runs it as scenario `s8`. It was not run for this document. See D9 for three checks that cannot fail.

## Editable properties

Not applicable: Play has no property of its own. Whether the project builds gameplay scripts is set by the project settings `GameplayDllName` and `GameplayCsprojName`; see [scripting-and-coroutines-editor.md](scripting-and-coroutines-editor.md).

## Workflow

1. Open a project and its world.
2. Press `F5` (or check the Play toggle). The viewport shows the played world with an orange border; `Play mode started on world '<name>'.` is in the Logs panel.
3. Press the Pause toggle to freeze the simulation, press it again to continue.
4. Press `Shift+F5` (or uncheck the Play toggle). The edit world is back, with its editor camera; `Play mode stopped, edit world restored.` is in the Logs panel.

Steps 2 and 4 were run through `play.start` and `play.stop` on a copy of `SpriteDrawOrderSample`; the toolbar buttons, the shortcuts and Pause were not driven (see Limitations).

## Shortcuts

| Shortcut | Action | Code |
| --- | --- | --- |
| `F5` | `StartPlayMode` | `GameEditor.Update`, keyboard shortcuts |
| `Shift+F5` | `StopPlayMode` | same |

The shortcuts are read only when the editor shell is not capturing the keyboard (`IsEditorShellCapturingKeyboard`). `F5` does not look at the state: pressed during a session it calls `StartPlayMode` again (D4). The other editor shortcuts stay read during Play. `Ctrl+Z`, `Ctrl+Shift+Z`, `Ctrl+Y` and `Ctrl+S` are described under [Undo and redo](#undo-and-redo) and [Saving](#saving). `Ctrl+D`, `Ctrl+C`, `Ctrl+X` and `Ctrl+V` call the duplicate, copy, cut and paste actions of `GameEditor`, which act on the active UI screen or cutscene document and do nothing on a world.

## Saving

Saving is refused during a session:

- `Ctrl+S`, `File > Save` and the other paths into `SaveCurrentProject` log the warning `Play mode is active: stop the play session before saving the project.` and write nothing.
- The remote `project.save` is refused with `The editor is in play mode: call play.stop first.`
- Leaving the editor or switching project with modified documents, then choosing to save, first stops the session (`TrySaveAllModifiedDocuments`). Opening a world from the editor also stops the session first.
- Opening the project launcher is refused with `Play mode is active: stop the play session before switching project.`; see D10.

Neither Start nor Stop changes the modified state of the world: the editor does not touch it.

## Undo and redo

The editor history is suspended for the whole session (`EditorHistoryService.IsSuspended`), and the session itself (`StartSession`, `StopSession`) does not clear the undo stacks. A Start that first rebuilds the gameplay scripts does clear the world history and replaces the open world before the session begins (`GameEditor.PrepareWorldsForScriptReload`); see [scripting-and-coroutines-editor.md](scripting-and-coroutines-editor.md).

- `Ctrl+Z`, `Ctrl+Shift+Z` and `Ctrl+Y` do nothing and write nothing: `Undo` and `Redo` return without acting while suspended.
- A command executed through the history is refused with the warning `Edit command '<description>' ignored: the editor history is suspended during a play session.` An Inspector write on an entity, a component or the world goes through that check.
- Documents written through `DocumentInspectorHistory` (Sound, Sprite, StaticModel, Texture) are changed without an entry and without a message; see D7.
- The remote edit commands, `history.undo`, `history.redo`, `world.open` and `world.create` are refused with `The editor is in play mode: call play.stop first.`

The remote refusals of `project.save`, `history.undo`, `entity.create` and `world.open` were seen in the running editor during a session. The keyboard and Inspector refusals come from the code.

## Limitations

The review is [retrodoc-review-play-in-editor-guide.md](../audits/retrodoc-review-play-in-editor-guide.md). The four `question` items are written as what the code does; the author has not decided them.

- **No frame step, no free camera.** Nothing in the service or the controller steps one frame, and the viewport has no eject camera.
- **No remote pause.** The pause toggle has no command and no shortcut.
- **No first screen.** `EditorSimulation` has `UseExternalViewManagement` on, so the project's `FirstScreenName` is not opened during Play (`GameManager.OpenFirstScreen` returns). Direct drawing by scripts works.
- **One play world.** The controller holds one play world and one edit world at a time.
- **D1** (major). A world a script switches to by name during Play is not cleared at Stop nor when the editor closes: `StopSession` clears only the world it created. Already named in [ADR-0259](../decisions/0259-the-edit-world-sleeps-during-play.md) (context, L17).
- **D2** (major). After such a switch the viewport keeps the camera of the first play world: the camera is bound only on the first `WorldLoaded` of the session.
- **D3.** An exception thrown after the play world is installed, in a handler of the start event, returns the service to `Editing` while the edit world sleeps and the play world is current; a Stop is then refused. The trigger is not established.
- **D4.** `F5` during a session with modified script sources writes `Stop the play session before rebuilding the gameplay scripts.` then `Play mode canceled: gameplay scripts are not buildable.`, though the session continues. With no modified scripts the second press is silent.
- **D5.** The selection is not cleared at Stop: an entity of the destroyed play world can stay selected.
- **D6** (question). Pause is the time scale at 0 plus paused voices, so coroutines that wait a frame, the UI, the screen fades and the audio fades continue; see [Pause](#pause).
- **D7** (question). During Play, the four document types listed under Undo and redo are modified without an entry, while the history comment says commands are refused while suspended. See also [editor-inspector.md](editor-inspector.md).
- **D8.** Capturing the world for Play writes the initial local transform of the world references of the edit world (`EditorEntityJsonSerializer.SaveWorld`), so the edit world is not "untouched", and it sleeps during the session. A script rebuild captures the world the same way.
- **D9.** In `--play-smoke`, `play session started`, `world swapped to play copy` and `play world materialized` are always `PASS`; a failure shows only as `FAIL - play never reached running state` after 15 seconds. The smoke does not check that the edit world is awake after Stop.
- **D10** (question). A project change chosen from a project launcher that was already open is not guarded against Play: only opening the launcher is refused.
- **D11** (question). Stop does not restore the virtual resolution of the edit world nor the window size to its cameras; the view camera is resized by the viewport.
- **Copy limits.** What a save loses is missing from the copy too (entities from `.entity` files, child entities, `IsEnabled`); see the reviews [world editing](../audits/retrodoc-review-world-editing.md) and [world and entities](../audits/retrodoc-review-world-and-entities.md).
- **Not verified.** The Pause toggle, `F5` and `Shift+F5`, the fail-stop, the refusals through the keyboard and the Inspector, and `--play-smoke` were not run (`manual check missing`).

## Screenshots

Taken on a temporary copy of `SpriteDrawOrderSample`, with `play.start`, `play.stop` and `capture.window`.

- [play-in-editor-edit.png](../images/editor/play-in-editor-edit.png): the editor before Play, with the default 3D editor camera, the Play and Pause toggles unchecked.
- [play-in-editor-playing.png](../images/editor/play-in-editor-playing.png): during Play, the orange border, the Play toggle checked, and the three discs seen by the game camera.
- [play-in-editor-logs.png](../images/editor/play-in-editor-logs.png): after Stop, the Logs panel showing the entity destruction lines and `Play mode stopped, edit world restored.`; the start message has scrolled out of the visible rows.

A capture of the paused state is a manual capture to make: it is not reachable by automation.

## Links

- Architecture: [play-in-editor-guide.md](../architecture/play-in-editor-guide.md).
- Scripts and Play: [scripting-and-coroutines-editor.md](scripting-and-coroutines-editor.md).
- Remote commands: [editor-remote-control.md](editor-remote-control.md). History: [editor-history.md](editor-history.md). Design notes: [play-in-editor-design-notes.md](play-in-editor-design-notes.md).
- ADR: [ADR-0018](../decisions/0018-play-in-editor-session-model.md), [ADR-0259](../decisions/0259-the-edit-world-sleeps-during-play.md), [ADR-0293](../decisions/0293-a-world-can-sleep-while-another-plays-and-resume.md).
