# Debug tools architecture

> **Status:** Partial
> **Verified against:** `19e4b7d05`
> **Verification:** code, build, tests, manual check missing
> **Summary:** How the debug tool registry of a game is built: ownership, the single write path, the session scope, the free camera and the build without tools.
> **Code:** `CasaEngine/Framework/DebugTools/`, `CasaEngine/Framework/Application/CasaEngineGame.DebugTools.cs`, `CasaEngine/Framework/Application/GameSession.cs`, `Directory.Build.props`, `CasaEngine/CasaEngine.csproj`

## Solutions and projects

Project `CasaEngine`, in both solutions. No editor or tooling code yet.

## Runtime and editor boundary

The registry is runtime code. Its constructor, `BeginSession` and `EndSession` are internal. The editor reaches the session scope through `EditorGameSessionService.Begin` and `End`, which call `CasaEngineGame.BeginGameSession` and `EndGameSession`.

## Dependencies

The registry depends on `Logs` and on MonoGame value types (`Vector3`, `Keys`). `CasaEngineGame` owns it and `GameSession` ends its session.

## Responsibilities

- `DebugTool` and its six sealed subclasses describe a tool and hold its delegates. Their constructor is `private protected`: there is no seventh kind outside the engine.
- `DebugToolRegistry` validates a description, holds the tools, reads, writes and runs them.
- `DebugToolValue` carries a value without allocating; `DebugToolResult` says why a write was refused.

## Entry points

`CasaEngineGame.DebugTools`, made on first use.

## Lifecycles

The registry lives as long as its game. `BeginGameSession` calls `BeginSession`, which notes how many tools exist and the values of those that can be written. `GameSession.End` calls `EndSession` after the shutdown of the game instance: it removes the later tools, then writes the noted values back, without the availability check. Each write that fails is logged and the next one runs.

## Update and render order

The registry has no update and draws nothing. The free camera (`Internal/FreeCamera.cs`, made with the registry and held by the game) runs at two points of `CasaEngineGame.Update`:

1. after the simulation clock, before any view interface updates, `UpdateDebugInputCapture` sets `DebugInputCapture` (keyboard and mouse while the camera is on);
2. in `InputComponent.Update`, after the routing and before the managers, `UpdateDebugTools` gives it the devices as read, and `SimulationClock.RealElapsedSeconds`. It moves with `ViewportCameraNavigation`, then sets `RenderView.ViewpointOverride` on the active view among `GameManager.GameViews`, clears it on the view it left and calls `Invalidate` when it changed.

`InputRouter` may give the input of a view of the editor: the camera then ignores it. A write of the registry applies at once, without waiting for a frame. `GameSession.End` calls `ResetFreeCamera` after `EndSession`.

## Data flows

Caller, `TrySet`, checks (registered, available, kind, bounds), delegate of the tool.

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

`Register` throws for a duplicate or invalid tool. `TrySet` and `TryRun` return a refusal. An exception of a delegate is caught, logged once per tool identifier and returned as text.

## Extension points

`Register` a tool of one of the six kinds.

## Performance constraints

The registry runs nothing per frame. A frame of the free camera allocates nothing.

## Patterns in use

A registry of descriptors with delegates.

## Related ADRs

- [ADR-0485](../decisions/0485-debug-tool-registry-per-game.md) — one registry per game, six kinds, left out at compile time.
