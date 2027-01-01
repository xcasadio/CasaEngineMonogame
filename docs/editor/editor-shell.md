# Editor shell

> **Status:** Implemented
> **Verified against:** `354bcf49c`; the history of a closed Animation2D document against `93f59cb71` with the change that drops it; the recent projects list, the start-up options and the clipboard warnings against `e249e3dc2 + this change`; floating and hidden documents against the change that finds them again; layout loading and reset against the change that keeps the open documents; the Logs filter and scrolling against `ad7dfab38 + this change` (tests, not seen in the editor); About and New Project against `2bf2f85dc + this change` (tests and editor); closing the launcher against the same (tests, not seen in the editor)
> **Verification:** code, build, tests, editor, manual check missing
> **Summary:** The main window of the editor: the project launcher, the default panel layout, the File, Edit, Windows, Tools and Help menus, the global shortcuts, undo and redo, saving, saved layouts, the Logs panel, the Editor Preferences panel and the start-up options a user needs.
> **Code:** `CasaEngine.Editor/GameEditor.cs` (`GameEditor`), `CasaEngine.Editor/Program.cs`, `CasaEngine.Editor/EditorAutomationOptions.cs`, `CasaEngine.Editor/ProjectLauncher/ProjectLauncherWindow.cs`, `CasaEngine.Editor/Docking/EditorShellLayoutBuilder.cs`, `CasaEngine.Editor/Workspaces/`, `CasaEngine.Editor/History/EditorHistoryService.cs`, `CasaEngine.EditorServices/History/EditorHistoryStack.cs`, `CasaEngine.Editor/Controls/LogsPanel.cs`, `CasaEngine.Editor/Log/LoggerEditor.cs`, `CasaEngine.Editor/Controls/EditorPreferencesPanel.cs`, `CasaEngine.Editor/Runtime/EditorPreferencesStore.cs`

The shell is the frame around every other tool of the editor. It opens a project, lays out the panels, hosts the menus and the global shortcuts, keeps the undo history, writes the project, and asks before a modified document is lost. The tools themselves (the world viewport, the screen editor, the cutscene editor...) have their own guides; this document covers what the shell does for all of them.

## Objective

Open a project, work in a docked window with a menu bar, undo and redo what was done, save, and leave without losing work by mistake.

## Prerequisites

- A project file (`<name>.json`) to open, or a folder where the launcher can create one.
- The menu bar exists only after a project has been opened (`GameEditor.EnsureShellChromeInitialized`, called once a project is loaded). Until then the window holds only the project launcher.

## Access

### Starting the editor

`CasaEngine.Editor.exe` without options shows the project launcher. With `--project <file>` the editor opens that project at once and skips the launcher.

| Option | What it does |
|---|---|
| `--project <project file>` | Opens the project. No launcher. |
| `--open-asset <path>` | After the project is loaded, opens the asset in its panel. A relative path is resolved against the project folder; a path outside the project is refused. A path that cannot be resolved, or an asset that cannot be opened, writes a warning in the Logs panel ("Unable to open startup asset ..."). Used alone, it is not an automated run. |
| `--remote` | Starts the remote-control server when the editor runtime is initialised (the same switch as Tools > Remote Control). That initialisation runs when a project opens (`GameEditor.EnsureEditorRuntimeInitialized`) or under automation, so without `--project` the server starts only once a project is opened from the launcher. The window title then ends with " [Remote Control]". See [editor-remote-control.md](editor-remote-control.md). |

The editor has many other options (`--screenshot-out`, `--save-project`, the `--cutscene-...` family...). They are the automation options of the remote-control document, not a user feature. An unknown option, a missing value or a value that cannot be read writes a warning in the log at start-up, and the editor starts without it: a misspelt `--projet` starts the editor on the launcher. An argument that starts with `--` is never taken as a value (`--project --remote` reports that `--project` has no value and starts the remote control). In an automation run each of these also makes the exit code 1.

Observed in the editor: started with `--remote --project <copy of a sample>`, the editor opened the project directly, without the launcher and without writing `mostRecentProjects.json`.

### The project launcher

The launcher is a modal window titled "Open a project", 700 by 480 pixels, centred on the editor.

