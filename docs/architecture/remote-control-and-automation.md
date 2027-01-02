# Remote control and automation architecture

> **Status:** Implemented
> **Verified against:** `04df783fe`; the exit code against `93f59cb71` with the change that remembers each failed step; `asset.reimport` and the `content_browser` history against `058373b6d` + this change (code, build, tests)
> **Verification:** code, build, tests, editor, manual check missing
> **Summary:** How the editor serves typed commands on a local named pipe, how a command reaches the game thread, how the `casa-editor` command line and the `casa-editor-mcp` MCP server find and call an editor, and how the start-up automation options run inside the editor and set its exit code.
> **Code:** `CasaEngine.Remote/` (`RemoteAccess`, `RemoteServer`, `RemoteDispatcher`, `RemoteCommandRegistry`, `RemoteCall`, `RemoteDebugCommands`, `GameRemoteHost`, `RemoteGameCommands`, `GamePicture`, `DebugLogBuffer`, `RemoteLog`, `RemoteCompareCommands`, `RemoteReportCommands`, `ImageComparison`, `CaptureCard`, `PngWriter`), `CasaEngine.Editor/Remote/` (`EditorRemoteControl`, `EditorRemoteValidation`, `EditorRemoteLogReader`), `CasaEngine.Editor/GameEditor.Remote.cs` (`GameEditorRemoteHost`), `CasaEngine.Editor/EditorAutomationOptions.cs`, `CasaEngine.Editor/EditorAutomationOutcome.cs`, `CasaEngine.Editor/GameEditor.cs` (`RunAutomation`), `Tools/CasaEngine.Editor.Remote.Protocol/`, `Tools/CasaEngine.Editor.Cli/`, `Tools/CasaEngine.Editor.Mcp/`, `Tools/automation-smokes.sh`

How to use the tools is in [the guide](../editor/editor-remote-control.md): this document describes how they are built. The defects named D1 to D14 below come from [the review](../audits/retrodoc-review-remote-control-and-automation.md); the doubles X1 to X4 and C1, C2 come from the same review.

## Solutions and projects

All five projects are in `CasaEngine.Editor.MonoGame.sln`; `CasaEngine.Remote` is in `CasaEngine.MonoGame.sln` too.

| Project | Output | Content |
|---|---|---|
| `Tools/CasaEngine.Editor.Remote.Protocol` | library | `RemoteProtocol` (version, limits), `RemoteMessageCodec`, `RemoteLineReader`, `RemoteDiscovery`, `RemoteEditorClient`, the message types of `RemoteMessages.cs`. No reference to the engine. |
| `CasaEngine.Remote` | library | `RemoteAccess` (registry, dispatcher, pipe server, discovery file), `RemoteCall`, the `debug.*` commands, `GameRemoteHost`, `capture.game` and `logs.read` of a game, `world.entities` and `entity.get` of the editor and a game (`RemoteEntityCommands`, `RemoteWorldModel`), `IDebugRemoteHost` and `IRemoteCommandGuard`. References `CasaEngine` and the protocol project ([ADR-0504](../decisions/0504-one-remote-server-shared-by-the-editor-and-a-game.md)). |
| `Tools/CasaEngine.Editor.Cli` | `casa-editor` (exe) | `CliApp`, `CliArguments`, `CliScript`. References the protocol project only. |
| `Tools/CasaEngine.Editor.Mcp` | `casa-editor-mcp` (exe) | `EditorConnection`, `EditorToolCatalog`, `EditorToolCatalogState`, `Program`. References the protocol project and the `ModelContextProtocol` package. |
| `CasaEngine.Editor` | editor | The editor commands (`Remote/`), the host (`GameEditor.Remote.cs`), the automation (`EditorAutomationOptions`, `EditorAutomationOutcome`, the `Automation` methods of `GameEditor`). References `CasaEngine.Remote` and the protocol project. |

`CasaEngine.Tests` references the three `Tools/` projects. `.mcp.json` and `.vscode/mcp.json` declare the MCP server on `Tools/CasaEngine.Editor.Mcp/bin/Debug/net9.0/casa-editor-mcp.exe` twice: `casa-editor` with no argument, `casa-game` with `--target game`.

## Runtime and editor boundary

The runtime (`CasaEngine`) references neither the protocol project nor `CasaEngine.Remote`, and `CasaEngine` only shows its internals to `CasaEngine.Remote`. `CasaEngine.Launcher` references `CasaEngine.Remote` in a build with the debug tools only: `GameRemoteHost` opens a `RemoteAccess` of kind `game` when `CASAENGINE_DEBUG_REMOTE` is 1, registers the `debug.*` commands, `world.entities` and `entity.get` (over the current world of the game), `debug.report` (`RemoteReportCommands`, over an `IRemoteReportSource` the editor implements too; it waits for the picture of a draw and reads the rest at the start of the next update, before anything is simulated, so that all of it is one frame), `capture.compare` (`RemoteCompareCommands`, which the editor registers too, with `ImageComparison` and a `PngWriter` that needs no graphics device), `capture.game` and `logs.read` (`RemoteGameCommands`), and sets two hooks of `CasaEngineGame`: `PumpRemoteAccess`, called at the start of each update, paused or not, and `RemoteFrameDrawn`, called in the draw before and after what the debug tools draw, where a `GamePicture` reads the back buffer. The log lines of a game are kept in a `DebugLogBuffer`, an `ILogger` added while the access is open. `CasaEngine.Remote` compiles to an empty library in a build without the debug tools. The commands call `CasaEngine.EditorServices` services and `GameEditor` panels through the `IEditorRemoteHost` interface (`EditorRemoteControl.cs`), implemented by the nested class `GameEditor.GameEditorRemoteHost`. The interface is also what the tests fake.

