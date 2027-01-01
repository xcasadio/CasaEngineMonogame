# Editor shell architecture

> **Status:** Implemented
> **Verified against:** `76fcbb6ca`; the recent projects list, the start-up options, the clipboard warnings and the timeline allocations against `e249e3dc2 + this change`; the removal of the obsolete close decision method against `d7474c7ac` + this change
> **Verification:** code, build, tests, manual check missing
> **Summary:** How the editor application starts and runs: the projects, `GameEditor` and what it owns, the panel registry and the dock layout, the open documents and the active one, the shared history and the modified state, the questions asked before changes are lost, the project save, the log, the preferences, the order of update and draw, the input of the shell, the generic timeline control, and the defects the review found.
> **Code:** `CasaEngine.Editor/Program.cs`, `CasaEngine.Editor/GameEditor.cs` (and the two companions `GameEditor.Remote.cs`, `GameEditor.DocumentUndoSmoke.cs`), `CasaEngine.Editor/EditorAutomationOptions.cs`, `CasaEngine.Editor/EditorAutomationOutcome.cs`, `CasaEngine.Editor/EditorContextService.cs`, `CasaEngine.Editor/EditorDocumentKind.cs`, `CasaEngine.Editor/Workspaces/`, `CasaEngine.Editor/Docking/`, `CasaEngine.Editor/History/`, `CasaEngine.EditorServices/History/`, `CasaEngine.Editor/Log/`, `CasaEngine.Editor/ProjectLauncher/`, `CasaEngine.Editor/Runtime/EditorPreferences*.cs`, `CasaEngine.Editor/Controls/LogsPanel.cs`, `CasaEngine.Editor/Controls/Timeline/`

This document describes system S28 of the retrodocumentation audit as the code stands. The user side is in the editor guide [editor-shell.md](../editor/editor-shell.md). The defects quoted (D, X and C numbers) come from the review [retrodoc-review-editor-shell.md](../audits/retrodoc-review-editor-shell.md); each was read again in the code for this document, and nothing is corrected by it. No OpenSpec spec covers this system.

Where another document already describes a part in detail, this one gives a few lines and a link: [editor-history.md](../editor/editor-history.md) (history), [editor-workspace-layouts.md](../editor/editor-workspace-layouts.md) (layouts and contextual panels), [editor-input-routing-architecture.md](../editor/editor-input-routing-architecture.md) (input routing), [editor-message-boxes.md](../editor/editor-message-boxes.md) (message boxes), [editor-preferences.md](../editor/editor-preferences.md) (preferences), [timeline-generic.md](../editor/timeline-generic.md) and [timeline_control_architecture.md](../editor/timeline_control_architecture.md) (timeline control).

Out of scope, only named where they meet the shell: the remote control and the automation runs (`GameEditor.Remote.cs`, `GameEditor.DocumentUndoSmoke.cs`, see [editor-remote-control.md](../editor/editor-remote-control.md)), the Play session ([play-in-editor.md](../editor/play-in-editor.md)), the Inspector, the Content Browser and every document editor, which each have their own system.

## Solutions and projects

| Project | Role for this system | In which solution |
|---|---|---|
| `CasaEngine.Editor/CasaEngine.Editor.csproj` | The editor application (`WinExe`): `Program`, `GameEditor`, panels, docking, history front end, log, launcher, preferences, timeline control. | `CasaEngine.Editor.MonoGame.sln` |
| `CasaEngine.EditorServices/` | Library without UI. Holds `EditorHistoryStack` (`History/`), shared by the editor and its tests. References `CasaEngine`, `MGUI.Core`, `MGUI.Shared`. | `CasaEngine.Editor.MonoGame.sln` |
| `CasaEngine/` | The runtime that the editor hosts (`HostedEditorGameAdapter`, see [application-and-game-loop.md](application-and-game-loop.md)); the input classes `InputRouter` and `ViewManager`. | both solutions |
| `MGUI/` (submodule) | `MGDesktop`, `MGDockHost`, `MGMenuBar`, `MGGrid` and the other controls. | both solutions |
| `Tools/CasaEngine.Editor.Remote.Protocol` | Protocol of the remote control. | `CasaEngine.Editor.MonoGame.sln` |
| `CasaEngine.Tests/CasaEngine.Tests.csproj` | Tests, reaching internal types through `InternalsVisibleTo("CasaEngine.Tests")` (`CasaEngine.Editor/InternalsVisibleTo.Tests.cs`). Not part of either solution file. | neither |

