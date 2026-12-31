# Debug tools architecture

> **Status:** Partial
> **Verified against:** `91be35efb`; the visibility steps and counts against `9fc711df5` + this change (build, tests)
> **Verification:** code, build, tests
> **Summary:** How the debug tool registry of a game is built: ownership, the single write path, the session scope, the free camera, the in-game menu and the build without tools.
> **Code:** `CasaEngine/Framework/DebugTools/`, `CasaEngine/Framework/Application/CasaEngineGame.DebugTools.cs`, `CasaEngine/Framework/Application/GameSession.cs`, `CasaEngine/Framework/Input/InputComponent.cs`, `Directory.Build.props`, `CasaEngine/CasaEngine.csproj`

## Solutions and projects

Project `CasaEngine`, in both solutions, for the registry, the built-in tools, the free camera and the in-game menu. The editor side is in `CasaEngine.EditorServices/DebugTools/` (the panel content and what the editor asks of a tool), `CasaEngine.Editor/Controls/DebugToolsDockPanel.cs` (the dock panel) and `CasaEngine.Remote/RemoteDebugCommands.cs` (the `debug.*` commands, shared with a game).

## Runtime and editor boundary

The registry is runtime code. Its constructor, `BeginSession` and `EndSession` are internal. The editor reaches the session scope through `EditorGameSessionService.Begin` and `End`, which call `CasaEngineGame.BeginGameSession` and `EndGameSession`. `EditorPlaySessionController` sets what the session starts with (tools on, physics volumes hidden, clock reset) before the scope opens, and gives the previous state back after it closed ([play-in-editor-guide.md](play-in-editor-guide.md)).

## Dependencies

The registry depends on `Logs` and on MonoGame value types (`Vector3`, `Keys`). `CasaEngineGame` owns it and `GameSession` ends its session.

## Responsibilities

- `DebugTool` and its six sealed subclasses describe a tool and hold its delegates. Their constructor is `private protected`: there is no seventh kind outside the engine.
- `DebugToolRegistry` validates a description, holds the tools, reads, writes and runs them.
- `DebugToolValue` carries a value without allocating; `DebugToolResult` says why a write was refused.

## Entry points

`CasaEngineGame.DebugTools`, made on first use.

## Lifecycles

The registry lives as long as its game. `BeginGameSession` calls `BeginSession`, which notes the tools that exist and the values of those that can be written. `GameSession.End` calls `EndSession` after the shutdown of the game instance: it removes the later tools, puts back the earlier ones the game removed, then writes the noted values back, without the availability check. Each write that fails is logged and the next one runs.

## Update and render order

The registry has no update and draws nothing. The free camera (`Internal/FreeCamera.cs`, made with the registry and held by the game) and the in-game menu (`Internal/DebugToolsMenu.cs`, made at the first input read with the tools on, outside the editor) run at these points of `CasaEngineGame.Update`:

1. after the simulation clock, before any view interface updates, `UpdateDebugInputCapture` sets `DebugInputCapture`: what the menu took at its last reading of the devices, plus keyboard and mouse while the camera is on;
2. after the view interfaces were given the chance to read the input, `UpdateDebugMenu` updates the menu in real time;
3. in `InputComponent.Update`, after the routing and before the managers, `UpdateDebugTools` takes the devices — those the router gave under a host, the snapshot of `RuntimeContext.WindowInputSource` in window coordinates for a game run alone, because a modal view without an input of its own gets nothing from the router — and first gives them to the menu (its key, what it takes), then to the camera without what the menu takes, with `SimulationClock.RealElapsedSeconds`. The camera moves with `ViewportCameraNavigation`, then sets `RenderView.ViewpointOverride` on the active view among `GameManager.GameViews`, clears it on the view it left and calls `Invalidate` when it changed.

`InputRouter` may give the input of a view of the editor: the camera then ignores it. A write of the registry applies at once, without waiting for a frame. `GameSession.End` calls `ResetFreeCamera` after `EndSession`.

The menu is drawn after the window interface, by its own `UIRoot` over the whole window (`UIRootMenuHost`, behind `IDebugMenuHost` so that tests give a desktop without a window). That surface is not a surface of the game: it keeps the real input and the real time. `DebugToolsPanel` is its content, built from the registry only: one `MGInspector`, rebuilt when `Version` or the search changes, its values refreshed each frame.

The view interfaces of the game read `DebugInputCapture` before the menu reads the devices: what the menu takes reaches them one frame later.

## Frame steps