The three `Tools/` projects are separate executables and a library: an agent can run them without the editor assemblies.

## Dependencies

```mermaid
flowchart LR
  CLI["casa-editor (Cli)"] --> P["Remote.Protocol"]
  MCP["casa-editor-mcp (Mcp)"] --> P
  ED["CasaEngine.Editor (Remote/)"] --> P
  ED --> REM["CasaEngine.Remote"]
  REM --> P
  REM --> RT
  MCP --> SDK["ModelContextProtocol package"]
  ED --> SVC["CasaEngine.EditorServices"]
  ED --> RT["CasaEngine (runtime)"]
```

- The protocol project holds what both ends must agree on: message types, codec, line reader, discovery files, pipe client.
- Nothing depends on the server or the commands except the editor and the tests. Searches done with `rg` only (no CodeGraph or Serena result is cited).

## Responsibilities

| Type | File | Duty |
|---|---|---|
| `RemoteAccess` | `CasaEngine.Remote/RemoteAccess.cs` | Owns the registry, the dispatcher and, while started, the server and the discovery file. `Start`, `Stop`, `Pump`, `Invoke`, `RefreshDiscovery`. Registers the two handshake methods. |
| `EditorRemoteControl` | `Remote/EditorRemoteControl.cs` | A `RemoteAccess` with the editor commands, `editor.status` among them, their captures and the editor log. |
| `EditorPointerGestureGuard` | `Remote/EditorPointerGestureGuard.cs` | The `IRemoteCommandGuard` of the editor: it suspends a gizmo drag around a command. |
| `RemoteServer` | `CasaEngine.Remote/RemoteServer.cs` | Four pipe instances, one accept loop each; reads lines, hands each request to the dispatcher, writes the answer. |
| `RemoteDispatcher` | `CasaEngine.Remote/RemoteDispatcher.cs` | Queue between the pipe threads and the game thread; `Pump` runs the calls. |
| `RemoteCommandRegistry`, `RemoteCommand` | `CasaEngine.Remote/RemoteCommandRegistry.cs` | Name, description, argument schema, `readOnly`, `destructive` and handler of each command. |
| `RemoteCall` | `CasaEngine.Remote/RemoteCall.cs` | One request in flight: typed argument readers, `Succeed`, `Fail`, `Defer`; the pipe thread waits on its `Completion`. |
| `EditorRemote*Commands`, `RemoteDebugCommands` | `Remote/EditorRemote{Read,Edit,View,Asset,Material,Particle,Screen,Sound,EntityAsset,Handle}Commands.cs`, `CasaEngine.Remote/RemoteDebugCommands.cs` | The handlers, one `Register` method per family. The handle commands ask `IEditorRemoteHandleHost`, a second small host that the world viewport answers (`ViewportHandleController`). |
| `EditorRemoteValidation`, `EditorRemoteAssets`, `EditorRemoteAssetCreation`, `EditorRemoteEntityAssets` | `Remote/` | Path and value checks, asset resolution, new-file reservation, entity-asset creation. The shapes returned by `world.entities` and `entity.get` are in `CasaEngine.Remote` (`RemoteWorldModel`). |
| `EditorRemoteLogReader` | `Remote/EditorRemoteLogReader.cs` | Cursor over the editor log. |
| `GameEditorRemoteHost` | `GameEditor.Remote.cs` | What the commands read and call on the editor. |
| `RemoteDiscovery`, `RemoteEditorClient`, `RemoteMessageCodec`, `RemoteLineReader` | `Tools/CasaEngine.Editor.Remote.Protocol/` | Discovery files, client end of the pipe, line codec. |
| `CliApp`, `CliArguments`, `CliScript` | `Tools/CasaEngine.Editor.Cli/` | The command line. |
| `EditorConnection`, `EditorToolCatalog`, `EditorToolCatalogState` | `Tools/CasaEngine.Editor.Mcp/` | Editor choice and connection, command-to-tool mapping, tool list state. |
| `EditorAutomationOptions`, `EditorAutomationOutcome` | `CasaEngine.Editor/` | Parsed start-up options, exit code of a run. |

## Entry points

