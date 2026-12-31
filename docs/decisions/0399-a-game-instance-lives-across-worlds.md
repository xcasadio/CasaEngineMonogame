# ADR-0399: A game instance lives across worlds, and a host may own the window

- **Status**: Accepted
- **Date**: 2026-12-24
- **Source**: this chantier: `openspec/changes/archive/2026-12-31-add-game-lifecycle-and-full-play/design.md` (decisions 1 to 4, 8 and 10)

## Context

- A world and its scripts end when the world is replaced. A game that keeps a session, options or sounds from one world to the next had only two places for them: static fields, or its own executable with a subclass of `CasaEngineGame`.
- The editor has its own subclass, `HostedEditorGameAdapter`. The code a game puts in its subclass therefore never runs in Play.
- With the launcher the game owns the window and creates one view per world. In the editor the views belong to the editor, some of them do not show the game, and a game had no way to tell them apart.
- `World.Clear` resets everything a world owns. Nothing told a game that its session ends.

## Decision

- **One object per session.** `GameInstance` is a plain abstract class: no component, no entity, no asset. The engine creates it, calls `OnStart`, `OnWorldLoaded`, `OnWorldResumed`, `OnUpdate` and `OnShutdown`, and forgets it.
- **Declared by the project.** The project key `GameInstanceClass` holds the full name of the class, resolved like every script object (ADR-0075). `EngineRuntimeContext.GameInstanceFactory` comes before the key, for tests and for an executable without a project file. Without either there is no object and nothing changes. A name that is not found stops the start.
- **Order of the calls.** `OnStart` runs before the first world is requested and may choose it. `OnWorldLoaded` and `OnWorldResumed` run just before the events of the same names, so before the first screen. `OnUpdate` is the last step of an update. `OnShutdown` runs once, after the current world is cleared, also when `OnStart` failed.
- **A host.** `IGameHost` is what owns the window when the game does not. It binds each world to its view where the launcher would create a view. `CasaEngineGame.RequestExit`, `HostWindow`, `IsGameActive` and `GameScreenBounds` read the host, or the window of the game without one, so a game does not test where it runs.
- **The views of the game.** `GameManager.GameViews` holds the views that show the game, and only those. `CreateGameView` adds one, and the engine removes it at the next world and at the end of the session. The camera rebinding of ADR-0260 and the assignment of players to views follow this list.
- **Player controllers.** `World.AddPlayerController`, `RemovePlayerController` and `ClearPlayerControllers` are public.
- **Static fields are a rule, not a mechanism.** The state of a session lives in the game instance or in a world. A static field holds only a cache of immutable data. The engine resets nothing in a game assembly.

Rejected: extending `IPlugin` (a plugin lives with its assembly and a project has several), a subclass of `CasaEngineGame` (the cause of the problem), a persistent entity (it belongs to a world), taking the first class found (the result would depend on the order of the assemblies).

## Consequences

- The same game code runs with the launcher, in Play and in a bench executable that gives a factory.
- `OnShutdown` must cope with a start that did not finish.
- A world the game put to sleep belongs to the game (ADR-0293), which clears it in `OnShutdown`.
- A script that calls `Game.Exit()` instead of `RequestExit()` bypasses the host. Its effect in Play is not defined.
- A game that keeps session state in static fields finds it again in the next Play session.
- There is no call before a world is unloaded (`OnEndPlay` of its scripts covers it) and no draw call.