## Runtime and editor boundary

The whole system is editor code. The runtime does not reference it. The shell reaches the runtime through `EditorRuntime` and `HostedEditorGameAdapter`; during a Play session it calls the runtime's update with the gameplay policy and stops the session if gameplay code throws.

Two parts are not in `CasaEngine.Editor`:

- `EditorHistoryStack` lives in `CasaEngine.EditorServices/History/`; the rest of the history (`EditorHistoryService`, `EditorHistoryContext`, `EditorDirtyStateService`, the close and exit coordinators) is in `CasaEngine.Editor/History/`.
- Several editor panels and the timeline control are `internal`; the tests see them through the `InternalsVisibleTo` attribute.

The shell is the only place where the editor owns the window and the views. When `GameplayExecutionPolicy.UseExternalViewManagement` is set by the adapter, the runtime leaves them to the editor.

## Dependencies

```mermaid
flowchart LR
    Program --> GameEditor
    GameEditor --> Registry[EditorPanelRegistry]
    GameEditor --> Layout[EditorShellLayoutBuilder]
    GameEditor --> Dock[MGDockHost]
    GameEditor --> Context[EditorContextService]
    GameEditor --> History[EditorHistoryService]
    GameEditor --> Dirty[EditorDirtyStateService]
    GameEditor --> Prefs[EditorPreferencesStore]
    GameEditor --> Log[LoggerEditor / EditorDiagnosticsBuffer]
    GameEditor --> Runtime[EditorRuntime / HostedEditorGameAdapter]
    History --> Stack[EditorHistoryStack]
    Stack -.in EditorServices.-> History
```

| Dependency | Direction | Use |
|---|---|---|
| `CasaEngine.EditorServices` | editor to library | the history stack. |
| `CasaEngine` | editor to runtime | the hosted game, the log (`Logs.AddLogger`), the input router. |
| `MGUI.*` | editor to UI framework | desktop, dock host, menu bar, grid, controls of every panel. |
| `NvgSharp` | editor to library | referenced by the project; not used by the shell code read for this document. |

Services are singletons reached through `Current` (`EditorHistoryService.Current`, `EditorDirtyStateService.Current`, `EditorContextService.Current`); `EditorPanelRegistry` is owned by `GameEditor`, and `EditorPreferencesStore` by the editor runtime (`HostedEditorGameAdapter.Preferences`).

## Responsibilities

| Type | Role |
|---|---|
| `Program` | Parses the command line, creates and runs `GameEditor`, writes a diagnostics file on a crash. |
| `EditorAutomationOptions` | Command line options of the editor; `HasAutomation` tells whether an automated run was asked. |
| `GameEditor` | The shell. Partial class of about 12 000 lines: menus, shortcuts, panel creation, document tables, saves, questions, dock events, project open and switch, automation. Its companion files belong to S32. |
| `EditorPanelRegistry`, `EditorPanelDescriptor`, `EditorPanelIds` | The fixed panels (id, title, kind, content factory, close and float flags) and the prefixes of the document panel ids. |
| `EditorShellLayoutBuilder` | Builds the default dock tree. |
| `EditorContextService` | The active document and the selection; raises `ActiveDocumentChanged` and `SelectionChanged`. |
| `ContextualDockPanelHost`, `ContextualPanelDefinition`, `ContextualToolPanelRegistry` | The panels that follow the active document (Hierarchy, Inspector, Toolbox, timelines). |
| `EditorHistoryService`, `EditorHistoryContext` | One history stack per context (world, one per open asset document). |
| `EditorHistoryStack` | Bounded undo and redo stack with transactions. |
| `EditorDirtyStateService` | Compares each stack's current revision to the saved revision. |
| `ModifiedScreenCloseDecision`, `ModifiedScreenCloseCoordinator`, `ModifiedScreensExitCoordinator`, `ModifiedDocumentsGate`, `EditorSavableDocument`, `ModifiedDocuments` | The questions asked before changes are lost. |
| `LoggerEditor`, `EditorDiagnosticsBuffer`, `LogsPanel` | The in-memory log, the automation buffer, the Logs panel. |
| `EditorPreferencesStore`, `EditorPreferences` | The user preferences file. |
| `ProjectLauncherWindow` | The modal "Open a project" window. |
| `TimelineControl` and its parts | The generic timeline used by the Animation2D and Cutscene editors. |

## Entry points