- **Start.** `GameEditor` creates `EditorRemoteControl` when the editor runtime is initialised and calls `Start` when `EditorAutomationOptions.StartRemoteControl` (`--remote`) is set (`GameEditor.cs`, near the preferences store creation). The menu entry `Tools > Remote Control` (`BuildToolsMenu`) is a check box that calls `Start` or `Stop`.
- **Per frame.** `GameEditor.Update` calls `_remoteControl?.Pump()`, then, later in the same `Update`, `RunAutomation`.
- **End of frame.** `GameEditor.Draw` ends with `ProcessRemoteCapture`.
- **Exit.** `GameEditor.OnExiting` calls `Stop`; `GameEditor.Dispose` calls `_remoteControl.Dispose()` and then `RestoreAutomationEditedFilesIfNeeded`.
- **Tools.** `casa-editor` starts in `Tools/CasaEngine.Editor.Cli/Program.cs` and `CliApp.RunAsync`; `casa-editor-mcp` in `Tools/CasaEngine.Editor.Mcp/Program.cs`.

## Lifecycles

### Server

1. `EditorRemoteControl.Start` returns `true` at once when a server already runs. It refuses, with a warning in the log, when the process is elevated (`IsProcessElevated`).
2. It draws a pipe name `casaengine-editor-<32 hex>` and starts an `RemoteServer`. `Start` of the server creates four `NamedPipeServerStream` instances (`MaxClients = 4`) with the same security and starts one accept loop per instance. The first instance is created with `PipeOptions.FirstPipeInstance`, so an already existing name fails. A pipe that cannot be opened logs a warning and `Start` returns `false`.
3. It draws a token and writes the discovery file `%LOCALAPPDATA%/CasaEngine/editor-remote/<pid>.json`: protocol version, process id, process start time in UTC ticks, pipe name, token, project file path. The file is written to a temporary name and moved over the final one (`RemoteDiscovery.Write`). `RefreshDiscovery` rewrites it when the project changes.
4. `Stop` disposes the server (cancels the loops, disposes the instances, waits up to 2 seconds), fails every queued or deferred call with `The editor stopped its remote control.` and deletes the discovery file.
5. `Pump` reports once, through `RunningChanged`, a server whose four loops all ended. A later `Start` replaces it.
6. `Dispose` stops the server, deletes the capture files of the session and disposes the log reader.

### A pipe instance

`AcceptLoopAsync` waits for a client, refuses it when `IsLocalClient` is false (see Threading), serves it with `ServeClientAsync` until the client leaves or stays idle for 10 minutes (`RemoteAccess.IdleTimeout`), then always calls `Disconnect` and waits for the next client. The instance is reused, never recreated, so the name is never free while the server runs.

### Discovery

A tool reads every `*.json` of the folder and keeps a record only when the protocol version matches, the pipe name has the editor form, the token is 32 hex digits, the file name is the process id, and the process is alive with the same start time (one second of tolerance) (`RemoteDiscovery.IsValid`). A file larger than 64 KiB is ignored. A crashed editor leaves its file: the process check removes it from the lists, the file stays on disk.

## Update and render order

Inside `GameEditor.Update`, in this order: the project launcher action, `_remoteControl?.Pump()`, shader hot reload, the rest of the update (the code comment says the commands run before the runtime and the panels update, so they see the change in the same frame), then `RunAutomation`, then `base.Update`. At the end of `GameEditor.Draw`, after `base.Draw`, `ProcessRemoteCapture` takes the pending capture.

`Pump` does, in this order: write the log lines posted by the pipe threads; run at most `MaxCallsPerPump = 4` new calls; poll the deferred calls, last to first. A pump with nothing queued returns before doing anything (`IsEmpty` checks) and allocates nothing.

Paths that draw outside this order: the window capture and every automation screenshot call `SaveDesktopAsPng`, which draws the MGUI desktop a second time into a `RenderTarget2D` (see Errors, D9). The window capture is taken from `Draw`; the automation screenshots are taken from `RunAutomation`, so from `Update`.

## Data flows

```mermaid
sequenceDiagram
  participant C as Client (CLI or MCP)
  participant P as Pipe thread (server instance)
  participant D as RemoteDispatcher
  participant G as Game thread (GameEditor.Update)
  C->>P: one JSON line
  P->>D: Enqueue(RemoteCall)
  G->>D: Pump (4 calls at most)
  D->>G: command.Handler(call)
  G-->>P: call.Completion (Succeed, Fail or deferred)
  P-->>C: one JSON line
```

1. **Request.** One JSON object per line, UTF-8: `jsonrpc` `"2.0"`, numeric `id`, `method`, optional `params` object (`RemoteMessageCodec.TryDecodeRequest`). Names use snake_case, null members are omitted (`RemoteProtocol.JsonOptions`).
2. **Line.** `RemoteLineReader` keeps at most `MaxMessageBytes` (1 MiB) of a line; a longer line is skipped to the next end of line and answered with `-32600` and the reason `message_too_long`.
3. **Call.** The server wraps the request in a `RemoteCall`, enqueues it, and waits for `Completion` or for the answer timeout (`RemoteAccess.AnswerTimeout`, 5 minutes), or for the `timeout_seconds` of the request when it is shorter (ADR-0624).
4. **Execution.** `Pump` finds the command in the registry and runs its handler. The handler reads typed arguments (`GetString`, `GetGuid`, `GetOptionalInt`...), which throw `RemoteArgumentException`, and ends with `Succeed`, `Fail` or `Defer`.
5. **Deferred commands.** `Defer(poll, timeoutSeconds)` keeps the call in the dispatcher's deferred list; its poll function runs once per frame until it completes the call. Used by `world.create` and `world.open` (60 s, until the new world is the current one) and `capture.window` and `capture.viewport` (30 s, until `ProcessRemoteCapture` has a result). `debug.run` is deferred too (60 s, until the action has no run left). A deferred call that passes its deadline fails with the reason `timeout`.
6. **Answer.** The pipe thread encodes the response. An answer longer than `MaxMessageBytes + 1` bytes is replaced by a `message_too_long` refusal that advises asking for less.
7. **Capture.** A capture command asks the host for a PNG at `%TEMP%/CasaEngine/editor-remote/capture-<guid>.png` (`EditorRemoteControl.NewCapturePath`; the client does not choose the name). `ProcessRemoteCapture` writes the file with `FileMode.CreateNew` at the end of the frame: the world viewport capture saves the viewport render target, the window capture calls `SaveDesktopAsPng`. The command answers `file`, `width`, `height` and `kind`.

