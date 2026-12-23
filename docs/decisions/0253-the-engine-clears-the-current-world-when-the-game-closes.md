# ADR-0253: The engine clears the current world when the game closes; a world passed by reference stays its caller's

- **Status**: Proposed
- **Date**: 2026-11-23
- **Source**: this chantier: `ai-agent/tasks/component-lifecycle-tasks.md` (task A8, decision D6) and the audit
  `ai-agent/audits/analysis-component-lifecycle.md` (L17, L50). It builds on
  [ADR-0037](0037-counted-handles-replace-load-and-categories.md) (a world change gives back what the world holds) and
  [ADR-0248](0248-every-way-an-entity-leaves-a-world-detaches-its-components.md) (`Clear` detaches the components of
  the discarded entities); it replaces neither.
- Renumbered from ADR-0162 on 2026-11-30 when origin/main was merged (its ADR-0162 is another decision)

## Context

Verified in the code at `fc8854d02`:

- `CasaEngineGame` overrode only `Dispose(bool)`, which releases the render pipeline. Nothing cleared the current world
  when a game closed: the `OnEndPlay` of the world and entity proxies and the `Detach` of every component never ran
  at exit, so voices, physics bodies, UI screens and asset handles held by the world were left to the process exit (L17).
- `GameManager` clears the current world only when it is replaced by a world named by file (`SetWorldToLoad(string)`,
  `GameManager.UpdateWorld`). `SetWorldToLoad(World)` and `RestoreWorld` install the given world and drop the previous
  reference without clearing it: the demos clear the outgoing world by hand before the call
  (`CasaEngine.Demos/DemosGame.cs`, `LeaveCurrentWorld`), and the editor keeps its edit world on purpose while a play
  session runs.
- MonoGame 3.8.5.1 closes a game in this order (decompiled `Game.Tick` and `Game.Dispose(bool)`): at the end of the tick
  that follows `Exit()`, `OnExiting` runs with an `ExitingEventArgs` whose `Cancel` a handler can set; when it is not
  cancelled, `UnloadContent` runs, then `Platform.Exit()` and `EndRun`. The caller's `Dispose` comes later (`using var game`),
  and releases the game components (audio, physics, renderers), the content manager and the graphics device, in that
  order. An SDL window close and a quit event both call `Game.Exit()`.
- The editor is a MonoGame `Game` (`GameEditor`) that hosts a `CasaEngineGame` (`HostedEditorGameAdapter`). It calls
  `Initialize`, `LoadContent`, `Update` and `Draw` on it through the adapter, and never `Run`, `Exit`, `UnloadContent` or
  `Dispose`: a read of `CasaEngine.Editor` finds no such call on the hosted game.
- `UniformGridSteeringSpatialIndex` unsubscribed from the component events of the entities of `World.Entities` when it
  received `EntitiesClear`, but `World.ClearEntities` empties `_entities` before it raises that event: the loop found no
  entity, the subscriptions stayed, and a component added afterwards to an old entity was registered in the index (L50).

## Decision

- `CasaEngineGame.UnloadContent` clears the current world (`GameManager.CurrentWorld.Clear()`), once. It is the first thing
  the close does once the exit is confirmed (a cancelled `OnExiting` skips it) and it runs before any service is released,
  so `OnEndPlay` and `Detach` find the audio, physics, UI and content services they use. An exception from the clear is
  logged and does not stop the close.
- The engine clears only the current world. A world passed by reference to `GameManager.SetWorldToLoad(World)` or
  `GameManager.RestoreWorld` stays its caller's: the manager never clears the world it replaces, the caller clears it when
  it no longer needs it (the demos do, the editor keeps its edit world). Both methods say so in their XML documentation.
  No behaviour of these two methods changes.
- The editor's own close is not changed here: the hosted game is not closed through `UnloadContent`, and the clearing of
  the editor's worlds when it closes is deferred to task B7 of the component life cycle plan, with the sleeping edit world
  during a play session.
- `UniformGridSteeringSpatialIndex` keeps the set of entities it subscribed to and unsubscribes from that set, like
  `CharacterMotionSystem.Clear`; an entity is subscribed once, and `EntityRemoved` unsubscribes it.

## Consequences

- At exit, the `OnEndPlay` of the world and entity proxies and the `Detach` of the components now run in every game
  built on `CasaEngineGame` (RPGDemo, the demos, SandBoxGame, a consuming project). The ones read at the time of the change
  (RPGDemo scripts, `RaceFlowCoordinatorComponent.Detach`, `RaceTrackGeneratorComponent.Detach`) use only services that are
  still alive during `UnloadContent`.
- A world cleared by hand and still current at exit is cleared a second time: its components are not detached twice, but
  the world's own proxy receives `OnEndPlay` again. Pairing `OnBeginPlay` and `OnEndPlay` is task B6.
- A game that is disposed without `UnloadContent` having run (a crash, a failed initialization) does not clear its world;
  the process end releases what it held, as before.
- A game that overrides `UnloadContent` must call the base method to keep the clear.
- The steering index no longer registers a component added to an entity after `World.Clear`.
- A consuming project builds against its own copy of the engine and is not changed by this record.