| Entry point | Where | Note |
|---|---|---|
| `Program.Main(string[] args)` | `CasaEngine.Editor/Program.cs` | `EditorAutomationOptions.Parse(args)`, then `using var game = new GameEditor(options); game.Run();`. |
| Project launcher | `ProjectLauncherWindow.Show` | Shown when no `--project` was given. |
| `QueueProjectOpen`, `QueueProjectCreate` | `GameEditor` | Go through the project switch gate; the work runs in the next `Update` (`ProcessPendingProjectLauncherAction`). |
| `OpenWorldAsset`, the `TryOpen<Kind>Asset` routes | `GameEditor` | Open a document. `GetAssetDocumentRoutes` maps 15 file extensions to a route (UI screen, legacy screen, skeleton animation, entity, Animation2D, sprite, particle, sound, audio mixer, cutscene, tile map, material, texture, static model, world); any other extension goes to the asset preview (`TryOpenEditorAsset`). |
| Menus | `BuildMenuBar` | File: New Project, Open Project (both call `OpenProjectLauncher`), Save, Build Scripts, Exit. Edit: Undo, Redo (with description), Duplicate, Cut, Copy, Paste. Windows: Audio, Editor Preferences, Save Layout, Load Layout, Reset Layout. Tools: Remote Control checkbox. Help: About CasaEngine, whose handler is empty. |
| Shortcuts | `GameEditor.Update` | F5, Shift+F5, Ctrl+Z, Ctrl+Shift+Z, Ctrl+Y, Ctrl+D, Ctrl+C, Ctrl+X, Ctrl+V, Ctrl+S. |

Defects at these entry points:

- `EditorAutomationOptions.Parse` collects in `Errors` the unknown options and the missing or unreadable values; a value never starts with `--`. `GameEditor.Initialize` logs them as warnings once the logger is in place, and when `EditorAutomationOutcome.StartFailed` is true (an automation option was read) records them as failed steps, which gives exit code 1. A run whose only automation option is unreadable is not an automation run.
- `Program.Main` writes `editor-automation-error.txt` (or the `--diagnostics-out` path) for any crash, in the launch folder when no path is given. When that path refuses the write, `EditorCrashReport` writes in `%APPDATA%/CasaEngine`, and to the error output when that fails too; the original exception is rethrown in every case.
- "New Project" and "Open Project" both open the launcher on the recent list, not on the creation form; Duplicate, Cut, Copy and Paste have no enabled state; "About CasaEngine" does nothing ([D12](../audits/retrodoc-review-editor-shell.md)).
- The launcher can be closed by its cross. The menu bar is created only once a project is open (`EnsureShellChromeInitialized`, called by `PresentLoadedProject`), so an editor started without `--project` and whose launcher was closed has no menu and no way to open a project ([D9](../audits/retrodoc-review-editor-shell.md)).
- The launcher keeps the recent projects through `RecentProjectsStore`, in `mostRecentProjects.json` in the folder of the preferences file (`%APPDATA%/CasaEngine`, or the temporary folder of an automation run). When that file does not exist, the one of the current directory is taken over and left in place. A read or write failure is logged as a warning.

## Lifecycles

### Start

1. `Program.Main` parses the options and creates `GameEditor`.
2. `GameEditor.Initialize`: creates the window input chain (see Update and render order), registers the loggers (`LoggerEditor` and `DebugLogger`) with `Logs.AddLogger` and sets `Logs.Verbosity` to `Trace`, builds the desktop, the three close coordinators (`ModifiedScreenCloseCoordinator`, `ModifiedScreensExitCoordinator`, `ModifiedDocumentsGate`) and the empty main window, and subscribes to the project events. `Initialize` builds neither the panel registry nor the preferences store.
3. The runtime is initialised by `EnsureEditorRuntimeInitialized`: it creates `HostedEditorGameAdapter` and loads the preferences into its `Preferences` store. It runs from `Initialize` only under automation (`HasAutomation`), otherwise from `PresentLoadedProject`, so at the first project presented. Under automation the preferences file is `%TEMP%/CasaEngine/editor.preferences.automation.json`; otherwise `%APPDATA%/CasaEngine/editor.preferences.json`.
4. The panel registry (`CreatePanelRegistry`) is created by `EnsureDockHostInitialized`, with the dock host, at the first project presented.
5. With `--project`, `Initialize` calls `QueueProjectOpen`: the open goes through the project switch gate and is queued as `_pendingProjectLauncherAction`, which runs in the first `Update` (`ProcessPendingProjectLauncherAction`). Without `--project`, the launcher is shown; the shell chrome (menu bar) does not exist yet.