### Selection of the editor

- `casa-editor`: `CliApp.TrySelectEditor` takes the record whose process id is `--pid`; without `--pid` it takes the only record, and refuses when there are none or several (exit code 3).
- `casa-editor-mcp`: `EditorConnection.ConnectAsync` reads the discovery folder at every call and takes the process id given by `--pid`. Without it, for the editor, the first command binds the session to the only record, or the one with the latest `ProcessStartUtcTicks`, and that editor is kept while its record lives. Once it is gone, the next command is refused with the reason and unbinds. Listing the commands, which the server does on its own, neither binds nor reports the closing (ADR-0624). The connection is still dropped after every call.

### Command line

`CliArguments.Parse` accepts `targets`, `commands`, `call <command> [json]`, `run <script.json>`, `--target editor|game` (`editor` by default), `--pid` and `--timeout` (seconds, above 0 and at most 3600, default 120). `CliApp.RunAsync` reads the discovery folder, selects the program of the target kind (`TrySelectTarget`), connects with `RemoteEditorClient.ConnectAsync` (wait limited to the smaller of `--timeout` and 30 s), then calls each step with the `--timeout` as the answer wait. `commands` is a call of `commands.list`. A script is a JSON array of at most `CliScript.MaxSteps` (1000) steps `{ "command", "params" }`; the first refusal stops it. Output is indented JSON on stdout; exit codes are `Success` 0, `CommandFailed` 1, `UsageError` 2, `NoEditor` 3, `NotAnsweredInTime` 4. The token of a record is not printed by `targets`. A discovery record carries its `Kind` (`editor` when absent) and a game pipe is named `casaengine-game-<32 hex>`, so a command line that only knows editors does not list games.

Exit code 3 is also returned when the connection breaks during a call (`IOException`). `RemoteEditorClient.CallAsync` sends its wait as `timeout_seconds` and waits 5 seconds longer (`AnswerGrace`) for the editor's own answer; a `timeout` error or no answer at all gives exit code 4.

### MCP server

`Program.cs` serves tools on stdio. `EditorToolCatalog.Build` makes one tool per command from `commands.list`, except `editor.hello` and `commands.list`: 52 tools for 54 commands. A tool name is the command name with every character that is not a letter, a digit, `_` or `-` replaced by `_` (`entity.create` becomes `entity_create`). Its description is the command description, the command name and `DataNotice`; `ReadOnlyHint` and `DestructiveHint` copy the command flags. The argument schema of the command is the tool schema: it is not applied by the editor (D11). When no editor serves, the list holds only `editor_connection`. `EditorToolCatalogState` keeps the previous list while the editor is busy or a call failed, and a timer in `Program.cs` refreshes the list every 5 seconds and sends the tool-list-changed notification when it differs. `casa-editor-mcp` accepts `--target editor|game` and `--pid <id>`; any other argument, or an unreadable value, ends with code 2. Bound to games, the server is named `casa-game`; it keeps the game it reached until that game ends, and refuses with their list when several serve and none was chosen.

A capture answer is turned into an image: `TryReadCapture` reads the PNG only when its directory is the capture folder of the editor or the one of a game (`%TEMP%/CasaEngine/debug-tools/`), or a `report-*` folder inside one of them, and its size is at most `MaxImageBytes` (8 MiB). The text returned to the model is cut at `MaxTextLength` (100 000 characters). The capture folder is written in `EditorRemoteControl.DefaultCaptureDirectory` and again in `TryReadCapture` (C1).

### Input replay

`CasaEngine.Editor/Runtime/EditorInputReplay.cs` is the window input source of the editor, between `MonoGameWindowInputSource` and `FrameCachedWindowInputSource`, which reads it once per update. `input.replay` (`CasaEngine.Editor/Remote/EditorRemoteInputCommands.cs`) turns its steps into one list of frames, starts the replay and defers its answer until the first read after the last frame; a `capture` step pauses the replay until the frame is written. `--dock-input-drag` starts the same replay with its mouse states ([ADR-0604](../decisions/0604-the-remote-control-replays-input-inside-the-editor-window.md)).

### Start-up automation