| Label | Effect |
|---|---|
| "Recent Projects" (list) | The projects opened before, most recent first. Each row shows the file name and, in italics, the full path. A double-click opens the project. |
| "Open Selected" | Opens the selected project of the list. Does nothing without a selection. |
| "Browse" | A native Windows file dialog titled "Open a CasaEngine Project", filtered on `*.json`. The chosen file is added to the list and opened. |
| "New Project" | Shows a form under the buttons: "Name:" (default `MyProject`), "Path:" (default the Documents folder; the "…" button opens a native folder dialog), "Cancel" (closes the form) and "Create". |

- A project file that no longer exists opens a box "File Not Found" ("Project file not found: ... It will be removed from the recent list.") and is removed from the list.
- "Create" with an empty name or path shows the box "Validation" ("Please enter a project name and path."). A folder that cannot be created shows the box "Error" ("Cannot create directory: ..."). A folder that already holds `AssetInfos.json`, `DefaultWorld.world` or `<Name>.json` shows the box "New Project" (`The folder already holds a project (...). Choose another folder.`) and the launcher stays open. Otherwise the folder is created if it does not exist, the launcher closes, and the project `<Path>/<Name>.json` is created and opened.
- A project that fails to open or to create shows the box "Error" with "Failed to open project:" or "Failed to create project:" and the reason. The launcher comes back once the box is dismissed.
- When documents or the world are modified, the choice is first confirmed by the question "Open Project" ([editor-message-boxes.md](editor-message-boxes.md)); every open document of the old project is then closed before the new one loads.
- The recent list is the file `%APPDATA%/CasaEngine/mostRecentProjects.json`, next to the editor preferences, so it is the same from any folder the editor is started from. When that file does not exist, a `mostRecentProjects.json` found in the working folder is read and written there; the old file is left as it is. A file that cannot be read or written gives a warning in the log with its path.
- "New Project" under the File menu opens the launcher on this form; "Open Project" opens it on the recent list. While the form is shown the list is shorter, so that the form fits the window. A new project is added to the recent list once it is created.
- Closing the launcher (close button or Escape) while no project was opened closes the editor.
- The launcher is refused during a Play session: the Logs panel gets the warning "Play mode is active: stop the play session before switching project."

Not observed in the editor: the launcher and its boxes were not reachable by remote control. Everything above comes from the code.

## Interface

![The editor with the default layout, on a copy of SpriteDrawOrderSample](../images/editor/editor-shell-main-window.png)

The window title is "CasaEngine Editor - <project name>", or "CasaEngine Editor" while the project has no name (`GameEditor.UpdateWindowTitle`).

From top to bottom: the menu bar (File, Edit, Windows, Tools, Help), then the dock area. The code has no status bar, although [editor-workspace-layouts.md](editor-workspace-layouts.md) lists one: that sentence of the neighbouring document does not match the code.

### Default layout

Built by `EditorShellLayoutBuilder.CreateDefaultLayout`, and used when a project opens without a saved layout, and by Reset Layout.

| Zone | Panels (tabs) | Notes |
|---|---|---|
| Left, 22% of the width | "Hierarchy" (active), "Toolbox" | Cannot be closed. |
| Centre, document area | "World Viewport" | Cannot be closed or floated. Other documents open as tabs in this area. |
| Right | "Inspector" | Cannot be closed. |
| Bottom, 28% of the height | "Content Browser" (active), "Logs" | Can be closed and floated. |

The contents of Hierarchy, Inspector and Toolbox change with the active document: see [editor-workspace-layouts.md](editor-workspace-layouts.md). Other panels are added on demand: "Audio" and "Editor Preferences" from the Windows menu, and the "Animation2D Timeline" and "Cutscene Timeline" panels when a document of that kind is active.

## Panels

| Panel | Opens from | What it shows |
|---|---|---|
| World Viewport | Default layout | The edited world. See [editor-2d-viewport.md](editor-2d-viewport.md) and [viewport-camera-controls.md](viewport-camera-controls.md). |
| Hierarchy, Inspector, Toolbox | Default layout | The panels of the active document. |
| Content Browser | Default layout | The assets of the project. |
| Logs | Default layout | The editor log, see below. |
| Audio | Windows > Audio | The audio profiler. |
| Editor Preferences | Windows > Editor Preferences | The mouse and camera preferences, see below. |