### Project load

`EditorProjectAuthoringService.ProjectLoaded` calls `OnProjectLoaded`, which clears the history, the modified state and the selection and resets the automation fields, then `PresentLoadedProject`: runtime initialisation, shader hot reload, project effects, shell chrome, dock host, the persisted layout (or the default layout when the file is absent or unreadable), the contextual panels, the world document, the Content Browser as active panel, the first world, the window title, the remote discovery file.

Before a project switch, `CloseAllDocumentsOfCurrentProject` closes the documents of the project. A request made while a question is waiting is ignored (`ModifiedDocumentsGate`).

### Document

A document is opened by a `TryOpen<Kind>Asset` route. If a panel with the id already exists in the dock model it is activated; otherwise a panel is docked as a tab in the document area. Closing a panel goes through `ReleaseDocumentPanel`, which removes the document from its table, from the dirty state and from the history, and re-synchronises the active document. The same asset reopened gets the same panel id, hence the stack is removed with the document for every kind, Animation2D included.

### World

`OpenWorldAsset` requires the world to be in the asset catalog, stops a Play session, only activates the viewport when the world is already open, and asks "Open World" if the current world is modified (`_worldOpenQuestionPending`, see [X5](../audits/retrodoc-review-editor-shell.md)). It loads the new world before clearing the old state, then clears the history, marks the world saved, discards the pending game-mode edits and clears the selection.

### Exit

`Exit` is intercepted: `OnExiting` cancels it, asks one question that lists every modified document, then calls `Exit()` again with `_exitConfirmed` set. It then flushes the preferences, saves the shared Inspector settings and stops the remote control. `Dispose` writes the viewport state (`.casaeditor/viewport.editor.json`) and restores the files that the automation edited.

## Update and render order

`GameEditor.Update`, in this order:

1. `Preferences.FlushIfDue` and the shared Inspector settings write, both on a timer.
2. `_windowInputSource.CaptureFrameInput()`: one keyboard and mouse snapshot for the frame.
3. `PreviewUpdate`.
4. The shell shortcuts, read from the raw keyboard state when `IsEditorShellCapturingKeyboard()` is false (`_desktop.ShouldCaptureGameplayInput()`).
5. Panel updates, `_desktop.Update()`, `ProcessPendingProjectLauncherAction`, `_remoteControl.Pump()`, shader and effect hot reload.
6. `_editorRuntime.UpdateHost` (during Play, a gameplay exception stops the session), then the panels' `UpdateInput(gameTime, shellCapturesKeyboard, shellBlocksViewportPointer)`.
7. The input probe (diagnostic, enabled by `CASA_EDITOR_INPUT_PROBE`), `RunAutomation`, `base.Update`, `EndUpdate`.

`GameEditor.Draw`: `PrepareForHostDraw`, `DrawHost`, each panel's `DrawViewport`, `GraphicsDevice.Clear(Color.DimGray)`, `_desktop.Draw()`, `base.Draw`, `ProcessRemoteCapture`.

The shell computes `IsEditorShellCapturingKeyboard()` before `_desktop.Update()`, so it uses the focus state of the previous frame ([D14](../audits/retrodoc-review-editor-shell.md)).

## Data flows

```mermaid
flowchart LR
    Dock[MGDockHost events] --> Sync[GameEditor active-document handlers]
    Sync --> Context[EditorContextService]
    Context --> Contextual[ContextualDockPanelHost]
    Edit[Panel edits] --> Stack[EditorHistoryStack]
    Stack --> Dirty[EditorDirtyStateService]
    Dirty --> Title[Panel title mark]
    Dirty --> Questions[Close, exit and switch questions]
```

**Active document.** `OnDockHostActivePanelChanged` handles a tab change and sets the active document through `EditorContextService.SetActiveDocument`; `SyncActiveEditorDocumentFromDockState` does the same after Load Layout, Reset Layout and each `ReleaseDocumentPanel`. `EditorDocumentKind` has 16 values (None, World, UIScreen, Material, Entity, Animation2d, Sprite, AnimationClip, Particle, Cutscene, TileMap, AudioMixer, AssetPreview, StaticModel, Texture, Sound). The two handlers disagree: the second has no Sprite branch and ends by activating the world, so a Sprite document at the front can become a World context ([D4](../audits/retrodoc-review-editor-shell.md)). The dispatch by document type is written at least six times with differences ([X1](../audits/retrodoc-review-editor-shell.md)).