`EditorAutomationOptions.Parse` reads the arguments with a `switch` on the lower-cased option, without a `default` branch. `HasAutomation` is true when any automation option is set; `--project`, `--open-asset`, `--remote` and `--keep-open` alone do not make a run. `RunAutomation` (`GameEditor.Update`) waits for the world to load (`_automationWorldLoaded`), applies the requested steps one at a time, each when its own conditions hold, waits `CaptureDelaySeconds` after the last step (default 6 s, at least 0.5 s), then:

1. takes the final screenshot when `--screenshot-out` is set (not for `--play-smoke`, which takes its own);
2. writes the diagnostics file (`CaptureAutomationDiagnostics`; default `editor-diagnostics.txt` next to the project file, or the `--diagnostics-out` path);
3. restores the edited files (`RestoreAutomationEditedFilesIfNeeded`) and deletes the created particle asset (`DeleteAutomationCreatedParticleAssetIfNeeded`);
4. exits (`ExitAutomation`) unless `--keep-open` is set.

The order 2, then 3, means the diagnostics file does not say whether the restore and the delete happened (D13). A `--play-smoke` run takes another path: when its scenario and its capture delay are done it writes the diagnostics and exits, without the restore and delete calls (`GameEditor.RunAutomation`, first branch).

The steps that change the project go through the commands, in process: `TryRunAutomationCommand` calls `EditorRemoteControl.Invoke`, which runs one registered command at once through `Dispatcher.ExecuteNow`, with the arguments a pipe client would send. A deferred command is refused there. `Invoke` is a C# method, not a command, so no pipe client reaches it, and it works whether or not the server runs. The flags that call a command are listed in [the guide](../editor/editor-remote-control.md); the others (dock, content browser, logs filter, cutscene, texture, static model, animation clip, undo smokes, play smoke) act on the panels directly.

A run has a time limit: `--automation-timeout` (default 300 s, at least 1 s). Past it, `StopTimedOutAutomation` writes `[Automation] Timed out after ...`, then `ReportAutomationStepsNotDone` names each step of `EnumerateAutomationSteps` not done (only once the world is loaded), writes the diagnostics, restores, deletes, and exits.

**Exit code.** `ExitAutomation` sets `Environment.ExitCode` to `EditorAutomationOutcome.ComputeExitCode`: 1 when `GameEditor._automationStepFailed` is set or a play smoke result starts with `FAIL`; else 2 when the run timed out; else 0 ([ADR-0480](../decisions/0480-an-automation-run-exits-with-one-as-soon-as-a-requested-step-is-not-done.md)). Every step writes its line through `ReportAutomationStep` or `ReportAutomationFailure`, which sets the field when the step was not done; the field is never reset, so a failure does not depend on the 256 entries of `EditorDiagnosticsBuffer`. Two lines stay warnings only: an entity not found or not selected, which is asked again at every frame (a run that never finds it names the step at the timeout and exits with 1), and the file kept because it changed after the automation wrote it. With `--keep-open`, `ExitAutomation` is never called, so the exit code is not set from the outcome (D12). An unknown option or an unreadable value is ignored without a message ([D15 of the editor shell review](../audits/retrodoc-review-editor-shell.md)).

**Smokes script.** `Tools/automation-smokes.sh <output-folder>` runs the built editor (`CasaEngine.Editor/bin/Debug/net9.0-windows/CasaEngine.Editor.exe`) nine times, each on a fresh copy of `Projects/SampleProject` in a temporary folder, with `timeout 300`:

| Smoke | Options |
|---|---|
| s1 | `--entity ground --activate-panel inspector` |
| s2 | `--open-asset NewLitDiffuseMaterial.material --set-material-property alpha_cutoff=0.5` |
| s3 | `--open-asset Particles/FireLoop_Minimal.particle --set-particle-property emitter0.max_particles=500 --particle-undo-redo-smoke` |
| s4 | `--create-particle-asset Particles` |
| s5 | `--entity ground --drop-particle-asset Particles/SparkBurst_Additive.particle` |
| s6 | `--open-asset Screens/main-menu.uiscreen --set-screen-property btnPlay:Content=Start` |
| s7 | `--entity ground --save-project` |
| s8 | `--entity ground --play-smoke` |
| s9 | `--entity ground --play-smoke-mode full-game` |

Every run adds `--diagnostics-out <copy>/diagnostics.txt`. For each smoke the script writes `sN-exit.txt` (the exit code), `sN-automation.txt` (the `[Automation]` and `[PlaySmoke]` lines, with timestamps and copy paths removed) and `sN-hashes.txt` (SHA-256 of every file of the copy after the editor exited, except `.casaeditor/`). Compared with a baseline run, the hashes show what a run wrote. It is run by hand; nothing in the repository calls it. The script header names a plan archived under `docs/tasks/archive/`.

## Memory and ownership