No menu entry reopens a closed Content Browser or Logs panel. Reset Layout, or Load Layout of a layout that holds them, brings them back.

### Logs panel

![The Logs panel, with the "All" filter, "Copy all" and the trash button](../images/editor/editor-shell-logs.png)

The Logs panel shows the messages the editor and the engine write through `Logs`, newest at the bottom. Each line reads `HH:mm:ss [Verbosity] message`, coloured by level (Trace grey, Debug light green, Info white, Warning yellow, Error red).

| Control | Effect |
|---|---|
| Filter box, default "All" | "All", "Trace", "Debug", "Info", "Warning" or "Error". "All" shows every line; a level shows that level and the worse ones ("Warning" shows the warnings and the errors). Choosing a filter goes to the last line. |
| "Copy all" | Copies the visible lines to the clipboard, one per line. Disabled while no line is visible. |
| Trash button | Empties the log. The button shows the text "Clear" instead if the trash icon is missing. |
| Right-click a line, "Copy line" | Copies that line. |

- The log keeps the last 10 000 messages. Past that limit the oldest 1 000 are dropped at once (`LoggerEditor`). The filtered view is rebuilt on every such cut.
- A new line scrolls the list down only when it already shows the last lines; a list scrolled up stays where it is.
- A clipboard failure of "Copy all" or "Copy line" writes a warning in the log.
- Observed in the editor: after `panel.activate` on `panel_output`, the capture shows the panel with "All", "Copy all" and the trash icon, and the lines of the start-up (asset loading, "Entity added", audio output).

### Editor Preferences panel

Windows > Editor Preferences docks the panel as a tab of the Content Browser and Logs group, or brings it to the front if it is already open. The panel edits the per-user mouse and camera preferences of the viewports, applied at once to every viewport. The labels, the bounds, the file and its rules are in [editor-preferences.md](editor-preferences.md). Its "Reset to defaults" button restores every preference, including the three toolbar toggles of the world viewport.

Not observed in the editor: no remote command opens this panel, and the preferences of the user were not touched. This section comes from the code.

## Actions

### File menu

| Entry | What it does |
|---|---|
| New Project | Opens the project launcher on the new project form. |
| Open Project | Opens the project launcher. |
| Save | Saves the project (see Saving). |
| Build Scripts | Rebuilds the gameplay scripts and the plugins of the project and reloads them. Refused during Play: the log gets "Stop the play session before rebuilding the gameplay scripts." |
| Exit | Closes the editor, after the question "Quit" if documents or the world are modified. The window close button does the same. |

### Edit menu

The menu is built each time it opens.

| Entry | What it does |
|---|---|
| Undo, or "Undo <description>" | Undoes the last entry of the active history. Greyed when there is nothing to undo. |
| Redo, or "Redo <description>" | Redoes the last undone entry. Greyed when there is nothing to redo. |
| Duplicate | In a cutscene document: duplicates the selected action. In a screen document: duplicates the selected node. In any other document: nothing. |
| Cut, Copy, Paste | In a cutscene document: act on the selected action. Otherwise: act on the selected node of the last screen opened, through a text clipboard private to the editor. |

Duplicate, Cut, Copy and Paste are never greyed (D12). They act on the document in front, and only when it is a screen or a cutscene: with the world active they do nothing and the node clipboard keeps what it held. The entities of the world have their own duplicate command (`EntitiesPanel`), which neither this menu nor Ctrl+D reaches (D12), and they cannot be copied yet.

### Windows menu

| Entry | What it does |
|---|---|
| Audio | Docks the Audio panel, or brings it to the front. |
| Editor Preferences | Docks the Editor Preferences panel, or brings it to the front. |
| One entry per plugin panel | Docks the panel, or brings it to the front. Present when the plugins of the project add panels ([editor-plugins.md](editor-plugins.md)). |
| Save Layout | Writes the current layout (see Saved layouts). |
| Load Layout | Reads the saved layout back. |
| Reset Layout | Puts back the default layout. |

### Tools menu