**Contextual panels.** The panels that depend on the active document are listed in [editor-workspace-layouts.md](../editor/editor-workspace-layouts.md): Hierarchy for 8 kinds, Inspector for 14, Toolbox for 4, AudioMixer for none. The Animation2D, Cutscene, VisualEffect and Particle kinds bring their timeline panel (`ContextualToolPanelRegistry`). Opening such an asset shows its timeline; on a document change it comes back in front only if it was in front when it left (`ContextualPanelTabs`), and `Windows > Timeline` shows it again ([ADR-0551](../decisions/0551-a-document-shows-its-timeline-and-leaves-a-detached-one-alone.md)). A floating timeline is left where it is and never added twice.

**History and modified state.** `EditorHistoryService` holds one `EditorHistoryStack` per `EditorHistoryContext(Kind, Id)`. There are 16 context kinds: None, World, UIScreen, Material, Entity, Animation2d, Sprite, AnimationClip, Particle, TileMap, ContentBrowser, AudioMixer, Texture, StaticModel, Cutscene, Sound; `FromDocument` maps a document kind to one of them, and the asset preview has none. `EditorDirtyStateService` computes `isDirty = CurrentRevision != SavedRevision`. The behaviour is described in [editor-history.md](../editor/editor-history.md); the defects are:

- The stack keeps 100 entries (`DefaultCapacity`). `CurrentRevision` is the revision of the newest entry left to undo, or, when there is none, of the newest entry the capacity dropped (0 after `Clear`), so a document past the capacity stays modified unless it was saved in that exact state.
- `EditorHistoryService.Undo` returns `true` after `_activeStack.Undo()`, but the stack does nothing while a transaction is open (text field of the screen Inspector, for example), so Edit > Undo looks done. During Play `Undo` and `Redo` return `false` without a message, while `RefuseWhileSuspended` logs a warning for the other entry points. `Clear()` calls `CancelTransaction()`, which undoes the changes of an open gesture ([D13](../audits/retrodoc-review-editor-shell.md)).

## Memory and ownership

| Object | Owner | Lifetime |
|---|---|---|
| `GameEditor` | `Program.Main` (`using var`) | the process. |
| Panel registry, dock host, desktop | `GameEditor` | the process; the registry and the dock host are created at the first project presented. |
| Preferences store | the editor runtime (`HostedEditorGameAdapter.Preferences`, created by `GameEditor`) | created with the runtime: in `Initialize` under automation, otherwise at the first project presented. |
| `EditorHistoryService.Current`, `EditorDirtyStateService.Current`, `EditorContextService.Current` | static singletons | the process; reset at each project load (`ClearAll` for the history and the modified state, an empty active document and no selection for the context); at a world open only the world context of the history and the modified state is cleared. |
| One `EditorHistoryStack` and one dirty entry per context | the two services | from the first edit until `Remove` at the close of the document. |
| Document tables (one per document kind) | `GameEditor` | from the open to `ReleaseDocumentPanel`. After a Reset Layout the documents stay in the tables without a tab ([D8](../audits/retrodoc-review-editor-shell.md)). |
| `LoggerEditor` entries | the logger | at most 10 000; trimmed by a tenth at a time. |
| `EditorDiagnosticsBuffer` | static | at most 256 entries. |

## Threading

The shell runs on the game thread: `Update`, `Draw`, every MGUI handler, the history and the document tables. Remote commands are queued and run from `Update` (`_remoteControl.Pump()`). `EditorDiagnosticsBuffer` takes a lock, because it is appended to from several places. `LoggerEditor` takes none: its documentation says "Not thread-safe", and it is registered with `Logs.AddLogger` ([D21](../audits/retrodoc-review-editor-shell.md)). The Content Browser has its own file watcher and thumbnail tasks (not part of this system).

## Events