- `EditorRemoteControl` owns the registry, the dispatcher, the log reader and the server; the `GameEditor` owns the control and disposes it. The server owns its four pipe instances and its cancellation source.
- The queue is a `ConcurrentQueue<RemoteCall>`; the deferred list is only touched on the game thread. Each call is one allocation plus its `TaskCompletionSource`.
- Captures: `EditorRemoteControl` records each capture path and deletes the files in `Dispose`, not in `Stop`. A capture whose answer timed out stays until the editor closes. `SaveDesktopAsPng` creates a `RenderTarget2D` for each capture and disposes it (one allocation per capture, outside any loop).
- The automation keeps a snapshot of each file it edits: text snapshots (material, particle) and byte snapshots (texture, static model), taken before the first edit of the file. The restore writes them back and reloads the asset. A text snapshot is restored only while the file still holds what the automation wrote (`IsAutomationFileUnchangedSinceWrite`; a `Kept '…'` line is logged and appended to the diagnostics file otherwise); a byte snapshot is restored without that test ([D17 of the editor shell review](../audits/retrodoc-review-editor-shell.md)).
- Which files a run leaves changed: `--set-material-property`, `--set-particle-property`, `--set-texture-sampler` and `--set-static-model-material` are snapshotted and restored. `--create-particle-asset` creates a file that the end of the run deletes unless `--keep-open` is set (D12). `--save-project` restores nothing ([D17 of the editor shell review](../audits/retrodoc-review-editor-shell.md)). `--document-undo-smoke` on a sound saves the `.sound` file with the edited volume; its bytes are snapshotted before the first edit and written back at the end.

## Threading