`FrameProfiler.Begin` and `End` (`DebugTools/FrameProfiler.cs`) mark the steps of a frame; a build without the tools does not compile the calls. `Internal/FrameRecorder.cs` records them: `BeginFrame` makes it the recorder of the calling thread, `EndFrame` keeps the frame in a ring of the last 600. A step is a name under a parent step, with its total time, its own time and its calls. A frame that ends with an open step is discarded and counted; a step beyond 128 steps or 16 levels is counted and its time stays in the step around it ([ADR-0506](../decisions/0506-frame-steps-removed-at-compile-time.md)). `CasaEngineGame.FrameRecorder` (internal) takes one; `Internal/MeasurementTools.cs` (the `perf.*` tools) makes it when `perf.measure` turns on, reads it after each frame kept, and builds its texts when read. It tells the draws of the game from those of the menu by the difference of `GraphicsDevice.Metrics` around `DrawDebugMenu`. `Internal/MeasurementPeriod.cs` copies the frames of a period (`perf.measure_a` and `perf.measure_b`) and gives the median with its 95% rank interval; `Internal/MeasurementTools.Comparison.cs` compares and exports, and `Internal/DebugOutputFolder.cs` is the only folder the export writes to. `Internal/GpuFrameTimer.cs` (`perf.gpu`) is driven by the recorder: `draw` and the steps inside it put a timestamp query at their start and end, in a ring of 8 frames read only once all their results are available. `Internal/GlGpuQueries.cs` takes the OpenGL functions through `SDL_GL_GetProcAddress`; the queries bind nothing, so they change no state MonoGame relies on.

With a recorder, a frame goes from its first `Update` to the end of the next `Draw` (not to the presentation: a game hosted by the editor is drawn and never presents). Between the two the recorder is detached from the thread, so what the editor updates there is not recorded. The steps are wide ones, never one per object:

| Step | Marked in | Covers |
|---|---|---|
| `update` | `CasaEngineGame.Update` | the whole update |
| `update` > `interface` | `CasaEngineGame.Update` | the interfaces of the views, of the window and of the worlds |
| `update` > `world` | `GameManager` | the update of the current world |
| > `systems`, `entities`, `world_script` | `World` | coroutines, cutscenes and character motion; all the entities, their scripts and animations included; the script of the world |
| `update` > `physics` | `PhysicsSystemComponent` | the physics step |
| `draw` | `CasaEngineGame.Draw` | the whole drawing; `ui` inside it is the interface of the window |
| `draw` > `clear`, `world`, `scene`, `ssao`, `bloom`, `tonemap`, `fxaa`, `ui`, `present` | `RenderPipeline`, `DefaultViewPipeline` | one view: each call adds to the same step |
| `draw` > `world` > `visibility`, `shadow_visibility` | `World.Draw` | the search of the spatial index for the camera of the view, and for its shadow map when it has one |
| `draw` > `scene` > `shadows` | `ForwardRenderPipeline` | the shadow pass and the skinned shadow casters |

`FrameProfiler.Count(FrameCounter, int)` records counts of the frame, removed at compile time like the steps: `World` gives them for `perf.visibility`, and `FrameRecorder` keeps them with the frame. The sizes of a world (`IndexedEntities`, `UnboundedEntities`) keep the largest value of the frame, so two views of one world do not count it twice; the others add up.

Recording costs about 60 ns for one `Begin` and `End` pair, and a drawn view marks about ten steps. Measured on 2026-12-25 on an AMD Radeon RX 9060 XT with a temporary test, not committed: 2000 renders of an empty world at 1280 x 720 averaged 4.5 us with the recorder and 4.2 us without.

## Data flows

Caller, `TrySet`, checks (registered, available, kind, bounds), delegate of the tool.

`debug.run` reads, before and after a run, a counter of the runs given up (`DebugAction.Interruptions`, internal, set by `time.step` only): `SimulationClock` raises it when pending steps are dropped, or when it is reset during a step whose update did not end (`EndFrame` closes the update).

## Memory and ownership

The registry holds the tools, and through their delegates what they capture. `EndSession` drops the tools of the session and the noted values, so a game assembly can unload; a test holds a weak reference to check it.

## Threading

No threading found: no lock, no dispatch.

## Events

None. A consumer compares `Version` to know that the list changed.

## Serialization

Not applicable: nothing is saved.

## Asset pipeline

Not applicable: no asset.

## Errors

`Register` throws for a duplicate or invalid tool. `TrySet` and `TryRun` return a refusal. An exception of a delegate is caught, logged once per tool identifier and returned as text. This holds for every delegate of a tool, `Unavailable` and the pending test of an action included: the interfaces ask `UnavailableReason`, so a tool that throws there reads as unavailable with the error as its reason.

## Extension points

`Register` a tool of one of the six kinds.

## Performance constraints

The registry runs nothing per frame. A frame of the free camera allocates nothing. The open menu refreshes its values each frame and was not measured.

## Patterns in use

A registry of descriptors with delegates.

## Related ADRs

- [ADR-0485](../decisions/0485-debug-tool-registry-per-game.md) — one registry per game, six kinds, left out at compile time.
- [ADR-0486](../decisions/0486-simulation-clock-apart-from-time-scale.md) — the clock the time tools drive.
- [ADR-0490](../decisions/0490-a-debug-camera-changes-the-viewpoint-of-the-picture-only.md) — the free camera changes the picture only.
- [ADR-0506](../decisions/0506-frame-steps-removed-at-compile-time.md) — the steps of a frame, removed at compile time, recorded per game.