| Source | Event | Listener |
|---|---|---|
| `EditorContextService` | `ActiveDocumentChanged`, `SelectionChanged` | the contextual panels host, the panels that follow the selection. |
| `EditorHistoryService` | `ActiveContextChanged`, `ActiveHistoryChanged`, `HistoryChanged` | the shell and the panels that follow the active history. |
| `EditorDirtyStateService` | `DirtyStateChanged` | the document titles. |
| `EditorHistoryStack` | `StackChanged` | the history service. |
| `MGDockHost` | `ActivePanelChanged`, `PanelRemoved`, `PanelClosing` | `OnDockHostActivePanelChanged`, `OnDockHostPanelRemoved` (which calls `ReleaseDocumentPanel`), `OnDockHostPanelClosing` (cancels the close with `e.Cancel = true` and asks first). |
| `Game` | `Exiting` | `OnExiting`. |
| `LoggerEditor` | `EntryAdded`, `EntriesTrimmed` | `LogsPanel`. |

MGUI removes the panel from the model before it raises `PanelRemoved`, and the group's `ActivePanelChanged` can come first: this ordering is the premise of [D4](../audits/retrodoc-review-editor-shell.md) and was read, not run.

## Serialization

| File | Written by | Read by | Format |
|---|---|---|---|
| `.casaeditor/layout.editor.json` (in the project folder) | Windows > Save Layout only | project load, Windows > Load Layout | the MGUI dock layout. |
| `.casaeditor/viewport.editor.json` | `Dispose`, Windows > Save Layout | with the layout file (project load, Windows > Load Layout) | viewport state. |
| `%APPDATA%/CasaEngine/editor.preferences.json` | `EditorPreferencesStore.Flush` | `EditorPreferencesStore.Load` | JSON, `CurrentVersion = 1`, blocks Camera3d, Camera2d, Viewport; values clamped by `EditorPreferenceBounds`. |
| `%APPDATA%/CasaEngine/mostRecentProjects.json` | `RecentProjectsStore.Save` | `RecentProjectsStore.Load` | JSON list of paths. |
| `editor-automation-error.txt` or the `--diagnostics-out` path | `Program.Main` and `CaptureAutomationDiagnostics` | the automation caller | text. |

- `SaveCurrentProject` runs through `TryPersistWorld`, which reports any exception but `OutOfMemoryException` and `StackOverflowException` in the log (with the stack trace when it is not an `InvalidOperationException`, `IOException` or `UnauthorizedAccessException`) and in a message box and returns false, so the world stays modified and a close waiting for it stops. Save Layout reports the two file errors the same way. `SaveCurrentProject` logs "Project saved" only when nothing is left modified; otherwise it logs a warning that names what is (`ModifiedDocuments.DescribeProjectSave`).
- Without a project, `GetCurrentProjectDirectory` falls back to `Environment.CurrentDirectory`, so `.casaeditor/` can be created in the launch folder ([D11](../audits/retrodoc-review-editor-shell.md)).
- A preferences file that cannot be read gives the defaults and a warning that names it and its copy `<name>.invalid`, and is left alone until a preference changes. The first change rewrites the whole file in version 1 with the known keys only, so the keys of a newer version are lost without a copy ([D18](../audits/retrodoc-review-editor-shell.md)). The preferences, the layout and the viewport state are written with `SafeFileWrite`; a write error is logged, or shown for Save Layout.

## Asset pipeline

Not applicable: the shell does not import or export assets. It routes a file to the editor of its type (see Entry points) and saves the open documents through each document's own `TrySave<Kind>Document`. The formats belong to the systems of those documents.

The save sequence of `SaveCurrentProject` (refused during Play and with no project open): the active Animation2D and Cutscene inspectors, each `SaveDirty<Kind>`, the pending game-mode edits (`_pendingGameModeEdits.TrySaveAll`), then the project and the asset catalog. The 13 per-kind save methods are nearly identical ([X3](../audits/retrodoc-review-editor-shell.md)).

## Errors

- Programming errors throw: `EditorPanelRegistry.GetDescriptor` throws `KeyNotFoundException` for an unknown id; `EditorHistoryStack` throws `InvalidOperationException` for a nested transaction. The registry stores descriptors in a `Dictionary` with an assignment, so a second descriptor with the same id replaces the first without a message ([D22](../audits/retrodoc-review-editor-shell.md)); the current registry has none.
- Data errors are logged with context: a project that fails to open shows an "Error" message box (`Failed to open project:`) and reopens the launcher; a preferences file error logs a warning with the path.
- The copies to the system clipboard (Logs panel, "Copy error" of the screen preview) and the screen paste go through `EditorClipboard`, which logs a warning when the write fails or the copied element cannot be read.
- Exit code of an automated run: `EditorAutomationOutcome.ComputeExitCode` returns 0, 1 (a requested step was not done, `GameEditor._automationStepFailed`, or a play-smoke result starting with "FAIL") or 2 (timeout with no step known to be missing; ADR-0480). It does not read the diagnostics buffer.
- Restoring the files that the automation edited does not happen if `SavePersistedViewportViewState` throws first, if `_remoteControl.Dispose()` throws, or if the process is killed ([D17](../audits/retrodoc-review-editor-shell.md)). A text or binary file is restored only while it still holds what the automation wrote.
- Menu and shortcut commands (Duplicate, Cut, Copy, Paste) act on the last opened screen preview panel, which is not reset when another document becomes active: Ctrl+C with the world active can replace the screen clipboard ([D12](../audits/retrodoc-review-editor-shell.md)). There are four separate clipboards ([C1](../audits/retrodoc-review-editor-shell.md)) and five duplicate paths ([C2](../audits/retrodoc-review-editor-shell.md)).