| Entry | What it does |
|---|---|
| Remote Control (check box) | Checked while the remote-control server runs. Checking it starts the server, unchecking it stops it. Off by default. See [editor-remote-control.md](editor-remote-control.md). |
| One submenu per plugin | The commands that the plugin adds ([editor-plugins.md](editor-plugins.md)). |

### Help menu

| Entry | What it does |
|---|---|
| About CasaEngine | A message box with the name and the version of the editor. |

## Editable properties

Not applicable: the shell has no property sheet. Its only editable values are the preferences, in [editor-preferences.md](editor-preferences.md).

## Workflow

1. Start the editor, choose a project in the launcher (or start it with `--project`).
2. Work in the documents. A tab title ending with " *" marks a document with unsaved changes.
3. Undo and redo with Ctrl+Z and Ctrl+Y, or the Edit menu.
4. Save with Ctrl+S or File > Save.
5. Arrange the panels, then Windows > Save Layout to keep the arrangement for the project.
6. Quit with File > Exit. Answer the "Quit" question if it appears.

## Shortcuts

The global shortcuts are read in `GameEditor.Update`.

| Shortcut | Action |
|---|---|
| Ctrl+Z | Undo |
| Ctrl+Y, Ctrl+Shift+Z | Redo |
| Ctrl+D | Duplicate (same behaviour as the Edit menu entry) |
| Ctrl+C, Ctrl+X, Ctrl+V | Copy, Cut, Paste (same behaviour as the Edit menu entries) |
| Ctrl+S | Save the project |
| F5, Shift+F5 | Start and stop Play. See [play-in-editor.md](play-in-editor.md). |

- A view that reads keys (the world view, the view of an entity or asset document, a preview with such a view) gives up the keyboard on a left click anywhere else, including a click on a floating panel drawn over it, so its keys no longer act (`GameEditor.HookViewportInputCoordination`, `WorldViewportPanel.IsOnView`). A right or middle click elsewhere does not take the keyboard from it. A view that gives up its input ends its own mouse capture only, not the one another view holds (`WorldViewportPanel.ReleaseInputOf`).
- The shortcuts are off while a menu is open, while a message box is open, and while a text field that can be edited holds the keyboard focus (`GameEditor.IsEditorShellCapturingKeyboard`). Ctrl+Z in a text field therefore does not undo the world.
- The keyboard is read directly, also when the editor window is not the active window, and without asking whether a focused control handled the same keys (D14, a question of the review). The review found no double effect today.

## Saving

Ctrl+S and File > Save run the same code (`GameEditor.RequestSaveProject`, which asks before overwriting a UI screen that another program changed, then calls `SaveCurrentProject`).