- **Pipe threads.** Four `Task.Run` accept loops, one per instance. They decode, enqueue, wait and write. They never run a handler and never touch the editor: they log through `RemoteDispatcher.PostLog`, which queues the line for `Pump`, because the editor log is not thread-safe.
- **Game thread.** `Pump` runs every handler, so a command never races the editor. Commands from several clients run one at a time, at most four new ones per frame. A busy frame delays every answer.
- **Client check on the server.** `IsLocalClient` calls `GetNamedPipeClientComputerName` (P/Invoke, `kernel32.dll`): a client that came through the network redirector, even `\\localhost`, has a computer name and is dropped; Windows answers `ERROR_PIPE_LOCAL` (229) for a local one, and any other answer is refused.
- **Pipe security.** `CreatePipeSecurity` gives full control to the current user and denies the network SID; the owner is the current user. Buffers are created with size 0.
- **Client side.** `RemoteEditorClient` connects to `"."` with `PipeOptions.CurrentUserOnly` and `TokenImpersonationLevel.Identification`, then calls `editor.hello` and requires the token of the discovery record and the same protocol version. One request at a time (`SemaphoreSlim`). The editor returns its token to anyone who calls `editor.hello`: the check proves to the client that the pipe belongs to the editor, it does not authenticate the client; the access control of the pipe does that. `EditorConnection` also holds a gate: one call at a time, a connection per call, `ConnectTimeout` 10 s and `CallTimeout` 6 minutes (longer than the 5 minutes of the editor, so the editor's own timeout answer arrives first).
- **Idle and write waits.** The 10-minute idle wait covers the read only. The write of an answer has no wait of its own, only the stop token; a client that stays connected and does not read a long answer keeps its instance until the server stops. Four such clients make the editor unreachable (D8, question: the behaviour of a Windows pipe with no buffer on a write of 1 MiB was not checked).

## Events

- `EditorRemoteControl.RunningChanged`: raised by `Start`, `Stop` and, once, by `Pump` when the loops ended. `GameEditor` subscribes `UpdateWindowTitle`, which appends ` [Remote Control]` to the window title while `IsRunning`.
- `LoggerEditor.EntriesTrimmed`: `EditorRemoteLogReader` subscribes in its constructor and unsubscribes in `Dispose`, to keep a sequence number that survives the trimming of the log.
- Pipe messages are not events: a request is one `RemoteCall`.

## Serialization

- **Messages.** JSON Lines over the pipe, shape of JSON-RPC 2.0 (`RemoteRequest`, `RemoteResponse`, `RemoteError`). Standard codes: `-32700` parse error, `-32600` invalid request, `-32601` unknown method, `-32602` invalid parameters, `-32603` internal error. The code `-32000` (`CommandRefused`) carries a machine-readable `data.reason`: `play_mode_active`, `unsaved_changes`, `not_found`, `invalid_argument`, `timeout`, `failed`, `message_too_long`. Some refusals of invalid arguments use `-32000` with the reason `invalid_argument` (`world.create` of an existing file, the "already exists" and catalog-name refusals of `EditorRemoteAssetCreation`), the others use `-32602` with the same reason (every `RemoteArgumentException`, among them `EditorRemoteValidation.LinkRefusal`): the same reason travels under two codes (checked in the editor: `entity.get` with a name that is not a GUID gives `-32602`, `world.create` of an existing world gives `-32000`).
- **Limits.** `RemoteProtocol.MaxMessageBytes` 1 MiB per line each way; `RemoteProtocol.Version` 1, incremented on an incompatible change.
- **Discovery file.** `RemoteDiscoveryRecord`: `protocol_version`, `process_id`, `process_start_utc_ticks`, `pipe_name`, `token`, `project_path`.
- **Command list.** `commands.list` returns each command with `name`, `description`, `input_schema`, `read_only`, `destructive`. The schemas declare `additionalProperties: false`, and the dispatcher refuses an argument the schema does not declare ([ADR-0623](../decisions/0623-a-remote-command-refuses-the-arguments-it-does-not-declare.md)).
- No asset format is read or written by the transport. The commands write assets through the editor services; those formats are in the documents of each asset type.

## Asset pipeline

The commands that take an asset resolve it with `EditorRemoteAssets.Resolve`: a GUID looked up in `AssetCatalog`, or a project-relative file looked up by name. The catalog file name and the argument must stay inside the project, have the expected type and exist; the five openable types are `material`, `particle`, `uiscreen`, `sound` and `entity` (`EditorRemoteAssetTypes`). `asset.open` opens the asset in its panel through `IEditorRemoteHost.OpenAsset`; the `*.get` commands do the same, and the `*.set_property` and `*.save` commands act on the open panel.

`asset.reimport` (`EditorRemoteReimportCommands`) resolves any catalogued type, then runs the service of the Content Browser (`ModelReimportTarget`, `ModelReimport.Plan`, `NewModel`, `Refusal`, `TryApply`) and, when files changed, adds the history entry of the browser through `IEditorRemoteHost.AddReimportToHistory`. It refuses a plan that makes a new model, and replaces every folder of this computer in its answer and errors (`HidePaths`); the log keeps the whole exception. `StepHistory` accepts `content_browser` and reads `TakeReimportStepResult`, so that a refused undo or redo of a reimport is an error.

New assets (`material.create`, `particle.create`, `sound.create`, `entity_asset.create`): `EditorRemoteAssetCreation` checks the name and the folder and reserves the file in `FileMode.CreateNew`, then the host writes it, adds it to the `AssetCatalog` and saves the catalog. The three families do not roll back alike: the particle and sound hosts call `EditorAssetCatalogService.Remove` for an `IOException` or `UnauthorizedAccessException`, `EditorRemoteEntityAssets.Create` undoes every step on any exception, and `material.create` has no rollback (D4, X4). `world.create` is another path: the host writes the world with `EditorWorldWriter.SaveWorld` and adds it to the catalog in memory, without saving `AssetInfos.json` and without reserving the file in `CreateNew`; the catalog entry is written by the next `project.save` (D3; checked in the editor on a copy: after `world.create`, `asset.list` listed the world and `AssetInfos.json` did not).

## Errors

- **Argument and state errors** are exceptions of two kinds: `RemoteArgumentException` (answered `-32602`, reason `invalid_argument`) and `RemoteRefusedException` (answered `-32000` with its reason). Any other exception is logged as a warning, `[Remote] '<method>' failed: ...`, and answered `-32603` `'<method>' failed: <message>`. No exception leaves `Pump` (`RemoteDispatcher.Execute` and `Poll` catch them all).
- **Particle failures.** `particle.create` answers `invalid_argument` for an unknown preset only, and `failed` when the file or the catalog cannot be written, like `sound.create`. `particle.set_property` is an error with the cause when the change is refused while it is applied.
- **Some answers carry a wrong reason**: `material.set_property` and `particle.set_property` throw an argument error with no fallback text; `TrySetSoundProperty` answers `The sound is not open.` even when the panel is open and refused the change (D14).
- **`logs.read` with `source: diagnostics`** answers `entries` only: `from_sequence` is not read, there is no `next_sequence` or `lost`, and `sequence` is the index in a buffer of 256 entries (D6; checked in the editor: `from_sequence: 5` still returned sequence 0).
- **Read-only and destructive flags** do not follow their definition in `RemoteCommandDescriptor`: the five save commands are `destructive: false`; `material.get`, `particle.get`, `screen.get`, `sound.get` and `entity_asset.get` are `readOnly: true` and open a panel, the last one loading the asset's script in a preview world (D5; for `sound.get`, [D11 of the audio review](../audits/retrodoc-review-audio.md)). The MCP server copies the flags into its tool hints.
- **Play mode guard.** A write command of `EditorRemoteEditCommands`, `...Material...`, `...MaterialGraph...`, `...Particle...`, `...Sound...` or `...Handle...` calls `EditorRemoteGuards.RequireEditable`; `screen.set_property`, `entity_asset.*`, `asset.reimport` and `asset.open` of an `.entity` test `IsPlaySessionActive` themselves. Both throw the refusal `play_mode_active` with the message `The editor is in play mode: call play.stop first.` (written six times in five files; X1 of the review); the `asset.open` check carries its own message, `The editor is in play mode: opening an entity asset loads it in a preview world, call play.stop first.` The guarded commands are `world.create`, `world.open`, `project.save`, `entity.create`, `entity.delete`, `entity.rename`, `entity.reparent`, `entity.duplicate`, `component.add`, `component.remove`, `property.set`, `asset.reimport`, `history.undo`, `history.redo`, `component.material_override`, `material.create`, `material.set_property`, `material.save`, the `material_graph.*` commands other than `.get`, `particle.create`, `particle.set_property`, `particle.add_module`, `particle.remove_module`, `particle.move_module`, `particle.save`, `particle.drop`, `sound.create`, `sound.set_property`, `sound.save`, `screen.set_property`, the five `viewport.handle_*` commands, every `entity_asset.*` command, and `asset.open` of an `.entity`. Not guarded: the reads, `selection.set`, `capture.*`, `play.*`, `panel.*`, `asset.open` of the other types, and `material.get`, `particle.get`, `screen.get`, `sound.get`, `viewport.handles`.
- **`history.undo` and `history.redo`.** The handler calls `EditorHistoryStack.TryUndo` or `TryRedo`. It answers `done: true` when the step ran. It answers `done: false` when the stack has nothing to undo, and, with `description` and `reason`, when nothing was done: the command refused (`IRefusableEditorCommand`, the file operations and the reimport of the Content Browser) or a transaction is open, in which case `reason` is null. A refused entry stays where it is ([ADR-0523](../decisions/0523-a-refused-history-step-stays-in-the-history.md)). When `EditorHistoryStack.UndoRefusedForGood` or `RedoRefusedForGood` names the entry, the reason adds that the editor offers to forget it; no remote command calls `Forget`.
- **`project.save`** is a refusal that names every document still modified after the save (`ModifiedDocuments.DescribeSaveRefusal`).
- **Waits.** `RemoteServer.RunAsync` waits the shorter of the answer timeout and the `timeout_seconds` of the request. Then `RemoteCall.TryGiveUp` settles, against `TryStart` on the game thread, whether the command had started: if not, it is failed and never run; if so and the client waits less than the editor, the error is answered and the call goes on.
- **Capture** (D9, question). `SaveDesktopAsPng` restores the render targets in a `finally`, and nothing else of the device state: the viewport, scissor rectangle, blend, rasterizer and depth-stencil states are not read or restored (AGENTS.md §9.4). The remote window capture is taken at the end of `Draw`; the automation captures are taken from `Update`. Whether `SetRenderTargets` of MonoGame resets the viewport was not checked.
- **Automation errors** are lines of `EditorDiagnosticsBuffer` with the prefix `[Automation]`, written by `ReportAutomationFailure`, which also sets the exit code above.
- **Discovery.** A discovery file that cannot be written logs a warning and the server does not start.

## Extension points

- **A new command**: create a `RemoteCommand` (name, description, JSON schema string, `readOnly`, `destructive`, handler) in a family's `Register` method or in a new one, and call that `Register` from the `EditorRemoteControl` constructor. The registry refuses a duplicated name. The command is then in `commands.list`, and the MCP server lists it as a tool by itself.
- **What a command calls on the editor** goes through a method of `IEditorRemoteHost` and its implementation in `GameEditorRemoteHost`: add one there, with a fake in the tests.
- **A new automation option**: a property and a `case` in `EditorAutomationOptions.Parse`, a term in `HasAutomation`, a step in `RunAutomation`. A step that changes the project should call a command through `TryRunAutomationCommand` and report a failure with `ReportAutomationFailure`, and snapshot the files it edits.
- No plug-in point exists for external code; the registry is filled by the editor assembly.

## Performance constraints

- `Pump` runs on the game thread each frame: an idle pump allocates nothing (it tests `IsEmpty` on the queues and the deferred count first), and at most four calls start per frame. It iterates the deferred list with a `for` loop.
- A call allocates its request objects, a `TaskCompletionSource` and a JSON element for the result; this is per command, not per frame. The handlers use `foreach`, LINQ and `List<T>` freely: the rules of AGENTS.md §9.3 apply to hot paths and a command is not one, but a handler that runs a long task blocks the frame.
- A deferred call is polled each frame until it completes (a poll function per call, no allocation in `Pump`).
- The pipe threads never run editor code, so a slow client costs an instance, not a frame.
- The window capture costs a second desktop draw and a PNG encode in the frame that takes it.

## Patterns in use

- **Registry and handler delegates** for the commands (`RemoteCommandRegistry`).
- **Producer and consumer queue** between the pipe threads and the game thread (`ConcurrentQueue`, `RemoteCall.Completion`).
- **Deferred completion by polling** (`RemoteCall.Defer`).
- **Host interface** (`IEditorRemoteHost`) between the commands and the editor, a real boundary: the tests use a fake host.
- **Repeated code, as the review lists it.** X1: six copies of the play-mode refusal and five of "resolve then open the asset". X2: `component.add` and `entity_asset.add_component`, `property.set` and `entity_asset.set_property`. X3: two path containment checks and two texts of the link refusal (`EditorRemoteValidation`, `EditorRemoteAssetCreation`). X4: three ways to create an asset and to roll back (see Asset pipeline). C1: the capture folder is written in two processes. C2: value checks repeated between asset families, with a different letter-case rule for enum names. See [the review](../audits/retrodoc-review-remote-control-and-automation.md).
- **The two selection rules are not a duplicate**: the command line refuses several programs without `--pid`; the MCP server takes the latest editor, then keeps it until it closes. Both share discovery and handshake through the protocol project.

## Related ADRs

- [ADR-0092](../decisions/0092-editor-remote-control-for-tools-and-ai-agents.md): the remote control for tools and AI agents (world, entities, captures, play).
- [ADR-0093](../decisions/0093-editor-remote-control-covers-assets-panels-and-automation.md): assets, panels, reparenting and the automation options.
- [ADR-0145](../decisions/0145-editor-remote-control-edits-entity-assets.md): the entity asset commands.
- [ADR-0315](../decisions/0315-every-inspector-view-uses-the-inspector-control-and-the-editor-history.md): the document undo smoke.