### Questions before changes are lost

All pure classes, tested in `CasaEngine.Tests`, and wired by `GameEditor`:

| Type | Role |
|---|---|
| `ModifiedScreenCloseDecision` | Answer Yes, No or Cancel; `NeedsAnswer`, `ApplyAnswer`. |
| `ModifiedScreenCloseCoordinator` | One instance, which keeps one pending question per panel, from `OnClosing`. |
| `ModifiedScreensExitCoordinator` | `OnExiting` cancels the exit, asks, then exits again. |
| `ModifiedDocumentsGate` | The same question before a project switch; a second request while one waits is ignored. |
| `EditorSavableDocument`, `ModifiedDocuments` | The list of titles and `TrySaveAll`. |

`TryGetSavableDocument` and `CollectSavableDocuments` cover 11 document kinds plus the world. Under automation (`HasAutomation`) nothing is asked; the abandoned documents are logged. The question itself is written three times ([X5](../audits/retrodoc-review-editor-shell.md)). The decision is [ADR-0143](../decisions/0143-every-modified-document-asks-before-its-changes-are-lost.md).

## Extension points

- Add a fixed panel: add an id to `EditorPanelIds`, a descriptor in `CreatePanelRegistry`, and a place in `EditorShellLayoutBuilder` if it is part of the default layout.
- Add a document kind: the shell does not have one registry for it. A kind needs its table, its `TryOpen<Kind>Asset` route in `GetAssetDocumentRoutes`, a branch in `OnDockHostActivePanelChanged` and in `SyncActiveEditorDocumentFromDockState`, in `GetPanelContentFactory`, in `DocumentPrefixesKeyedByAssetId` or `DocumentPrefixesKeyedByFilePath`, in `ReleaseDocumentPanel`, in `TryGetSavableDocument`, in `EditorDocumentKind` and in `EditorHistoryContext.FromDocument` ([X1](../audits/retrodoc-review-editor-shell.md)). A layout is applied by `ApplyPersistedDockLayout`: it opens the documents the layout names before loading it, keeps the open ones that it does not name, and removes, with a warning, a panel whose document cannot be opened (ADR-0576).
- Add a contextual panel: `ContextualPanelDefinition` and the role table, see [editor-workspace-layouts.md](../editor/editor-workspace-layouts.md).
- Add a timeline consumer: derive from `TimelineControl` or use it with an adapter, an edit policy and an item renderer (see below).

### Panel registry and dock layout

`EditorPanelRegistry` registers 10 fixed panels: World Viewport (Document, cannot close or float), Hierarchy, Inspector, Toolbox (cannot close), Content Browser, Logs (id `panel_output`), Audio, Editor Preferences, Animation2D Timeline and Cutscene Timeline. `EditorPanelDescriptor` has `CanClose` and `CanFloat` (default true) and `CanAutoHide` (default false). The default layout is a vertical split at 0.72: above, Hierarchy and Toolbox on the left (0.22, Hierarchy active), the World Viewport and the Inspector on the right (0.74); below, Content Browser and Logs (Content Browser active). The details are in [editor-workspace-layouts.md](../editor/editor-workspace-layouts.md).

`DockLayoutModel.FindPanelById` starts from `RootNode`, and floating windows are in a separate list, so opening a document, updating its title and activating it go through `GameEditor.FindDocumentPanelNode` (floating windows, auto-hidden panels, then the tree): one panel per asset, and `ActivateDockPanel` brings a floating window to the front. A floating contextual timeline is still not removed when the document changes (it is not duplicated, ADR-0551). `ResetDockLayoutToDefault` replaces `RootNode`; it first takes the open documents out of the floating windows and auto-hide strips, then docks them in the document area (ADR-0576). Floating and auto-hidden tool panels are not reset.