- Refused during Play: the Logs panel gets "Play mode is active: stop the play session before saving the project." and nothing is written.
- Without a loaded project: "No project is currently loaded."
- Otherwise, in this order: the active Animation2D and cutscene documents, then every document that has unsaved changes (screens, materials, textures, static models, visual effects, sprites, sounds, particles, audio mixers, Animation2D, cutscenes, entity assets, documents of plugins), then the game modes edited from the world inspector, then the shared assets edited in the viewport ([viewport-component-handles.md](viewport-component-handles.md#saving)), then the world and the project file, then the asset catalog. The log ends with "Project saved: <project file>" when nothing is left modified, and otherwise with the warning "Project only partly saved, still modified: <Kind: title, …> (<project file>)".
- If a game mode cannot be saved, the world stays modified and the log says "A game mode could not be saved: the world stays modified." If only a shared asset cannot be saved, it says "An asset edited in the viewport could not be saved: the world stays modified."
- Observed in the editor, through the remote command `project.save`, which calls the same method: on the copy of the sample, after one entity was added, `AssetInfos.json`, `DrawOrderWorld.world` and the project file `SpriteDrawOrderSample.json` were rewritten, `editor.status` went from `unsaved_changes: true` to `false`, and the log got "Project saved: <project file>". The layout file was not written by the save.

What the user must know about failures:

- Any error raised while the world or the project file is written, or a world that has no file name, shows a message with the error and leaves the editor open; the world stays modified (`GameEditor.TryPersistWorld`). Only an out-of-memory or stack-overflow error is not caught. The stack trace of an error that is not a file or operation error is in the log. Not tried in the running editor.
- When a document could not be saved, the line "Project saved" is not written: the warning "Project only partly saved, still modified: <Kind: title, …> (<project file>)" names what is left (`ModifiedDocuments.DescribeProjectSave`). Not tried in the running editor.

### Unsaved changes and the questions

A document with unsaved changes shows " *" at the end of its tab title. Closing it, quitting, opening another project and opening another world ask "Save / Don't Save / Cancel". The questions, their texts and the documents that ask are in [editor-message-boxes.md](editor-message-boxes.md).

- Closing a document drops its undo history, Animation2D included: a document opened again starts with an empty one.
- A document shown in a floating window or an auto-hide drawer keeps its one tab: opening its asset again creates no second tab (a floating window comes to the front), and its title shows " *" while it is modified.

## Undo and redo

The shell keeps one history per authoring context: the world, and one per open document. Undo and Redo act on the history of the active document (World Viewport active: the world), or on the Content Browser history once the author has pressed in that panel, until a press in the viewport, the Hierarchy or the Inspector. The structure, the contexts and the plug-in of a new panel are in [editor-history.md](editor-history.md); the values written by the Inspector are in [editor-inspector.md](editor-inspector.md).

- The menu label is "Undo <description>" or "Redo <description>" with the description of the entry (`BuildHistoryMenuLabel`). Observed in the editor: adding an entity with `entity.create`, then `history.undo`, answered the description "Add Entity" (so the menu reads "Undo Add Entity"); the status went from `unsaved_changes: true` to `false` and back to `true` after `history.redo`.
- Each history keeps 100 entries (`EditorHistoryStack`); the oldest is dropped beyond that.
- During Play the history is suspended: edits are refused, and Undo and Redo do nothing and say nothing (D13). A refused edit writes "Edit command '<description>' ignored: the editor history is suspended during a play session." in the Logs panel.
- While a gesture or a text transaction is open (the text of the screen Inspector), Undo is enabled and reports success without undoing anything (D13). Clearing a history while a transaction is open undoes its pending changes.
- Switching project clears every history.

## Saved layouts

Three entries of the Windows menu manage the layout of the panels. The file is `.casaeditor/layout.editor.json` in the folder of the project file (the viewport state is in `.casaeditor/viewport.editor.json` beside it).

| Entry | Effect |
|---|---|
| Save Layout | Writes `layout.editor.json` and the viewport state, then logs "Editor layout saved: <path>". This is the only moment the layout is written: closing the editor does not save it. |
| Load Layout | Reads the file. Without a file the Logs panel gets the warning "No persisted editor layout was found." and the default layout is put back. A file that cannot be read gives "Failed to load persisted editor layout '<path>': <reason>" and the default layout. |
| Reset Layout | Puts back the default layout. |

- When a project opens, its saved layout is read without an "Editor layout loaded" line; without a file the default layout is used. A file that cannot be read is not silent: the Logs panel gets the warning "Failed to load persisted editor layout '<path>': <reason>".
- Reset Layout docks every open document as a tab of the document area, with its content and its changes, whether it was docked, floating or auto-hidden. A tool panel that was floating or auto-hidden is not reset (D8).
- A loaded layout, at project open or through Load Layout, keeps the documents: each document tab of the layout is filled, by the open document or by opening its file again; a document whose file is gone is removed with a warning; an open document that the layout does not name keeps a tab in the document area (D7).
- Without a project the layout and the viewport state would be written in the working folder of the editor (D11). The menu is only reachable once a project is open, so this concerns the closing of the editor only: on every close the editor writes the viewport state when one exists (`GameEditor.Dispose` calls `SavePersistedViewportViewState`, which returns without writing when no world viewport was shown and no saved state was read) and never the layout, so `viewport.editor.json` is rewritten at each such close.
- The window layout and the Hierarchy, Inspector and Toolbox panels are described in [editor-workspace-layouts.md](editor-workspace-layouts.md).

## Preferences file

The per-user preferences are written by the shell, not by the project: `%APPDATA%/CasaEngine/editor.preferences.json`, one second after the last change and when the editor closes. An unreadable file or a file of another version is reported in the Logs panel with its path. See [editor-preferences.md](editor-preferences.md), which also states that a file that cannot be read is copied to `<name>.invalid` before anything replaces it.

## Limitations

Defects of [the review](../audits/retrodoc-review-editor-shell.md) that touch the gestures above:

- **D1** (fixed) "Project saved" was written even when a document failed. A write error during Save or Save Layout shows a message naming the file and leaves the editor open (the world stays modified after Save). Not tried here.
- **D6** (fixed) A floating or hidden document is found again: one tab per asset, and its title is updated.
- **D7** (fixed) A loaded layout gives every kind of document its content back.
- **D8** (fixed for documents) Reset Layout keeps the open documents. A floating or auto-hidden tool panel is still left where it is.
- **D9** (fixed) Closing the launcher while no project was opened closes the editor.
- **D10** (fixed for the listing; the list escapes the path) The name of a new project is not validated.
- **D11** Without a project, layout and viewport state are written in the working folder.
- **D12** (fixed for About and New Project) Duplicate, Cut, Copy and Paste are always enabled, and act only in a screen or cutscene document.
- **D23** (fixed) Outside a screen or cutscene document, Copy, Cut, Paste and Duplicate do nothing and leave the node clipboard as it was.
- **D13** Undo reports success during a text transaction without undoing; Ctrl+Z during Play does nothing and says nothing; Clear on a history undoes an open transaction.
- **D14** The global shortcuts read the raw keyboard, also when the window is inactive (a question of the review, not a confirmed defect).
- **D18** (fixed for an unreadable file) A preferences file that cannot be read is copied to `<name>.invalid`; the keys of a newer version are still dropped by the first change, without a copy.
- **D21** (fixed for the filter and the scrolling) The Logs view is still rebuilt on every cut of the log.

Other limits:

- A crash writes `editor-automation-error.txt` in the working folder, or the file given by `--diagnostics-out`, even outside an automated run. When that place refuses the write, the report goes to `%APPDATA%/CasaEngine`; the original error is rethrown in every case.
- The shell has no status bar.
- Not seen in the editor: the menus, the launcher, the message boxes, the Editor Preferences panel, Save Layout, Load Layout and Reset Layout, and the keyboard shortcuts (the automation cannot click or press keys). They are described from the code. The unit tests cover the logic of the preferences, the questions and the history, not the clicks.

## Screenshots

- `docs/images/editor/editor-shell-main-window.png`: the whole editor window, default layout, on a temporary copy of `SpriteDrawOrderSample`. The menu bar reads File, Edit, Windows, Tools, Help. The Hierarchy panel lists the four entities of the sample world, the Inspector shows "Select an entity or the world to ..." (its text is cut at the panel edge), and the Content Browser shows the folder of the project.
- `docs/images/editor/editor-shell-logs.png`: the same window with the Logs tab in front, "All" filter, "Copy all" and the trash button.

Screenshots still to be taken by hand (the automation cannot open them): a menu open (File, Edit, Windows), the project launcher, the "Quit" question, the Editor Preferences panel.

## Links

- Internals of the shell: [docs/architecture/editor-shell.md](../architecture/editor-shell.md).
- [editor-history.md](editor-history.md): the history stacks and the dirty state.
- [editor-message-boxes.md](editor-message-boxes.md): the questions.
- [editor-preferences.md](editor-preferences.md): the preferences file and panel.
- [editor-workspace-layouts.md](editor-workspace-layouts.md): contextual panels and the layout file.
- [editor-inspector.md](editor-inspector.md): the Inspector control.
- [editor-input-routing-architecture.md](editor-input-routing-architecture.md): how the input reaches the shell and the viewports.
- [editor-remote-control.md](editor-remote-control.md): `--remote`, the Tools menu and `casa-editor`.
- [play-in-editor.md](play-in-editor.md): Play, F5 and the suspended history.
- ADR: [0041](../decisions/0041-editor-message-boxes-are-mgui.md), [0091](../decisions/0091-editor-user-preferences-file.md), [0143](../decisions/0143-every-modified-document-asks-before-its-changes-are-lost.md).