### Log

`LoggerEditor` keeps at most `DefaultMaxEntries = 10_000` entries and trims a tenth when it is full; `LogsPanel` shows them with one verbosity filter. The filter compares for equality, so "Warning" does not show errors; every new entry scrolls the list to the bottom; each trim rebuilds the visible list by up to 9 000 `Add` calls ([D21](../audits/retrodoc-review-editor-shell.md)). The two in-memory logs, `LoggerEditor` and `EditorDiagnosticsBuffer`, overlap ([X4](../audits/retrodoc-review-editor-shell.md)).

### Timeline control

`CasaEngine.Editor/Controls/Timeline/` holds a generic timeline. `TimelineControl` is an `internal` class derived from `MGGrid`; the model (`TimelineModel`, `TimelineTrack`, `TimelineItem`, `TimelineItemKind`), the interfaces (`ITimelineAdapter`, `ITimelineEditPolicy`, `ITimelineItemRenderer`, `ITimelineRenderer`) and the snap and view types are public. The consumers are `Animation2dTimelineControl`, which derives from it, and `CutsceneTimelineControl`, which derives from it with a vertical scroll, precise hit-test, ruler scrub, track change and multiple selection. The contract and the options are in [timeline-generic.md](../editor/timeline-generic.md), the layout and hit-test in [timeline_control_architecture.md](../editor/timeline_control_architecture.md). The decision is [ADR-0014](../decisions/0014-generic-timeline-base-for-the-editor.md); the cutscene behaviour is [ADR-0280](../decisions/0280-the-cutscene-timeline-resizes-snaps-and-takes-keys.md) and [ADR-0314](../decisions/0314-the-cutscene-timeline-has-a-row-per-role.md). The two timeline panels share a lot of code ([C3](../audits/retrodoc-review-editor-shell.md)).

## Performance constraints

AGENTS.md section 9.3 applies to the timeline control, which is drawn and hit-tested every frame it is visible:

- The ruler takes its tick texts from `TimelineTimeLabelCache` (formatted once per time, unit and frame rate), `TimelineViewport` reuses one `TimelineRenderContext` from a draw to the next (a renderer must not keep it), `TimelineHitTestResult` is a struct, and the font lookup is answered by the text engine's cache from a `FontSpec` struct.
- The MGUI draw calls used by the control were not read, so the cost of each draw is not known.

The shell itself uses a `Stopwatch` clock for the preferences flush, not a frame count. `GameEditor.Update` has no allocation-free guarantee that was checked.

## Patterns in use

- **Singleton services** reached through `Current` for history, modified state and context; no dependency injection.
- **Pure decision classes** (`ModifiedScreenCloseDecision` and its coordinators) separated from the MGUI question, so they are unit-tested.
- **Descriptor registry** for the fixed panels; the document panels are not in it and are created by the `TryOpen<Kind>Asset` routes.
- **Role-based contextual panels** driven by `EditorContextService`.
- **Command and revision**: each edit is an `IEditorCommand` on a stack; the modified state is a revision comparison, not a flag.
- **Partial class** `GameEditor` as the single shell; no separation by feature other than the companion files of S32.

## Related ADRs

- [ADR-0014](../decisions/0014-generic-timeline-base-for-the-editor.md): the generic timeline base.
- [ADR-0041](../decisions/0041-editor-message-boxes-are-mgui.md): message boxes are MGUI.
- [ADR-0091](../decisions/0091-editor-user-preferences-file.md): the user preferences file.
- [ADR-0092](../decisions/0092-editor-remote-control-for-tools-and-ai-agents.md): the remote control.
- [ADR-0143](../decisions/0143-every-modified-document-asks-before-its-changes-are-lost.md): the question before changes are lost.
- [ADR-0197](../decisions/0197-backfill-editor-contextual-panels.md) and [ADR-0204](../decisions/0204-backfill-editor-workspace-layout.md): contextual panels and the workspace layout.
- [ADR-0259](../decisions/0259-the-edit-world-sleeps-during-play.md): the edit world sleeps during Play.
- [ADR-0280](../decisions/0280-the-cutscene-timeline-resizes-snaps-and-takes-keys.md) and [ADR-0314](../decisions/0314-the-cutscene-timeline-has-a-row-per-role.md): cutscene timeline behaviour.
